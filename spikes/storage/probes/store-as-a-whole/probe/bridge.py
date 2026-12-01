"""The recommended store over real files, beside the model's prediction.

A copy in spirit of probes\\crdt\\survival\\probe\\bridge.py, rewritten for the store as decided.
Every gate act is the model's write path (the family's crdt_model.py under STORE, through
model_ext.LWorld with every entry counted wherever it sits), written into a real .kdbx as entries
with a keyed check (store.py). Every other step is done on the file by KeePassLib 2.62 or
keepassxc-cli. After each step:

- the model's prediction for the file is compared with the file, entry by entry and record by
  record (as the survival critique's bridge did), and the read rule of read.py is applied to the
  file and compared with the model's read of its prediction (C of the brief);
- the model then continues from what the file holds.

After a Synchronize at a gate, the repair of change 7 runs on what the file holds: the gate's state
before the merge against the merged file, and what takes access away again is written into the file
before it is saved (and, with both=True, into the other file of the Synchronize too, as KeePass
writes the merged database to both; that order is read, not run).

ADDED (decided store): `decide()` switches the module to the store as decided on 2026-11-16: no
repair after a Synchronize (decision 14), and every read through the history rule (decision 7):
read.py with `history`, over dumps that carry each entry's history items; the model adopts an entry
as intact when any of its versions passes the check, which is what the rule counts. Its databases go
to `work\\d-<tag>`, so that both configurations can run at once.

ADDED (two readings): two further configurations of the store as decided. `rewrite(form)`: at every
write of the plugin's own (a gate act, never a merge and never a read), after the act, every record
of that file that counts only by its history is written again so that its written version is
current again (Store.cs `rewrite`, form 'backup' or 'cleared'). `copies(variant)`: every read by
read.py's reading of a copy under another identifier ('held' or 'exempt'), and a gate act refused
where that reading stops the store while the model, which holds no such reading, would write.
`recanon(i)` writes a record counted from a copy under the identifier its content gives. Their
databases go to `work\\w<form>-<tag>` and `work\\c<variant>-<tag>`.

ADDED (copies extended): `extended(level, variant, ...)`, the store as decided read with read.py's
wider readings of a copy (its `ext`), with rules per profile switched on in the model and in
read.py. Under it `outcome` also reads the same file as the store as decided does and counts, in
TRANS, how the answer moved, and in MONO every answer that grants what the file's own records do
not. A gate act is refused where the reading serves no authority and the act needs an authority.
`seal_copies(i)` is Seal again after a stop that a copy caused: a summary entry over the file's own
records that names the copies it acknowledges, and writes nothing from them. The databases go to
`work\\x<level><variant>-<tag>`.
"""
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
sys.path.insert(0, os.path.join(os.path.dirname(HERE), 'model'))
import kp  # noqa: E402
import read as RD  # noqa: E402
import store as S  # noqa: E402
import crdt_model as M  # noqa: E402
import model_ext as X  # noqa: E402

WORK = os.path.join(kp.FAMILY, 'work')
TREE = 'ab112233445566778899aabbccddeeff'
# The model's switches in the bridge: the store, with change 4 off (a rule written at the dialog's
# OK, since no file shows a rule waiting in memory) and the repair done here on real files.
FLAGS = M.STORE.but(pending=False, repair=False)
METHODS = ('Synchronize', 'OverwriteIfNewer', 'OverwriteExisting', 'KeepExisting', 'CreateNewUuids')
RELEASES = ('2.4.2', '2.6.6', '2.7.12', '2.8.0')
DECIDED = False     # ADDED (decided store): set by decide()
REWRITE = None      # ADDED (two readings): 'backup' or 'cleared', set by rewrite()
COPIES = None       # ADDED (two readings): 'held' or 'exempt', set by copies()
PREFIX = ''         # ADDED (two readings): the configuration's directories under work
EXT = None          # ADDED (copies extended): read.py's `ext`, set by extended()
TRANS = {}          # ADDED (copies extended): (the store as decided, the reading) -> files
MONO = []           # ADDED (copies extended): answers wider than the file's own records give


def decide():
    """ADDED (decided store): no repair, and the history rule in every read."""
    global DECIDED, PREFIX
    DECIDED = True
    PREFIX = 'd-'   # ADDED (two readings): what was written inline before


def rewrite(form):
    """ADDED (two readings): the store as decided, and an edited record written again at the
    plugin's next own write."""
    global REWRITE, PREFIX
    decide()
    REWRITE, PREFIX = form, 'w%s-' % form[0]
    if form == 'none':      # the control: the same parts with nothing written again
        REWRITE = None


def copies(variant):
    """ADDED (two readings): the store as decided, read with a record that can only take access away
    counted from a copy under another identifier."""
    global COPIES, PREFIX
    decide()
    COPIES, PREFIX = variant, 'c%s-' % variant[0]


def extended(level, variant, **toggles):
    """ADDED (copies extended): the store as decided, read with a wider reading of a copy."""
    global COPIES, EXT, PREFIX
    decide()
    COPIES = variant
    tag = level[0]
    if level.endswith('-items'):    # 'cap-items': the items of a copied summary entry count as well
        level, tag = level[:-6], 'i'
        toggles = dict(toggles, heads=True)
    EXT = dict(rules=level, settle=False, heads=False, key=False)
    EXT.update(toggles)
    PREFIX = 'x%s%s-' % (tag, variant[0])
    M.PP = True
    RD.PP = True


ROWS = None     # ADDED (rules per profile): set by rows()


def rows(variant):
    """ADDED (rules per profile): the store as decided, with a rule stored as a record for each node
    and profile and the node's switch as a record of its own (crdt_model.ROWS, read.ROWS).
    `variant` is how a removed row is written: 'empty' (decided), 'again' or 'off' (the control)."""
    global PREFIX, ROWS
    decide()
    ROWS = variant
    M.ROWS = variant
    M.PP = True
    RD.PP = True
    RD.ROWS = True
    PREFIX = 'p%s-' % variant[0]


NODES = ('N', 'root')       # ADDED (owed forms): the nodes the model and read.py are compared at
JUDGE = ('root', 'N')       # ADDED (owed forms): the nodes a file is held to the oracle at, in order


def owed(profs, letters, levels):
    """ADDED (owed forms): rules per profile with more profiles, the letters of a rule, and, with
    three levels, the group General between the root and N as the model's node 'G'."""
    global NODES, JUDGE
    M.configure(profs, letters, levels)
    S.PROFS = tuple(profs)
    S.LETTERS = letters
    RD.LETTERS = letters
    if levels == 3:
        NODES, JUDGE = ('N', 'root', 'G'), ('root', 'G', 'N')


def dep(form, variant):
    """ADDED (S34 forms): rules per profile under a form of `S34-DESIGN.md`, DEP None, 'seen' or
    'above', with a removed row written as `variant`, in the model and in the file's texts. Called
    after rows() and owed(); a part may call it again to play the store as decided beside."""
    global ROWS
    M.DEP, S.DEP = form, form
    M.ROWS = ROWS = variant


def answers():
    """ADDED (renewal answers): the store as decided with the standing answers to a renewal of
    crdt_model.ANSWERS, in the model and in read.py, each certificate and client key written as 64
    hexadecimal characters (store.HEX), and the reading of lost versions of `measured-lost-settled`
    (JUDGE `lost`), so that a lift names in `lost` what it settles. Rules stay a version of a node's
    whole rule, as in the store as decided."""
    global PREFIX
    decide()
    M.ANSWERS = RD.ANSWERS = S.HEX = True
    M.JUDGE = RD.JUDGE = 'lost'
    PREFIX = 'an-'


def seal():
    """ADDED (seal again): the configuration of answers(), with Seal again as PLAN 3.1 of the pull
    request that builds it designs it (crdt_model.SEAL) and read.py's listing of what a stopped store
    lost (read.SEAL). The bridge writes every act at once, so the seal is saved as it is written."""
    global PREFIX
    answers()
    M.SEAL = RD.SEAL = True
    # ADDED (seal restates): the form these parts were run in, the control, unless the environment
    # names another in SEAL_RESTATES (which reaches every worker a part starts)
    M.SEAL_RESTATES = os.environ.get('SEAL_RESTATES', 'all')
    PREFIX = 'se-' + restates_dir()
    # ADDED (seal's ledger): where SEAL_LEDGER is set, the seal writes its ledger, read.py reads it, and
    # the databases go into directories of their own
    if M.seal_ledger():
        RD.LEDGER = True
        if S.LEDGER_KIND not in S.KINDS:
            S.KINDS = S.KINDS + (S.LEDGER_KIND,)
    PREFIX = ledger_dir() + PREFIX


def ledger_dir():
    """ADDED (seal's ledger): `sl-` where SEAL_LEDGER is set, else nothing, before a configuration's
    directories under work."""
    return 'sl-' if os.environ.get('SEAL_LEDGER') else ''


def restates_dir():
    """ADDED (seal restates): nothing for the control, else the form and a hyphen, so that the databases
    of a part run under another form go into directories of their own."""
    return '' if M.SEAL_RESTATES == 'all' else M.SEAL_RESTATES + '-'


def starts():
    """ADDED (started again): the configuration of seal() with the keys of STORE.md 649 and the
    command of 632 that starts the store again (crdt_model.STARTS, read.STARTS), the keep record and
    the version record among the kinds the file holds, and the room of 643 read on files."""
    global PREFIX
    seal()      # Seal again as designed beside it: the seal lifts a store a start stopped
    M.STARTS = RD.STARTS = RD.ROOM = True
    if 'kept' not in S.KINDS:
        S.KINDS = S.KINDS + S.STARTED
    PREFIX = ledger_dir() + 'sa-' + restates_dir()     # ADDED (seal's ledger): ledger_dir


def keeps(ledger=False):
    """ADDED (kept store): the configuration of starts() with the choice of a store among several
    (crdt_model.KEEPS); with `ledger`, the configuration of compaction() with it, and the compaction at the
    plugin's own write (crdt_model.AUTO), so that a keep compacts the kept store first past its line."""
    global PREFIX
    if ledger:
        compaction()
        M.AUTO = True
        PREFIX = 'kc-'
    else:
        starts()
        PREFIX = 'kp-'
    M.KEEPS = True
    # ADDED (kept store, stop): where KEEP_STOPS is set, a keep stops each store it sets aside, and the databases go into
    # directories of their own (ks-, kcs-)
    M.KEEP_STOPS = bool(os.environ.get('KEEP_STOPS'))
    if M.KEEP_STOPS:
        PREFIX = PREFIX[:2] + 's-' if PREFIX == 'kc-' else 'ks-'


def compaction():
    """ADDED (compaction): the configuration of starts() with the ledger of replaced entries of PLAN 2.1 of
    the compaction (crdt_model.LEDGER, read.LEDGER), the record of kind `replaced` among the kinds the
    file holds, and what a summary entry restates in the form the product reads, `hashes`, unless the
    environment names another in SEAL_RESTATES."""
    global PREFIX
    starts()
    M.LEDGER = RD.LEDGER = True
    M.SEAL_RESTATES = os.environ.get('SEAL_RESTATES', 'hashes')
    if S.LEDGER_KIND not in S.KINDS:
        S.KINDS = S.KINDS + (S.LEDGER_KIND,)
    PREFIX = 'cp-' + ('' if M.SEAL_RESTATES == 'hashes' else M.SEAL_RESTATES + '-')


def carry():
    """ADDED (carry): the configuration of compaction() with STORE.md 648 in the model and in read.py
    (crdt_model.CHAIN, read.CHAIN), the record of kind `withdrawn` among the kinds the file holds, and the
    statements of certificates taken away moved into the ledger at every compaction and seal
    (crdt_model.CARRY), the record moving as the maintainer's answer 11 has it unless the environment names
    `stays` in CARRY_RECORD."""
    global PREFIX
    compaction()
    M.CHAIN = M.CARRY = RD.CHAIN = True
    M.DROP = False
    M.CARRY_RECORD = os.environ.get('CARRY_RECORD', 'moves')
    if S.WITHDRAWN not in S.KINDS:
        S.KINDS = S.KINDS + (S.WITHDRAWN,)
    PREFIX = 'ca-' + ('' if M.CARRY_RECORD == 'moves' else 'stays-')


def use(form):
    """ADDED (rules per profile): 'rows', the configuration's form, or 'whole', a version of a node's
    whole rule as every configuration before, with the words per profile kept on, so that a part
    can play the same history in both forms. Each Bridge is played and read in a single form."""
    M.ROWS = ROWS if form == 'rows' else None
    RD.ROWS = form == 'rows'


def cat(o):
    """ADDED (copies extended): an outcome's class, with what `outcome` puts in braces left out."""
    return o.split(' {')[0].split(':')[0]


def moved():
    """ADDED (copies extended): the lines a part ends with under extended()."""
    if not EXT:
        return []
    same = sum(n for (a, b), n in TRANS.items() if a == b)
    out = ['== the same file read as the store as decided reads it, and under this reading: %d answers, '
           '%d of the same class' % (sum(TRANS.values()), same)]
    for (a, b), n in sorted(TRANS.items()):
        if a != b:
            out.append('   %s -> %s: %d' % (a, b, n))
    out.append('== answers that give more than the file\'s own records give: %d' % len(MONO))
    for w in sorted(set(MONO)):
        out.append('   %s: %d' % (w, MONO.count(w)))
    return out


def rd(dump, history):
    """ADDED (two readings): read.py's read in the configuration."""
    return RD.read(dump, history=history, copies=COPIES, ext=EXT)     # ADDED (copies extended): ext


def versions(e):
    """ADDED (decided store): an entry's versions as the reading takes them: the current, then,
    with the history rule, its history items newest first."""
    return [e['strings']] + ([h['strings'] for h in reversed(e.get('history', []))] if DECIDED else [])


def node_ids():
    root = TREE[0:2] + '00' + TREE[2:30]
    return {'root': root, 'General': TREE[0:2] + '01' + TREE[2:30], 'Other': TREE[0:2] + '02' + TREE[2:30],
            'N': TREE[0:2] + '03' + TREE[2:30]}


class Bridge:
    def __init__(self, host, nrep, tag, speed='fast', repair=None, both=False, flags=FLAGS):
        if repair is None:          # ADDED (decided store): the repair unless decided
            repair = not DECIDED
        self.h, self.n, self.speed, self.repair, self.both = host, nrep, speed, repair, both
        self.W = X.LWorld(nrep, flags, binall=True)
        self.ids = node_ids()
        if M.PARENT:    # ADDED (owed forms): the group General is the model's node 'G'
            self.ids['G'] = self.ids.pop('General')
        self.enc = S.Encoder(self.W, {n: self.ids[n] for n in NODES})     # ADDED (owed forms): NODES
        self.macs = {}
        self.by_history = 0     # ADDED (decided store): an edit the model reads as damage, the file by history
        self.rewrites, self.copy_stops = [], 0     # ADDED (two readings)
        self.dir = os.path.join(WORK, PREFIX + tag)     # ADDED (two readings): PREFIX
        os.makedirs(self.dir, exist_ok=True)
        for x in os.listdir(self.dir):
            os.remove(os.path.join(self.dir, x))
        self.files = [os.path.join(self.dir, 'f%d.kdbx' % i) for i in range(nrep)]
        self.log, self.disagree, self.readdiff = [], [], []
        self.t0 = 0
        base = self.W.reps[0]
        self.h.run('new', self.files[0], '5a17c0de00000001', speed, TREE)
        lines = [self.addline(u, base.entries[u]) for u in base.entries]
        lines += [self.delline(u, t) for u, t in base.dels.items()]
        self.patch(0, lines)
        for i in range(1, nrep):
            kp.copy(self.files[0], self.files[i])

    # ------------------------------------------------------------------ writing
    def uid(self, mu):
        return self.enc.u(mu) if not mu.startswith('X:') else mu[2:]

    def addline(self, u, ent):
        eid, mt, ok = ent
        uu, title, strings, prot = self.enc.entry(eid)
        self.macs[strings['KPG.Mac']] = eid
        parts = ['A', uu, str(mt), kp.b64(title)]
        for k in sorted(strings):
            parts.append(('!' if k in prot else '') + k + '=' + kp.b64(strings[k]))
        return '\t'.join(parts)

    def delline(self, u, t):
        if u.startswith('T|'):
            raise ValueError('a witness in the store as decided')
        return '\t'.join(['D', self.uid(u), str(t)])

    def patch(self, i, lines):
        if not lines:
            return
        p = os.path.join(self.dir, 'spec.txt')
        with open(p, 'w', encoding='utf-8', newline='\n') as fh:
            fh.write('\n'.join(lines) + '\n')
        self.h.run('patch', self.files[i], p)

    # ------------------------------------------------------------------ reading
    def dump(self, i):
        """ADDED (decided store): the file's dump, with history items when decided."""
        return self.h.dump(self.files[i], history=DECIDED)

    def read(self, i, history=None):
        """ADDED (decided store): read.py's answer for file i, by the configuration's rule unless
        `history` names a rule."""
        h = DECIDED if history is None else history
        return rd(self.h.dump(self.files[i], history=h), h)     # ADDED (two readings): rd

    def real(self, i):
        d = self.dump(i)
        ents, loc, dels = {}, {}, {}
        for u, e in d['entries'].items():
            vs = versions(e)        # ADDED (decided store): the current alone unless decided
            if not any('KPG.Kind' in x for x in vs):
                continue
            mu = self.enc.eid.get(u)
            eid = mu
            for x in vs:
                if eid is None:
                    eid = self.macs.get(x.get('KPG.Mac'))
            if eid is None:
                continue        # an entry the bridge never wrote, which no step here makes
            key = S.keybytes(self.W.EL[eid].key)
            intact = any(S.mac(key, x.get('KPG.Kind', ''), x.get('KPG.Data', ''),
                               {k: v for k, v in x.items() if k.startswith('KPG.S.')
                                or k.startswith('KPG.W.')}) == x.get('KPG.Mac')     # ADDED (carry): KPG.W
                         for x in vs)
            if mu is None:
                mu = 'X:' + u   # an entry under an identifier the gate never gave it
            ents[mu] = [eid, e['mt'], intact]
            place = e['place']
            loc[mu] = ['B' if place.startswith('B') else ('S' if place == 'S' else 'O'), e['loc']]
        for u, t in d['dels'].items():
            mu = self.enc.eid.get(u)
            dels[mu if mu is not None else 'U:' + u] = t
        return ents, loc, dels, d

    def compare(self, i, pred, step):
        ents, loc, dels, d = self.real(i)
        pe = {u: tuple(v) for u, v in pred.entries.items() if not u.startswith('X')}
        re_ = {u: tuple(v) for u, v in ents.items() if not u.startswith('X:')}
        if DECIDED:     # ADDED (decided store): the model reads an edit as damage, the rule by history
            for u, v in list(pe.items()):
                if not v[2] and re_.get(u) == (v[0], v[1], True):
                    pe[u] = re_[u]
                    self.by_history += 1
        diffs = []
        for u in sorted(set(pe) | set(re_)):
            if pe.get(u) != re_.get(u):
                diffs.append('entry %s: model %s, file %s' % (u, pe.get(u), re_.get(u)))
        px = sorted((v[0], v[1], v[2]) for u, v in pred.entries.items() if u.startswith('X'))
        rx = sorted((v[0], v[1], v[2]) for u, v in ents.items() if u.startswith('X:'))
        if px != rx:
            diffs.append('entries under new identifiers: model %s, file %s' % (px, rx))
        for u in sorted(set(pred.dels) | set(dels)):
            if u.startswith('U:'):
                continue    # a record of a user's node or group, which the model does not hold
            if pred.dels.get(u) != dels.get(u):
                diffs.append('record %s: model %s, file %s' % (u, pred.dels.get(u), dels.get(u)))
        if diffs:
            self.disagree.append((step, i, diffs))
        return ents, loc, dels, d

    def adopt_real(self, i, ents, loc, dels):
        rep = self.W.reps[i]
        rep.entries = {u: list(v) for u, v in ents.items()}
        rep.loc = {u: list(v) for u, v in loc.items()}
        rep.dels = dict(dels)

    def as_model(self, r):
        """read.py's answer in the model's names."""
        inv = {v: k for k, v in self.ids.items()}
        out = dict(r)
        # ADDED (owed forms): NODES for ('N', 'root')
        out['words'] = {inv[n]: w for n, w in r['words'].items() if n in inv and inv[n] in NODES}
        out['words_raw'] = {inv[n]: w for n, w in r['words_raw'].items() if n in inv and inv[n] in NODES}
        if S.HEX:   # ADDED (renewal answers): certificates and client keys by the model's names
            def name(x):
                return S.NAMES.get(x, x)
            for k in ('adm', 'valid', 'renew', 'renew_detail'):
                if k in out:
                    out[k] = {name(c): v for c, v in out[k].items()}
        return out

    def readcheck(self, i, d, step):
        """C: the model's read of what the file holds against read.py's read of the file."""
        v = self.W.fold(self.W.reps[i])
        r = self.as_model(rd(d, DECIDED))     # ADDED (two readings): rd
        mine = (v['status'], v['served'], sorted((c, sorted(p)) for c, p in v['adm'].items()),
                sorted((n, M.words_text(w)) for n, w in v['words'].items() if n in NODES),     # ADDED (copies extended): words_text; (owed forms): NODES
                sorted(c for c, a in v['renew'].items() if a == 'forever'), sorted(v['names']))
        theirs = (r['status'], r['served'], sorted((c, sorted(p)) for c, p in r['adm'].items()),
                  sorted((n, M.words_text(w)) for n, w in r['words'].items()),     # ADDED (copies extended): words_text
                  sorted(c for c, a in r['renew'].items() if a == 'forever'), sorted(r['names']))
        if M.ANSWERS:   # ADDED (renewal answers): every answer that is not ask, with its cause
            why = dict((c, x['cause']) for c, x in r.get('renew_detail', {}).items())
            mine = mine[:4] + (sorted((c, a, v['renew_why'].get(c)) for c, a in v['renew'].items() if a != 'ask'),) + mine[5:]
            theirs = theirs[:4] + (sorted((c, a, why.get(c)) for c, a in r['renew'].items() if a != 'ask'),) + theirs[5:]
        if M.STARTS:    # ADDED (started again): the keys that stand and the keys set aside
            mine += (sorted(v['held']), sorted(v['aside']))
            theirs += (r['keys']['standing'], r['keys']['aside'])
        if M.LEDGER:    # ADDED (compaction): the ledgers in force and how many names they hold
            mine += (len(v['ledgers']), len(v['replaced']))
            theirs += (r['ledger']['inforce'], r['ledger']['names'])
        if M.CHAIN and RD.CHAIN:    # ADDED (carry): how many statements, and how many the ledgers present carry
            mine += (len(v['stm']['stmts']), len(v['stm']['carried']))
            theirs += (r['chain']['statements'], r['chain']['carried'])
        if mine != theirs:
            self.readdiff.append((step, i, 'model %r; read.py %r' % (mine, theirs)))
        return r

    def sync_file(self, i):
        ents, loc, dels, d = self.real(i)
        self.adopt_real(i, ents, loc, dels)
        return d

    # ADDED (two readings)
    def rewrite_again(self, i):
        """At a write of the plugin's own on file i, after the act: every record that counts only
        by its history is written again from the history item it counts by. Answers the file's
        dump after it, or None when nothing was written, and lines for the log."""
        r = rd(self.dump(i), True)
        if not r['byhist']:
            return None, []
        t = self.W.t
        notes = []
        for u, idx in sorted(r['byhist'].items()):
            out = self.h.run('rewrite', self.files[i], u, t, REWRITE, idx)
            self.rewrites.append((i, u))
            notes.append('   the gate wrote again at %d: %s, from history item %d (%s)' % (i, u[:8], idx, out))
        return self.sync_file(i), notes

    def seal_copies(self, i, k=0):
        """ADDED (copies extended): Seal again after a stop that a copy caused. The plugin writes a
        summary entry over the file's own records, as any write of its own does, and names in it
        the identifier each counted copy's content gives; it writes nothing from a copy. Answers
        how many copies it acknowledged, 0 when nothing was written."""
        r = rd(self.dump(i), True)
        ids = sorted(r['fromcopy'])
        if not ids:
            return 0
        W = self.W
        rep = W.reps[i]
        before = rep.clone()
        W.now()
        hid = W.write_head(rep, set())
        W.EL[hid].data['ack'] = frozenset(ids) | frozenset(W.EL[hid].data.get('ack', ()))
        W.K[i].add(hid)
        W.Kever[i] |= W.K[i]
        W.flush(i)
        d = self.gate_write(i, before)
        self.readcheck(i, d, k)
        self.log.append('%2d Seal again at %d, acknowledging %d copies' % (k, i, len(ids)))
        return len(ids)

    def recanon(self, i):
        """A record counted from a copy written again under the identifier its content gives, where
        the file holds neither an entry nor a deletion record under it. Lines for the log."""
        d = self.dump(i)
        r = rd(d, True)
        notes = []
        for u, c in sorted(r['fromcopy'].items()):
            if u in d['entries'] or u in d['dels']:
                notes.append('   %s, counted from a copy: not written, the file holds %s' % (
                    u[:8], 'its entry' if u in d['entries'] else 'its deletion record'))
                continue
            # ADDED (copies extended): a copy of a summary entry is left out of this control
            if any(x.get('KPG.Kind') == 'head' for x in versions(d['entries'][c])):
                continue
            out = self.h.run('recanon', self.files[i], c, u, self.W.t)
            # the copy's own identifier is drawn at random by the import, so it is not printed
            notes.append('   %s, counted from a copy: written under its own identifier (%s)' % (u[:8], out))
        self.sync_file(i)
        return notes

    # ------------------------------------------------------------------ one step
    def gate_write(self, i, before):
        after = self.W.reps[i]
        lines = [self.addline(u, after.entries[u]) for u in after.entries if u not in before.entries]
        lines += ['\t'.join(['R', self.uid(u)]) for u in before.entries if u not in after.entries]
        lines += [self.delline(u, t) for u, t in after.dels.items() if before.dels.get(u) != t]
        # ADDED (pruned deletions): a deletion record the write removed, which only a compaction under
        # crdt_model.PRUNE does
        lines += ['\t'.join(['P', self.uid(u)]) for u in before.dels if u not in after.dels]
        self.patch(i, lines)
        return self.sync_file(i)

    def step(self, k, op):
        W = self.W
        kind = op[0]
        if kind in M.GATE_ACTS:
            i = op[1]
            # ADDED (two readings): the plugin is stopped where the reading of copies stops the store
            if COPIES and kind != 'create' and op[1] < len(W.reps) and W.fold(W.reps[i])['status'] == 'ok':
                rr = rd(self.dump(i), DECIDED)
                if rr['status'] != 'ok':
                    self.copy_stops += 1
                    return False
                # ADDED (copies extended): no authority served under the reading, which the act needs
                if EXT and kind in ('pair', 'renewcert', 'revoke', 'recreate', 'delauth') \
                        and not rr['served'] and W.fold(W.reps[i])['served']:
                    self.copy_stops += 1
                    return False
            # ADDED (copies extended): the copies of this object's versions the file reads
            xl = {}
            if EXT and EXT.get('names', True) and kind in ('rule', 'renew'):
                xl = rd(self.dump(i), DECIDED)['live_copies']
            before = W.reps[i].clone()
            if not W.step(op):
                return False
            # ADDED (copies extended): the version the gate writes names them as replaced
            for u in W.reps[i].entries:
                e = W.EL.get(u)
                if xl and u not in before.entries and e is not None and e.kind == 'ver':
                    seen = [self.enc.eid[c] for c in xl.get(self.enc.obj(e.obj), ()) if c in self.enc.eid]
                    e.after = frozenset(e.after | set(seen))
                    for m in seen:
                        W.reps[i].dels.setdefault(m, W.t)
            d = self.gate_write(i, before)
            notes = []
            if REWRITE:     # ADDED (two readings): what counts only by its history, written again
                d2, notes = self.rewrite_again(i)
                d = d2 or d
            self.readcheck(i, d, k)
            self.log.append('%2d %s' % (k, ' '.join(map(str, op))))
            self.log += notes
            return True
        if kind in ('dup', 'move', 'restore'):
            return self.tree_step(k, op)
        if kind in ('dupel', 'dupgroup', 'dde', 'deg'):
            return self.maintenance(k, op)
        if kind == 'kimport':
            return self.kimport(k, op[1], op[2], op[3], op[4])
        if kind in ('plantk', 'unreadable', 'foreign'):        # somebody holding the store key writes a version and a head
            # ADDED (renewal answers): unreadable, an answer whose text is out of form
            # ADDED (kept store): foreign, a store under a key of its own from outside, written where a merge brings it
            i = op[1]
            before = W.reps[i].clone()
            if not W.step(op):
                return False
            d = self.gate_write(i, before)
            self.readcheck(i, d, k)
            self.log.append('%2d %s' % (k, ' '.join(map(str, op))))
            return True
        P = W.clone()
        t = W.t + 10
        target = op[2] if kind == 'merge' else op[1]
        uid = None
        if kind in ('del', 'touch', 'edit'):
            u = W.pick(W.reps[op[1]], op[2])
            if not u:
                return False
            uid = self.uid(u)
        if kind == 'bin':
            u = W.pick_at(W.reps[op[1]], op[2], 'S')
            if not u:
                return False
            uid = self.uid(u)
        if kind == 'unbin':
            u = W.pick_at(W.reps[op[1]], op[2], 'B')
            if not u:
                return False
            uid = self.uid(u)
        mop = op
        if kind == 'merge':
            mop = op[:4]
            if op[1] == 'cni':
                mop = ('import', op[2], op[3])
        before_fold = W.fold(W.reps[target]) if kind == 'merge' and op[1] == 'kp_sync' else None
        if not P.step(mop):
            return False
        f = self.files
        note = ''
        if kind == 'merge':
            prog, d, s = op[1], op[2], op[3]
            tmp = os.path.join(self.dir, 'merged.kdbx')
            if prog in ('kp_sync', 'k2a'):
                self.h.run('merge', f[d], f[s], 'Synchronize', tmp)
                os.replace(tmp, f[d])
            elif prog == 'kp_other':
                m = op[4]
                note = ' [' + m + ']'
                self.h.run('merge', f[d], f[s], m, tmp)
                os.replace(tmp, f[d])
            elif prog == 'cni':
                note = ' [CreateNewUuids]'
                self.h.run('merge', f[d], f[s], 'CreateNewUuids', tmp)
                os.replace(tmp, f[d])
            elif prog == 'xc':
                v = op[4]
                note = ' [keepassxc-cli ' + v + ']'
                rc, txt = kp.xc_merge(v, f[d], f[s])
                if rc != 0:
                    raise RuntimeError('keepassxc-cli: ' + txt)
            else:
                raise ValueError(op)
        elif kind == 'del':
            if op[3] == 1:
                self.h.run('delrec', f[op[1]], uid, t)
            else:
                lines = ['\t'.join(['R', uid])]
                if op[3] == 2:
                    lines.append('\t'.join(['D', uid, '0']))
                self.patch(op[1], lines)
        elif kind == 'bin':
            self.h.run('bin', f[op[1]], uid, t)
        elif kind == 'unbin':
            self.h.run('restore', f[op[1]], uid, t)
            # the model puts it back in the store group; the file into the group it left
        elif kind == 'touch':
            self.h.run('touch', f[op[1]], uid, t)
        elif kind == 'edit':
            self.h.run('edit', f[op[1]], uid, t)
        elif kind == 'empty':
            self.h.run('empty', f[op[1]], t)
        elif kind == 'clear':
            self.h.run('clear', f[op[1]])
        elif kind == 'over':
            kp.copy(f[op[2]], f[op[1]])
        elif kind == 'import':
            tmp = os.path.join(self.dir, 'merged.kdbx')
            self.h.run('merge', f[op[1]], f[op[2]], 'CreateNewUuids', tmp)
            os.replace(tmp, f[op[1]])
        elif kind == 'dedupe':
            self.h.run('dedupe', f[op[1]])
        elif kind == 'nmove':       # ADDED (S34 forms): N moved between G (General) and the root
            self.h.run('move', f[op[1]], self.ids[op[2]], 'General' if op[3] == 'G' else 'Root', t)
        elif kind == 'lose':        # ADDED (renewal answers): a deletion record whose entry no file holds
            self.enc.W = P
            self.patch(op[1], [self.delline(u, P.reps[op[1]].dels[u]) for u in P.reps[op[1]].dels
                               if u not in W.reps[op[1]].dels])
        else:
            raise ValueError(op)
        self.W = P
        self.enc.W = P
        ents, loc, dels, d = self.compare(target, P.reps[target], k)
        self.adopt_real(target, ents, loc, dels)
        self.readcheck(target, d, k)
        self.log.append('%2d %s%s' % (k, ' '.join(map(str, op[:4])), note))
        if before_fold is not None:
            self.after_sync(k, op[2], op[3], before_fold)
        return True

    def after_sync(self, k, d, s, before):
        """KeePass's Synchronize at gate d: the repair inside its save, then the other file."""
        W = self.W
        if self.both == 'before':          # the other file written before the plugin's additions
            kp.copy(self.files[d], self.files[s])
            W.other(('over', s, d))
            self.sync_file(s)
            self.log.append('   the other file of the Synchronize written from gate %d before the repair' % d)
        if self.repair:
            prev = W.reps[d].clone()
            n0 = dict(W.stats)
            W.repair(d, before)
            if W.stats != n0:
                self.gate_write(d, prev)
                self.log.append('   the repair at gate %d wrote: %s' % (d, ', '.join(
                    '%s +%d' % (x, W.stats[x] - n0.get(x, 0)) for x in sorted(W.stats) if W.stats[x] != n0.get(x, 0))))
                self.readcheck(d, self.dump(d), k)
        if self.both == 'after':           # KeePass writes the merged database, additions in, to both
            kp.copy(self.files[d], self.files[s])
            W.other(('over', s, d))
            self.sync_file(s)
            self.log.append('   the other file of the Synchronize written from gate %d' % d)

    # Added from the desktop measurement: maintenance commands over the store.
    def maintenance(self, k, op):
        """dupel i sel: Duplicate Entry with no suffix (equal strings, another identifier, later);
        dupgroup i suffix: Duplicate Group of the plugin's group; dde i: Delete Duplicate Entries,
        whose records KeePassLib dates at the moment it runs; deg i: Delete Empty Groups."""
        W = self.W
        P = W.clone()
        i = op[1]
        rep = P.reps[i]
        t = W.t + 10
        P.t = t
        f = self.files[i]
        if op[0] == 'dupel':
            u = W.pick(W.reps[i], op[2])
            if not u:
                return False
            self.ncopy = getattr(self, 'ncopy', 0) + 1
            nu = 'cd%030x' % self.ncopy
            self.h.run('dup', f, self.uid(u), nu, t)
            rep.entries['X:' + nu] = [rep.entries[u][0], t, True]
            rep.loc['X:' + nu] = ['S', t]
        elif op[0] == 'dupgroup':
            self.h.run('dupgroup', f, '1' if op[2] else '0', t)
            self.suffixed = getattr(self, 'suffixed', set())
            for u, ent in list(rep.entries.items()):
                if X.getloc(rep, u)[0] == 'S' and not u.startswith('X'):
                    self.ncopy = getattr(self, 'ncopy', 0) + 1
                    key = 'Xg%d' % self.ncopy
                    rep.entries[key] = [ent[0], t, ent[2]]
                    rep.loc[key] = ['O', t]
                    if op[2]:
                        self.suffixed.add(ent[0])
        elif op[0] == 'dde':
            out = self.h.run('dedupe', f)
            suffixed = getattr(self, 'suffixed', set())
            copied = set(ent[0] for u, ent in rep.entries.items() if u != ent[0] and ent[0] not in suffixed)
            for u in [u for u, ent in rep.entries.items() if u == ent[0] and u in copied]:
                del rep.entries[u]
                rep.loc.pop(u, None)
                rep.dels[u] = t
            self.log.append('   KeePassLib: Delete Duplicate Entries %s' % out)
        elif op[0] == 'deg':
            out = self.h.run('deg', f)
            self.log.append('   KeePassLib: Delete Empty Groups %s' % out)
        self.W = P
        self.enc.W = P
        ents, loc, dels, d = self.compare(i, P.reps[i], k)
        self.adopt_real(i, ents, loc, dels)
        self.readcheck(i, d, k)
        self.log.append('%2d %s' % (k, ' '.join(map(str, op))))
        return True

    def kimport(self, k, d, s, method, repair_at_save):
        """KeePass's File, Import of the other file with one of its methods: merged into the open
        file only, and no event a plugin sees (measured). With repair_at_save, the repair runs at the
        person's next save (FileSavingPre) against the state the plugin held before."""
        before = self.W.fold(self.W.reps[d])
        if method == 'Synchronize':
            op = ('merge', 'kp_sync', d, s)
        elif method == 'CreateNewUuids':
            op = ('merge', 'cni', d, s)
        else:
            op = ('merge', 'kp_other', d, s, method)
        keep = self.repair, self.both
        self.repair, self.both = False, False
        try:
            ok = self.step(k, op)
        finally:
            self.repair, self.both = keep
        if not ok:
            return False
        self.log[-1] += ' (as File, Import)'
        if repair_at_save:
            prev = self.W.reps[d].clone()
            n0 = dict(self.W.stats)
            self.W.repair(d, before)
            if self.W.stats != n0:
                self.gate_write(d, prev)
                self.log.append('   the repair at the next save of gate %d wrote: %s' % (d, ', '.join(
                    '%s +%d' % (x, self.W.stats[x] - n0.get(x, 0)) for x in sorted(self.W.stats)
                    if self.W.stats[x] != n0.get(x, 0))))
        return True

    def tree_step(self, k, op):
        """A user's node moved, duplicated or restored: real files only; the model has no tree."""
        f = self.files
        t = self.W.now()
        if op[0] == 'dup':
            self.h.run('dup', f[op[1]], self.ids['N'], op[2], t)
        elif op[0] == 'move':
            self.h.run('move', f[op[1]], self.ids['N'], op[2], t)
        elif op[0] == 'restore':
            self.h.run('restore', f[op[1]], self.ids['N'], t)
        self.log.append('%2d %s (a user node: the model has no tree)' % (k, ' '.join(map(str, op))))
        return True


def global_ideal(W, i):
    r = M.Rep()
    r.nodes = W.reps[i].nodes
    for k in W.Kever:
        for eid in k:
            r.entries[eid] = [eid, 0, True]
    return W.fold(r, M.IDEAL)


def outcome(b, i, history=None, dump=None):
    """The file's answer by read.py, held to every decision any gate made (the oracle). ADDED
    (decided store): read by the configuration's rule unless `history` names a rule. ADDED (two
    readings): `dump`, a dump of file i already made, read instead of a new one. ADDED (copies
    extended): under extended(), the same file is also read as the store as decided reads it; the
    pair of answers is counted in TRANS, an answer that differs carries the other in braces, and
    an answer wider than the file's own records give is noted in MONO and marked."""
    if EXT and history is None:
        d = dump if dump is not None else b.dump(i)
        r = b.as_model(rd(d, DECIDED))
        r0 = b.as_model(RD.read(d, history=DECIDED))
        o, o0 = judge(b, i, r), judge(b, i, r0)
        key = (cat(o0), cat(o))
        TRANS[key] = TRANS.get(key, 0) + 1
        w = RD.wider_than(r, r0)
        if w:
            MONO.append(w)
            o += ' {MORE THAN THE FILE\'S OWN RECORDS GIVE: %s}' % w
        if o0 != o.split(' {')[0]:
            o += ' {the store as decided: %s}' % o0
        return o, r
    if dump is None:
        r = b.as_model(b.read(i, history))
    else:
        r = b.as_model(rd(dump, DECIDED if history is None else history))
    return judge(b, i, r), r


def judge(b, i, r):
    """ADDED (copies extended): an answer held to every decision any gate made, taken out of
    `outcome` unchanged."""
    I = global_ideal(b.W, i)
    nodes = JUDGE       # ADDED (owed forms): JUDGE for ('root', 'N')
    w = M.narrower(r, I, nodes)
    if w:
        return 'WIDER: ' + w
    if I['status'] == 'ok' and I['served'] and r['status'] != 'ok':
        return 'refuses: the whole database (store %s)' % r['status']
    if I['served'] and not r['served']:
        return 'refuses: nothing served (%d authorities stand)' % len(r['auths'])
    t = M.narrower_than(r, I, nodes)
    return 'narrower: ' + t if t else 'as decided'


def view(r):
    return '%s, served %s, admitted %s, words %s, refused renewals %s, names %s' % (
        r['status'], r['served'], {c: ' '.join(sorted(p)) for c, p in sorted(r['adm'].items())},
        {n: M.words_text(w) for n, w in sorted(r['words'].items())},     # ADDED (copies extended): words_text
        sorted(c for c, a in r['renew'].items() if a == 'forever'), r['names'])


def play(host, ops, nrep, tag, **kw):
    b = Bridge(host, nrep, tag, **kw)
    for k, op in enumerate(ops):
        if not b.step(k, op):
            b.log.append('%2d %s (does not apply)' % (k, ' '.join(map(str, op))))
    return b
