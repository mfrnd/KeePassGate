"""ADDED (trimmed lists): the versions' lists on real files, the compaction's PLAN 2.4 and 4.4, before anything of
it is built in the product.

Run:  uv run --no-project python -I -X utf8 trim.py PART [ARGS]

The configuration is model\\trim_runs.py's (the ledger, the statements carried with the record staying, Seal
again, the reading of lost versions, rules per profile in the form by what arrived with the profile tags of
STORE.md 609) on files: every gate act is the model's write path written into a real .kdbx by KeePassLib 2.62
through bridge.Bridge under the history rule; every edit, deletion and merge is KeePassLib's or keepassxc-cli's;
every file is read by read.py, with read.TRIM in the trim world.

Parts:
  cells [N] [ONLY] [SEAL]
                     L1 to L4 of trim_runs.py's hand part on real files (L1 with N rounds, 20 unless given), each in
                     the three worlds (trim, untrimmed, plain: the store with no compaction), then every merge both
                     ways by KeePassLib's five methods and four keepassxc-cli releases and a pairing in the copy
                     merged into; each cell's read held across the worlds; C, steps where file and model disagreed.
                     ONLY names sequences, comma separated, `-` for every one; ADDED (refusing seal): SEAL `take`
                     unless given, or `refuse`, the seal over a lost ledger writing the refusals, with the four
                     sequences set again after the seal and read.py's read of each file before its seal
  growth WORLD TOTAL EVERY
                     the growth run of b-growth (growth.py: one gate, 10 clients, 5 names, 20 ruled nodes) under the
                     ledger's configuration with a compaction every EVERY writes, to TOTAL writes, the lists trimmed
                     (WORLD trim) or not (untrimmed): the longest version list and the bytes of strings at each mark
  big                stores of 2,000 and 9,000 versions naming 400,000 and 360,000 renewals, composed in the probe and
                     read from a dump: before a compaction, after it, and after the renewal that trims them, beside
                     the same renewal untrimmed
"""
import os
import statistics
import sys
import time

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
sys.path.insert(0, os.path.join(os.path.dirname(HERE), 'model'))
import bridge as B  # noqa: E402
import cases as C  # noqa: E402
import compact as CP  # noqa: E402
import kp  # noqa: E402
import read as RD  # noqa: E402
import store as S  # noqa: E402
import crdt_model as M  # noqa: E402
import trim_runs as TR  # noqa: E402

P, Q = TR.P, TR.Q


def setup_cells(seal='take'):
    TR.setup(seal=seal)     # ADDED (refusing seal): the seal's form, read.py's seal row with it
    B.decide()
    B.PREFIX = 'tr-' if seal == 'take' else 'trr-'     # ADDED (refusing seal): databases of their own
    B.ROWS = 'off'


def world_on(name):
    M.TRIM = RD.TRIM = name == 'trim'
    M.AUTO = False


def ops_of(name, ops):
    """The steps of a world on files: the plain world leaves every press out; the ledger edited past the history
    limit is `edit11`, as compact.py edits it."""
    out = []
    for op in ops:
        if name == 'plain' and op[0] in ('compact', 'compactsee'):
            continue
        if op[0] == 'edit' and op[2] == ('led',):
            op = ('edit11', op[1], op[2])
        if op[0] == 'merge' and op[1] == 'xc' and len(op) == 4:
            op = op + ('2.8.0',)    # a KeePassXC merge within a sequence: the latest release measured
        if op[0] == 'merge' and op[1] == 'kp_other' and len(op) == 4:
            op = op + ('OverwriteIfNewer',)
        out.append(op)
    return out


def fork(b, tag):
    """A copy of a Bridge whose files are copied into a directory of their own and whose model is cloned."""
    c = B.Bridge.__new__(B.Bridge)
    c.__dict__.update(b.__dict__)
    c.W = b.W.clone()
    c.W.maxclients = getattr(b.W, 'maxclients', 4)
    c.enc = S.Encoder(c.W, b.enc.nodes)
    c.enc.uuid, c.enc.eid = dict(b.enc.uuid), dict(b.enc.eid)
    c.macs = dict(b.macs)
    c.log, c.disagree, c.readdiff = list(b.log), list(b.disagree), list(b.readdiff)
    c.dir = os.path.join(B.WORK, B.PREFIX + tag)
    os.makedirs(c.dir, exist_ok=True)
    for x in os.listdir(c.dir):
        os.remove(os.path.join(c.dir, x))
    c.files = [os.path.join(c.dir, 'f%d.kdbx' % i) for i in range(len(b.files))]
    for a, z in zip(b.files, c.files):
        kp.copy(a, z)
    return c


def gives(r, n, p):
    return frozenset(x.split('.', 1)[1] for x in r['words_raw'].get(n, ()) if x.split('.', 1)[0] == p)


def serves(r):
    ok = r['status'] == 'ok' and r['served']
    return dict(((n, p), gives(r, n, p) if ok else frozenset()) for n in ('root', 'N') for p in M.PROFS)


def line(r):
    L = r.get('ledger', {})
    rules = ' '.join('%s:%s' % (TR.al(p), TR.ml(gives(r, 'N', p))) for p in M.PROFS)
    return '%s; N %s; refusing %d; ledgers %d naming %d; longest after %s' % (
        'served' if r['status'] == 'ok' and r['served'] else r['status'], rules,
        len([o for o, f in r.get('row_values', {}).items() if f is not None and f[0] == 'const']),
        L.get('inforce', 0), L.get('names', 0), L.get('versionAfter', '-'))


def read(b, i):
    return b.as_model(B.rd(b.dump(i), B.DECIDED))


def dialog_line(r):
    """ADDED (refusing seal): what read.py reads of a stopped store, as the seal's dialog shows it: the status, the
    reasons, the ledger's row and the refusals the seal would write."""
    L = r.get('losses') or {}
    led = L.get('ledger') or {}
    return 'store %s; reasons: %s; the ledger told lost %s, versions taken as the plugin\'s own %s, objects refusing' \
        ' %s; the seal would write a refusal for %s' % (
            r['status'], ', '.join(L.get('reasons', [])) or 'none', 'yes' if led.get('lost') else 'no',
            led.get('versionsTakenAsOwn', '-'), led.get('objectsRefusing', '-'),
            ', '.join(s.get('object', s.get('kind', '?')) for s in L.get('seal', [])) or 'nothing')


def part_cells(host, n, only=None, seal='take'):
    setup_cells(seal)
    print('== L1 to L4 on real files, two copies, L1 with %d rounds; each sequence in the three worlds (trim: the' % (n // 2))
    print('   versions\' lists trimmed; untrimmed: the ledger naming summary entries and statements alone; plain: the')
    print('   store with no compaction), then every merge both ways by KeePassLib\'s five methods and four')
    print('   keepassxc-cli releases and a pairing in the copy merged into. Each cell: read.py\'s read of the merged')
    print('   file in each world; the trim world held to the plain and the untrimmed world by what each serves; C,')
    print('   steps where the file and the model disagreed, entry by entry and in the read')
    if seal == 'refuse':    # ADDED (refusing seal)
        print('   ADDED (refusing seal): Seal again over a lost ledger writes a refusal for every object refusing for a')
        print('   lost version, read.py\'s seal row in the same form; L2, L2s, L2e and L2d once more with a plus, every')
        print('   object the seal left granting nothing set again after it; before each seal, read.py\'s read of the')
        print('   file sealed in each world')
    tally = {}
    for label, what, ops, merges in TR.hand_sequences(n, seal):
        if only and label not in only:
            continue
        print()
        print('## %s: %s' % (label, what))
        reads = {}
        notes = {}
        dialogs = {}    # ADDED (refusing seal)
        for name in TR.WORLDS:
            world_on(name)
            b = B.Bridge(host, 2, 'cells-' + name)
            b.W.maxclients = 6
            steps = ops_of(name, ops)
            for k, op in enumerate(steps):
                if seal == 'refuse' and op[0] == 'reseal':     # ADDED (refusing seal)
                    dialogs[name] = (k, dialog_line(B.rd(b.dump(op[1]), B.DECIDED)))
                if not CP.step(b, k, op):
                    b.log.append('%2d %s (does not apply)' % (k, TR.op_text(op)))
            notes[name] = (len(b.disagree), len(b.readdiff), C.c_lines(b, '      '))
            reads[(name, 'before')] = (read(b, 0), read(b, 1))
            for prog_label, prog in C.PROGRAMS:
                for d, s in ((1, 0), (0, 1)):
                    c = fork(b, 'cell-' + name)
                    k = len(steps)
                    CP.step(c, k, C.merge_op(prog, d, s))
                    r = read(c, d)
                    CP.step(c, k + 1, ('pair', d))
                    r2 = read(c, d)
                    reads[(name, prog, d)] = (r, r2, len(c.disagree) - len(b.disagree), len(c.readdiff) - len(b.readdiff),
                                              C.c_lines(c, '         ')[len(notes[name][2]):])
        world_on('untrimmed')
        for name in TR.WORLDS:
            dis, rdd, lines = notes[name]
            print('   %-9s before the merges: copy 0 %s | copy 1 %s [C entries %d, read %d]' % (
                name, line(reads[(name, 'before')][0]), line(reads[(name, 'before')][1]), dis, rdd))
            for x in lines[:4]:
                print(x)
            if name in dialogs:     # ADDED (refusing seal)
                print('      before the seal at %d: %s' % dialogs[name])
        for prog_label, prog in C.PROGRAMS:
            for d, s in ((1, 0), (0, 1)):
                rt, rt2, ce, cr, cl = reads[('trim', prog, d)]
                ru, ru2, _, _, _ = reads[('untrimmed', prog, d)]
                rp, rp2, _, _, _ = reads[('plain', prog, d)]
                flags = []
                for when, a, u_, p_ in (('merged', rt, ru, rp), ('then paired', rt2, ru2, rp2)):
                    w = TR.wider(serves(a), serves(p_))
                    if w:
                        flags.append('%s WIDER THAN NO COMPACTION: %s' % (when, ', '.join(w)))
                    w = TR.wider(serves(a), serves(u_))
                    if w:
                        flags.append('%s WIDER THAN UNTRIMMED: %s' % (when, ', '.join(w)))
                    if TR.wider(serves(p_), serves(a)):
                        flags.append('%s narrower than no compaction' % when)
                    if TR.wider(serves(u_), serves(a)):
                        flags.append('%s narrower than untrimmed' % when)
                cls = 'wider' if any('WIDER' in f for f in flags) else 'narrower' if flags else 'equal'
                tally[(label, cls)] = tally.get((label, cls), 0) + 1
                tally[('C', 'entries')] = tally.get(('C', 'entries'), 0) + ce
                tally[('C', 'read')] = tally.get(('C', 'read'), 0) + cr
                print('   %-28s into %d: %s [C %d, %d]' % (prog_label, d, '; '.join(flags) or 'equal across the worlds',
                                                          ce, cr))
                print('      trim      %s; then %s' % (line(rt), line(rt2)))
                print('      untrimmed %s; then %s' % (line(ru), line(ru2)))
                print('      plain     %s; then %s' % (line(rp), line(rp2)))
                for x in cl:
                    print(x)
    print()
    print('== the cells by sequence, the trim world against the other two after the merge and after the pairing:')
    for key, c in sorted(tally.items()):
        print('   %s: %d' % (' | '.join(key), c))


# ------------------------------------------------------------------ the growth run
def part_growth(host, name, total, every):
    import growth as G
    import random
    B.compaction()
    M.CHAIN = M.CARRY = RD.CHAIN = True
    M.DROP, M.CARRY_RECORD = False, 'stays'
    if S.WITHDRAWN not in S.KINDS:
        S.KINDS = S.KINDS + (S.WITHDRAWN,)
    M.TRIM = RD.TRIM = name == 'trim'
    B.PREFIX = 'tr-'
    print('== the growth run of b-growth (growth.py: one gate, %d clients, 5 names, 20 ruled nodes, writes drawn with'
          ' seed 20261116) under the ledger\'s configuration, the statements carried with the record staying, a'
          ' compaction after every %d writes, to %d writes; the versions\' lists %s' % (
              10, every, total, 'trimmed' if name == 'trim' else 'untrimmed'))
    rng = random.Random(20261116)
    t0 = time.time()
    W = G.setup()
    W.maxclients = 10 ** 6
    work = os.path.join(B.WORK, B.PREFIX + 'growth-' + name)
    os.makedirs(work, exist_ok=True)
    for x in os.listdir(work):
        os.remove(os.path.join(work, x))

    def write(W, rng):
        v = W.fold(W.reps[0])
        if M.ANSWERS and 0.60 <= rng.random() < 0.75:
            c = rng.choice(sorted(M.ckey(c) for c in v['adm']))
            return W.step(('renew', 0, c, rng.choice(['forever', 'ask'])))
        return G.one_write(W, rng)

    def extra(path):
        d = host.dump(path, history=B.DECIDED)
        r = RD.read(d, history=B.DECIDED)
        ents = [e for e in d['entries'].values() if 'KPG.Kind' in e['strings']]
        vers = [e for e in ents if e['strings']['KPG.Kind'] == 'version']
        heads = [e for e in ents if e['strings']['KPG.Kind'] == 'head']
        leds = [e for e in ents if e['strings']['KPG.Kind'] == S.LEDGER_KIND]

        def size(es):
            return sum(sum(len(k.encode()) + len(v.encode()) for k, v in e['strings'].items()) for e in es)
        afters = sorted(len(RD.strict(e['strings']['KPG.Data'])['after'].split()) for e in vers)
        return ('             versions %d, %s bytes of their strings, `after` longest %d, median %s; summary entries'
                ' %d, %s bytes; ledgers %d, %s bytes; read %s, ledger names %s' % (
                    len(vers), '{:,}'.format(size(vers)), afters[-1] if afters else 0,
                    statistics.median(afters) if afters else 0, len(heads), '{:,}'.format(size(heads)), len(leds),
                    '{:,}'.format(size(leds)), r['status'], '{:,}'.format(r['ledger']['names'])))
    print(G.measure(host, W, 'start', os.path.join(work, 'g0.kdbx')))
    done, compactions = 0, 0
    for target in [m for m in (10, 100, 1000, 10000) if m <= total]:
        while done < target:
            if write(W, rng):
                done += 1
                if done % every == 0:
                    assert W.step(('compact', 0))
                    compactions += 1
        p = os.path.join(work, 'g%d.kdbx' % target)
        print(G.measure(host, W, '%d writes' % target, p))
        print(extra(p))
        print('             compactions so far %d' % compactions)
    print('== %.0f s' % (time.time() - t0))


# ------------------------------------------------------------------ the shapes of STORE.md 643
def compose(nver, per, trimmed_renewal):
    """A store of `nver` versions below the root, each naming `per` renewals at its own place, each renewal with
    its deletion record, in the order writes above leave them; then Compact store; then a write above renewing every
    version once. Answers the three dumps and the model's world."""
    B.compaction()
    M.TRIM = RD.TRIM = trimmed_renewal
    W = M.World(1, B.FLAGS)
    W.maxclients = 5
    rep = W.reps[0]
    nodes = {'root': 'aa' * 16, 'N': 'bb' * 16}
    t = W.now()
    stand = []
    for k in range(nver):
        node = 'v%05d' % k
        nodes[node] = '%032x' % (0xee << 120 | k)
        obj = 'rule:' + node
        olds = []
        for j in range(per):
            e = W.mk('ver', obj, data=M.DOCS['r'])
            rep.dels[e.id] = t
            olds.append(e.id)
        e = W.mk('ver', obj, after=olds, data=M.DOCS['r'])
        rep.entries[e.id] = [e.id, t, True]
        stand.append(e)
    W.K[0] |= set(rep.entries)
    W.K[0].add(W.write_head(rep, set(e.id for e in stand)))
    dumps = [('before a compaction', dump_of(W, nodes))]
    assert W.step(('compact', 0))
    dumps.append(('after Compact store', dump_of(W, nodes)))
    v = W.fold(rep)
    W.trim_names = v['replaced'] if trimmed_renewal else None
    t = W.now()
    new = []
    for e in stand:
        n = W.mk('ver', e.obj, after={e.id} | e.after, data=M.DOCS['rw'])
        rep.entries[n.id] = [n.id, t, True]
        new.append(n.id)
    W.trim_names = None
    W.K[0] |= set(new)
    W.K[0].add(W.write_head(rep, set(new)))
    dumps.append(('after the renewal %s' % ('that trims them' if trimmed_renewal else 'untrimmed'), dump_of(W, nodes)))
    return dumps


def dump_of(W, nodes):
    enc = S.Encoder(W, nodes)
    rep = W.reps[0]
    entries = {}
    for eid in sorted(eid for u, (eid, mt, ok) in rep.entries.items() if u == eid):
        u, title, s, prot = enc.entry(eid)
        entries[u] = {'strings': s, 'history': [], 'place': 'S', 'parent': nodes['root'], 'title': title}
    groups = dict((n, {'parent': nodes['root']}) for k, n in nodes.items() if k != 'root')
    return {'root': nodes['root'], 'groups': groups, 'dels': {enc.u(x): 0 for x in rep.dels}, 'entries': entries}


def describe(d):
    ents = list(d['entries'].values())

    def size(es):
        return sum(sum(len(k.encode()) + len(v.encode()) for k, v in e['strings'].items()) for e in es)
    vers = [e for e in ents if e['strings']['KPG.Kind'] == 'version']
    heads = [e for e in ents if e['strings']['KPG.Kind'] == 'head']
    leds = [e for e in ents if e['strings']['KPG.Kind'] == S.LEDGER_KIND]
    afters = [len(RD.strict(e['strings']['KPG.Data'])['after'].split()) for e in vers]
    items = [k for e in heads for k in e['strings'] if k.startswith('KPG.S.')]
    item_after = max([len(RD.strict(e['strings'][k]).get('after', '').split()) for e in heads for k in e['strings']
                      if k.startswith('KPG.S.') and RD.strict(e['strings'][k]).get('kind') == 'version'] + [0])
    longest = max(len(x) for e in ents for x in e['strings'].values())
    return ('versions %d, `after` longest %d, bytes of their strings %s; summary entry %s bytes in %d items, an item\'s'
            ' `after` longest %d; ledgers %d, %s bytes; deletion records %s; longest string %s characters' % (
                len(vers), max(afters + [0]), '{:,}'.format(size(vers)), '{:,}'.format(size(heads)), len(items),
                item_after, len(leds), '{:,}'.format(size(leds)), '{:,}'.format(len(d['dels'])), '{:,}'.format(longest)))


def part_big():
    print('== stores of the shapes of STORE.md 643 (2,000 versions below the root naming 400,000 renewals, 9,000 naming')
    print('   360,000), each renewal an identifier at its own version\'s place with its deletion record; composed in the')
    print('   probe and read from a dump (no KeePass): before a compaction, after Compact store, and after a write above')
    print('   that renews every version once, trimmed (naming the version it renews) and untrimmed (naming that version and')
    print('   everything it names); the sizes of the strings, and read.py\'s read in this Python process, the median of 5')
    print('   after a first')
    for nver, per in ((2000, 200), (9000, 40)):
        for trimmed in (True, False):
            dumps = compose(nver, per, trimmed)
            print('## %d versions naming %s renewals, the renewal %s' % (nver, '{:,}'.format(nver * per),
                                                                     'trimmed' if trimmed else 'untrimmed'))
            for label, d in dumps:
                if not trimmed and label != dumps[-1][0]:
                    continue
                times = []
                for k in range(6):
                    t0 = time.perf_counter()
                    r = RD.read(d, history=True)
                    times.append(time.perf_counter() - t0)
                times = sorted(times[1:])
                print('   %-34s %s' % (label, describe(d)))
                print('   %-34s read %s, ledger names %s, %.1f ms' % ('', r['status'], '{:,}'.format(r['ledger']['names']),
                                                                    times[2] * 1000))


def main():
    sys.stdout.reconfigure(line_buffering=True, newline='\n')
    t0 = time.time()
    part = sys.argv[1]
    if part == 'big':
        part_big()
        print('== %.0f s' % (time.time() - t0))
        return
    host = kp.Host()
    try:
        if part == 'cells':
            part_cells(host, int(sys.argv[2]) if len(sys.argv) > 2 else 20,
                       sys.argv[3].split(',') if len(sys.argv) > 3 and sys.argv[3] != '-' else None,
                       sys.argv[4] if len(sys.argv) > 4 else 'take')     # ADDED (refusing seal): the seal's form
        elif part == 'growth':
            part_growth(host, sys.argv[2], int(sys.argv[3]), int(sys.argv[4]))
        else:
            raise SystemExit('unknown part ' + part)
    finally:
        host.close()
    print('== %.0f s' % (time.time() - t0))


if __name__ == '__main__':
    main()
