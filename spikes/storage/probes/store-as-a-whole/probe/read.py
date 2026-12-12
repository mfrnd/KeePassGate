"""The recommended store's read rule, once, over a dump of a real file (kp.Host.dump).

Design 5.2 with EVALUATION.md 4.1: every entry counts wherever it sits, the recycle bin included
(change 1); there is no limit of 64 (change 2); an entry that fails its check and is not under a
plugin identifier is passed over and counted, never damage (change 3); a revocation refuses the
client's key (change 5); a retirement may carry the store key (change 6); no witness, no mark
(decisions 15 and 11), so a node with no rule inherits. It knows nothing of the model.

read(dump) answers: status (ok, incomplete, nostore), the authority served, the clients admitted
with their profiles, the profile names, the words each user node gives, the renewal answers, and
counts of what it found.

ADDED (decided store): read(dump, history=True) is the store as decided on 2026-11-16, the history
rule of EVALUATION.md 4.3 (decision 7), over a dump that carries each entry's history items: a
record counts in its current version when that version passes the check, or else in its newest
history item that passes, and only an entry with no passing version is damage. A store key is
found in any version of an authority or a retirement. Without it, the reading is that of the run
with the repair had, and its answers are unchanged.

ADDED (two readings): the answer also names, under `byhist`, each entry that counts by a history
item and that item's index, oldest first, as the dump numbers it, and under `held` the store keys
the file holds; neither is printed by a part that existed before. read(dump, history, copies) with
`copies` set is the reading of a copy under another identifier: a record that can only take access
away counts from any entry whose content passes the check under a key held, whatever the entry's
identifier, as the record under the identifier its content gives. Such a record is a revocation, a
retirement (its refusal; a store key is never taken from a copy), a profile removal, and a version
whose value refuses everything (a rule of nothing, renewals refused forever). An admission, a
profile addition, an authority, a version of any other value and a summary entry never count from
a copy. With `copies` 'held' a record counted so is held to the completeness check like any other
(a summary entry has to restate it); with 'exempt' it is not. `fromcopy` names each, under the
identifier its content gives, with the copy it was read from.

ADDED (copies extended): read(dump, history, copies, ext) with `ext` set is a wider reading of a
copy, in which every record a copy gives is applied only as far as it can take away, whatever else
the file holds. `ext` is a dict:

  rules   how a copied rule version or renewal answer limits the object it names. A copy never
          joins the object's versions: it replaces nothing and grants nothing. It limits unless a
          version the file reads, or another passing copy, names it as replaced.
          'nothing'  only a copy that refuses everything limits (the reading measured before)
          'profile'  per profile the copy names: the copy limits that profile where what it grants
                     is within what the file's own rule of that node grants the profile (where
                     the file's own rule does not name the profile: only a copy granting nothing)
          'verb'     per profile the copy names: every word the copy does not grant is taken away
          'cap'      the same, and a profile the copy does not name gets at most what arrives from
                     above (the copy met with the file's own rule as two versions made apart are)
  settle  True: a retirement read from a copy can leave a single authority standing, which is
          then served (the reading measured before). False: it refuses the authority it names
          and that authority's clients, and never makes another authority served.
  heads   True: a copy of a summary entry gives its refusal items and, as copies of versions, its
          version items; never its presence, which would complete the store.
  key     True: a store key is taken from a copy of an authority or of a retirement.
  among   False: a copy that another passing copy names as replaced still limits (True unless set).
  names   read by bridge.py: a rule version the gate writes names, as replaced, the copies of
          that object's versions the file reads (True unless set).

A summary entry may carry items of kind `copy`, written by a Seal again that acknowledged copies:
a copy named there is not held to the completeness check. PP is set by the configurations that
write rules per profile (store.py's 'pp:' documents); every word is then a profile's letter.
"""
import json

import store as S

ALL = frozenset('rw')
IDENT = ('cap', ALL)
REFUSE = ('const', frozenset())
PP = False      # ADDED (copies extended): rules per profile
UNIV = frozenset(p + '.' + v for p in S.PROFS for v in 'rw')
# ADDED (rules per profile): a rule stored as a record for each node and profile, 'rule:<node>/<p>',
# and the node's switch as a record of its own, 'switch:<node>' (crdt_model.ROWS). A node's rule is
# put together from them as crdt_model.rows_node does. A deletion record of a row's version is told
# by trying, for each node of the tree, each profile name the file knows (store.ID_FORM 'pair'), or,
# in the form 'split', each node once and each name once.
ROWS = False
SHOW = False    # the answer also lists the standing versions of every rule object, in either form
# ADDED (owed forms): the letters a row may hold, and how a deletion record of a row's version is
# told in the form 'split' where the tags of several names the file knows meet. The form was run
# with a dictionary from a tag to a name, filled from a set of names, so that it kept whichever name
# the set yielded last, an order that changes with the process's hash seed. Here the names are
# sorted, and 'first' or 'last' keeps the first or the last in ordinal order, the two answers that
# reading can give for two names; 'each' tells it for every such name, and then only where no
# version present or restated carries its identifier
LETTERS = 'rw'
TAG_READ = 'last'
# ADDED (lost settled): how a deletion record of a version whose content is nowhere is answered, as
# crdt_model.JUDGE: None, the reading above; 'union', answered for every object it tells of once a
# version in force of any object names it in `after`; 'object', answered for an object only where a
# version in force of that object names it in `after`, a version present beside its deletion record
# told of by its own object alone; 'lost', answered for every object it tells of where a version in
# force of an object it tells of names it in `after`, and for an object alone where a version in
# force of that object names it in `lost`, a version present beside its deletion record told of by
# its own object and answered where a version in force of it names it in `after` or in `lost`. With
# JUDGE set, a deletion record under a tag tells of every name of the tag the file knows, whatever
# TAG_READ holds, and under a tag of 0 of the object `rule:` and the node with no slash as well,
# where the file holds a version of it.
JUDGE = None
# ADDED (renewal answers): the standing answers to a renewal, STORE.md 618 and its S7. A version
# of `renew:` and a client key holds `refuse:forever`, `refuse:until:` and a moment, RFC 3339 in UTC to
# the second, or `ask`, read strictly here and by nothing of the model: a text is in form only where
# composing what was read gives the same bytes. The answer is the strictest standing version, the
# later moment the stricter; a lost version and a text out of form refuse forever. The answer names
# every client key the file knows, from its admissions and revocations and from the object of every
# version present or restated. No clock is read: `renew` holds `ask`, `until:` and the moment, or
# `forever`, and `renew_detail` the cause and what stands.
ANSWERS = False
ANSWER_FORMAT = '%Y-%m-%dT%H:%M:%SZ'
# ADDED (seal again): the answer also holds `losses`, what a stopped store lost as PLAN 3.1 of the
# pull request that builds Seal again lists it for the seal's dialog and the seal's act: every
# condition of STORE.md 624 that holds, not only the first; each entry that is damage, by its
# identifier, the kind its tag names and its title; every deletion record that tells of a summary
# entry and that no summary entry in force names; each revocation, retirement and removal in force by
# a deletion record alone; each record no summary entry restates; each object a lost version makes
# refuse, with the deletion records; each object the deletion record of a damaged version would make
# refuse once the seal has deleted it; and `seal`, the versions granting nothing the seal writes,
# each with its object, its text, `after` and `lost`, composed from this reading alone.
SEAL = False
# ADDED (started again): the keys of STORE.md 649, the version record of 650 and the room of 643,
# read here as the product reads them and by nothing of the model. With STARTS, a keep record (kind
# `kept`, naming a key by its name, store.keyname) counts as a record, as an item of a summary entry
# present and as a deletion record under the tag of `kept` and the subject hash of `key:` and a name,
# under a key found and naming another; which keys stand is marked as the product marks them
# (`mark_keys`); a single standing key is the store key and only what passes under it counts, damage
# under its tags alone; several standing keys are a split store; a version record or a summary entry's
# item `format` above 1 makes the store outdated; a keep record or a version record no summary entry
# restates stops it. With ROOM, a store whose next summary entry does not fit the product's ceilings
# (StoreFormat.MaxWritten for its content, MaxItems for its items) is stopped, after every other check.
STARTS = False
# ADDED (bins, format 2): FORMAT, the format of the plugin reading: with STARTS, a version record or an item
# `format` above it makes the store outdated, and so does a number above 0 and below it, the operator's ruling of
# 2026-12-12 that a plugin of format 2 starts a store of format 1 again rather than raising it (STORE.md 651).
# 1, the plugin of 0.3.0: every output as before.
FORMAT = 1
ROOM = False
MAX_WRITTEN, MAX_ITEMS = 262144, 9999
# ADDED (compaction): the ledger of replaced entries, PLAN 2.1 of the compaction, read here as the product
# would read it and by nothing of the model. With LEDGER, a record of kind `replaced` holds identifiers in
# its strings `KPG.S.nnnn`, numbered from 0001 with no gap, each a list of 32 lowercase hexadecimal
# characters ascending by ordinal across the whole record, separated by single spaces, at most 262,144
# characters a string; a ledger that does not read so is damage. A ledger is in force where no deletion
# record names it and no other ledger present names it; the names of the ledgers in force are a union.
# A summary entry present that a ledger in force names is out of force; a deletion record under the tag
# of `head` passes where a ledger in force names it; a deletion record under the tag of `replaced` that no
# ledger in force names stops the store; the room counts the next summary entry's `after` less the names.
# The answer holds `ledger`: the ledgers present and in force, their names, and the longest `after` of a
# summary entry in force; with SEAL, `losses` holds whether a ledger was lost and how many deletion records
# of summary entries the seal would take as the plugin's own.
LEDGER = False
# ADDED (trimmed lists): the versions' lists, the compaction's PLAN 2.4, read as the product would read them. With
# TRIM and LEDGER, a deletion record under the tag of `version` that a ledger in force names is answered for every
# object it tells of; a version present or restated whose identifier a ledger in force names is out of force; and
# the seal's row for a lost ledger counts the deletion records of versions nothing answers, which the seal takes as
# the plugin's own and writes no refusal for. Off, every reading as before.
TRIM = False
# ADDED (refusing seal): the seal's form over a lost ledger with TRIM: 'take' as above; 'refuse' takes none of those
# deletion records and writes a refusal for every object refusing for them, as with the lists untrimmed.
TRIM_SEAL = 'take'
# ADDED (pruned deletions): the ledger taking over the deletion records it answers. The reading is the same; with
# PRUNE, LEDGER and TRIM the answer's `ledger` holds `deletions`, the deletion records the file holds, and `answered`,
# those of a summary entry or a version that a ledger in force names, which a compaction would remove.
PRUNE = False
# ADDED (carry): STORE.md 648 read as StoreInForce and StoreAdmissions read it, and the ledger's statements of
# drop-plan PLAN-DROP 2 and 3. With CHAIN, an admission holds `from`, the certificate it was renewed from; a
# record of kind `withdrawn` takes its certificate away, holding `certificate`, `renewed` and, where it holds an origin,
# `from`; a statement is a record present, an item of that kind of any summary entry present, a statement a
# ledger present carries in its strings `KPG.W.nnnn`, or a deletion record under the kind's tag whose subject hash
# is that of a certificate the file knows and that nothing present answers, which names nothing; rules 1 to 5 as
# StoreAdmissions.Origins follows them. A record no item and no ledger present restates stops the store; a
# ledger's `KPG.W` strings that do not read a single way are damage, as its `KPG.S` strings are. The answer holds
# `chain`: how many statements each carrier gives.
CHAIN = False
HEXCHARS = set('0123456789abcdef')
# ADDED (bins): the recycle bin as a record of the store, review 4's T049. A version of the object
# `bin:<group identifier>` holds `const:` for a group out of reach and `const:rw` for a group the
# operator released; concurrent versions meet narrower, so a bin and a release that neither saw meet as
# out of reach, and a lost version refuses, which for a bin is out of reach. With BINS every group of
# the file is an object `bin:` the subject hashes are computed over, and the answer holds `bins`: the
# value of every such object the file holds or restates, 'hidden', 'released' or 'lost'. TYPES, where
# set, is every type of object the reading knows, as a plugin before the new kind knows them: a version
# or an item of a version whose object is of another type makes the store `outdated`.
BINS = False
TYPES = None
# ADDED (bins, the product's texts): BIN_TEXTS, where set beside BINS, the product's texts of a bin's version,
# each with the model's text it reads as, {'bin': 'const:', 'released': 'const:rw'}: a version of a bin's object
# holding any other text is out of form and holds its group out of reach, as `const:` does, and an object `bin:`
# that holds anything but 32 lowercase hexadecimal characters is the object of nothing, with no answer in `bins`
# (STORE.md 619). None, the model's texts read as they are: every output as before.
BIN_TEXTS = None


def bin_group_form(g):
    """ADDED (bins, the product's texts): whether a bin's object names a group: 32 lowercase hexadecimal
    characters."""
    return len(g) == 32 and set(g) <= HEXCHARS


def outdated_format(n):
    """ADDED (bins, format 2): whether a store whose highest format is n is outdated for a plugin of FORMAT:
    above it, or above 0 and below it; 0, a store that states no format, is read as it is."""
    return n > FORMAT or 0 < n < FORMAT


def ledger_carried(c):
    """ADDED (carry): the statements a ledger's `KPG.W` strings carry, {identifier: (certificate, renewed,
    from)}, or None where they do not read a single way: numbered from 0001 with no gap, each at most 262,144
    characters, each a flat JSON object of 32 lowercase hexadecimal names whose values are arrays of two or three
    strings, the names ascending across the whole record."""
    keys = sorted(k for k in c.extra if k.startswith('KPG.W.'))
    if keys != ['KPG.W.%04d' % (k + 1) for k in range(len(keys))]:
        return None
    out, ids = {}, []
    for k in keys:
        text = c.extra[k]
        if not text or len(text) > 262144:
            return None
        try:
            pairs = json.loads(text, object_pairs_hook=list)
        except ValueError:
            return None
        if not isinstance(pairs, list) or not pairs:
            return None
        for name, val in pairs:
            if len(name) != 32 or not set(name) <= HEXCHARS:
                return None
            if not isinstance(val, list) or len(val) not in (2, 3) or not all(isinstance(x, str) for x in val):
                return None
            ids.append(name)
            out[name] = (val[0], val[1], val[2] if len(val) == 3 else None)
    if any(a >= b for a, b in zip(ids, ids[1:])):
        return None
    return out


def chain_of(by, named, refusals, stm, served, on, retired=None):
    """ADDED (carry): who the chain of origins lets count, STORE.md 648 rules 3 to 5, as StoreAdmissions.Origins
    answers it: an admission counts where it is the single admission of its certificate in force that no
    decision refuses, issued by the authority served, and its chain passes. Answers (valid, adm). ADDED
    (retirement under its own key): `retired`, read's, a retirement under the admission's own key."""
    inforce = {}
    for c in by.get('client', []):
        if c.u not in named:
            inforce.setdefault(c.d['certificate'], []).append(c)
    taken = set(stm['of'])

    def refused(c):
        gone = retired(c.d['issuer'], c.key) if retired is not None else ('retired', c.d['issuer']) in refusals
        return (('revoked', c.d['client']) in refusals or gone     # ADDED (retirement under its own key): gone
                or c.d['certificate'] in taken)

    def judge(issuer_ok):
        single = {}

        def one(cert):
            if cert not in single:
                xs = [c for c in inforce.get(cert, ()) if not refused(c)]
                single[cert] = xs[0] if len(xs) == 1 and issuer_ok(xs[0].d['issuer']) else None
            return single[cert]

        def renewed_from(cert):
            st = stm['of'].get(cert)
            if st:
                return [f for (r, f) in st] + [c.d.get('from') for c in inforce.get(cert, ())]
            s_ = one(cert)
            return None if s_ is None else [s_.d.get('from')]

        def leads(cert, o):
            st = stm['of'].get(o)
            if st:
                return all(cert in r for (r, f) in st)
            return one(o) is not None

        passes, met = {}, set()

        def passes_of(cert):
            if cert in passes:
                return passes[cert]
            stack = []

            def enter(x):
                met.add(x)
                o = renewed_from(x)
                stack.append([x, list(o) if o is not None else [], 0, o is None])
            enter(cert)
            while stack:
                step = stack[-1]
                if step[3] or step[2] >= len(step[1]):
                    stack.pop()
                    met.discard(step[0])
                    passes[step[0]] = not step[3]
                    if step[3] and stack:
                        stack[-1][3] = True
                    continue
                o = step[1][step[2]]
                step[2] += 1
                if o is None:
                    continue
                if o in met or not leads(step[0], o):
                    step[3] = True
                    continue
                if o in passes:
                    step[3] = not passes[o]
                    continue
                enter(o)
            return passes[cert]

        got = {}
        for cert in inforce:
            s_ = one(cert)
            if s_ is not None and passes_of(cert):
                got[cert] = frozenset(s_.d['profiles'].split()) & on
        return got

    return judge(lambda a: served is None or a == served), judge(lambda a: a == served)


def ledger_names(c):
    """ADDED (compaction): the identifiers a ledger's strings hold, or None where they do not read a single
    way. ADDED (carry): its `KPG.S` strings alone; with CHAIN, a ledger may hold none where it carries
    statements."""
    keys = sorted(k for k in c.extra if k.startswith('KPG.S.'))     # ADDED (carry): KPG.S alone
    if not keys and CHAIN and any(k.startswith('KPG.W.') for k in c.extra):     # ADDED (carry)
        return frozenset() if set(c.d) in ({'v', 'nonce'}, {'nonce'}) else None
    if not keys or keys != ['KPG.S.%04d' % (k + 1) for k in range(len(keys))]:
        return None
    ids = []
    for k in keys:
        s = c.extra[k]
        if not s or len(s) > 262144:
            return None
        part = s.split(' ')
        if any(len(x) != 32 or x != x.lower() or any(ch not in '0123456789abcdef' for ch in x) for x in part):
            return None
        ids += part
    if any(a >= b for a, b in zip(ids, ids[1:])):
        return None
    if set(c.d) not in ({'v', 'nonce'}, {'nonce'}):     # the measured code's member v, or none, as STORE.md S1 reads
        return None
    return frozenset(ids)


def mark_keys(keys, rels):
    """ADDED (started again): the keys that stand and the keys set aside, as the product marks them:
    a relation another names in `after` counts for nothing; a key no counting relation names, or only
    relations under keys set aside, stands; a key a counting relation under a standing key names is
    set aside; unmarked keys on a circle of counting relations stand; again until a round marks
    nothing. `rels` is (source, target or None, identifier, after)."""
    named = set()
    for r in rels:
        named |= r[3]
    edges = set((r[0], r[1]) for r in rels if r[1] is not None and r[2] not in named)
    mark = {k: None for k in keys}
    while True:
        changed = True
        while changed:
            changed = False
            for k in keys:
                if mark[k] is not None:
                    continue
                into = [s for (s, t) in edges if t == k]
                if any(mark[s] == 'standing' for s in into):
                    mark[k], changed = 'aside', True
                elif all(mark[s] == 'aside' for s in into):
                    mark[k], changed = 'standing', True
        loose = [k for k in keys if mark[k] is None]

        def back(k):
            reached, todo = set(), [k]
            while todo:
                x = todo.pop()
                for (s, t) in edges:
                    if s == x and mark[t] is None:
                        if t == k:
                            return True
                        if t not in reached:
                            reached.add(t)
                            todo.append(t)
            return False
        circled = [k for k in loose if back(k)]
        if not circled:
            break
        for k in circled:
            mark[k] = 'standing'
    return [k for k in keys if mark[k] != 'aside'], [k for k in keys if mark[k] == 'aside']


def answer_text(text):
    """ADDED (renewal answers): ('forever',), ('until', moment), ('ask',), or None out of form."""
    import datetime
    if text == 'refuse:forever':
        return ('forever',)
    if text == 'ask':
        return ('ask',)
    if isinstance(text, str) and text.startswith('refuse:until:'):
        m = text[13:]
        try:
            ok = datetime.datetime.strptime(m, ANSWER_FORMAT).strftime(ANSWER_FORMAT) == m
        except ValueError:
            ok = False
        if ok:
            return ('until', m)
    return None


def answer_key_form(key):
    """ADDED (renewal answers): a client key as the product writes it, 64 lowercase hexadecimal
    characters. With store.HEX off the model's names pass, so that the family's runs read as before."""
    if not S.HEX:
        return True
    return len(key) == 64 and all(c in '0123456789abcdef' for c in key)


def answer_order(text):
    """ADDED (renewal answers): the stricter the greater; out of form the strictest."""
    a = answer_text(text)
    if a is None:
        return (3, '')
    if a[0] == 'until':
        return (1, a[1])
    return (0, '') if a[0] == 'ask' else (2, '')


def switch_refuses(s):
    """ADDED (rules per profile): as crdt_model.switch_refuses."""
    return s is not None and (s[0] == 'const' or 'deny' in s[1])


def gen(f):
    """ADDED (copies extended): a document of the two older forms as naming every profile alike."""
    if f[0] == 'pp':
        return f
    s = frozenset(p + '.' + v for p in S.PROFS for v in f[1])
    return ('pp', s, frozenset()) if f[0] == 'const' else ('pp', frozenset(), s)


def und(s):
    """ADDED (copies extended): a document's text read; with PP, in the form with profiles."""
    f = S.undoc(s)
    return gen(f) if PP and f[0] not in ('rows', 'sws') else f     # ADDED (rules per profile): not a row


def deps_of(x):
    """ADDED (S34 forms): the records a value holds, as crdt_model.deps_of."""
    if x is None:
        return frozenset()
    if x[0] == 'rows' and len(x) > 3:
        return x[3]
    if x[0] == 'sws' and len(x) > 2:
        return x[2]
    return frozenset()


def value_of(obj, doc):
    """ADDED (renewal answers): a version's value: an answer's text as it stands, or the text read."""
    if ANSWERS and obj.startswith('renew:'):
        return ('ans', doc)
    if BIN_TEXTS is not None and obj.startswith('bin:'):    # ADDED (bins, the product's texts): out of form held
        return und(BIN_TEXTS.get(doc, 'const:'))
    return und(doc)


def meet(f, g):
    if f[0] == 'ans' and g[0] == 'ans':     # ADDED (renewal answers): the stricter, by text alone
        return max(f, g, key=lambda x: (answer_order(x[1]), x[1]))
    if f[0] == 'rows' and g[0] == 'rows':   # ADDED (rules per profile): as crdt_model.meet
        G = f[1] if g[1] is None else g[1] if f[1] is None else f[1] & g[1]
        D = deps_of(f) | deps_of(g)         # ADDED (S34 forms): the records of every version
        return ('rows', G, f[2] or g[2], D) if D else ('rows', G, f[2] or g[2])
    if f[0] == 'sws' and g[0] == 'sws':     # ADDED (rules per profile)
        D = deps_of(f) | deps_of(g)         # ADDED (S34 forms)
        return ('sws', f[1] | g[1], D) if D else ('sws', f[1] | g[1])
    if f[0] == 'pp' or g[0] == 'pp':    # ADDED (copies extended): letter by letter
        f, g = gen(f), gen(g)
        c = f[1] & g[1]
        return ('pp', c, ((f[1] | f[2]) & (g[1] | g[2])) - c)
    return ('const' if f[0] == 'const' and g[0] == 'const' else 'cap', f[1] & g[1])


def app(f, x):
    if f[0] == 'pp':                    # ADDED (copies extended)
        return f[1] | (f[2] & x)
    return f[1] if f[0] == 'const' else f[1] & x


def limit_of(d, own, level):
    """ADDED (copies extended): what a copied document d may take away at `level`, as a document to
    meet with the file's own (`own`, or None where the file holds no version of the object)."""
    d = gen(d)
    allowed = d[1] | d[2]
    if level == 'cap':
        return d
    if level == 'verb':
        return ('pp', allowed, frozenset())
    if level == 'nothing':
        return d if not allowed else ('pp', UNIV, frozenset())
    o = gen(own) if own is not None else ('pp', frozenset(), UNIV)
    keep = set(UNIV)
    for p in S.PROFS:
        L = frozenset(p + '.' + v for v in 'rw')
        if L & d[2]:
            continue                    # the copy does not name the profile
        g = d[1] & L
        if (not (L & o[2]) and g <= o[1]) or not g:
            keep -= L - g
    return ('pp', frozenset(keep), frozenset())


def wider_than(r, r0):
    """ADDED (copies extended): None when the answer r grants nothing the answer r0 does not; else
    what is wider. Both are answers of read()."""
    if r['status'] == 'ok' and r['served'] and not (r0['status'] == 'ok' and r0['served']):
        return 'serves %s' % r['served']
    for c, profs in r['adm'].items():
        if c not in r0['adm']:
            return 'client %s admitted' % c
        if not profs <= r0['adm'][c]:
            return 'client %s holds %s' % (c, sorted(profs - r0['adm'][c]))
    for n, w in r['words'].items():
        if not w <= r0['words'].get(n, frozenset()):
            return 'a node grants more'
    for c, a in r['renew'].items():
        if a == 'ask' and r0['renew'].get(c) == 'forever' and r['status'] == 'ok' and r['served']:
            return 'renewal of %s asked' % c
    return None


def strict(text):
    """One flat JSON object of strings, nothing else."""
    d = json.loads(text)
    if not isinstance(d, dict) or not all(isinstance(k, str) and isinstance(v, str) for k, v in d.items()):
        raise ValueError('not a flat object of strings')
    return d


class Cand:
    # ADDED (decided store): `versions`, every version of the entry the reading may count, the
    # current first and then the history items newest first; `by_history`, counted by a history item
    __slots__ = ('u', 'kind', 'data', 'd', 'mac', 'extra', 'key', 'place', 'versions', 'by_history',
                 'hidx', 'copy',     # ADDED (two readings): the history item counted; the copy read
                 'names',            # ADDED (compaction): what a ledger names
                 'carried')          # ADDED (carry): what a ledger carries


def version(s):
    """A version of an entry: its kind, data, check and summary strings, the data parsed."""
    c = Cand()
    c.kind, c.data, c.mac = s.get('KPG.Kind'), s.get('KPG.Data'), s.get('KPG.Mac')
    c.extra = {k: v for k, v in s.items() if k.startswith('KPG.S.') or k.startswith('KPG.W.')}     # ADDED (carry): KPG.W
    try:
        c.d = strict(c.data) if c.data is not None else None
    except ValueError:
        c.d = None
    return c


def take(c, v):
    """The candidate reads as version v."""
    c.kind, c.data, c.mac, c.extra, c.d = v.kind, v.data, v.mac, v.extra, v.d


def candidates(dump, history=False):
    out = []
    for u, e in dump['entries'].items():
        s = e['strings']
        hist = [h['strings'] for h in reversed(e.get('history', []))] if history else []
        if not any(k.startswith('KPG.') for x in [s] + hist for k in x):
            continue
        c = version(s)
        c.u, c.place, c.key, c.by_history = u, e['place'], None, False
        c.hidx, c.copy = None, None     # ADDED (two readings)
        c.versions = [version(x) for x in [s] + hist]
        out.append(c)
    return out


def store_entries(dump, history=False):
    """ADDED (decided store): the entries the reading takes as the store's candidates."""
    return set(c.u for c in candidates(dump, history))


def verifies(c, key):
    if c.kind not in S.KINDS or c.d is None or c.mac is None:
        return False
    try:
        m = S.mac(key, c.kind, c.data, c.extra)
        height = int(c.d['height']) if c.kind == 'head' else 0
        if STARTS and c.kind == 'format':     # ADDED (started again): the number in the identifier
            height = int(c.d['format'])
        return m == c.mac and c.u == S.ident(key, c.kind, S.subject_of(c.kind, c.d), height, m)
    except (KeyError, ValueError):
        return False


def heads_items(h):
    return [json.loads(v) for k, v in sorted(h.extra.items())]


def subject_item(it):
    """ADDED (seal restates): whether an item of a revocation, a retirement or a removal names its
    subject; an item that does not holds the identifier of a deletion record, `id`, or its keyed tag
    and subject hash, `hash`, and its kind."""
    return {'revoked': 'client', 'retired': 'authority', 'removed': 'name'}[it['kind']] in it


def read(dump, history=False, copies=None, ext=None, only=None):     # ADDED (two readings): `copies`; (copies extended): `ext`
    # ADDED (kept store): `only`, the name of a key found (store.keyname): the store under that key read as if every
    # other key found were set aside, as a keep of that key leaves it before the keep's own write (StoreReading.AsIf
    # of the store chooser's plan); the answer's `keys` then holds `keptAlone`, whether what stops it is a keep
    # record no summary entry restates and nothing else, room included
    """ADDED (decided store): `history` is the history rule of EVALUATION.md 4.3 (decision 7): a
    record counts in its current version when that version passes the check, or else in the
    newest history item that passes; a store entry with no passing version anywhere is damage and
    stops the whole database. Without it, the reading of the run with the repair: an entry under a
    plugin identifier whose current version fails is damage. The dump needs `history` too."""
    cands = candidates(dump, history)
    dels = dump['dels']
    named = set(dels)
    # The store keys: an authority verifies under the key its own document holds; a retirement that
    # carries a key verifies under that key (change 6). With the history rule, in any version.
    held = []
    for c in cands:
        for v in (c.versions if history else [c]):
            if v.kind in ('authority', 'retired') and v.d and 'storeKey' in v.d:
                try:
                    k = bytes.fromhex(v.d['storeKey'])
                except ValueError:
                    continue
                v.u = c.u
                if verifies(v, k) and k not in held:
                    held.append(k)
    # ADDED (copies extended): with `key`, a store key is also taken from a copy of an authority or
    # of a retirement: its content passes under the key it holds, whatever the entry's identifier
    copied_keys = 0
    if copies and ext and ext.get('key'):
        for c in cands:
            for v in (c.versions if history else [c]):
                if v.kind in ('authority', 'retired') and v.d and 'storeKey' in v.d and v.mac is not None:
                    try:
                        k = bytes.fromhex(v.d['storeKey'])
                    except ValueError:
                        continue
                    if k not in held and S.mac(k, v.kind, v.data, v.extra) == v.mac:
                        held.append(k)
                        copied_keys += 1
    els, passed, damage, by_history = [], 0, 0, 0
    damaged = []        # ADDED (seal again): (identifier, the kind its tag names, title)
    for c in cands:
        for n, v in enumerate(c.versions if history else [c]):
            v.u = c.u
            for k in held:
                if verifies(v, k):
                    c.key = k
                    break
            if c.key is not None:
                if n:
                    take(c, v)
                    c.by_history = True
                    by_history += 1
                    c.hidx = len(c.versions) - 1 - n     # ADDED (two readings)
                break
        if c.key is not None:
            els.append(c)
        elif any(c.u[:6] == S.tag(k, kind) for k in held for kind in S.KINDS):
            damage += 1             # under a plugin identifier and failing: damage
            e = dump['entries'][c.u]     # ADDED (seal again)
            damaged.append((c.u, [kind for k in held for kind in S.KINDS if c.u[:6] == S.tag(k, kind)][0],
                            e.get('title', e['strings'].get('Title', ''))))
        else:
            passed += 1             # passed over and shown (change 3)
    # ADDED (started again): which keys stand; only what passes under the store key counts
    found, aside, kept_read, split, store_rels = list(held), [], [], False, []
    if STARTS:
        byname = {S.keyname(k): k for k in held}
        rels = []
        for c in els:
            if c.kind == 'kept' and c.d is not None:
                rels.append((c.key, byname.get(c.d.get('key')), c.u, frozenset(c.d.get('after', '').split()), 'record'))
            elif c.kind == 'head':
                for it in heads_items(c):
                    if it.get('kind') == 'kept':
                        rels.append((c.key, byname.get(it.get('key')), it.get('id'), frozenset(it.get('after', '').split()),
                                     'item'))
        for u in sorted(dels):
            for k in held:
                if u[:6] == S.tag(k, 'kept'):
                    for t in held:
                        if t != k and u[6:16] == S.subject_hash(k, 'key:' + S.keyname(t)):
                            rels.append((k, t, u, frozenset(), 'deletion'))
        standing, aside = mark_keys(held, [r[:4] for r in rels])
        if only is not None:    # ADDED (kept store): the named key stands, every other key found is set aside
            if only not in byname:
                raise ValueError('no key named %s found' % only)
            standing, aside = [byname[only]], [k for k in held if k != byname[only]]
        kept_read = sorted(set(r[2] for r in rels))
        split = len(standing) > 1
        store_rels = [r for r in rels if r[0] in standing]
        els = [c for c in els if c.key in standing]
        damage = sum(1 for c in cands if c.key is None and any(
            c.u[:6] == S.tag(k, kind) for k in standing for kind in S.KINDS))
        held = standing
    # ADDED (two readings): a record that can only take access away, counted from a copy under
    # another identifier, as the record under the identifier its content gives
    fromcopy = {}
    # ADDED (copies extended): what the wider reading takes from copies, kept apart from the file's
    # own records: refusals as (kind, subject, the identifier the copy's content gives), removals as
    # (name, identifier), versions as (identifier, object, after, document)
    copy_refusals, copy_removals, copy_versions = [], [], []
    if copies and ext:
        have = set(c.u for c in els)
        for c in cands:
            if c.key is not None:
                continue
            for v in (c.versions if history else [c]):
                kinds = ('revoked', 'retired', 'removed', 'version') + (('head',) if ext.get('heads') else ())
                if v.kind not in kinds or v.d is None or v.mac is None:
                    continue
                canon = None
                for k in held:
                    try:
                        if S.mac(k, v.kind, v.data, v.extra) == v.mac:
                            height = int(v.d['height']) if v.kind == 'head' else 0
                            canon = S.ident(k, v.kind, S.subject_of(v.kind, v.d), height, v.mac)
                            break
                    except (KeyError, ValueError):
                        continue
                if canon is None:
                    continue
                if canon not in have:
                    if v.kind == 'revoked':
                        copy_refusals.append(('revoked', v.d['client'], canon))
                    elif v.kind == 'retired':
                        copy_refusals.append(('retired', v.d['authority'], canon))
                    elif v.kind == 'removed':
                        copy_removals.append((v.d['name'], canon))
                    elif v.kind == 'version':
                        copy_versions.append((canon, v.d['object'], frozenset(v.d['after'].split()), und(v.d['doc']), c.u))
                    else:       # a copy of a summary entry: its items, never its presence
                        for it in heads_items(v):
                            if it['kind'] == 'revoked':
                                copy_refusals.append(('revoked', it['client'], canon))
                            elif it['kind'] == 'retired':
                                copy_refusals.append(('retired', it['authority'], canon))
                            elif it['kind'] == 'removed':
                                copy_removals.append((it['name'], it['id']))
                            elif it['kind'] == 'version' and it['id'] not in have:
                                copy_versions.append((it['id'], it['object'], frozenset(it['after'].split()),
                                             und(it['doc']), c.u))
                    if v.kind != 'version':
                        fromcopy[canon] = c.u
                break
    if copies and not ext:
        have = set(c.u for c in els)
        for c in cands:
            if c.key is not None:
                continue
            for v in (c.versions if history else [c]):
                if v.kind not in ('revoked', 'retired', 'removed', 'version') or v.d is None or v.mac is None:
                    continue
                if v.kind == 'version' and v.d.get('doc') != 'const:':
                    continue
                canon = None
                for k in held:
                    try:
                        if S.mac(k, v.kind, v.data, v.extra) == v.mac:
                            canon = (S.ident(k, v.kind, S.subject_of(v.kind, v.d), 0, v.mac), k)
                            break
                    except (KeyError, ValueError):
                        continue
                if canon is None:
                    continue
                if canon[0] not in have:
                    a = Cand()
                    a.u, a.place, a.key, a.by_history, a.hidx, a.copy = canon[0], c.place, canon[1], False, None, c.u
                    a.versions = [v]
                    take(a, v)
                    els.append(a)
                    have.add(canon[0])
                    fromcopy[canon[0]] = c.u
                break
    by = {}
    for c in els:
        by.setdefault(c.kind, []).append(c)

    # The keyed tag of each kind under each key held, once, so that a record is read by lookup.
    tags = {}
    for k in held:
        for kind in S.KINDS:
            tags.setdefault(S.tag(k, kind), []).append((kind, k))

    def tagged(u, kind):
        return [k for (kd, k) in tags.get(u[:6], ()) if kd == kind]

    heads = by.get('head', [])
    heads_live = [h for h in heads if h.u not in named]
    # ADDED (compaction): the ledgers, those in force and their names; a summary entry they name is out of force
    leds, led_inforce, replaced = [], [], frozenset()
    if LEDGER:
        for c in by.get('replaced', []):
            c.names = ledger_names(c)
            c.carried = ledger_carried(c) if CHAIN else {}      # ADDED (carry)
            if c.names is None or c.carried is None:     # a ledger that does not read a single way is damage
                damage += 1
                damaged.append((c.u, 'replaced', dump['entries'][c.u].get('title', '')))
            else:
                leds.append(c)
        for c in leds:
            if c.u not in named and not any(c.u in o.names for o in leds if o is not c):
                led_inforce.append(c)
        replaced = frozenset().union(*[c.names for c in led_inforce]) if led_inforce else frozenset()
        heads_live = [h for h in heads_live if h.u not in replaced]
    refusals, prem = set(), set()
    # ADDED (retirement under its own key): the authorities each key held retires, {key: ids}, beside `refusals`,
    # from every place a retirement is read; STORE.md 614, a retirement under another store key retires nothing
    retires_by = {}

    def retiring(key, authority):
        retires_by.setdefault(key, set()).add(authority)
    for c in by.get('revoked', []):
        refusals.add(('revoked', c.d['client']))
    for c in by.get('retired', []):
        refusals.add(('retired', c.d['authority']))
        retiring(c.key, c.d['authority'])     # ADDED (retirement under its own key)
    for c in by.get('removed', []):
        prem.add((c.d['name'], c.u))
    hv = []
    by_id = []      # ADDED (seal restates): (kind, identifier or tag and subject hash) of an item with no subject
    for h in heads:
        for it in heads_items(h):
            if it['kind'] in ('revoked', 'retired', 'removed') and not subject_item(it):
                by_id.append((it['kind'], it.get('id') or it.get('hash')))
            elif it['kind'] == 'revoked':
                refusals.add(('revoked', it['client']))
            elif it['kind'] == 'retired':
                refusals.add(('retired', it['authority']))
                retiring(h.key, it['authority'])     # ADDED (retirement under its own key)
            elif it['kind'] == 'removed':
                prem.add((it['name'], it['id']))
    # versions: entries not named by a record; and what the heads in force restate
    vers, supers = {}, set()
    lostsets, beside_obj = {}, {}   # ADDED (lost settled): what each version names in `lost`; a version beside its record
    for c in by.get('version', []):
        if c.u in named:
            supers.add(c.d['object'])
            beside_obj[c.u] = c.d['object']     # ADDED (lost settled)
        else:
            # ADDED (renewal answers): value_of for und
            vers.setdefault(c.d['object'], {})[c.u] = (frozenset(c.d['after'].split()),
                                                       value_of(c.d['object'], c.d['doc']))
            lostsets[c.u] = frozenset(c.d.get('lost', '').split())     # ADDED (lost settled)
    for h in heads_live:
        for it in heads_items(h):
            if it['kind'] == 'version':
                # ADDED (renewal answers): value_of for und
                vers.setdefault(it['object'], {})[it['id']] = (frozenset(it['after'].split()),
                                                               value_of(it['object'], it['doc']))
                lostsets[it['id']] = frozenset(it.get('lost', '').split())     # ADDED (lost settled)
    # what a deletion record still tells, by its keyed tag and hash (design 5.2 points 3 and 4)
    clients = set(c.d['client'] for c in by.get('client', [])) | set(s for (k, s) in refusals if k == 'revoked')
    clients |= set(s for (k, s, i) in copy_refusals if k == 'revoked')      # ADDED (copies extended)
    authorities = set(c.d['id'] for c in by.get('authority', [])) | set(s for (k, s) in refusals if k == 'retired')
    names = set(c.d['name'] for c in by.get('profile', []) + by.get('removed', [])) | set(n for (n, i) in prem)
    renewing = set(clients)
    if ANSWERS:     # ADDED (renewal answers): the client key of every answer present or restated; an
        # object of type renew in any other text than 64 lowercase hexadecimal characters is the object
        # of nothing (STORE.md 658), which no answer is read from
        renewing = set(c for c in clients if answer_key_form(c))
        renewing |= set(o[6:] for o in set(vers) | supers if o.startswith('renew:') and answer_key_form(o[6:]))
    objects = set(vers) | supers | set('renew:' + c for c in renewing)     # ADDED (renewal answers): renewing
    for g in dump['groups']:
        objects.add('rule:' + g)
    objects.add('rule:' + dump['root'])
    for u, e in dump['entries'].items():
        objects.add('rule:' + u)
    if BINS:        # ADDED (bins): every group may be the object of a bin's version
        for g in dump['groups']:
            objects.add('bin:' + g)
    # ADDED (rules per profile): every node's switch and, in the form 'pair', every node's row for
    # each profile name the file knows: the names of the list's records and items, and the profile
    # of every row object a version or an item names
    row_names = set()
    if ROWS:
        row_names = set(names)
        for o in set(vers) | supers:
            if o.startswith('rule:') and '/' in o:
                row_names.add(o.split('/', 1)[1])
        nodes = [o[5:] for o in objects if o.startswith('rule:') and '/' not in o]
        for n in nodes:
            objects.add('switch:' + n)
            if S.ID_FORM == 'pair':
                for p in row_names:
                    objects.add('rule:%s/%s' % (n, p))
    deadall = set()
    for V in vers.values():
        for after, f in V.values():
            deadall |= after
    if TRIM:        # ADDED (trimmed lists): what a ledger in force names is replaced
        deadall |= replaced
    lost = {}
    # The keyed hash of each subject the file names, once per key: a record's subject by lookup.
    subj = {}
    for k in held:
        for cl in clients:
            subj[(k, S.subject_hash(k, 'client:' + cl))] = ('client', cl)
        for a in authorities:
            subj[(k, S.subject_hash(k, 'authority:' + a))] = ('authority', a)
        for n in names:
            subj[(k, S.subject_hash(k, 'profile:' + n))] = ('profile', n)
        for o in objects:
            subj[(k, S.subject_hash(k, o))] = ('object', o)
    profile_tags = {}      # ADDED (rules per profile): the form 'split', a profile's tag to its name
    if ROWS and S.ID_FORM == 'split':
        for k in held:
            for p in sorted(row_names):     # ADDED (owed forms): sorted, and every name of a tag kept
                profile_tags.setdefault((k, S.profile_tag(k, p)), []).append(p)
    present = set()     # ADDED (owed forms): the identifier of every version present or restated
    for V in vers.values():
        present |= set(V)
    after_of, lost_of = {}, {}      # ADDED (lost settled): what the versions in force of each object name
    for o, V in vers.items():
        for i, (after, f) in V.items():
            after_of.setdefault(o, set()).update(after)
            lost_of.setdefault(o, set()).update(lostsets.get(i, ()))

    def judged(u, k):
        """ADDED (lost settled): the objects a deletion record under the tag of `version` is lost
        to, under JUDGE."""
        if u in present:
            return []       # a version a summary entry in force restates: its text is held
        if TRIM and u in replaced:
            return []       # ADDED (trimmed lists): a ledger in force names it as replaced, whosever it was
        if u in beside_obj and JUDGE in ('object', 'lost'):
            told = [beside_obj[u]]      # told of by its own object, with nothing hashed
        else:
            what = subj.get((k, u[6:16]))
            if what is None or what[0] != 'object':
                return []
            o = what[1]
            if ROWS and S.ID_FORM == 'split' and o.startswith('rule:') and '/' not in o:
                told = ['%s/%s' % (o, p) for p in profile_tags.get((k, u[16:20]), [])]
                if u[16:20] == '0000' and o in set(vers) | supers:
                    told.append(o)
            else:
                told = [o]
        named = set()
        for x in told:
            named |= after_of.get(x, set())
        out = []
        for o in told:
            if JUDGE == 'union':
                ok = u in deadall
            elif JUDGE == 'object':
                ok = u in after_of.get(o, ())
            else:
                ok = u in named or u in lost_of.get(o, ())
            if not ok:
                out.append(o)
        return out

    # ADDED (seal restates): an item with no subject tells its decision of every subject the file names
    # whose hash under a key held is the one it holds; it restates the record of its identifier, and
    # with `hash` every record of its kind whose identifier begins with it
    c_ids, c_hashes = set(), set()
    for kind, u in by_id:
        if not u:
            continue
        (c_ids if len(u) > 16 else c_hashes).add(u)
        for kd, k in tags.get(u[:6], ()):
            what = subj.get((k, u[6:16])) if kd == kind else None
            if what is None:
                continue
            if kind == 'revoked' and what[0] == 'client':
                refusals.add(('revoked', what[1]))
            elif kind == 'retired' and what[0] == 'authority':
                refusals.add(('retired', what[1]))
                retiring(k, what[1])     # ADDED (retirement under its own key)
            elif kind == 'removed' and what[0] == 'profile' and len(u) > 16:
                prem.add((what[1], u))
    stated = (set(refusals), set(prem))     # ADDED (seal again): what records and items state
    for u in dels:
        for kind, k in tags.get(u[:6], ()):
            if JUDGE is not None and kind == 'version':     # ADDED (lost settled)
                for o in judged(u, k):
                    lost.setdefault(o, set()).add(u)
                continue
            what = subj.get((k, u[6:16]))
            if what is None:
                continue
            whats = [what]      # ADDED (owed forms): a deletion record may tell of several rows
            # ADDED (rules per profile): in the form 'split' a row's version is told by the node's
            # rule and the profile's tag
            if profile_tags and kind == 'version' and what[0] == 'object' and what[1].startswith('rule:') \
                    and '/' not in what[1] and u[16:20] != '0000':
                ps = profile_tags.get((k, u[16:20]))
                if ps is None:
                    continue
                whats = [('object', what[1] + '/' + p)
                         for p in (ps if TAG_READ == 'each' else ps[:1] if TAG_READ == 'first' else ps[-1:])]
            for what in whats:
                if kind == 'revoked' and what[0] == 'client':
                    refusals.add(('revoked', what[1]))
                elif kind == 'retired' and what[0] == 'authority':
                    refusals.add(('retired', what[1]))
                    retiring(k, what[1])     # ADDED (retirement under its own key)
                elif kind == 'removed' and what[0] == 'profile':
                    prem.add((what[1], u))
                elif kind == 'version' and what[0] == 'object':
                    o = what[1]
                    if u not in deadall and (u not in present if TAG_READ == 'each' and profile_tags
                                             else u not in vers.get(o, {})):
                        lost.setdefault(o, set()).add(u)

    # ADDED (trimmed lists): a version a ledger in force names is out of force wherever versions are read
    if TRIM and replaced:
        vers = dict((o, V) for o, V in ((o, dict((i, x) for i, x in V.items() if i not in replaced))
                                        for o, V in vers.items()) if V)

    def freg_own(o):
        """The object's value by the file's own versions (moved up, unchanged, for the limits)."""
        if o in lost:
            return REFUSE
        V = vers.get(o)
        if not V:
            return REFUSE if o in supers else None
        dead = set()
        for after, f in V.values():
            dead |= after
        f = None
        for i, (after, g) in V.items():
            if i not in dead:
                f = g if f is None else meet(f, g)
        return f

    # ADDED (copies extended): what copies add. The file's own refusals are kept apart; a copied
    # version limits its object unless a version the file reads, or another passing copy, names
    # it as replaced, or the file holds it among its own versions already.
    own_refusals = set(refusals)
    limits, limited, acknowledged, live_copies = {}, {}, set(), {}
    if copies and ext:
        for h in heads_live:
            for it in heads_items(h):
                if it['kind'] == 'copy':
                    acknowledged.add(it['id'])
        for (k, s, i) in copy_refusals:
            refusals.add((k, s))
            if k == 'retired':      # ADDED (retirement under its own key): a copy's, under every key held
                retiring(None, s)
        for (n, i) in copy_removals:
            prem.add((n, i))
        replaced_ids = set(deadall)
        if ext.get('among', True):      # a copy another passing copy names as replaced
            for (i, o, after, d, src) in copy_versions:
                replaced_ids |= after
        for (i, o, after, d, src) in copy_versions:
            if i in replaced_ids or i in vers.get(o, {}) or i in named:
                continue
            live_copies.setdefault(o, set()).add(i)
            e = limit_of(d, freg_own(o), ext.get('rules', 'nothing'))
            if meet(gen(freg_own(o) or IDENT), e) != gen(freg_own(o) or IDENT):
                limited.setdefault(o, []).append(i)
                fromcopy[i] = src
            limits[o] = e if o not in limits else meet(limits[o], e)

    def freg(o):
        f = freg_own(o)
        if o in limits:
            f = meet(f if f is not None else IDENT, limits[o])
        return f

    # ADDED (carry): the statements, each (identifier, certificate, renewed, from), by carrier
    stm = None
    if CHAIN:
        records = {}
        for c in by.get('withdrawn', []):
            records[c.u] = (c.u, c.d['certificate'], frozenset(x for x in c.d.get('renewed', '').split(' ') if x),
                            c.d.get('from'))
        items = set()
        for h in heads:
            for it in heads_items(h):
                if it.get('kind') == 'withdrawn':
                    items.add((it['id'], it['certificate'],
                               frozenset(x for x in it.get('renewed', '').split(' ') if x), it.get('from')))
        carried, carried_inforce = set(), set()
        for c in leds:
            for u_, (cert, ren, frm) in c.carried.items():
                carried.add((u_, cert, frozenset(x for x in ren.split(' ') if x), frm))
        for c in led_inforce:
            carried_inforce |= set(c.carried)
        known_certs = set()
        for c in by.get('client', []):
            known_certs.add(c.d['certificate'])
            if c.d.get('from'):
                known_certs.add(c.d['from'])
        for st in list(records.values()) + list(items) + list(carried):
            known_certs.add(st[1])
            if st[3]:
                known_certs.add(st[3])
            known_certs |= st[2]
        answered = set(records) | set(st[0] for st in items) | set(st[0] for st in carried)
        stmts = set(records.values()) | items | carried
        told = []
        hashed = {}
        for k in held:
            for cert in known_certs:
                hashed[(k, S.subject_hash(k, 'certificate:' + cert))] = cert
        for u in sorted(dels):
            if u in answered:
                continue
            for k in tagged(u, 'withdrawn'):
                cert = hashed.get((k, u[6:16]))
                if cert is not None:
                    st = (u, cert, frozenset(), None)
                    stmts.add(st)
                    told.append(st)
                    break
        of = {}
        for st in stmts:
            of.setdefault(st[1], []).append((st[2], st[3]))
        stm = dict(records=records, items=items, carried=carried, carried_inforce=carried_inforce, stmts=stmts,
                   told=told, of=of)

    # whole or incomplete (point 5)
    store = bool(els) or any(tagged(u, 'head') for u in dels)
    status = 'ok'
    if not heads_live:
        status = 'incomplete' if store else 'nostore'
    else:
        known = set(h.u for h in heads_live)
        for h in heads_live:
            known |= set(h.d['after'].split())
        known |= replaced       # ADDED (compaction): a summary entry a ledger in force names
        if any(tagged(u, 'head') and u not in known for u in dels):
            status = 'incomplete'
    # ADDED (compaction): a ledger told of by a deletion record that no ledger in force names
    lost_ledgers = sorted(u for u in dels if tagged(u, S.LEDGER_KIND) and u not in replaced) if LEDGER else []
    if lost_ledgers and status == 'ok':
        status = 'incomplete'
    if status == 'ok' and damage:
        status = 'incomplete'
    if status == 'ok':
        c_ref, c_prem, c_regs = set(), set(), set()
        for h in heads:
            for it in heads_items(h):
                if it['kind'] in ('revoked', 'retired', 'removed') and not subject_item(it):
                    continue    # ADDED (seal restates): by identifier, below
                if it['kind'] == 'revoked':
                    c_ref.add(('revoked', it['client']))
                elif it['kind'] == 'retired':
                    c_ref.add(('retired', it['authority']))
                elif it['kind'] == 'removed':
                    c_prem.add((it['name'], it['id']))
                elif it['kind'] == 'version':
                    c_regs.add(it['id'])
        def held_to(c):     # ADDED (two readings): with 'exempt', a record from a copy is not
            return c.copy is None or copies != 'exempt'

        def by_ident(c):    # ADDED (seal restates): an item with no subject restates it
            return c.u in c_ids or (c.kind != 'removed' and c.u[:16] in c_hashes)

        for c in by.get('revoked', []):
            if ('revoked', c.d['client']) not in c_ref and held_to(c) and not by_ident(c):
                status = 'incomplete'
        for c in by.get('retired', []):
            if ('retired', c.d['authority']) not in c_ref and held_to(c) and not by_ident(c):
                status = 'incomplete'
        for c in by.get('removed', []):
            if (c.d['name'], c.u) not in c_prem and held_to(c) and not by_ident(c):
                status = 'incomplete'
        for c in by.get('version', []):
            if c.u not in named and c.u not in deadall and c.u not in c_regs and held_to(c):
                status = 'incomplete'
        if CHAIN:   # ADDED (carry): a record that took a certificate away that no item and no ledger restates
            for st in stm['records'].values():
                if st not in stm['items'] and st not in stm['carried']:
                    status = 'incomplete'
        # ADDED (copies extended): held to the check, a copy that takes away what no summary entry
        # in force restates stops the store, unless a Seal again acknowledged it
        if copies == 'held' and ext:
            for (k, s, i) in copy_refusals:
                if (k, s) not in c_ref and i not in acknowledged:
                    status = 'incomplete'
            for (n, i) in copy_removals:
                if (n, i) not in c_prem and i not in acknowledged:
                    status = 'incomplete'
            for o, ids in limited.items():
                if any(i not in c_regs and i not in acknowledged for i in ids):
                    status = 'incomplete'
    # ADDED (started again): a keep record and a version record a summary entry restates; the room;
    # then a split store, and an outdated store, ahead of every other state (STORE.md 656)
    room = None
    if STARTS:
        items_kept = set(it.get('id') for h in heads for it in heads_items(h) if it.get('kind') == 'kept')
        items_fmt = [int(it['format']) for h in heads for it in heads_items(h) if it.get('kind') == 'format']
        fmts = [int(c.d['format']) for c in by.get('format', [])]
        kept_alone = False      # ADDED (kept store)
        if status == 'ok' and (any(c.u not in items_kept for c in by.get('kept', []))
                               or any(n > max(items_fmt + [0]) for n in fmts)):
            kept_alone = not any(n > max(items_fmt + [0]) for n in fmts)     # ADDED (kept store)
            status = 'incomplete'
        if ROOM and not split:
            told = set(u for u in dels if tagged(u, 'head'))
            nxt = set(told)
            for h in heads:
                nxt.add(h.u)
                nxt |= set(h.d['after'].split())
            nxt -= replaced     # ADDED (compaction): what a ledger in force names is not named again
            height = max([int(h.d['height']) for h in heads] + [0]) + 1
            standing_vers = 0
            for V in vers.values():
                dd = set()
                for after, f in V.values():
                    dd |= after
                standing_vers += sum(1 for i in V if i not in dd)
            carried = set(r[2] for r in store_rels)
            n_items = 1 + len(refusals) + len(prem) + standing_vers + len(carried)
            if CHAIN:   # ADDED (carry): an item for each statement no ledger in force carries
                n_items += sum(1 for st in stm['stmts'] if st[0] not in stm['carried_inforce'])
            content = (len(nxt) * 33 - 1 if nxt else 0) + len(S.dumps({'after': '', 'height': str(height),
                                                                        'nonce': '0' * 32, 'v': '2'}))
            room = dict(named=len(nxt), content=content, items=n_items,
                        has=content <= MAX_WRITTEN and n_items < MAX_ITEMS)
            if status == 'ok' and not room['has']:
                status = 'incomplete'
            kept_alone = kept_alone and room['has']     # ADDED (kept store)
        if split:
            status = 'split'
        elif held and outdated_format(max(fmts + items_fmt + [0])):     # ADDED (bins, format 2): FORMAT
            status = 'outdated'
    # ADDED (bins): a version whose object is of a type the reading does not know stops the store as a store
    # raised above the plugin does (STORE.md 621 and 658)
    if TYPES is not None and status == 'ok' and any(o.split(':', 1)[0] not in TYPES for o in set(vers) | supers):
        status = 'outdated'

    # ADDED (retirement under its own key): with several keys standing, a retirement retires the authority, and the
    # admissions it issued, under its own key alone (STORE.md 614); with a single key every retirement is under it
    def retired(authority, key):
        if not (STARTS and split):
            return ('retired', authority) in refusals
        return authority in retires_by.get(key, ()) or authority in retires_by.get(None, ())
    # the authority served (two standing: 503 undecided)
    auths = sorted(c.d['id'] for c in by.get('authority', []) if c.u not in named
                   and not retired(c.d['id'], c.key))     # ADDED (retirement under its own key): retired
    served = auths[0] if len(auths) == 1 and status == 'ok' else None
    # ADDED (copies extended): without `settle`, which authority is served is decided by the file's
    # own records alone, and a retirement read from a copy can only take that authority away
    if copies and ext and not ext.get('settle'):
        own_auths = sorted(c.d['id'] for c in by.get('authority', [])
                           if c.u not in named and ('retired', c.d['id']) not in own_refusals)
        served = own_auths[0] if len(own_auths) == 1 and own_auths[0] in auths and status == 'ok' else None
    # names: an addition counts when it has seen every removal of its name the file knows
    on = set()
    for c in by.get('profile', []):
        if c.u not in named and set(i for (n, i) in prem if n == c.d['name']) <= set(c.d['after'].split()):
            on.add(c.d['name'])
    valid, adm = {}, {}
    if CHAIN:   # ADDED (carry): rules 1 to 5 of STORE.md 648
        valid, adm = chain_of(by, named, refusals, stm, served, on, retired)     # ADDED (retirement under its own key)
    for c in (by.get('client', []) if not CHAIN else ()):
        if c.u in named:
            continue
        if ('revoked', c.d['client']) in refusals \
                or retired(c.d['issuer'], c.key):     # ADDED (retirement under its own key): retired
            continue
        profs = frozenset(c.d['profiles'].split()) & on
        valid[c.d['certificate']] = profs
        if served == c.d['issuer']:
            adm[c.d['certificate']] = profs

    # the user tree: groups and entries outside the plugin's group, each walked from the root
    parent = {g: v['parent'] for g, v in dump['groups'].items()}
    for u, e in dump['entries'].items():
        parent[u] = e['parent']
    memo = {}

    # ADDED (S34 forms): what a node lets through for a profile, cut or checked by what its versions
    # that let through record, as crdt_model.dep_cut, over the file's tree
    def standing_ids(o):
        V = vers.get(o) or {}
        dd = set()
        for after, f in V.values():
            dd |= after
        return frozenset(i for i in V if i not in dd)

    def walk_above(n, p):
        ids, m = set(), n
        while m != dump['root']:
            m = parent[m]
            ids |= standing_ids('rule:%s/%s' % (m, p))
            r = freg('rule:%s/%s' % (m, p))
            if r is not None and (r[0] == 'const' or (r[1] is not None and not r[2])):
                break
            ids |= standing_ids('switch:' + m)
            if switch_refuses(freg('switch:' + m)):
                break
        return frozenset(ids)

    def dep_cut(L, r, sw, n, p):
        if S.DEP is None:
            return L
        for rec in deps_of(r):
            if rec[0] == 'deny':
                return set()
            if S.DEP == 'seen':
                L = L & set(p + '.' + w for w in rec[1])
            elif rec[1] != walk_above(n, p) | standing_ids('switch:' + n):
                return set()
        for rec in deps_of(sw):
            if S.DEP == 'seen':
                L = L & rec[1]
            elif dict(rec[1]).get(p, frozenset()) != walk_above(n, p):
                return set()
        return L

    def words(n):
        if n in memo:
            return memo[n]
        f = freg('rule:' + n) or IDENT
        if PP:      # ADDED (copies extended)
            f = gen(f)
        if ROWS:    # ADDED (rules per profile): the node's rule from its rows and its switch
            sw = freg('switch:' + n)
            deny = switch_refuses(sw)
            C, P = set(), set()
            for p in S.PROFS:
                r = freg('rule:%s/%s' % (n, p))
                if r is not None and r[0] == 'const':
                    continue
                if r is None or r[1] is None:
                    if not deny:
                        P |= dep_cut(set(p + '.' + w for w in LETTERS), r, sw, n, p)     # ADDED (owed forms): LETTERS; (S34 forms): dep_cut
                elif r[2]:
                    if not deny:
                        P |= dep_cut(set(p + '.' + w for w in r[1]), r, sw, n, p)     # ADDED (S34 forms): dep_cut
                else:
                    C |= set(p + '.' + w for w in r[1])
            f = ('pp', frozenset(C), frozenset(P))
        up = frozenset() if n == dump['root'] else words(parent[n])
        memo[n] = app(f, up)
        return memo[n]

    raw = {}
    mine = set(c.u for c in cands)      # ADDED (decided store): with history, an entry with a KPG.
    for n in [dump['root']] + sorted(dump['groups']) + sorted(u for u, e in dump['entries'].items()
                                                              if not any(k.startswith('KPG.') for k in e['strings'])
                                                              and u not in mine):
        raw[n] = words(n)
    serve = status == 'ok' and served is not None
    renew = {}
    renew_detail = {}       # ADDED (renewal answers)
    for cl in sorted(renewing):     # ADDED (renewal answers): renewing for clients
        f = freg('renew:' + cl)
        if ANSWERS:     # ADDED (renewal answers): the chain, with no clock
            o = 'renew:' + cl
            if f is None:
                tok, why = 'ask', 'none'
            elif f[0] != 'ans':
                tok, why = 'forever', 'lost'
            else:
                a = answer_text(f[1])
                tok, why = ('forever', 'unreadable') if a is None else \
                    ('until:' + a[1] if a[0] == 'until' else a[0], 'stands')
            V = vers.get(o) or {}
            dd = set()
            for after, g in V.values():
                dd |= after
            renew[cl] = tok
            renew_detail[cl] = {'value': tok, 'cause': why, 'lost': sorted(lost.get(o, ())),
                                'standing': sorted(g[1] for i, (after, g) in V.items() if i not in dd)}
            continue
        if PP and f is not None:    # ADDED (copies extended)
            renew[cl] = 'forever' if not app(gen(f), UNIV) else 'ask'
            continue
        renew[cl] = 'forever' if f is not None and not app(f, ALL) else 'ask'
    counts = dict(elements=len(els), passed=passed, damage=damage, heads=len(heads),
                  heads_live=len(heads_live), records=len(dels), keys=len(held))
    if history:     # ADDED (decided store): records that count by a history item
        counts['byhistory'] = by_history
    if copies:      # ADDED (two readings): records that count from a copy
        counts['fromcopy'] = len(fromcopy)
    if copies and ext:      # ADDED (copies extended): objects a copy limits; keys taken from a copy
        counts['limited'] = len(limited)
        counts['copied_keys'] = copied_keys
    extra = {}
    if ROWS or SHOW:    # ADDED (rules per profile): each row's and switch's standing versions, as
        # text, and the keyed hashes the reading computed to tell what a deletion record is of
        counts['subject_hashes'] = len(subj) + len(profile_tags)
        standing = {}
        for o, V in vers.items():
            if o.startswith('rule:') or o.startswith('switch:'):
                dead = set()
                for after, f in V.values():
                    dead |= after
                standing[o] = sorted(S.doc(f) for i, (after, f) in V.items() if i not in dead)
        extra = dict(standing=standing, lost=sorted(lost), row_values={o: freg(o) for o in
                     set(vers) | set(lost) | supers if o.startswith('rule:') or o.startswith('switch:')})
        # ADDED (owed forms): the names whose tags meet, which the reading can see; the names the
        # file knows for a row; the names of the list's records and items
        extra['tag_meets'] = sorted(tuple(ps) for ps in profile_tags.values() if len(ps) > 1)
        extra['row_names'] = sorted(row_names)
        extra['known_names'] = sorted(names)
    if ANSWERS:     # ADDED (renewal answers)
        extra['renew_detail'] = renew_detail
    if BINS:        # ADDED (bins): every object of type bin with a value, by its group
        extra['bins'] = {}
        for o in sorted(set(vers) | set(lost) | supers):
            # ADDED (bins, the product's texts): with BIN_TEXTS, an object that names a group
            if o.startswith('bin:') and (BIN_TEXTS is None or bin_group_form(o[4:])):
                f = freg(o)
                extra['bins'][o[4:]] = ('lost' if o in lost else 'hidden' if f is None or not app(f, ALL)
                                        else 'released')
    if SEAL:        # ADDED (seal again): what a stopped store lost, and what the seal writes
        reasons = []
        told_heads = []
        if store and not heads_live:
            reasons.append('no summary entry of the store is in force')
        if heads_live:
            known_h = set(h.u for h in heads_live)
            for h in heads_live:
                known_h |= set(h.d['after'].split())
            known_h |= replaced     # ADDED (compaction)
            told_heads = sorted(u for u in dels if tagged(u, 'head') and u not in known_h)
            if told_heads:
                reasons.append('a summary entry was deleted that nothing in force replaces')
        if lost_ledgers:        # ADDED (compaction)
            reasons.append('the ledger of replaced entries was deleted')
        if damaged:
            reasons.append('entries of the store have no version that passes')
        n_ref, n_prem, n_regs = set(), set(), set()
        for h in heads:
            for it in heads_items(h):
                if it['kind'] in ('revoked', 'retired', 'removed') and not subject_item(it):
                    continue    # ADDED (seal restates): by identifier, below
                if it['kind'] in ('revoked', 'retired'):
                    n_ref.add((it['kind'], it['client'] if it['kind'] == 'revoked' else it['authority']))
                elif it['kind'] == 'removed':
                    n_prem.add((it['name'], it['id']))
                elif it['kind'] == 'version':
                    n_regs.add(it['id'])

        def restated_by_id(c):  # ADDED (seal restates)
            return c.u in c_ids or (c.kind != 'removed' and c.u[:16] in c_hashes)
        not_restated = sorted(
            [c.u for c in by.get('revoked', []) if ('revoked', c.d['client']) not in n_ref and not restated_by_id(c)]
            + [c.u for c in by.get('retired', []) if ('retired', c.d['authority']) not in n_ref and not restated_by_id(c)]
            + [c.u for c in by.get('removed', []) if (c.d['name'], c.u) not in n_prem and not restated_by_id(c)]
            + [c.u for c in by.get('version', []) if c.u not in named and c.u not in deadall and c.u not in n_regs])
        if not_restated and heads:
            reasons.append('a record no summary entry restates')
        by_deletion = {
            'revoked': sorted(s for (k, s) in refusals - stated[0] if k == 'revoked'),
            'retired': sorted(s for (k, s) in refusals - stated[0] if k == 'retired'),
            'removed': sorted('%s %s' % (n, i) for (n, i) in prem - stated[1])}
        after_damage = set()
        for (u, kind, title) in damaged:
            if kind == 'version':
                for kd, k in tags.get(u[:6], ()):
                    if kd == 'version':
                        after_damage |= set(judged(u, k)) if JUDGE is not None else set()

        def granting_nothing(o):
            if o.startswith('renew:'):
                return 'refuse:forever'
            if o.startswith('switch:'):
                return S.doc(('sws', frozenset(['deny'])))
            if o.startswith('rule:') and '/' in o:
                return S.doc(('rows', frozenset(), False))
            return S.doc(('const', frozenset()))
        seal = []
        # ADDED (trimmed lists): over a lost ledger every deletion record of a version nothing answers is taken
        # as the plugin's own, and no refusal is written for an object that refuses for those alone
        ledger_gone = LEDGER and (bool(lost_ledgers) or any(kind == S.LEDGER_KIND for (u, kind, title) in damaged))
        taken = set().union(*lost.values()) if TRIM and TRIM_SEAL == 'take' and ledger_gone and lost else set()     # ADDED (refusing seal): TRIM_SEAL
        if status == 'incomplete' and held:
            for o, ids in sorted(lost.items()):
                if taken and set(ids) <= taken:
                    continue
                V = vers.get(o, {})
                aft = set(V)
                for after, f in V.values():
                    aft |= after
                lst = set(ids) | lost_of.get(o, set())
                seal.append({'object': o, 'doc': granting_nothing(o), 'after': sorted(aft), 'lost': sorted(lst)})
        extra['losses'] = {
            'reasons': reasons, 'heads': told_heads,
            'damaged': [{'id': u, 'kind': kind, 'title': title} for (u, kind, title) in sorted(damaged)],
            'notRestated': not_restated, 'byDeletion': by_deletion,
            'lost': {o: sorted(ids) for o, ids in sorted(lost.items())},
            'refusesAfter': sorted(after_damage - set(lost)), 'seal': seal}
        if LEDGER:      # ADDED (compaction): the seal's row for a lost ledger
            gone = bool(lost_ledgers) or any(kind == S.LEDGER_KIND for (u, kind, title) in damaged)
            extra['losses']['ledger'] = {'lost': gone, 'deletions': lost_ledgers,
                                         'takenAsOwn': len(told_heads) if gone else 0}
            if TRIM:    # ADDED (trimmed lists): the deletion records of versions the seal takes as the plugin's own
                extra['losses']['ledger']['versionsTakenAsOwn'] = len(taken)
                extra['losses']['ledger']['objectsRefusing'] = len(lost) if gone else 0
    if STARTS:      # ADDED (started again): the keys by the model's labels, and the room
        def label(k):
            return S.KEYLABEL.get(k, k.hex()[:8])
        extra['keys'] = dict(found=sorted(label(k) for k in found), standing=sorted(label(k) for k in held),
                             aside=sorted(label(k) for k in aside), kept_read=kept_read, room=room)
        if only is not None:    # ADDED (kept store)
            extra['keys']['keptAlone'] = kept_alone and status == 'incomplete'
        if SEAL and 'losses' in extra:
            # a stop a start wrote: a keep record no summary entry restates that names a key not found,
            # which the seal's dialog shows as the store set aside by a start, and the keep record the
            # seal writes for it, keeping this store, naming that key and, in `after`, the stop
            ik = set(it.get('id') for h in heads for it in heads_items(h) if it.get('kind') == 'kept')
            by_start = sorted((c for c in by.get('kept', []) if c.u not in ik and c.d.get('key') not in byname),
                              key=lambda c: c.u)
            L = extra['losses']
            L['setAsideBy'] = [{'id': c.u, 'key': c.d.get('key')} for c in by_start]
            if by_start:
                L['notRestated'] = sorted(set(L['notRestated']) | set(c.u for c in by_start))
                if 'a record no summary entry restates' not in L['reasons']:
                    L['reasons'].append('a record no summary entry restates')
                if status == 'incomplete' and held:
                    L['seal'] = L['seal'] + [{'kind': 'kept', 'key': c.d.get('key'), 'after': [c.u]} for c in by_start]
    if CHAIN:       # ADDED (carry): the statements by carrier
        extra['chain'] = dict(statements=len(stm['stmts']), records=len(stm['records']), items=len(stm['items']),
                              carried=len(stm['carried']), inforce=len(stm['carried_inforce']), told=len(stm['told']))
    if LEDGER:      # ADDED (compaction): the ledgers and what they name
        extra['ledger'] = dict(present=len(leds), inforce=len(led_inforce), names=len(replaced),
                               after=max([len(h.d['after'].split()) for h in heads_live] + [0]),
                               lost=lost_ledgers)
        if TRIM:    # ADDED (trimmed lists): the most identifiers a version in force names in `after`
            extra['ledger']['versionAfter'] = max([len(after) for V in vers.values() for (after, f) in V.values()]
                                                  + [0])
        if PRUNE:   # ADDED (pruned deletions): the deletion records, and those a ledger in force answers
            extra['ledger']['deletions'] = len(dels)
            extra['ledger']['answered'] = len([u for u in dels if u in replaced
                                               and (tagged(u, 'head') or tagged(u, 'version'))])
    return dict(**extra,status=status, served=served, auths=auths, adm=adm if serve else {}, valid=valid,
                names=sorted(on), words={n: (w if serve else frozenset()) for n, w in raw.items()},
                words_raw=raw, renew=renew, refusals=refusals, counts=counts,
                # ADDED (two readings)
                byhist={c.u: c.hidx for c in els if c.by_history and c.copy is None},
                held=list(held), fromcopy=fromcopy,
                limited=sorted(limited), live_copies=live_copies)    # ADDED (copies extended)
