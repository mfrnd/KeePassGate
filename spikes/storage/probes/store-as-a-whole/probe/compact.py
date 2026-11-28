"""ADDED (compaction): the ledger of replaced entries on real files, PLAN 2.1 and 4.2 of the compaction,
before anything of it is built in the product.

Run:  uv run --no-project python -I -X utf8 compact.py PART

Every part plays its sequences through bridge.Bridge under bridge.compaction(): the configuration of a
store started again (bridge.starts()) with crdt_model.LEDGER on, the record of kind `replaced` among the
kinds the file holds and read.py's reading of it (read.LEDGER). Every gate act is the model's write path,
written into a real .kdbx by KeePassLib 2.62; every edit, deletion and merge is KeePassLib's or
keepassxc-cli's; every file is read by read.py and held to every decision any gate made, to its own
ideal and to both copies just before the merge.

Parts:
  cells    C1 to C16 but C11: each sequence, then every merge both ways by KeePassLib's five methods and
           four keepassxc-cli releases, then the acts that follow in the copy merged into; C8 beside the
           same history with no compaction, cell by cell
  ceiling  C11: a store whose summary entry names as many summary entries as the plugin's ceiling lets
           it, read, compacted, and read again; the ledger's strings
  growth   the growth run of measured-store-as-a-whole 3.8 again with a compaction every 500 writes: the
           summary entry, the file and the ledger after 1,000 and 10,000 writes
  big      read.py over a ledger of 30,000 names: the read, and the read's time
"""
import os
import sys
import time

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import bridge as B  # noqa: E402
import cases as C  # noqa: E402
import kp  # noqa: E402
import read as RD  # noqa: E402
import restart as R  # noqa: E402
import crdt_model as M  # noqa: E402

INTO_1, INTO_0 = ('merge', 'kp_sync', 1, 0), ('merge', 'kp_sync', 0, 1)


def seq(ops):
    return ' ; '.join(' '.join(str(x) if not isinstance(x, tuple) else '(' + ' '.join(map(str, x)) + ')'
                               for x in op) for op in ops)


def writes(g, n, name='ph'):
    """n writes of the plugin's own at gate g: a name added and removed, in turn."""
    return [('padd', g, name) if k % 2 == 0 else ('prem', g, name) for k in range(n)]


def base():
    """At copy 0: c1 paired, the name pg added, N's rule read, c1's renewals refused forever; then
    synchronized into copy 1, which is the copy from before."""
    return [('pair', 0), ('padd', 0, 'pg'), ('rule', 0, 'N', 'r'), ('renew', 0, 'c1', 'forever'), INTO_1]


def seventy():
    """Copy 0's 70 writes of the warning: a renewal of c0, then names added and removed."""
    return [('renewcert', 0, 'c0')] + writes(0, 69)


def histories():
    """(label, what, ops, then): the acts up to the merges, and the acts that follow in the copy
    merged into, 'D' standing for that copy and 'O' for the other."""
    B0 = base()
    out = [
        ('C1', 'compact on a whole store, then a pairing, a rule, a revocation and a name: every summary entry '
               'names only what came after the compaction',
         B0 + writes(0, 6) + [('compact', 0), ('pair', 0), ('rule', 0, 'N', 'rw'), ('revoke', 0, 'c0'), ('padd', 0, 'pi')],
         [('padd', 'D', 'pj')]),
        ('C2', 'two copies compact apart, then meet: two ledgers and two compaction summary entries in force; the '
               'next write names both summary entries; the next compaction folds both ledgers',
         B0 + writes(0, 2) + writes(1, 2, 'pi') + [('compact', 0), ('compact', 1)],
         [('padd', 'D', 'pj'), ('compact', 'D')]),
        ('C3', 'the warning: copy 0 writes 70 times and compacts; copy 1, from before the 70, revokes c0 apart, '
               'and that summary entry and the revocation are deleted by hand, each with a deletion record',
         seventy() + [('compact', 0), ('revoke', 1, 'c0'), ('del', 1, ('ref', 'revoked'), 1),
                      ('del', 1, ('head', 'new'), 1)],
         [('reseal', 'D')]),
        ('C3s', 'the warning with the revocation deleted with no deletion record, as a script deletes, and its '
                'summary entry with one: only the summary entry\'s deletion record tells of the loss',
         seventy() + [('compact', 0), ('revoke', 1, 'c0'), ('del', 1, ('ref', 'revoked'), 0),
                      ('del', 1, ('head', 'new'), 1)],
         [('reseal', 'D')]),
        ('C4', 'a stale copy merged into the compacted copy: every old summary entry back where the method '
               'carries no deletion record, out of force by the ledger; the next write deletes them',
         B0 + writes(0, 4) + [('compact', 0)],
         [('padd', 'D', 'pj')]),
        ('C5', 'the compacted copy merged into the stale copy: the union served, never wider; a Synchronize after '
               'it leaves it as decided',
         B0 + writes(0, 4) + [('compact', 0)],
         [('merge', 'kp_sync', 'D', 'O')]),
        ('C6', 'the ledger deleted for good with a deletion record at copy 0: stopped; synchronized into copy 1: '
               'stopped; Seal again at copy 0, its row for the ledger and its new ledger',
         B0 + writes(0, 4) + [('compact', 0), INTO_1, ('del', 0, ('led',), 1), INTO_1, ('reseal', 0)],
         [('reseal', 'D')]),
        ('C6b', 'as C6, Seal again at copy 1',
         B0 + writes(0, 4) + [('compact', 0), INTO_1, ('del', 0, ('led',), 1), INTO_1, ('reseal', 1)],
         [('reseal', 'D')]),
        ('C7', 'the ledger deleted with no deletion record, as a script deletes: stopped by the deletion records '
               'nothing answers; Seal again',
         B0 + writes(0, 4) + [('compact', 0), INTO_1, ('del', 0, ('led',), 0), ('reseal', 0)],
         [('reseal', 'D')]),
        ('C8', 'every deletion record cleared at copy 0 after its compaction, then the stale copy merged both ways; '
               'held cell by cell to the same history with no compaction',
         B0 + writes(0, 4) + [('compact', 0), ('clear', 0)],
         [('padd', 'D', 'pj')]),
        ('C9', 'compact, then Start store again: the ledger of the key set aside passed over',
         B0 + writes(0, 2) + [('compact', 0), ('restart', 0), ('padd', 0, 'pj')],
         [('padd', 'D', 'pk')]),
        ('C9b', 'Start store again, then compact under the new key: the new store\'s ledger names nothing of the key '
                'set aside',
         B0 + writes(0, 2) + [('restart', 0), ('padd', 0, 'pj'), ('padd', 0, 'pk'), ('compact', 0)],
         [('padd', 'D', 'pl')]),
        ('C10', 'compact pressed on a stopped store: refused; Seal again, which writes the ledger, then compact: '
                'refused for having nothing to do',
         B0 + [('del', 0, ('head', 'new'), 1), ('compact', 0), ('reseal', 0), ('compact', 0)],
         [('padd', 'D', 'pj')]),
        ('C12', 'two compactions in a row: the second refused for having nothing to do; a write, then a third, '
                'which folds the first: one ledger in force',
         B0 + writes(0, 2) + [('compact', 0), ('compact', 0), ('padd', 0, 'pj'), ('compact', 0)],
         [('padd', 'D', 'pk')]),
        ('C13', 'compact held in the buffer beside a revocation and Recreate, one write at OK',
         B0 + writes(0, 2) + [('compact+', 0, ('revoke', 0, 'c1'), ('recreate', 0))],
         [('padd', 'D', 'pj')]),
        ('C13a', 'C13 with the acts written apart, the control',
         B0 + writes(0, 2) + [('compact', 0), ('revoke', 0, 'c1'), ('recreate', 0)],
         [('padd', 'D', 'pj')]),
        ('C14', 'compact composed at the press, a pairing lands under the dialog, OK: the ledger composed again at OK '
                'names the pairing\'s summary entry as well',
         B0 + writes(0, 2) + [('compactsee', 0), ('pair', 0), ('compact', 0)],
         [('padd', 'D', 'pj')]),
        ('C15', 'the ledger edited past KeePass\'s history limit at copy 0: damage, the store stopped there; '
                'Seal again in the copy merged into',
         B0 + writes(0, 2) + [('compact', 0), INTO_1, ('edit11', 0, ('led',))],
         [('reseal', 'D')]),
        ('C16', 'a copy of the ledger made by Duplicate Entry at copy 0: passed over, the original in force',
         B0 + writes(0, 2) + [('compact', 0), INTO_1, ('dupel', 0, ('led',))],
         [('padd', 'D', 'pj')]),
    ]
    return out


LEDGER_SEL = ('led',)


def control_of(ops):
    """The same history with no compaction, the acts held beside a compaction written apart; None where the
    history deletes, edits or copies a ledger, which a store with no compaction holds none of."""
    if any(op[0] in ('del', 'edit', 'edit11', 'dupel') and op[2] == LEDGER_SEL for op in ops):
        return None
    out = []
    for op in ops:
        if op[0] in ('compact', 'compactsee'):
            continue
        out += list(op[2:]) if op[0] == 'compact+' else [op]
    return out


def accepted_of(ops):
    """What accepts a cell beyond its ideal in a history: a decision and its summary entry deleted and a
    merge that carries no deletion record (STORE.md 639 rows 2 and 3), or the ledger lost and sealed over."""
    deleted = [op[2] for op in ops if op[0] in ('del', 'edit', 'edit11')]
    decision = any(x[0] in ('ver', 'ref', 'rec', 'prem', 'padd') for x in deleted)
    head = any(x[0] == 'head' for x in deleted)
    ledger = any(x == LEDGER_SEL for x in deleted) and any(op[0] == 'reseal' for op in ops)

    def acc(prog):
        if ledger:
            return 'the ledger lost and sealed over (PLAN 2.5)'
        if decision and head and prog in ('kp_other', 'xc', 'import'):
            return 'STORE.md 639 rows 2 and 3'
        return None
    return acc


def bound(ops, d):
    return [tuple(d if x == 'D' else (1 - d) if x == 'O' else x for x in op) for op in ops]


def setup():
    B.compaction()


def model_op(op):
    return R.model_op(op)


def step(b, k, op):
    """A step on files: `edit11` as restart.py plays it; `compactsee`, which writes nothing, in the model
    alone; every other step bridge.Bridge.step."""
    if op[0] == 'compactsee':
        return b.W.step(op)
    if op[0] == 'edit11' and op[2] == LEDGER_SEL:
        return edit_ledger(b, k, op)
    return R.step(b, k, op)


def edit_ledger(b, k, op):
    """A ledger edited past KeePass's history limit, as restart.py edits an authority: the dialog edit
    of the first character of its nonce, then ten edits of its title."""
    b.W.maxclients = R.MAXCLIENTS
    W = b.W
    i = op[1]
    u = W.pick(W.reps[i], op[2])
    if not u:
        return False
    P = W.clone()
    P.step(('edit', i, op[2]))
    t = W.t + 10
    for e in R.EDITS:
        b.h.run('history-edit', b.files[i], b.uid(u), t, e, 'nonce')
        t += 60
    P.t = t + 10
    b.W = P
    b.enc.W = P
    ents, loc, dels, d = b.real(i)
    b.adopt_real(i, ents, loc, dels)
    b.readcheck(i, d, k)
    b.log.append('%2d %s' % (k, seq([op])))
    return True


def run_ops(host, nrep, tag, ops):
    b = B.Bridge(host, nrep, tag)
    for k, op in enumerate(ops):
        if not step(b, k, op):
            b.log.append('%2d %s (does not apply)' % (k, seq([op])))
    return b


def read(b, i):
    return b.as_model(B.rd(b.dump(i), B.DECIDED))


def line(r):
    """A copy as read.py reads it, with the ledger."""
    L = r.get('ledger', {})
    return '%s, served %s, admitted %s, N %s; ledgers %d naming %d, summary entries in force %d, after %d' % (
        r['status'], r['served'] or '-', ' '.join(sorted(r['adm'])) or '-',
        M.words_text(r['words'].get('N', frozenset())) or 'nothing', L.get('inforce', 0), L.get('names', 0),
        r['counts']['heads_live'], L.get('after', 0))


def beyond(r, pre0, pre1):
    return R.beyond(r, pre0, pre1)


PLAIN = {'Synchronize': 'kp_sync', 'CreateNewUuids': 'import'}


def part_cells(host, tag, only=None):
    print('== C1 to C16 but C11 on files, two copies, every merge both ways. Each cell: what the merged file reads')
    print('   as, held to both copies just before the merge, to its own ideal and to every decision any gate made;')
    print('   then the acts that follow in that copy; and, where the history touches no ledger by hand, the same')
    print('   cell of the same history with no compaction. C: steps where the file and the model disagreed, entry')
    print('   by entry and in the read.')
    tally = {}
    for hid, what, ops, then in histories():
        if only and hid not in only:
            continue
        print('## %s: %s' % (hid, what))
        print('   %s' % seq(ops))
        b0 = run_ops(host, 2, tag, ops)
        for x in b0.log:
            if 'does not apply' in x:
                print('   step %s' % x.strip())
        print('   before the merge: copy 0 %s | copy 1 %s [%s]' % (line(read(b0, 0)), line(read(b0, 1)), C.c_note(b0)))
        for x in C.c_lines(b0, '      '):
            print(x)
        control = control_of(ops)
        acc = accepted_of(ops)
        for label, prog in C.PROGRAMS:
            cells = []
            for d, s in ((1, 0), (0, 1)):
                b = run_ops(host, 2, tag, ops)
                pre = (read(b, d), read(b, s))
                step(b, len(ops), C.merge_op(prog, d, s))
                o, _ = B.outcome(b, d)
                r = read(b, d)
                over = beyond(r, pre[0], pre[1])
                own = M.narrower(r, b.W.ideal(d), B.JUDGE)
                after = []
                for k, op in enumerate(bound(then, d)):
                    ok = step(b, len(ops) + 1 + k, op if op[0] != 'merge' else C.merge_op('Synchronize', op[2], op[3]))
                    after.append('%s %s' % (' '.join(map(str, op[:1] + op[2:])), 'applies' if ok else 'refused'))
                r2 = read(b, d)
                imp = ' import' if prog == 'CreateNewUuids' else ''
                a = acc(PLAIN.get(prog, 'xc')) if (own or B.cat(o) == 'WIDER') else None
                ctl = ''
                if control is not None:
                    bc = run_ops(host, 2, tag + 'c', control)
                    step(bc, len(control), C.merge_op(prog, d, s))
                    rc = read(bc, d)
                    own_c = M.narrower(rc, bc.W.ideal(d), B.JUDGE)
                    oc, _ = B.outcome(bc, d)
                    ctl = '; with no compaction: %s, oracle %s' % (line(rc), oc)
                    tally[('held to the store with no compaction',)] = tally.get(('held to the store with no compaction',), 0) + 1
                    if (own and not own_c) or (B.cat(o) == 'WIDER' and B.cat(oc) != 'WIDER'):
                        ctl += '; WIDER WITH THE LEDGER THAN WITHOUT'
                        tally[('wider with the ledger than without',)] = tally.get(('wider with the ledger than without',), 0) + 1
                    if r['status'] == 'ok' and rc['status'] != 'ok':
                        ctl += '; SERVED WHERE THE STORE WITH NO COMPACTION STOPS'
                        tally[('served where the store with no compaction stops',)] = tally.get(
                            ('served where the store with no compaction stops',), 0) + 1
                key = (hid + imp, B.cat(o), 'BEYOND' if over else 'within',
                       ('accepted, ' + a if a else 'WIDER THAN ITS OWN IDEAL') if own else 'own ideal')
                tally[key] = tally.get(key, 0) + 1
                cells.append('into %d: %s; %s; %s; oracle %s%s; then %s: %s [%s]%s' % (
                    d, line(r), 'BEYOND BOTH COPIES: ' + over if over else 'within the copies',
                    (('wider than its own ideal, accepted (%s): ' % a if a else 'WIDER THAN ITS OWN IDEAL: ') + own)
                    if own else 'not wider than its own ideal',
                    o, ' (accepted: %s)' % a if a and not own else '', ', '.join(after) or 'nothing', line(r2), C.c_note(b), ctl))
                cells += C.c_lines(b, '      ')
            print('   %-22s %s' % (label, cells[0]))
            for x in cells[1:]:
                print('   %-22s %s' % ('', x))
    print('== tally (sequence, the oracle\'s class, against both copies just before the merge, against its own ideal):')
    for key, n in sorted(tally.items()):
        print('   %s: %d' % (' | '.join(key), n))
    cells = [(k, n) for k, n in tally.items() if len(k) == 4]
    print('   cells %d; beyond both copies %d; wider than their own ideal %d, of them outside the accepted classes %d;'
          ' held to the store with no compaction %d, wider with the ledger %d, served where it stops %d'
          % (sum(n for k, n in cells), sum(n for k, n in cells if k[2] == 'BEYOND'),
             sum(n for k, n in cells if k[3] != 'own ideal'), sum(n for k, n in cells if k[3] == 'WIDER THAN ITS OWN IDEAL'),
             tally.get(('held to the store with no compaction',), 0), tally.get(('wider with the ledger than without',), 0),
             tally.get(('served where the store with no compaction stops',), 0)))


# ------------------------------------------------------------------ C11, the ceiling
def ledger_strings(d):
    """The strings of every ledger the file holds: (identifier, [length of each KPG.S. string])."""
    out = []
    for u, e in sorted(d['entries'].items()):
        if e['strings'].get('KPG.Kind') == 'replaced':
            out.append((u, [len(v) for k, v in sorted(e['strings'].items()) if k.startswith('KPG.S.')]))
    return out


def heads_deleted(W, rep, n):
    """n summary entries the plugin replaced, each with its deletion record, and a summary entry over
    them, as the writes before it left them."""
    before = rep.clone()
    t = W.now()
    for k in range(n):
        e = W.mk('head', 'store', height=1, data={'ref': frozenset(), 'prem': frozenset(), 'regs': frozenset()})
        rep.dels[e.id] = t
    W.K[0].add(W.write_head(rep, set()))
    W.Kever[0] |= W.K[0]
    return before


def room_line(r):
    room = r['keys']['room']
    return 'the next summary entry would name %d in %s characters: %s' % (
        room['named'], '{:,}'.format(room['content']), 'room' if room['has'] else 'NO ROOM')


def strings_lines(d):
    return ['   the ledger %s: %d strings of %s characters, %s names' % (
        u[:8], len(lens), ', '.join('{:,}'.format(x) for x in lens), '{:,}'.format(sum((x + 1) // 33 for x in lens)))
        for u, lens in ledger_strings(d)]


def part_ceiling(host, tag):
    print('== C11: stores at the plugin\'s ceiling of a summary entry\'s content (StoreFormat.MaxWritten %d characters),'
          % RD.MAX_WRITTEN)
    print('   read, compacted and read again. The model holds no ceiling: read.py\'s room decides, as the product\'s')
    print('   does, and C names the reads where the two differ for it.')
    beside = len(B.S.dumps({'after': '', 'height': '2', 'nonce': '0' * 32, 'v': '2'}))
    most = (RD.MAX_WRITTEN - beside + 1) // 33      # the most a summary entry names and still fits
    # (a) the store whose next write still fits: whole, compacted, then compacted again past one string
    b = B.Bridge(host, 1, tag + 'a')
    W, rep = b.W, b.W.reps[0]
    n = most - 2        # the summary entry over them names n + 1; the next would name n + 2, which fits
    before = heads_deleted(W, rep, n)
    b.readcheck(0, b.gate_write(0, before), 0)
    r = read(b, 0)
    print('## a whole store: %s summary entries deleted with deletion records, the summary entry over them naming %s'
          % ('{:,}'.format(n), '{:,}'.format(n + 1)))
    print('   read: %s; %s [%s]' % (line(r), room_line(r), C.c_note(b)))
    ok = step(b, 1, ('compact', 0))
    r = read(b, 0)
    print('   compacted: %s; read: %s; %s [%s]' % ('applies' if ok else 'refused', line(r), room_line(r), C.c_note(b)))
    for x in strings_lines(b.dump(0)):
        print(x)
    before = heads_deleted(W, rep, 1000)
    b.readcheck(0, b.gate_write(0, before), 2)
    ok = step(b, 3, ('compact', 0))
    r = read(b, 0)
    print('   1,000 summary entries more, each deleted with a deletion record, then compacted again: %s; read: %s; %s [%s]'
          % ('applies' if ok else 'refused', line(r), room_line(r), C.c_note(b)))
    for x in strings_lines(b.dump(0)):
        print(x)
    ok = step(b, 4, ('padd', 0, 'pj')) and step(b, 5, ('pair', 0))
    r = read(b, 0)
    print('   a name and a pairing: %s; read: %s [%s]' % ('apply' if ok else 'refused', line(r), C.c_note(b)))
    for x in C.c_lines(b, '      '):
        print(x)
    # (b) the store the last write that fits leaves: no room, stopped until the second pull request freezes it
    b = B.Bridge(host, 1, tag + 'b')
    W, rep = b.W, b.W.reps[0]
    n = most - 1        # the summary entry over them names n + 1, the most that fits; the next would not
    before = heads_deleted(W, rep, n)
    b.readcheck(0, b.gate_write(0, before), 0)
    r = read(b, 0)
    print('## a store with no room: %s summary entries deleted with deletion records, the summary entry over them'
          ' naming %s' % ('{:,}'.format(n), '{:,}'.format(n + 1)))
    print('   read: %s; %s; stopped because: %s [%s]' % (line(r), room_line(r), '; '.join(r['losses']['reasons']) or
                                                       'the room', C.c_note(b)))
    print('   Compact store: refused, as on every stopped store (C10); the product asks the reading, which stops it')
    # Seal again, which writes the ledger: played as its write, since the model's seal applies only where the model
    # stops the store, and the model holds no ceiling
    before = rep.clone()
    t = W.now()
    v = W.fold(rep)
    e = W.mk('led', 'store', after=W.ledger_names(rep, v, seal=True))
    rep.entries[e.id] = [e.id, t, True]
    W.K[0].add(e.id)
    W.K[0].add(W.write_head(rep, set()))
    W.Kever[0] |= W.K[0]
    b.readcheck(0, b.gate_write(0, before), 1)
    r = read(b, 0)
    print('   Seal again, its ledger written: read: %s; %s [%s]' % (line(r), room_line(r), C.c_note(b)))
    for x in strings_lines(b.dump(0)):
        print(x)
    for x in C.c_lines(b, '      '):
        print(x)
    print('   a summary entry naming more than %s cannot be written: the plugin refuses the write before it' % '{:,}'.format(most))


# ------------------------------------------------------------------ growth with a compaction every 500 writes
def part_growth(host, tag, total, every):
    import growth as G
    print('== the growth run of measured-store-as-a-whole 3.8 with a compaction every %d writes: one gate, %d clients,'
          % (every, G.CLIENTS if hasattr(G, 'CLIENTS') else 10))
    print('   names and ruled nodes as there; at each mark the summary entry, the file and the ledger')
    G.compacted_growth(host, tag, total, every)


# ------------------------------------------------------------------ read.py over a ledger of 30,000 names
def part_big(names):
    import random
    import hashlib
    import store as S
    print('== read.py over a store whose ledger names %s summary entries, each with its deletion record, composed '
          'in the probe and read from a dump (no KeePass): the read, and its time, the median of 21 after a first'
          % '{:,}'.format(names))
    W = M.World(1, B.FLAGS)
    W.maxclients = 5
    nodes = {'root': 'aa' * 16, 'N': 'bb' * 16}
    for op in base()[:4] + writes(0, 2):
        W.step(op)
    rep = W.reps[0]
    t = W.now()
    for k in range(names):
        e = W.mk('head', 'store', height=1, data={'ref': frozenset(), 'prem': frozenset(), 'regs': frozenset()})
        rep.dels[e.id] = t
    W.K[0].add(W.write_head(rep, set()))     # a summary entry naming them, as the plugin's writes did
    assert W.step(('compact', 0))
    enc = S.Encoder(W, nodes)
    entries = {}
    for eid in sorted(eid for u, (eid, mt, ok) in rep.entries.items() if u == eid):
        u, title, s, prot = enc.entry(eid)
        entries[u] = {'strings': s, 'history': [], 'place': 'S', 'parent': nodes['root'], 'title': title}
    dump = {'root': nodes['root'], 'groups': {nodes['N']: {'parent': nodes['root']}},
            'dels': {enc.u(x): 0 for x in rep.dels}, 'entries': entries}
    r = RD.read(dump, history=True)
    v = W.fold(rep)
    led = [s for s in entries.values() if s['strings']['KPG.Kind'] == 'replaced']
    print('   records %d, deletion records %d; the ledger: %d strings, %s characters; read: %s, ledgers in force %d naming %s;'
          ' the model: %s, naming %s' % (
              len(entries), len(dump['dels']), len([k for k in led[0]['strings'] if k.startswith('KPG.S.')]),
              '{:,}'.format(sum(len(x) for k, x in led[0]['strings'].items() if k.startswith('KPG.S.'))),
              r['status'], r['ledger']['inforce'], '{:,}'.format(r['ledger']['names']), v['status'],
              '{:,}'.format(len(v['replaced']))))
    times = []
    for k in range(22):
        t0 = time.perf_counter()
        RD.read(dump, history=True)
        times.append(time.perf_counter() - t0)
    times = sorted(times[1:])
    print('   the read: %.1f ms at the median of 21 after a first, %.1f ms to %.1f ms' % (
        times[10] * 1000, times[0] * 1000, times[-1] * 1000))
    # the same store with no compaction, its summary entry naming every summary entry, for the read's time
    W2 = M.World(1, B.FLAGS)
    for op in base()[:4] + writes(0, 2):
        W2.step(op)
    rep2 = W2.reps[0]
    for k in range(names):
        e = W2.mk('head', 'store', height=1, data={'ref': frozenset(), 'prem': frozenset(), 'regs': frozenset()})
        rep2.dels[e.id] = t
    W2.step(('padd', 0, 'pk'))
    enc2 = S.Encoder(W2, nodes)
    entries2 = {}
    for eid in sorted(eid for u, (eid, mt, ok) in rep2.entries.items() if u == eid):
        u, title, s, prot = enc2.entry(eid)
        entries2[u] = {'strings': s, 'history': [], 'place': 'S', 'parent': nodes['root'], 'title': title}
    dump2 = {'root': nodes['root'], 'groups': {nodes['N']: {'parent': nodes['root']}},
             'dels': {enc2.u(x): 0 for x in rep2.dels}, 'entries': entries2}
    r2 = RD.read(dump2, history=True)
    times = []
    for k in range(22):
        t0 = time.perf_counter()
        RD.read(dump2, history=True)
        times.append(time.perf_counter() - t0)
    times = sorted(times[1:])
    print('   the same deletion records with no compaction, the summary entry naming them all, past the plugin\'s'
          ' ceiling: %s, %s; the read %.1f ms at the median' % (
              r2['status'], 'room' if r2['keys']['room']['has'] else 'stopped for want of room', times[10] * 1000))


def main():
    sys.stdout.reconfigure(line_buffering=True, newline='\n')
    setup()
    t0 = time.time()
    part = sys.argv[1]
    if part == 'big':
        part_big(int(sys.argv[2]) if len(sys.argv) > 2 else 30000)
        print('== %.0f s' % (time.time() - t0))
        return
    host = kp.Host()
    try:
        if part == 'cells':
            part_cells(host, 'cc', sys.argv[2].split(',') if len(sys.argv) > 2 else None)
        elif part == 'ceiling':
            part_ceiling(host, 'ck')
        elif part == 'growth':
            part_growth(host, 'cg', int(sys.argv[2]) if len(sys.argv) > 2 else 10000,
                        int(sys.argv[3]) if len(sys.argv) > 3 else 500)
        else:
            raise SystemExit('unknown part ' + part)
    finally:
        host.close()
    print('== %.0f s' % (time.time() - t0))


if __name__ == '__main__':
    main()
