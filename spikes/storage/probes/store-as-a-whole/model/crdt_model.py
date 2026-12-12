"""Executable model of option `crdt` (see ..\\option-crdt.md).

Run:  uv run --no-project python -I -X utf8 crdt_model.py [quick|full]

What is modeled, and on what basis each transport behavior rests, is in
option-crdt.md sections 1 and 9. Nothing here touches a real database: a "file"
is a dict of entries, a dict of deletion records and a small user tree.

COPY for the family `store-as-a-whole`. Every line this copy adds or changes carries the mark
"ADDED (store-as-a-whole)" on it or on the line above it, and RUN.md of the family lists each
addition. With every new switch at its default the copy is the design's model, and run.ps1 holds
its output to the design's record. The recommended store is the preset STORE below Flags.
"""
import copy
import datetime     # ADDED (renewal answers)
import itertools
import os           # ADDED (seal's ledger)
import random
import sys
import time

# ----------------------------------------------------------------- the lattice
# What one node answers one profile: a function of what arrives from above.
#   ('const', S): the node names the profile and grants S, whatever is above.
#   ('cap',   S): the node gives what arrives from above, cut to S (a limit).
# identity (a silent node) is ('cap', ALL). The meet is pointwise intersection.
ALL = frozenset('rw')


def const(s=''):
    return ('const', frozenset(s))


def cap(s):
    return ('cap', frozenset(s))


IDENT = cap(ALL)
REFUSE = const('')


# ADDED (copies extended): rules per profile. A document may name each profile with its own words
# and leave a profile unnamed, which then inherits. Such a document is ('pp', C, P): C the letters
# it grants whatever is above, P the letters it passes on from above, each letter a profile, a dot
# and a word ('pf.r'); every other letter it refuses. A document of the two forms above reads, where
# it meets a document of this form, as naming every profile of PROFS alike. PP is set by the
# configurations that write such documents; with it off none exists and nothing here differs.
PP = False
PROFS = ('pf', 'pg')


def lift(x):
    """A set of words as the same words for every profile; letters of a profile stay."""
    return frozenset(p + '.' + v for v in x if len(v) == 1 for p in PROFS) | frozenset(v for v in x if len(v) > 1)


def gen(f):
    if f[0] == 'pp':
        return f
    s = lift(f[1])
    return ('pp', s, frozenset()) if f[0] == 'const' else ('pp', frozenset(), s)


# ADDED (rules per profile): a rule stored as a record for each node and profile, and the node's
# switch "Refuse any profile not named here" as a record of its own (STORE.md 617). With ROWS set,
# a rule act writes a version of the object 'rule:<node>/<profile>' for each row it changes, and
# 'sw:<node>' for the switch; a node's rule is put together from those objects (`rows_node`). The
# value of a row's versions is ('rows', G, off): G the letters the granting versions all hold
# (None where no version grants), `off` whether a version takes the rule off. A version holds
# ('rows', letters, False), an empty rule ('rows', frozenset(), False), or the rule taken off
# ROW_OFF. ROW_VOID, a version that holds nothing of its own, is written only by the removal of a
# single version in the form 'void' (the part `same` of rows.py). The switch's value is ('sws',
# the values its standing versions hold). ROWS names how a removed row is written: 'empty', as
# decided, an empty rule where the gate reads the switch as refusing, and nothing written where the
# row is an empty rule already; 'again' the same, but removing an empty rule under a refusing switch
# takes the rule off; 'off', the control, the rule taken off always. None: a version of a node's
# whole rule, as every configuration before.
ROWS = None
ROW_ACTS = False     # the alphabet holds the acts on a single row and on the switch (store_runs.py)
ROW_OFF = ('rows', None, True)
ROW_VOID = ('rows', None, False)


def row(letters):
    return ('rows', frozenset(letters), False)


# ADDED (S34 forms): what a version that lets through records of what stood above it, the design
# `S34-DESIGN.md` section 8. DEP None: nothing, the store as decided. 'seen' (form B, by what
# arrived): a version that takes a rule off is ('rows', None, True, D) and a version of the switch
# that inherits ('sws', {'inherit'}, D), D a frozenset holding a record for each version met: for a
# row ('s', letters) or ('deny',) for a rule taken off while the node's own switch refused; for a
# switch ('s', the letters of each profile as 'pf.r'), a profile left out having seen nothing.
# 'above' (form A, by identity): for a row ('a', identifiers) or ('deny',); for a switch ('a',
# pairs of a profile and its identifiers). MOVES: a node carries its parent, and the act `nmove`
# moves N between G and the root, the later move winning a merge.
DEP = None
MOVES = False


def is_off(x):
    """ADDED (S34 forms): a version, or versions met, that take the rule off and grant nothing."""
    return x is not None and x[0] == 'rows' and x[1] is None and x[2]


def deps_of(x):
    """ADDED (S34 forms): the records a value holds."""
    if x is None:
        return frozenset()
    if x[0] == 'rows' and len(x) > 3:
        return x[3]
    if x[0] == 'sws' and len(x) > 2:
        return x[2]
    return frozenset()


def meet(f, g):
    if f[0] == 'rows' and g[0] == 'rows':   # ADDED (rules per profile): the versions of a row
        G = f[1] if g[1] is None else g[1] if f[1] is None else f[1] & g[1]
        D = deps_of(f) | deps_of(g)         # ADDED (S34 forms): the records of every version
        return ('rows', G, f[2] or g[2], D) if D else ('rows', G, f[2] or g[2])
    if f[0] == 'sws' and g[0] == 'sws':     # ADDED (rules per profile): the versions of a switch
        D = deps_of(f) | deps_of(g)         # ADDED (S34 forms)
        return ('sws', f[1] | g[1], D) if D else ('sws', f[1] | g[1])
    if f[0] == 'ans' and g[0] == 'ans':     # ADDED (renewal answers): the stricter, by text alone
        return max(f, g, key=lambda x: (answer_key(x[1]), x[1]))
    if f[0] == 'pp' or g[0] == 'pp':    # ADDED (copies extended): letter by letter
        f, g = gen(f), gen(g)
        c = f[1] & g[1]
        return ('pp', c, ((f[1] | f[2]) & (g[1] | g[2])) - c)
    kind = 'const' if f[0] == 'const' and g[0] == 'const' else 'cap'
    return (kind, f[1] & g[1])


def limit(f):
    if f[0] == 'pp':                    # ADDED (copies extended)
        return ('pp', frozenset(), f[1] | f[2])
    return ('cap', f[1])


def app(f, x):
    if f[0] == 'pp' or any(len(v) > 1 for v in x):     # ADDED (copies extended)
        f = gen(f)
        return f[1] | (f[2] & lift(x))
    return f[1] if f[0] == 'const' else f[1] & x


DOCS = {'rw': const('rw'), 'r': const('r'), 'none': const(''), 'inherit': IDENT}


# ADDED (copies extended): a rule act's document: a name of DOCS, or 'pf=rw,pg=' naming each profile
# with its words, a profile left out inheriting
def doc_of(spec):
    if spec in DOCS:
        return DOCS[spec]
    named = {}
    for part in spec.split(','):
        p, w = part.split('=')
        if p not in PROFS or not set(w) <= ALL:
            raise ValueError(spec)
        named[p] = w
    return ('pp', frozenset(p + '.' + v for p, w in named.items() for v in w),
            frozenset(p + '.' + v for p in PROFS if p not in named for v in ALL))


# ADDED (copies extended): words as text. The same words for every profile print as they did
# before there were profiles; else each profile with its words, '-' for none.
def words_text(w):
    if not any(len(v) > 1 for v in w):
        return ''.join(sorted(w))
    per = {p: ''.join(sorted(v[-1] for v in w if v.startswith(p + '.'))) for p in PROFS}
    if len(set(per.values())) == 1:
        return per[PROFS[0]]
    return ' '.join('%s:%s' % (p, per[p] or '-') for p in PROFS)


# ADDED (rules per profile): a rule act's table: for each profile, the letters of its row, or None
# where the act names no row for it (a row taken off, or never made)
def table_of(spec):
    if spec in DOCS:
        f = DOCS[spec]
        return {p: (f[1] if f[0] == 'const' else None) for p in PROFS}
    named = {}
    for part in spec.split(','):
        p, w = part.split('=')
        if p not in PROFS or not set(w) <= ALL:
            raise ValueError(spec)
        named[p] = frozenset(w)
    return {p: named.get(p) for p in PROFS}


# ADDED (rules per profile): what a switch's value means
def switch_refuses(s):
    """No version of the switch standing inherits; a refusal (a version lost), or any standing
    version that refuses, refuses: versions made apart refuse while they differ."""
    return s is not None and (s[0] == 'const' or 'deny' in s[1])


def dep_cut(L, r, sw, p, walk):
    """ADDED (S34 forms): the letters of profile p a node lets through, `L`, cut by what its
    versions that let through record. 'seen': to the letters of each version of the row that takes
    the rule off (none for `deny`) and of each version of the switch that holds a record. 'above':
    nothing unless each names exactly what stands now: for a row's version the versions the walk
    reads above the node and the node's own switch, for a switch's version those above. `walk(p)`
    answers (the identifiers above, the identifiers of the node's own switch)."""
    if DEP is None:
        return L
    for rec in deps_of(r):
        if rec[0] == 'deny':
            return set()
        if DEP == 'seen':
            L = L & set(p + '.' + w for w in rec[1])
        else:
            above, own = walk(p)
            if rec[1] != above | own:
                return set()
    for rec in deps_of(sw):
        if DEP == 'seen':
            L = L & rec[1]
        elif dict(rec[1]).get(p, frozenset()) != walk(p)[0]:
            return set()
    return L


def rows_node(freg, n, depth, walk=None):
    """ADDED (rules per profile): a node's rule put together from its rows and its switch, as a
    document of the form with profiles. A row that grants gives its letters whatever arrives from
    above; a row whose versions grant and take the rule off gives what arrives cut to the granted
    letters where the switch inherits, and nothing where it refuses; a profile with no row standing,
    or with every version taking the rule off, is a profile the node does not name: what arrives
    where the switch inherits, nothing where it refuses; a row that refuses (a version lost) gives
    nothing. ADDED (S34 forms): what passes is cut by `dep_cut`."""
    sw = freg('sw:' + n, depth)
    deny = switch_refuses(sw)
    C, P = set(), set()
    for p in PROFS:
        r = freg('rule:%s/%s' % (n, p), depth)
        L = set(p + '.' + w for w in ALL)
        if r is not None and r[0] == 'const':
            continue
        if r is None or r[1] is None:
            if not deny:
                P |= dep_cut(L, r, sw, p, walk)     # ADDED (S34 forms): dep_cut
        elif r[2]:
            if not deny:
                P |= dep_cut(set(p + '.' + w for w in r[1]), r, sw, p, walk)     # ADDED (S34 forms)
        else:
            C |= set(p + '.' + w for w in r[1])
    return ('pp', frozenset(C), frozenset(P))


def refusal_of(obj):
    """ADDED (rules per profile): what Seal again writes for an object whose version was lost."""
    if ROWS and obj.startswith('sw:'):
        return ('sws', frozenset(['deny']))
    if ROWS and obj.startswith('rule:') and '/' in obj:
        return row('')
    if ANSWERS and obj.startswith('renew:'):    # ADDED (renewal answers): refuse:forever
        return ('ans', FOREVER)
    return REFUSE


def obj_match(obj, sel):
    """ADDED (rules per profile): a selection by a node's rule names every row of that node."""
    return obj == sel or (ROWS is not None and sel.startswith('rule:') and obj.startswith(sel + '/'))


def row_text(f):
    """ADDED (rules per profile): a row's or a switch's value as text, for the parts that print it."""
    if f is None:
        return 'none'
    if f[0] == 'const':
        return 'refuses'
    if f[0] == 'sws':
        return '/'.join(sorted(f[1])) + rec_text(f)     # ADDED (S34 forms): rec_text
    if f[1] is None:
        return ('off' if f[2] else 'void') + rec_text(f)    # ADDED (S34 forms): rec_text
    return (''.join(sorted(f[1])) or 'empty') + ('|off' if f[2] else '') + rec_text(f)


def rec_text(f):
    """ADDED (S34 forms): the records a value holds, as text; nothing where it holds none."""
    out = []
    for rec in sorted(deps_of(f), key=repr):
        if rec[0] == 'deny':
            out.append('deny')
        elif f[0] == 'rows':
            out.append(''.join(sorted(rec[1])) if rec[0] == 's' else '@%d' % len(rec[1]))
        elif rec[0] == 's':
            out.append(' '.join(sorted(rec[1])))
        else:
            out.append(' '.join('%s@%d' % (p, len(i)) for p, i in sorted(rec[1])))
    return '[%s]' % '|'.join(out) if out else ''


# ADDED (owed forms): the forms STORE.md 644 item 24 left owed. Each switch at its default is the
# configuration of rules per profile as it was run. `configure` sets more profiles, the letters of a
# rule, and a group 'G' between the root and N (PARENT: a node's parent; empty, every node under the
# root). KNOWN: a deletion record of a removal of a name, or of a row's version, is told only for a
# name the file knows, as read.py tells it (the names of the list's records and items, and for a
# row the profile of every row object a version present names); without it the model reads every
# deletion record by the element it names. ADD_FORM, under KNOWN: how an addition of a name names
# the removals of that name: 'text' those the reading before the write holds, 'name' those as well
# that a deletion record tells once the name being added is counted as known. TAG_OF, the form
# `split`: a name's keyed tag, so that a deletion record of a row's version is told for the names
# the file knows whose tag is that name's tag; TAG_READ 'first' or 'last' tells it for a single
# such name, the first or the last in ordinal order (read.py's reading as the form was run kept a
# single name, in an order its hash seed decided), and 'each' for every such name.
PARENT = {}
ROOT_ROWS = None    # the profiles the root's rule names at the start; None, every profile
KNOWN = False
ADD_FORM = 'text'
TAG_OF = None
TAG_READ = 'last'
SWITCH_LETTERS = frozenset('ap')     # attachments, protected values: "and those too"
REMOVE_VERBS = frozenset('sd')       # strip, delete: neither switch is asked about for a removal

# ADDED (lost settled): how a deletion record of a version whose content is nowhere is answered,
# and how an act names the lost versions the gate's reading shows for the row it sets. None: as
# every configuration before, a row act naming no lost version and the reading of the branch.
#   'union'   the measured reading (read.py's `deadall`): a deletion record is answered for every
#             object it tells of once a version in force of any object names it in `after`; an act
#             names the lost versions its row shows in `after`, as the product's acts do
#   'object'  the product's reading as built: answered for an object only where a version in force
#             of that object names it in `after`; a version present beside its deletion record is
#             told of by its own object alone; the acts as for 'union'
#   'lost'    the refinement: a version names in `after` the versions of its own object it replaces
#             and what they named in `after`, and in `lost` the lost versions its row shows and what
#             the versions it replaces named in `lost`; a deletion record is answered for every
#             object it tells of where a version in force of an object it tells of names it in
#             `after`, and for an object alone where a version in force of that object names it in
#             `lost`; a version present beside its deletion record is told of by its own object,
#             answered where a version in force of that object names it in `after` or in `lost`
# With JUDGE set and TAG_OF set, a deletion record under a tag of 0 at a node's rows tells of the
# row of every name the file knows whose tag is 0, and of the object `rule:` and the node with no
# slash where the file holds a version of it (STORE.md 609); with TAG_OF None every deletion record
# is told of by the object of the element it names, which is the exact reading.
JUDGE = None

# ADDED (renewal answers): the standing answers to a renewal as the store keeps them, a version of
# the object `renew:` and the client key whose `doc` is the product's text: `refuse:forever`,
# `refuse:until:` and a moment as RFC 3339 in UTC to the second, or `ask`, the lift. A text is in
# form only where composing what was read gives the same bytes; a text out of form refuses forever
# and stops nothing. The answer is the strictest standing version: forever, then the later moment,
# then the earlier, then ask; a lost version refuses forever. Whether an answer refuses is a reading
# against the gate's clock (`World.clock`, a position of CLOCK for each copy), made where a renewal is
# answered (`renewcert`) and where a dialog shows (`see`), and nowhere else. ANSWERS False: every
# renewal answer as before, `forever` and `allowed` as stand-in documents. With it on:
#   - a refusal is given only where the gate's reading asks at its clock, for a client admitted there,
#     and a lift only where the reading refuses at its clock (Allow renewal is offered only there);
#   - an answer names in `after` the standing versions its writer was shown (`see`, or the reading of
#     the write where no `see` came first) that still stand, with what those name in `after`; a lift
#     names in `lost` the lost versions it was shown that are still lost, with what the versions it
#     replaces name in `lost`, and comes to nothing where it names nothing;
#   - a deletion record of an answer is told only for a client key the file knows: the client of a
#     record of kind `client` present, a revocation in a record or a summary item, and the object of a
#     version present or restated, as read.py tells it;
#   - IDEAL_LOST: in the oracle, a version that a version of the same answer names in `lost` counts as
#     seen and replaced, a lift that settled a lost version having been shown it lost. Off, the oracle
#     replaces by `after` alone, as for every other object.
ANSWERS = False
FOREVER, ASK, UNTIL = 'refuse:forever', 'ask', 'refuse:until:'
MOMENTS = ('2026-12-14T23:00:00Z', '2027-03-31T22:00:00Z')     # midnights where the operator is, in UTC
CLOCK = ('2026-11-22T12:00:00Z', '2027-01-15T12:00:00Z', '2027-06-01T12:00:00Z')    # before, between, after
ANSWER_TEXTS = {'forever': FOREVER, 'until1': UNTIL + MOMENTS[0], 'until2': UNTIL + MOMENTS[1],
                'ask': ASK, 'allowed': ASK}
OUT_OF_FORM = UNTIL + '2026-12-15'      # what `unreadable` writes: a day with no time
IDEAL_LOST = True
MOMENT_FORMAT = '%Y-%m-%dT%H:%M:%SZ'

# ADDED (seal again): Seal again as PLAN 3.1 of the pull request that builds it designs it, played
# before anything of it is built in the product. SEAL False: every act as before. With it on:
#   - Create is refused on a stopped store while a store key stands (STORE.md 624), as the product
#     refuses it; where no key stands it starts a store as before;
#   - the seal's write names in the new summary entry's `after` every damaged summary entry it
#     deletes, so that the deletion record it leaves for one tells of a summary entry named;
#   - under `pending` the seal, and an act written with it, waits in the open database for the next
#     save, as every act of the settings dialog's OK does (PLAN 3.1, what the write is believed on);
#   - the act `sealsee` (gate) fixes what the seal's dialog shows, the reading of a stopped store, and
#     `reseal+` (gate, act) writes the seal and the act after it in a single write, the act composed
#     over the sealed store, with one summary entry (PLAN 1, §625 point 6);
#   - SEAL_COMPOSE 'write' composes the seal over the reading at the write, as designed (§625 point
#     5); 'shown', the control, over what the last `sealsee` showed.
SEAL = False
SEAL_COMPOSE = 'write'
SEAL_NAME_DAMAGED = True    # off: a damaged summary entry the seal deletes left unnamed, the control

# ADDED (seal restates): what a summary entry restates of a revocation, a retirement and a removal of
# a name that a deletion record under the store key tells of, the seal's first among them. With SEAL
# on, by SEAL_RESTATES:
#   'named'   the product's form as first built: a deletion record of such a decision is told only for a subject the
#             file names, as read.py tells it (a client of a record of kind `client` or of a revocation
#             in a record or an item; an authority of a record of kind `authority` or of a retirement
#             in a record or an item; a name of a record of kind `profile` or `removed` or of a removal
#             in an item), and a summary entry restates what is told; an addition of a name names a
#             removal of it that only a deletion record tells of
#   'all'     the control, the model's form before: every such deletion record told by the element it
#             names, whatever the file names, and restated by its subject
#   'ids'     the form first proposed: as 'named', and a decision a deletion record tells of whose subject
#             nothing names is restated by the deletion record's identifier alone, an item holding the
#             identifier and the kind, carried by every summary entry after it while nothing names the
#             subject; such an item restates the record with its identifier and tells the decision of
#             a subject named again, matched by computing the subject's hash
#   'hashes'  the form adopted, the default: as 'ids', but a revocation or a retirement restated by the
#             identifier's keyed tag and subject hash alone, so that the item restates every record of
#             its kind about the subject; a removal of a name, whose identifier an addition has to name,
#             by its identifier
# With SEAL off every deletion record is read as before, whatever the switch holds. 'named' and 'ids'
# stay as measured in measured-seal-restates.
SEAL_RESTATES = 'hashes'


def restates_by_subject():
    """ADDED (seal restates): whether a deletion record of a decision is told whatever the file names."""
    return not SEAL or SEAL_RESTATES == 'all'


def seal_names(sk, t):
    """ADDED (seal restates): whether the file names the subject of a revocation or a retirement."""
    return t[1] in (sk[0] if t[0] == 'revoked' else sk[1])


def grants_nothing(obj, f):
    """ADDED (seal again): whether an object's value grants nothing: an empty rule for a row, the
    switch refusing, refuse:forever for an answer, a rule that grants nothing whatever arrives."""
    if f is None:
        return False
    if obj.startswith('renew:') and ANSWERS:
        return answer_token(f)[0] == 'forever'
    if f[0] == 'rows':
        return f[1] is not None and not f[1]
    if f[0] == 'sws':
        return 'deny' in f[1]
    if f[0] == 'ans':
        return answer_token(f)[0] == 'forever'
    return all(not app(f, x) for x in (frozenset(), frozenset('r'), frozenset('w'), ALL))


# ADDED (started again): the keys of STORE.md 649 and the command of 632 that starts the store again.
# STARTS False: every store key a file holds is read at once, as every configuration before. With it on:
#   - a key is found in an authority's entry, or a retirement that carries it, that passes under that
#     very key, whatever lineage the key is of (a foreign file's key among them); the oracle finds every
#     key of the lineage, as before;
#   - a keep record is an element of kind `kept` under a key, its object the key it names, its `after`
#     the keep records its writer had read; it counts as a record, as an item of a summary entry present
#     (`kept` in the head's data, each with its `after`) and as a deletion record that tells of it, the
#     last naming nothing in `after`, under a key found and naming a key found;
#   - which keys stand is worked out as the product works it out (`marked`): a keep record another names
#     in `after` counts for nothing, under whichever key either is; a key no counting record names, or
#     only records under keys set aside, stands; a key a counting record under a standing key names is
#     set aside; keys left that lead back to themselves stand, a circle, and the two rules run again;
#   - a single standing key is the store key, and only what passes under it counts; several standing keys
#     are a split store, which serves nothing (status `split`); the oracle reads under every standing key;
#   - a version record is an element of kind `fmt` whose data is the format number, restated by a summary
#     entry's `fmt`; a store whose number is above 1 is outdated (status `outdated`), not in the oracle;
#   - `restart` starts the store again: a new key, an authority under it, a keep record under it for every
#     other key found naming in `after` every keep record read under any key found, a version record of
#     format 1 and a summary entry of height 1 with an empty `after`; it deletes nothing. `newer` is a
#     plugin of a later format, holding the store key, raising the format to 2. A pairing and a renewal
#     are written under the key that stands, and a write of the plugin's own looks at nothing under any
#     other key.
STARTS = False
# ADDED (bins, format 2): FORMAT, the plugin's format: the version record `restart` writes holds it, `newer`
# raises the format to FORMAT + 1, and a store whose number is above it, or above 0 and below it, is outdated,
# the operator's ruling of 2026-12-12 that a plugin of format 2 starts a store of format 1 again rather than
# raising it (STORE.md 651). 1, the plugin of 0.3.0: every output as before.
FORMAT = 1


def outdated_format(n):
    """ADDED (bins, format 2): whether a store whose highest format is n is outdated under FORMAT."""
    return n > FORMAT or 0 < n < FORMAT


# ADDED (started again): a start stops the store it sets aside. With START_STOPS on, `restart`
# also writes, under each key it sets aside, a keep record naming the new key that no summary entry under
# that key restates, so that the earlier store, should its key stand alone again, is stopped (STORE.md 624,
# a record no summary entry restates); the keep records under the new key name it in `after`, so that it
# counts for nothing while the new key is found. Seal again over such a store keeps the earlier store: a
# keep record under its key naming the key the stop named, naming the stop in `after`. Off, the control:
# the start as first measured.
START_STOPS = True
# ADDED (kept store): the choice of STORE.md 649 that keeps one store among several, PLAN 4.1 of the store chooser,
# played before anything of it is built in the product. KEEPS False: no act keeps a store, and every output prints
# as before. With it on, under STARTS:
#   - `('keepstore', copy, key)`, the choice, keeps the store under `key` (a key label, or an index into the keys it
#     may keep, sorted, taken modulo their count): under that key, a keep record naming each other key found,
#     standing or set aside (O1), each naming in `after` every keep record the reading read under any key found
#     (`keptread`); then the summary entry under that key, restating every keep record under it; nothing deleted
#     under any other key. Offered where more than one key is found: on a split store for a key that stands, and
#     with KEEP_LATER (the maintainer's answer 1, Choose store on the Store page) for any key found but a single
#     standing key kept again. Refused where the store under that key alone (`fold(only=key)`) is not whole and of
#     the plugin's format, unless what stops it is a keep record no summary entry restates and nothing else (a
#     start's stop, which the keep restates); refused for damage, a lost summary entry, a later format or no store;
#   - written into the open database and kept by the next save, as a rule set on a node's dialog is (O5);
#   - under LEDGER with AUTO, the store under the key compacted first in the same write where it is past the line;
#   - `('keepstore+', copy, key, act)`, the keep and an act in a single write at OK (K11), as `reseal+` writes;
#   - KEEP_FORM, the form of what a keep names: 'found', the design; 'standing', the control of O1, naming the
#     standing keys alone; 'empty', the control naming nothing in `after`. A fourth member of the act names the
#     form for that act alone;
#   - the property `keep-settles` (`run`): after a keep in the design's form, exactly the key kept stands there.
KEEPS = False
KEEP_LATER = True
KEEP_FORM = 'found'
# ADDED (kept store, stop): the maintainer's answer 5 of 2026-12-01, a keep stops each store it sets aside, as a start
# does (measured-started-again 9 and 10.1, STORE.md 632). KEEP_STOPS False: the keep as first measured, the control,
# and every output prints as before. With it on, `keepstore` also writes, first and under each key it names, a stop:
# a keep record naming the key kept, with an empty `after`, which no summary entry under that key restates; the keep
# records under the key kept name every stop of the write in `after` beside what the form names, so that a stop
# counts for nothing while the key kept is found, and stops the store it sits under once that key is lost. A key
# kept later (answer 1) lifts the stop under it as Seal again lifts a start's: its keep records name the stop in
# `after` (it is among the keep records read) and its summary entry restates it. `keep_stops` holds every stop a
# keep wrote, so that a history can be classed by what it deleted.
KEEP_STOPS = False
# ADDED (retirement under its own key): STORE.md 614, a retirement under another store key retires nothing. Under
# STARTS, with several keys held (a split store, or the oracle reading several keys), a retirement counts for an
# authority, and for the admissions it issued, under its own key alone (`fold`'s `retired`, `retired_by_key`). With a
# single key held every retirement is under that key and nothing changes. RETIRE_POOLED True: the control, the
# reading as first measured, which counted a retirement under any key held, so that a file from outside retired the
# database's authority by naming it (K6a's split readings answered under the foreign authority alone).
RETIRE_POOLED = False

# ADDED (compaction): the ledger of replaced entries, PLAN 2.1 of the compaction, played before anything of
# it is built in the product. LEDGER False: every act and every reading as before. With it on:
#   - a ledger is an element of kind `led` under a key, its object `store`, its `after` the identifiers it
#     names; it is in force where it is a record, no deletion record names it and no other ledger present
#     names it; the names of every ledger in force are `replaced`, a union;
#   - a summary entry present that a ledger in force names is out of force, as one beside its deletion
#     record is; its items are still united for what takes access away, as every summary entry present's are;
#   - a deletion record of a summary entry passes where a ledger in force names it, as where a summary entry
#     in force names it in `after`; a deletion record of a ledger that no ledger in force names stops the
#     store ("the ledger of replaced entries was deleted");
#   - a write names in a summary entry's `after` only what no ledger in force names, writes no deletion record
#     for an identifier a ledger names, and deletes an entry present whose identifier a ledger names;
#   - the act `compact` (gate) writes a ledger naming every summary entry present, everything those name,
#     every summary entry a deletion record tells of, every name of the ledgers in force and every ledger
#     present, so that the write deletes every summary entry and every ledger present and its own summary
#     entry names nothing; refused on a store that is not whole and on one where it has nothing to do;
#   - Seal again writes a ledger too, naming everything its summary entry named until now, the deletion
#     records of ledgers that nothing answers among it, so that its summary entry's `after` is empty;
#   - ADDED (empty ledger): a write whose ledger would name nothing writes no ledger, the seal's and the
#     compaction's alike, as the product's seal writes none (`write_ledger`).
# FENCE, the control: the design paper's cut. A deleted summary entry more than 64 heights below the highest
# summary entry in force is taken for an ancestor, each summary entry's `after` names its 64 nearest
# ancestors, and `compact` is a write with nothing new. Kept only to replay the measured warning against it.
# The act `compactsee` (gate) fixes what the press showed; `compact+` (gate, act, ...) writes the compaction and
# the acts after it in a single write, each composed over the store the one before leaves, with one summary
# entry, as the settings dialog's OK writes what its buffer holds. COMPACT_COMPOSE 'write' composes the
# compaction over the reading at the write (StoreAct.Again); 'shown', the control, over what the press showed.
LEDGER = False
FENCE = False
FENCE_CUT = 64
COMPACT_COMPOSE = 'write'
# ADDED (seal's ledger): Seal again writing its ledger in a configuration measured before the ledger.
# LEDGER_ALPHABET False keeps every alphabet as it stood before the ledger (no Compact store, no ledger
# among what a person deletes and edits, no deletion records cleared beyond what the configuration
# clears), so that a part plays the histories it played before, with LEDGER on in every act and every
# reading. `seal_ledger` sets both from the environment: SEAL_LEDGER set, LEDGER on and LEDGER_ALPHABET
# off; unset, nothing changes.
LEDGER_ALPHABET = True
# ADDED (drop): a single certificate taken away, STORE.md 648, and the drop of the compaction's third pull
# request, PLAN 2.3. CHAIN: a renewal's admission names in `frm` the certificate it was renewed from; the
# element `wd` (kind `withdrawn`) takes the certificate it is about away and holds `ren`, the renewals its
# writer named, `frm`, the origin it was written with, and `na`, the certificate's notAfter, where an
# admission of it read; a summary entry restates each by an item of its own, `wd` in its data, as
# (identifier, certificate, renewed, from, notAfter); rules 1 to 5 of 648 in `fold`; the acts `giveup`
# (the certificate on the connection given up by its client) and `takeaway` (the operator's single removal
# on the clients page). Every certificate has a notAfter (World.notafter), set from the clock of the gate
# that issued it (NOT_AFTER), and a gate refuses a certificate past it at the gate's clock, at a renewal, a
# give-up and every connection, and nowhere else: the fold reads no clock. DROP: the compaction drops, at
# the clock of the gate that presses it, every statement in force whose notAfter is before that moment and
# every admission present whose certificate's is, and roots every admission that counts whose chain
# reaches a dropped certificate; the ledger names what it drops and the admissions it roots, and a record,
# an item or a deletion record whose identifier a ledger in force names is out of force. ROOTS: the
# amended rule 4, where an admission in force of a certificate taken away holds no `from`, the `from` the
# statements about it hold is not asked; off, the control. The oracle keeps every statement and lets a
# root replace the admission it was written from (`root`). Every switch off, every output as before.
CHAIN = False
DROP = False
ROOTS = True
# A certificate issued at clock position 0 ends between positions 1 and 2, one issued later after the last;
# the first certificate of the start, c0, ends between positions 0 and 1 (FIRST_NOT_AFTER).
NOT_AFTER = ('2027-03-31T22:00:00Z', '2126-11-22T12:00:00Z', '2126-11-22T12:00:00Z')    # issued at each position
FIRST_NOT_AFTER = '2026-12-14T23:00:00Z'
# ADDED (auto compaction): the compaction at the plugin's own write, the fourth pull request of the chain.
# AUTO: every write of the plugin's own of AUTO_ACTS first compacts where the store is whole, its next summary
# entry would name AUTO_LINE or more summary entries (the room for the summary entry's names, as the product's
# StoreRoom.Named counts it, half or more taken: in the model, a count of names), and the compaction has
# something to do; the compaction and the act in a single write, the compaction composed first over the
# reading of the write and the act over the store it leaves, as Compact store held before other acts is
# written at OK (`compact+`). A write that does not apply compacts nothing; a write over a store that is not
# whole compacts nothing, as the press does; a write the compaction beside it would leave with no entry
# holding the store key is written alone. Start store again is not among the acts: StoreWrite.Plan leaves a
# compaction out of a write that starts the store again, which sets aside the store it would compact; nor are
# Seal again, which writes a ledger of its own over a store that is not whole, the press itself, a save, and a
# plugin of a later format. Off, every output as before.
AUTO = False
AUTO_LINE = 3
# ADDED (items trigger): AUTO_ITEMS, with AUTO, the product's StoreRoom.ItemsDue: a write of the plugin's own
# compacts first as well where the items of its next summary entry reach AUTO_ITEMS (half the room for items,
# in the model a count of items, the model holding no ceiling) and a compaction would move statements out of
# it, statements in force that no ledger in force carries (under CARRY). None, off: every output as before.
# AUTO_ITEMS_FORM 'full', the product's rule: due where a compaction moves statements and either the items are
# at their ceiling, AUTO_ITEMS_MAX (twice the line unless set), or they are at the line and the items the
# compaction keeps (all but the statements it moves) below it, so that the compaction brings the items back
# under the line; 'kept', a control, the second clause alone; 'any', a control, due at every write at the line
# with a statement to move, however many items the compaction keeps.
AUTO_ITEMS = None
AUTO_ITEMS_FORM = 'full'
AUTO_ITEMS_MAX = None
AUTO_ACTS = frozenset(('pair', 'revoke', 'recreate', 'padd', 'prem', 'rule', 'renew', 'renewcert', 'delauth',
                       'create', 'keep', 'row', 'switch', 'drop', 'lift', 'settle', 'plain', 'giveup',
                       'takeaway', 'adopt'))
# ADDED (carry): the statements of certificates taken away moved into the ledger, the compaction's third pull
# request as redesigned (drop-plan PLAN-DROP 2 and 3, the maintainer's answers 10, 11 and 13). CARRY, with CHAIN
# and LEDGER: a ledger carries in its data `wd` statements, each (identifier, certificate, renewed, from,
# notAfter) as an item holds it; a statement a ledger present carries is a statement wherever statements are
# read, in force or not, and answers a deletion record of its identifier; a write writes no item for a
# statement a ledger in force carries; the compaction and the seal carry every statement in force into the
# ledger they write, and (answer 11) delete every record of kind `withdrawn` present with a deletion record
# and name it in that ledger, so that the ledger is the statement's only carrier from then on; a compaction
# has something to do where a statement in force is carried by no ledger in force, or a record of the kind is
# present that no ledger in force names. The clock is read nowhere in the store. No root and no amended rule
# 4: DROP stays off beside it. CARRY_RECORD 'moves' is answer 11; 'stays', the plan's recommendation, keeps
# the record where it is and leaves it unnamed (the control). Off, every output as before.
CARRY = False
CARRY_RECORD = 'moves'
# ADDED (trimmed lists): the versions' lists, the compaction's PLAN 2.4, measured before anything of it is built in
# the product. TRIM, with LEDGER and JUDGE 'lost': every ledger a compaction or a seal writes names, beside what it
# names already, every version a version of the reading names in `after`; a version a ledger in force names is
# replaced, out of force wherever versions are read, as a summary entry a ledger names is; a deletion record under
# the tag of `version` a ledger in force names is answered for every object it tells of, as where a version in force
# of one of them names it in `after`; every version a write composes names in `after` only what no ledger in force
# names (`World.trim_names`, the writer's reading); nothing is rewritten at a compaction, so a version is written
# short when its row is edited or a write above renews it; a compaction has something to do where a version names
# in `after` what no ledger in force names. A seal over a store whose ledger was lost (by its deletion record or
# damage) takes every deletion record under the tag of `version` that nothing answers as the plugin's own: its
# ledger names them, and it writes no refusal for an object that refuses for those alone; those names are kept in
# the ledger's data as `taken` (never written to a file), so that the oracle, which reads every ledger the copy
# received less what a seal took, does not take them as replaced. Off, every output as before.
TRIM = False
# ADDED (trimmed lists): what Seal again does over a lost ledger under TRIM: 'take', as PLAN 2.5 designs it, takes every
# deletion record of a version nothing answers as the plugin's own; 'refuse', the control, writes a refusal for every
# object that refuses for a lost version, as with the lists untrimmed.
TRIM_SEAL = 'take'
# ADDED (pruned deletions): the ledger taking over the deletion records it answers, measured before anything of it is
# built in the product. PRUNE, with LEDGER: at a compaction (Compact store, the press beside acts, the compaction at
# the plugin's own write), once its write stands, every deletion record (KeePass's DeletedObjects) of an entry a ledger
# in force names is removed, where that entry is of a kind in PRUNE_KINDS: a summary entry, and a version of a row, of
# a switch, of a rule or of an answer to a renewal (a pin among them). A deletion record of a ledger is never removed,
# whatever names it, and nothing a ledger in force does not name is removed. Seal again writes a ledger and removes
# nothing. Off, every output as before.
PRUNE = False
PRUNE_KINDS = ('head', 'ver', 'pin')
# ADDED (pruned deletions): a write writes no deletion record for an identifier a ledger in force names that the copy
# does not hold, as the product's StoreWrite does (step 5): the model wrote a deletion record for such a name, or set
# its time again, at every write for every name in `after` of a version in force. On under PRUNE whatever this holds; HELD_NO_RECORD turns it
# on with PRUNE off, a control.
HELD_NO_RECORD = False


def seal_ledger():
    """ADDED (seal's ledger): LEDGER on and the alphabets as before, where SEAL_LEDGER is set."""
    global LEDGER, LEDGER_ALPHABET
    if os.environ.get('SEAL_LEDGER'):
        LEDGER, LEDGER_ALPHABET = True, False
    return LEDGER


def head_height(u):
    """ADDED (compaction): a summary entry's height, read off its identifier, for any number of digits."""
    return int(u[1:u.index('.')])


def marked(keys, rels):
    """ADDED (started again): the keys that stand and the keys set aside, as the product's reading marks
    them (`StoreReading.Judgment.Standing`). `rels` is (source, target, identifier, after) for every keep
    record, item and deletion record read; a relation whose target is no key found marks nothing."""
    keys = sorted(keys)
    named = set()
    for r in rels:
        named |= set(r[3])
    names = set((r[0], r[1]) for r in rels if r[1] in keys and r[0] in keys and r[2] not in named)
    mark = dict((k, None) for k in keys)
    while True:
        changed = True
        while changed:
            changed = False
            for k in keys:
                if mark[k] is not None:
                    continue
                srcs = [s for (s, t) in names if t == k]
                if any(mark[s] == 'standing' for s in srcs):
                    mark[k], changed = 'aside', True
                elif all(mark[s] == 'aside' for s in srcs):
                    mark[k], changed = 'standing', True
        left = [k for k in keys if mark[k] is None]
        if not left:
            break
        circled = []
        for k in left:
            seen, todo = set(), [k]
            while todo:
                x = todo.pop()
                for (s, t) in names:
                    if s == x and mark[t] is None:
                        if t == k:
                            circled.append(k)
                            todo = []
                            break
                        if t not in seen:
                            seen.add(t)
                            todo.append(t)
        if not circled:
            break
        for k in circled:
            mark[k] = 'standing'
    return [k for k in keys if mark[k] != 'aside'], [k for k in keys if mark[k] == 'aside']


def answer_read(text):
    """ADDED (renewal answers): a text read strictly: ('forever',), ('until', moment), ('ask',), or None
    for a text out of form."""
    if text == FOREVER:
        return ('forever',)
    if text == ASK:
        return ('ask',)
    if isinstance(text, str) and text.startswith(UNTIL):
        m = text[len(UNTIL):]
        try:
            d = datetime.datetime.strptime(m, MOMENT_FORMAT)
        except ValueError:
            return None
        if d.strftime(MOMENT_FORMAT) == m:
            return ('until', m)
    return None


def answer_key(text):
    """ADDED (renewal answers): a text's place on the chain, the stricter the greater; a text out of
    form above forever, since it refuses forever whatever else stands."""
    a = answer_read(text)
    if a is None:
        return (3, '')
    return {'ask': (0, ''), 'forever': (2, '')}.get(a[0], (1, a[-1]))


def answer_token(f):
    """ADDED (renewal answers): what an answer's value gives: (token, cause). The token is `ask`,
    `until:` and the moment, or `forever`; the cause `none` (no version), `stands`, `lost` (a lost
    version, or a version beside its deletion record) or `unreadable` (a text out of form)."""
    if f is None:
        return 'ask', 'none'
    if f[0] != 'ans':
        return 'forever', 'lost'
    a = answer_read(f[1])
    if a is None:
        return 'forever', 'unreadable'
    return ('until:' + a[1] if a[0] == 'until' else a[0]), 'stands'


def answer_rank(token):
    """ADDED (renewal answers): a token's place on the chain."""
    if token.startswith('until:'):
        return (1, token[6:])
    return {'ask': (0, ''), 'forever': (2, '')}[token]


def answer_refuses(token, clock):
    """ADDED (renewal answers): whether a token refuses at a moment of the clock."""
    if token.startswith('until:'):
        return clock < token[6:]
    return token == 'forever'


def answer_label(token):
    """ADDED (renewal answers): a token as the runs print it: the moments by their place."""
    if token.startswith('until:') and token[6:] in MOMENTS:
        return 'until-%d' % (MOMENTS.index(token[6:]) + 1)
    return token


def refusing_at(token):
    """ADDED (renewal answers): the clock positions at which a token refuses, as text."""
    return ''.join(str(p) for p, c in enumerate(CLOCK) if answer_refuses(token, c)) or '-'


def place_of(obj):
    """ADDED (lost settled): the ten keyed bytes of a version's identifier, as (subject, number): a
    row's subject is its node's rule and its number its name's tag; every other object is its own
    subject with 0."""
    if obj.startswith('rule:') and '/' in obj and TAG_OF is not None:
        node, p = obj[5:].split('/', 1)
        return ('rule:' + node, TAG_OF(p))
    return (obj, '0000')


def configure(profs=None, letters=None, levels=None):
    """ADDED (owed forms): more profiles, the letters of a rule, and three levels."""
    global PROFS, ALL, IDENT, PARENT
    if profs:
        PROFS = tuple(profs)
    if letters:
        ALL = frozenset(letters)
        IDENT = cap(ALL)
        DOCS['inherit'] = IDENT
    if levels == 3:
        PARENT = {'G': 'root', 'N': 'G'}


def caps(words):
    """ADDED (owed forms): what a set of letters lets a profile do, as (profile, verb, scope): each
    verb alone, and with each switch of the same rule for a verb that reads or writes; a removal
    reaches attachments and protected values without a switch; a switch without a verb grants
    nothing. With the letters read and write and no switch, a letter is a verb and nothing more."""
    per = {}
    for x in words:
        p, _, w = x.rpartition('.')
        per.setdefault(p, set()).add(w)
    out = set()
    for p, ws in per.items():
        verbs = ws - SWITCH_LETTERS
        sw = ws & SWITCH_LETTERS
        for v in verbs:
            out.add((p, v, ''))
            for s in (SWITCH_LETTERS if v in REMOVE_VERBS else sw):
                out.add((p, v, s))
    return frozenset(out)


def caps_text(c):
    """ADDED (owed forms): capabilities as text, 'pf r+a' for read with attachments."""
    return ' '.join('%s %s%s' % (p, v, '+' + s if s else '') for p, v, s in sorted(c))


# -------------------------------------------------------------------- elements
class El:
    # ADDED (store-as-a-whole): `carry`, the store key a retirement carries (change 6)
    # ADDED (lost settled): `lost`, the lost versions at its place a version settles for its object
    # ADDED (drop): `frm`, `ren`, `na` and `root` of CHAIN and DROP
    __slots__ = ('id', 'kind', 'obj', 'after', 'data', 'height', 'key', 'carry', 'lost', 'frm', 'ren', 'na', 'root')

    def __init__(self, id, kind, obj, after=(), data=None, height=0, key='K', carry=None, lost=()):
        self.id, self.kind, self.obj = id, kind, obj
        self.after, self.data, self.height, self.key = frozenset(after), data, height, key
        self.carry = carry
        self.lost = frozenset(lost)     # ADDED (lost settled)
        self.frm, self.ren, self.na, self.root = None, frozenset(), None, None     # ADDED (drop)


# ADDED (store-as-a-whole): a client is a key; its certificates are `c0`, `c0.1`, `c0.2`.
def ckey(cert):
    return cert.split('.')[0]


# ADDED (store-as-a-whole): what a refusal refuses: a revocation by the client's key (change 5) or
# by the certificate, as the design has it.
def rtuple(data, fl):
    if data[0] == 'revoked' and fl.revkey:
        return ('revoked', ckey(data[1]))
    return (data[0], data[1])


# ADDED (retirement under its own key): whether a reading `v` (fold's, or its refusals and `retires`) retires the
# authority `subject` for an entry under `key`. With `retires` None every retirement is under the single key held
# and counts as before; else a retirement counts under its own key alone (STORE.md 614), and one that names no key
# (a witness of the design, `T|`) under every key held.
def retired_in(v, subject, key):
    retires = v.get('retires')
    if retires is None:
        return ('retired', subject) in v['refusals']
    return subject in retires.get(key, ()) or subject in retires.get(None, ())


# ADDED (store-as-a-whole): a store key of this database's own lineage, never a foreign file's.
def own(label):
    return label.startswith('K')


class Rep:
    """One copy of the file."""

    def __init__(self):
        self.entries = {}   # uuid -> [element id, modification time, content intact]
        self.dels = {}      # uuid -> deletion time (DeletedObjects)
        self.nodes = {}     # user node -> [marker (KPG.Node value or None), modification time]
        self.disk = None    # ADDED (store-as-a-whole): the file while a rule waits for a save (change 4)

    def clone(self):
        r = Rep()
        r.entries = {u: list(v) for u, v in self.entries.items()}
        r.dels = dict(self.dels)
        r.nodes = {n: list(v) for n, v in self.nodes.items()}
        r.disk = self.disk.clone() if self.disk is not None else None   # ADDED (store-as-a-whole)
        return r


class Flags:
    """The parts of the read rule, so each can be switched off (ablation)."""

    # ADDED (store-as-a-whole): the switches after `dtag`. Each default is the design as written.
    #   witness    the gate writes the witnesses of design 5.3 (T reads them)
    #   mark       the mark, the link, the pin and Adopt of design 8, and the half of Seal again's
    #              seventh change that writes a refusal for a marked node
    #   revkey     a revocation refuses the client's key, not one certificate (change 5)
    #   keyretire  a retirement with no authority after it carries the store key (change 6)
    #   pending    a rule set in a node's dialog waits in memory for the next save (change 4)
    #   repair     after a Synchronize in its own KeePass the gate adds, inside that save, what takes
    #              access away again (change 7)
    #   gates      how many of the files are gates that write: 0 is every file
    #   newacts    the alphabet holds the store's other acts: a renewal under the same key, Delete
    #              of the authority, Create, a save and KeePass ending before a save
    #   idealkeys  the oracle reads under every store key of the lineage (for the ideal only)
    def __init__(self, snapshot=True, T=True, recrule=True, headtag=True, causal_add=True, cover=True,
                 dtag=True, witness=True, mark=True, revkey=False, keyretire=False, pending=False,
                 repair=False, gates=0, newacts=False, idealkeys=False):
        self.snapshot, self.T, self.recrule = snapshot, T, recrule
        self.headtag, self.causal_add, self.cover = headtag, causal_add, cover and snapshot
        self.dtag = dtag
        # ADDED (store-as-a-whole)
        self.witness, self.mark, self.revkey, self.keyretire = witness, mark, revkey, keyretire
        self.pending, self.repair, self.gates, self.newacts = pending, repair, gates, newacts
        self.idealkeys = idealkeys

    # ADDED (store-as-a-whole)
    def but(self, **kw):
        f = Flags.__new__(Flags)
        f.__dict__.update(self.__dict__)
        f.__dict__.update(kw)
        if 'cover' in kw or 'snapshot' in kw:
            f.cover = f.cover and f.snapshot
        return f


FULL = Flags()
# ADDED (store-as-a-whole): the oracle. Under the design's alphabet it reads exactly as FULL does:
# certificates and keys have the same names there, and every element is under the one key `K`.
IDEAL = Flags(revkey=True, idealkeys=True)
# ADDED (store-as-a-whole): the recommended store, EVALUATION.md 4.1 as read on 2026-11-16. Changes
# 1 to 3 are what this model already does: it has no place, no limit of 64, and counts as damage
# only an entry under its own element's identifier.
STORE = Flags(T=False, witness=False, mark=False, revkey=True, keyretire=True, pending=True,
              repair=True, gates=0, newacts=True)
GATE_ACTS = ('pair', 'revoke', 'recreate', 'padd', 'prem', 'rule', 'renew', 'adopt', 'save', 'reseal',
             'renewcert', 'delauth', 'create',   # ADDED (store-as-a-whole): the last three
             'keep',                             # ADDED (copies extended): no alphabet holds it
             'row', 'switch', 'drop',            # ADDED (rules per profile): with ROWS only
             'lift',                             # ADDED (S34 forms): with DEP only
             'settle', 'plain',                  # ADDED (lost settled)
             'see', 'clock',                     # ADDED (renewal answers): with ANSWERS only
             'sealsee', 'reseal+',               # ADDED (seal again): with SEAL only
             'restart', 'newer',                 # ADDED (started again): with STARTS only
             'compact', 'compactsee', 'compact+',     # ADDED (compaction): with LEDGER or FENCE only
             'giveup', 'takeaway',                    # ADDED (drop): with CHAIN only
             'keepstore', 'keepstore+')               # ADDED (kept store): with KEEPS only


class World:
    def __init__(self, nrep, flags=FULL):
        self.EL = {}
        self.n = 0
        self.t = 10
        self.flags = flags
        self.copies = {}            # copy node -> node it was copied from, when that node was ruled
        self.ncopy = 0
        self.clients = ['c0']
        self.reps = [Rep() for _ in range(nrep)]
        self.K = [set() for _ in range(nrep)]       # elements this file has been given
        self.Kever = [set() for _ in range(nrep)]   # the same, not reset by an overwrite
        self.Kdisk = [None] * nrep      # ADDED (store-as-a-whole): K of the file on disk (change 4)
        self.stats = {}                 # ADDED (store-as-a-whole): counts of what the repair did
        self.ncert = 0                  # ADDED (store-as-a-whole): certificates renewed so far
        self.clock = [0] * nrep         # ADDED (renewal answers): each gate's clock, a position of CLOCK
        self.seen = {}                  # ADDED (renewal answers): (gate, client) -> what a dialog showed
        self.notafter = {'c0': FIRST_NOT_AFTER} if CHAIN else {}     # ADDED (drop): certificate -> notAfter
        base = self.reps[0]
        base.nodes = {'root': ['root', 1], 'N': [None, 1]}
        if PARENT:      # ADDED (owed forms): the group between the root and N
            base.nodes['G'] = [None, 1]
            if MOVES:   # ADDED (S34 forms): N carries its parent, G at the start
                base.nodes['N'] = [None, 1, 'G']
        els = [El('auth:a0', 'auth', 'a0'),
               self.mk('padd', 'pf', height=1),
               El('rec:c0', 'rec', 'c0', data=('a0', frozenset(['pf'])))]
        if ROWS is None:
            els.append(self.mk('ver', 'rule:root', data=DOCS['r']))
        else:       # ADDED (rules per profile): the root's rule of read, a row for each profile
            # ADDED (owed forms): ROOT_ROWS, the profiles the root names at the start
            els += [self.mk('ver', 'rule:root/' + p, data=row('r')) for p in (ROOT_ROWS or PROFS)]
        for e in els:
            self.EL[e.id] = e
            base.entries[e.id] = [e.id, 1, True]
        self.write_head(base, set())
        ids = set(base.entries)
        for i in range(nrep):
            self.reps[i] = base.clone()
            self.K[i] = set(ids)
            self.Kever[i] = set(ids)

    def clone(self):
        w = World.__new__(World)
        w.EL, w.n, w.t, w.flags = dict(self.EL), self.n, self.t, self.flags
        w.copies, w.clients, w.ncopy = dict(self.copies), list(self.clients), self.ncopy
        w.reps = [r.clone() for r in self.reps]
        w.K = [set(k) for k in self.K]
        w.Kever = [set(k) for k in self.Kever]
        # ADDED (store-as-a-whole)
        w.Kdisk = [set(k) if k is not None else None for k in self.Kdisk]
        w.stats, w.ncert = dict(self.stats), self.ncert
        w.wkey = getattr(self, 'wkey', 'K')
        w.loses = getattr(self, 'loses', frozenset())      # ADDED (lost settled)
        w.clock, w.seen = list(self.clock), dict(self.seen)     # ADDED (renewal answers)
        w.sealshown = dict(getattr(self, 'sealshown', {}))     # ADDED (seal again)
        w.notafter = dict(getattr(self, 'notafter', {}))       # ADDED (drop)
        if hasattr(self, 'adopted'):        # ADDED (kept store)
            w.adopted = set(self.adopted)
        if hasattr(self, 'last_kept'):      # ADDED (kept store)
            w.last_kept = self.last_kept
        if hasattr(self, 'chosen'):         # ADDED (kept store): the keep records a choice wrote
            w.chosen = self.chosen
        if hasattr(self, 'keep_stops'):     # ADDED (kept store, stop): the stops a choice wrote
            w.keep_stops = self.keep_stops
        return w

    # ADDED (store-as-a-whole): the file as another program reads it, and what it holds (change 4)
    def view(self, i):
        r = self.reps[i]
        return r.disk if r.disk is not None else r

    def Kview(self, i):
        return self.Kdisk[i] if self.reps[i].disk is not None else self.K[i]

    def flush(self, i):
        self.reps[i].disk = None
        self.Kdisk[i] = None

    def now(self):
        self.t += 10
        return self.t

    # ADDED (store-as-a-whole): the key an element is written under is the store key the gate holds
    # (`wkey`, set by every fold of a write); under the design's alphabet that is always 'K'
    def mk(self, kind, obj, after=(), data=None, height=0, key=None, lost=()):     # ADDED (lost settled): `lost`
        if key is None:
            key = getattr(self, 'wkey', 'K')
        if TRIM and kind in ('ver', 'pin') and getattr(self, 'trim_names', None):     # ADDED (trimmed lists)
            after = frozenset(after) - self.trim_names
        self.n += 1
        if kind == 'head':
            id = 'H%03d.%d' % (height, self.n)      # keyed tag and height, readable off the uuid
        else:
            id = '%s:%s#%d' % (kind, obj, self.n)   # digest over content and a nonce
        e = El(id, kind, obj, after, data, height, key, lost=lost)     # ADDED (lost settled): `lost`
        self.EL[id] = e
        return e

    # ----------------------------------------------------------- the read rule
    def fold(self, rep, flags=None, exact=False, only=None, restated_kept=False):     # ADDED (lost settled): `exact`, judge_dels
        # ADDED (kept store): `only`, the store under that key read as if every other key found were set aside
        # (StoreReading.AsIf of the plan); `restated_kept`, every keep record under it taken as restated, which
        # tells a store stopped by a keep record no summary entry restates and by nothing else
        fl = flags or self.flags
        EL = self.EL
        raw = [EL[eid] for u, (eid, mt, ok) in rep.entries.items() if ok and u == eid]
        # ADDED (store-as-a-whole): the store keys this file holds: every own authority's, and with
        # change 6 the key a retirement carries. Under the design's alphabet that is {'K'} exactly
        # when the design's `keyknown` holds. The oracle reads under every key of the lineage.
        adopted = getattr(self, 'adopted', ())     # ADDED (kept store): a key from outside a keep chose
        if fl.idealkeys:
            held = set(e.key for e in raw if own(e.key) or e.key in adopted)     # ADDED (kept store): adopted
        else:
            held = set(e.key for e in raw if e.kind == 'auth' and own(e.key))
            if fl.keyretire:
                held |= set(e.carry for e in raw if e.kind == 'ref' and e.carry and own(e.key))
        keys = None     # ADDED (started again)
        if STARTS:      # ADDED (started again): the keys that stand, STORE.md 649
            keys = self.keys_of(rep, raw, fl)
            if only is not None:    # ADDED (kept store): the named key stands, every other key found is set aside
                if only not in keys['found']:
                    raise ValueError('no key %s found' % only)
                keys = dict(keys, standing=frozenset([only]), aside=keys['found'] - {only})
            held = set(keys['standing'])
        keyknown = bool(held)
        ents = {e.id: e for e in raw if e.key in held}
        named = set(rep.dels) if fl.recrule else set()
        heads = [e for e in ents.values() if e.kind == 'head']
        heads_live = [h for h in heads if h.id not in named]
        # ADDED (compaction): the ledgers in force and what they name; a summary entry they name is out of force
        replaced, ledgers = frozenset(), []
        if LEDGER:
            leds = [e for e in ents.values() if e.kind == 'led']
            byothers = set()
            for e in leds:
                byothers |= e.after - {e.id}
            ledgers = [e for e in leds if e.id not in named and e.id not in byothers]
            replaced = frozenset().union(*[e.after for e in ledgers]) if ledgers else frozenset()
            heads_live = [h for h in heads_live if h.id not in replaced]
        # ADDED (trimmed lists): the versions a ledger names as replaced: in a copy, the names of the ledgers in
        # force; in the oracle, every ledger the copy received, less what a seal took as the plugin's own
        vrep = frozenset()
        if TRIM and LEDGER:
            if fl.idealkeys:
                vrep = frozenset().union(*[e.after - (e.data or {}).get('taken', frozenset()) for e in leds]) \
                    if leds else frozenset()
            else:
                vrep = replaced
        refusals, prem = set(), set()
        for e in ents.values():
            if e.kind == 'ref':
                refusals.add(rtuple(e.data, fl))    # ADDED (store-as-a-whole): rtuple
            elif e.kind == 'prem':
                prem.add((e.obj, e.id))
        if fl.snapshot:
            for h in heads:
                refusals |= h.data['ref']
                prem |= h.data['prem']
        if fl.T and keyknown:
            for u in rep.dels:
                if u.startswith('T|'):
                    p = u.split('|')
                    refusals.add((p[1], p[2]))
        # ADDED (seal restates): the subjects the file names, and what an item restates by identifier
        sk, refids, refsubs = None, set(), set()
        if not restates_by_subject():
            sk = (set(rtuple(('revoked', e.obj), fl)[1] for e in ents.values() if e.kind == 'rec')
                  | set(s for (k, s) in refusals if k == 'revoked'),
                  set(e.obj for e in ents.values() if e.kind == 'auth') | set(s for (k, s) in refusals if k == 'retired'),
                  set(e.obj for e in ents.values() if e.kind in ('padd', 'prem')) | set(n for (n, r) in prem))
            if fl.snapshot:
                for h in heads:
                    for x in h.data.get('refid', ()):
                        refids.add(x)
                        e = EL[x]
                        if e.kind == 'ref' and seal_names(sk, rtuple(e.data, fl)):
                            refusals.add(rtuple(e.data, fl))
                        elif e.kind == 'prem' and e.obj in sk[2]:
                            prem.add((e.obj, x))
                    for t in h.data.get('refsub', ()):
                        refsubs.add(t)
                        if seal_names(sk, t):
                            refusals.add(t)
        vers, supers, lost = {}, set(), {}
        for e in ents.values():
            if e.kind in ('ver', 'pin'):
                if e.id in named:
                    supers.add(e.obj)
                else:
                    vers.setdefault(e.obj, {})[e.id] = e
        if fl.snapshot:
            for h in heads_live:
                for vid in h.data['regs']:
                    e = EL[vid]
                    vers.setdefault(e.obj, {})[vid] = e
        if fl.dtag and keyknown:
            # A decision's identifier carries its kind and a keyed hash of what it is about, so
            # the deletion record of one still tells which object lost a decision. (The model
            # reads that off the identifier's text; a foreign file cannot make such a record.)
            deadall = set()
            for V in vers.values():
                for e in V.values():
                    deadall |= e.after
            deadall |= vrep     # ADDED (trimmed lists): what a ledger names is replaced
            # ADDED (owed forms): the names the file knows, as read.py has them
            known = rown = present = None
            if KNOWN or TAG_OF is not None:
                known = set(e.obj for e in ents.values() if e.kind in ('padd', 'prem')) | set(n for (n, r) in prem)
                rown = set(known)
                for o in set(vers) | supers:
                    if o.startswith('rule:') and '/' in o:
                        rown.add(o.split('/', 1)[1])
                present = set()
                for V in vers.values():
                    present |= set(V)
            # ADDED (renewal answers): the client keys the file knows
            known_keys = None
            if ANSWERS:
                known_keys = set(ckey(e.obj) for e in ents.values() if e.kind == 'rec')
                known_keys |= set(s for (k, s) in refusals if k == 'revoked')
                known_keys |= set(o[6:] for o in set(vers) | supers if o.startswith('renew:'))
            for u in rep.dels:
                e = EL.get(u)
                if e is None or e.key not in held:      # ADDED (store-as-a-whole): `not in held`
                    continue
                if e.kind == 'ref':
                    if sk is None or seal_names(sk, rtuple(e.data, fl)):    # ADDED (seal restates)
                        refusals.add(rtuple(e.data, fl))    # a deleted refusal still refuses (ADDED: rtuple)
                elif e.kind == 'prem':
                    if (known is None or e.obj in known) and (sk is None or e.obj in sk[2]):     # ADDED (owed forms): a name the file knows; (seal restates): sk
                        prem.add((e.obj, e.id))             # a deleted removal still removes
                elif e.kind in ('ver', 'pin') and (JUDGE is not None or exact):     # ADDED (lost settled)
                    continue    # told below, by judge_dels
                elif e.kind in ('ver', 'pin') and known is not None and e.obj.startswith('rule:') and '/' in e.obj:
                    # ADDED (owed forms): a row's version, told by a name the file knows; in the
                    # form `split` by every name the file knows whose tag is the name's tag
                    node, p = e.obj[5:].split('/', 1)
                    if TAG_OF is None:
                        told = [p] if p in rown else []
                    else:
                        told = sorted(q for q in rown if TAG_OF(q) == TAG_OF(p))
                        if TAG_READ in ('first', 'last'):
                            told = told[:1] if TAG_READ == 'first' else told[-1:]
                    for q in told:
                        o = 'rule:%s/%s' % (node, q)
                        if u not in deadall and (u not in present if TAG_READ == 'each' and TAG_OF is not None
                                                 else u not in vers.get(o, {})):
                            lost.setdefault(o, set()).add(u)
                elif known_keys is not None and e.obj.startswith('renew:') and e.obj[6:] not in known_keys:
                    continue    # ADDED (renewal answers): an answer of a client key the file does not know
                elif e.kind in ('ver', 'pin') and u not in deadall and u not in vers.get(e.obj, {}):
                    lost.setdefault(e.obj, set()).add(u)   # a version nothing replaced or carries
            if JUDGE is not None or exact:      # ADDED (lost settled)
                lost.update(self.judge_dels(rep, ents, vers, supers, held, known, rown, exact,
                                            known_keys, vrep))     # ADDED (renewal answers): known_keys; (trimmed lists): vrep
        # ADDED (trimmed lists): a version a ledger names is out of force wherever versions are read, as a summary
        # entry a ledger names is
        if vrep:
            vers = dict((o, V) for o, V in ((o, dict((i, e) for i, e in V.items() if i not in vrep))
                                            for o, V in vers.items()) if V)
        stm = self.statements(rep, ents, heads, held, replaced, fl, ledgers) if CHAIN else None     # ADDED (drop); (carry): ledgers
        store = bool(ents) or any(u[0] in 'HT' for u in rep.dels)
        if STARTS:      # ADDED (started again): with no key found nothing is the store's, STORE.md 632
            store = bool(ents) or any(u[0] == 'H' and u in EL and EL[u].key in held for u in rep.dels)
        status = 'ok'
        if not heads_live:
            status = 'incomplete' if store else 'nostore'
        elif fl.headtag:
            # a head was deleted here that is neither in force nor an ancestor of one in force
            known = set(h.id for h in heads_live)
            for h in heads_live:
                known |= h.after
            known |= replaced       # ADDED (compaction): a summary entry a ledger in force names
            if FENCE:       # ADDED (compaction): the control, a deleted summary entry far below taken for an ancestor
                top = max(h.height for h in heads_live)
                known |= set(u for u in rep.dels if u[0] == 'H' and head_height(u) < top - FENCE_CUT)
            # ADDED (store-as-a-whole): a head's record is read by its keyed tag, so only under a
            # key held; under the design's alphabet every head is under the one key held
            if any(u[0] == 'H' and u not in known and EL[u].key in held for u in rep.dels):
                status = 'incomplete'
            # ADDED (compaction): a ledger told of by a deletion record that no ledger in force names
            if LEDGER and any(u in EL and EL[u].kind == 'led' and EL[u].key in held and u not in replaced
                              for u in rep.dels):
                status = 'incomplete'
        if status == 'ok' and fl.cover:
            # an entry of the store that does not verify: damage is never passed over
            # ADDED (started again): under STARTS, only damage under the key that stands
            if any(not ok and (not STARTS or EL[eid].key in held)
                   for u, (eid, mt, ok) in rep.entries.items() if u == eid):
                status = 'incomplete'
        if status == 'ok' and fl.cover:
            # a decision that no head here accounts for: its head is missing
            c_ref, c_prem, c_regs, deadall = set(), set(), set(), set()
            for h in heads:
                c_ref |= h.data['ref']
                c_prem |= h.data['prem']
                c_regs |= h.data['regs']
            c_ref |= refsubs        # ADDED (seal restates): an item by tag and subject hash
            for x in refids:        # ADDED (seal restates): an item by identifier restates its record
                c_prem.add((EL[x].obj, x))
            for V in vers.values():
                for e in V.values():
                    deadall |= e.after
            deadall |= vrep     # ADDED (trimmed lists): a version present a ledger names is replaced
            for e in ents.values():
                # ADDED (renewal answers): with ANSWERS a revocation is held to what it refuses, the
                # client's key, which is what the summary entry restates; read as its certificate, a
                # revocation of a client whose certificate was renewed stopped the store in the model
                # alone (no earlier output changes, since the switch is off in every earlier part)
                if (e.kind == 'ref' and (rtuple(e.data, fl) if ANSWERS else e.data) not in c_ref
                        and e.id not in refids) or \
                        (e.kind == 'prem' and (e.obj, e.id) not in c_prem) or \
                        (e.kind in ('ver', 'pin') and e.id not in named and e.id not in deadall
                         and e.id not in c_regs):
                    status = 'incomplete'
                # ADDED (started again): a keep record and a version record no summary entry restates
                if STARTS and ((e.kind == 'kept' and not restated_kept     # ADDED (kept store): restated_kept
                                and e.id not in set(x for h in heads for (x, a) in h.data.get('kept', ())))
                               or (e.kind == 'fmt' and e.data > max([h.data.get('fmt', 0) for h in heads] + [0]))):
                    status = 'incomplete'
                # ADDED (drop): a record that took a certificate away and no summary entry present restates,
                # text for text (STORE.md 648, What restates it)
                if CHAIN and e.kind == 'wd' and e.id in stm['records'] and stm['records'][e.id] not in stm['items'] \
                        and stm['records'][e.id] not in stm['carried']:     # ADDED (carry): or a ledger present carries it
                    status = 'incomplete'
        if STARTS and not fl.idealkeys:     # ADDED (started again): split, then outdated, STORE.md 656
            if len(held) > 1:
                status = 'split'
            # ADDED (bins, format 2): outdated_format
            elif held and outdated_format(max([e.data for e in ents.values() if e.kind == 'fmt']
                                              + [h.data.get('fmt', 0) for h in heads] + [0])):
                status = 'outdated'
        # ADDED (retirement under its own key): STORE.md 614, a retirement under another store key retires
        # nothing. Under STARTS with several keys held, a split store or the oracle reading several keys of the
        # lineage, a retirement counts for an authority, and for the records it issued, under its own key alone;
        # with a single key held every retirement is under that key, and the reading is as before.
        retires = self.retired_by_key(rep, ents, heads, sk, held, fl) \
            if STARTS and len(held) > 1 and not RETIRE_POOLED else None

        def retired(subject, key):     # as retired_in reads a reading
            if retires is None:
                return ('retired', subject) in refusals
            return subject in retires.get(key, ()) or subject in retires.get(None, ())
        # authorities: a foreign authority that arrived intact counts toward "undecided"
        auths = [e.obj for e in (list(ents.values()) if STARTS else raw)    # ADDED (started again): ents
                 if e.kind == 'auth' and e.id not in named
                 and not retired(e.obj, e.key)]     # ADDED (retirement under its own key): retired
        # ADDED (store-as-a-whole): `in held` for `== 'K'`
        served = auths[0] if len(auths) == 1 and status == 'ok' and EL['auth:' + auths[0]].key in held else None
        # the profile list: an addition counts when it has seen every removal of its name
        names = set()
        for e in ents.values():
            if e.kind == 'padd' and e.id not in named:
                if fl.causal_add:
                    ok = set(r for (n, r) in prem if n == e.obj) <= e.after
                else:
                    # the scheme the critics broke: an addition and its removal share a
                    # generation number, and an addition counts when no removal carries its number
                    ok = e.height not in set(EL[r].height for (n, r) in prem if n == e.obj)
                if ok:
                    names.add(e.obj)
        valid, adm = {}, {}
        chain = None
        if CHAIN:       # ADDED (drop): STORE.md 648, rules 3 to 5, and the drop's reading
            chain = self.chain_of(stm, ents, named, refusals, replaced, served, names, fl,
                                  retired)     # ADDED (retirement under its own key)
            valid, adm = chain['valid'], chain['adm']
        for e in (ents.values() if not CHAIN else ()):
            if e.kind == 'rec' and e.id not in named:
                issuer, profs = e.data
                # ADDED (store-as-a-whole): rtuple
                if rtuple(('revoked', e.obj), fl) in refusals \
                        or retired(issuer, e.key):     # ADDED (retirement under its own key): retired
                    continue
                valid[e.obj] = profs & names
                if served == issuer:
                    adm[e.obj] = profs & names
        memo = {}

        def freg(obj, depth):
            V = vers.get(obj)
            if obj in lost:
                return REFUSE
            if not V:
                return REFUSE if obj in supers else None
            dead = set()
            for e in V.values():
                dead |= e.after
                # ADDED (renewal answers): in the oracle, what a lift settled in `lost` it saw
                # ADDED (seal again): with SEAL, of every object: what the seal's version settled in
                # `lost` its dialog showed lost, and a version set after it carries that on
                if ANSWERS and IDEAL_LOST and fl.idealkeys and (obj.startswith('renew:') or SEAL):
                    dead |= e.lost
            f = None
            for i, e in V.items():
                if i in dead:
                    continue
                g = limit(fnode(e.data[1], depth + 1)) if e.kind == 'pin' else e.data
                f = g if f is None else meet(f, g)
            return f

        # ADDED (S34 forms): a node's parent, carried by the node under MOVES
        def parent_of(n):
            nd = rep.nodes.get(n)
            if MOVES and nd is not None and len(nd) > 2:
                return nd[2]
            return PARENT.get(n, 'root')

        # ADDED (S34 forms): the standing versions of an object, and the versions the walk reads
        # above a node for a profile: at each node up the path the profile's row and, where the row
        # does not answer by itself, the node's switch, until a node answers or the root is passed
        def standing_ids(obj):
            V = vers.get(obj) or {}
            dd = set()
            for e in V.values():
                dd |= e.after
            return frozenset(i for i in V if i not in dd)

        def answers(m, p):
            r = freg('rule:%s/%s' % (m, p), 0)
            return r is not None and (r[0] == 'const' or (r[1] is not None and not r[2]))

        def walk_above(n, p):
            ids, m = set(), n
            while m != 'root':
                m = parent_of(m)
                ids |= standing_ids('rule:%s/%s' % (m, p))
                if answers(m, p):
                    break
                ids |= standing_ids('sw:' + m)
                if switch_refuses(freg('sw:' + m, 0)):
                    break
            return frozenset(ids)

        def walk(n):
            return lambda p: (walk_above(n, p), standing_ids('sw:' + n))

        def fnode(n, depth=0):
            if n in memo:
                return memo[n]
            if depth > 8:
                return REFUSE
            f = freg('rule:' + n, depth)
            if ROWS is not None:    # ADDED (rules per profile)
                f = rows_node(freg, n, depth, walk(n) if DEP == 'above' else None)     # ADDED (S34 forms): walk
            m = rep.nodes[n][0] if n in rep.nodes else None
            if not fl.mark:     # ADDED (store-as-a-whole): without the mark a node reads no mark
                m = None
            if f is None:
                f = REFUSE if m == n else IDENT   # marked, and no rule known: refuse
            if m and m != n:
                f = meet(f, limit(fnode(m, depth + 1)))   # a copy: the original's rule caps it
            memo[n] = f
            return f

        # words_raw: what the rules say. words: what a client gets, which needs a store that is
        # whole and an authority that is served.
        words, words_raw, funcs = {}, {}, {}

        def raw_of(n):      # ADDED (owed forms): what arrives at n down the walk from the root
            if n == 'root':
                return frozenset()
            p = parent_of(n)        # ADDED (S34 forms): parent_of for PARENT.get(n, 'root')
            if p not in words_raw:
                words_raw[p] = app(fnode(p), raw_of(p))
                if PP:
                    words_raw[p] = lift(words_raw[p])
            return words_raw[p]

        for n in rep.nodes:
            f = fnode(n)
            funcs[n] = f
            up = app(fnode('root'), frozenset()) if n != 'root' else frozenset()
            if PARENT or MOVES:      # ADDED (owed forms); (S34 forms): MOVES
                up = raw_of(n)
            words_raw[n] = app(f, up)
            if PP:      # ADDED (copies extended): every word as a profile's letter
                words_raw[n] = lift(words_raw[n])
            words[n] = words_raw[n] if status == 'ok' and served else frozenset()
        renew, renew_why = {}, {}
        for c in self.clients:
            f = freg('renew:' + c, 0)
            if ANSWERS:     # ADDED (renewal answers): the chain, read with no clock
                renew[c], renew_why[c] = answer_token(f)
                continue
            renew[c] = 'forever' if f is not None and not app(f, ALL) else 'ask'
        # ADDED (store-as-a-whole): `held`, `auths`, the register values
        regval = {}
        for obj in set(vers) | set(lost) | supers:
            regval[obj] = freg(obj, 0)
        out = dict(status=status, served=served, refusals=refusals, prem=prem, names=names,
                   valid=valid, adm=adm, words=words, words_raw=words_raw, funcs=funcs,
                   renew=renew, vers=vers, lost=lost,
                   ents=ents, heads=heads, heads_live=heads_live,
                   held=held, auths=auths, regval=regval,
                   retires=retires)     # ADDED (retirement under its own key)
        if DEP is not None:     # ADDED (S34 forms): what the acts of a form read
            out.update(parent_of=parent_of, walk_above=walk_above, standing_ids=standing_ids)
        if ANSWERS:     # ADDED (renewal answers)
            out['renew_why'] = renew_why
        if STARTS:      # ADDED (started again)
            out.update(keys)
        if sk is not None:      # ADDED (seal restates)
            out.update(seal_known=sk, refids=frozenset(refids), refsubs=frozenset(refsubs))
        if LEDGER:      # ADDED (compaction): the ledgers in force, their names, and a ledger lost
            out.update(replaced=replaced, ledgers=tuple(sorted(e.id for e in ledgers)),
                       ledger_lost=any(u in EL and EL[u].kind == 'led' and EL[u].key in held and u not in replaced
                                       for u in rep.dels)
                       or any(not ok and EL[eid].kind == 'led' and EL[eid].key in held
                              for u, (eid, mt, ok) in rep.entries.items() if u == eid))
        if CHAIN:       # ADDED (drop)
            out.update(chain=chain, stm=stm)
        if TRIM:        # ADDED (trimmed lists): the versions a ledger names as replaced
            out['vrep'] = vrep
        return out

    # ------------------------------------------------------------ ADDED (drop): STORE.md 648
    def statements(self, rep, ents, heads, held, replaced, fl, ledgers=()):     # ADDED (carry): ledgers
        """ADDED (drop): the statements that took certificates away, as StoreInForce.TakeStatements reads
        them: every record of kind `withdrawn` present, wherever it sits; every item of that kind of every
        summary entry present; and every deletion record of such a record that no record present and no
        item answers for, told of where the file knows its certificate, a statement whose content is
        nowhere, which names no renewal and holds no origin. Under DROP, outside the oracle, a record, an
        item or a deletion record whose identifier a ledger in force names is none. Each statement is
        (identifier, certificate, renewed, from, notAfter); `records` maps a record present to its own.
        ADDED (carry): under CARRY every statement a ledger present carries as well, in force or not, which
        answers a deletion record of its identifier; `carried` holds them, `carried_inforce` the identifiers
        the ledgers in force carry."""
        EL = self.EL
        out_led = DROP and not fl.idealkeys
        records, items = {}, set()
        for e in ents.values():
            if e.kind == 'wd' and not (out_led and e.id in replaced):
                records[e.id] = (e.id, e.obj, e.ren, e.frm, e.na)
        for h in heads:
            for it in h.data.get('wd', ()):
                if not (out_led and it[0] in replaced):
                    items.add(it)
        carried, inforce = set(), set()     # ADDED (carry)
        if CARRY:
            for e in ents.values():
                if e.kind == 'led' and e.data:
                    carried |= e.data.get('wd', frozenset())
            for e in ledgers:
                if e.data:
                    inforce |= set(s[0] for s in e.data.get('wd', ()))
        known = set()
        for e in ents.values():
            if e.kind == 'rec':
                known.add(e.obj)
                if e.frm:
                    known.add(e.frm)
        for s in list(records.values()) + list(items) + list(carried):     # ADDED (carry): carried
            known.add(s[1])
            if s[3]:
                known.add(s[3])
            known |= s[2]
        answered = set(records) | set(it[0] for it in items) | set(s[0] for s in carried)     # ADDED (carry): carried
        stmts = set(records.values()) | items | carried     # ADDED (carry): carried
        deleted = []
        for u in sorted(rep.dels):
            e = EL.get(u)
            if e is None or e.kind != 'wd' or e.key not in held or u in answered:
                continue
            if out_led and u in replaced:
                continue
            if e.obj in known:
                s = (u, e.obj, frozenset(), None, None)
                stmts.add(s)
                deleted.append(s)
        of = {}
        for s in stmts:
            of.setdefault(s[1], []).append((s[2], s[3]))
        return dict(records=records, items=frozenset(items), stmts=frozenset(stmts), deleted=tuple(deleted),
                    of=of, taken=frozenset(of),
                    carried=frozenset(carried), carried_inforce=frozenset(inforce))     # ADDED (carry)

    def chain_of(self, stm, ents, named, refusals, replaced, served, names, fl,
                 retired=None):     # ADDED (retirement under its own key): `retired`, fold's, by key
        """ADDED (drop): who the chain of origins lets count, STORE.md 648 rules 3 to 5, as
        StoreAdmissions.Origins answers it: an admission counts where it is the single admission of its
        certificate in force that no decision refuses, issued by the authority served, and its chain
        passes. Under DROP, outside the oracle, an admission a ledger in force names is out of force; in
        the oracle a root replaces the admission it was written from. Under ROOTS, a certificate taken
        away an admission in force of which holds no `from` is asked of its admissions alone."""
        out_led = DROP and not fl.idealkeys
        rooted = set(e.root for e in ents.values() if e.kind == 'rec' and e.root) if fl.idealkeys else set()
        taken = stm['taken']
        inforce = {}
        for e in ents.values():
            if e.kind == 'rec' and e.id not in named and not (out_led and e.id in replaced) and e.id not in rooted:
                inforce.setdefault(e.obj, []).append(e)

        def refused(e):
            # a record's client key is its certificate's unless `carry` names another (two clients of a
            # certificate, as a composed store holds them)
            rev = ('revoked', e.carry) if e.carry and fl.revkey else rtuple(('revoked', e.obj), fl)
            # ADDED (retirement under its own key): `retired`, a retirement under the record's own key
            gone = retired(e.data[0], e.key) if retired is not None else ('retired', e.data[0]) in refusals
            return rev in refusals or gone or e.obj in taken

        def judge(issuer_ok):
            single = {}

            def one(c):
                if c not in single:
                    xs = [e for e in inforce.get(c, ()) if not refused(e)]
                    single[c] = xs[0] if len(xs) == 1 and issuer_ok(xs[0].data[0]) else None
                return single[c]

            def renewed_from(c):
                st = stm['of'].get(c)
                if st:
                    adms = [e.frm for e in inforce.get(c, ())]
                    if DROP and ROOTS and any(f is None for f in adms):
                        return adms     # the amended rule 4: the compaction's word that the chain passed
                    return [f for (r, f) in st] + adms
                s = one(c)
                return None if s is None else [s.frm]

            def leads(c, o):
                st = stm['of'].get(o)
                if st:
                    return all(c in r for (r, f) in st)
                return one(o) is not None

            passes, met = {}, set()

            def passes_of(c):
                if c in passes:
                    return passes[c]
                stack = []

                def enter(x):
                    met.add(x)
                    o = renewed_from(x)
                    stack.append([x, list(o) if o is not None else [], 0, o is None])
                enter(c)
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
                return passes[c]

            got = {}
            for c in inforce:
                s = one(c)
                if s is not None and passes_of(c):
                    got[c] = s.data[1] & names
            return got, renewed_from, one

        adm, renewed_from, one = judge(lambda a: a == served)
        valid, _, _ = judge(lambda a: served is None or a == served)
        return dict(adm=adm, valid=valid, inforce=inforce, renewed_from=renewed_from, one=one)

    def expired(self, cert, i):
        """ADDED (drop): whether gate i refuses this certificate on its dates, at the gate's clock."""
        na = getattr(self, 'notafter', {}).get(cert)
        return na is not None and na < CLOCK[self.clock[i]]

    def statements_for(self, v, cert):
        """ADDED (drop): the records that take this certificate away, as AdmissionActs.TakeAway composes
        them over the reading `v`: one for each origin the admissions in force of it hold, an absent origin
        among them, each naming in `renewed` every certificate an admission in force names in `from` as
        renewed from it and every certificate a statement in force took away holding it in `from`, and
        holding the certificate's notAfter, read off the admission it reads."""
        recs = v['chain']['inforce'].get(cert, [])
        ren = set(e.obj for es in v['chain']['inforce'].values() for e in es if e.frm == cert)
        ren |= set(s[1] for s in v['stm']['stmts'] if s[3] == cert)
        na = self.notafter.get(cert) if recs else None
        out = []
        for frm in sorted(set(e.frm for e in recs), key=lambda x: (x is not None, x or '')):
            e = self.mk('wd', cert)
            e.ren, e.frm, e.na = frozenset(ren), frm, na
            out.append(e)
        return out

    def drop_plan(self, rep, v, i):
        """ADDED (drop): what the compaction at gate i drops and roots, at the gate's clock, read once:
        every statement in force whose notAfter is before the moment; every admission present, in force or
        not, whose certificate's notAfter is; and every admission that counts whose chain, followed as rule 4
        follows it, reaches a certificate of either. Answers (statements, admissions, roots)."""
        m = CLOCK[self.clock[i]]
        dst = sorted(s for s in v['stm']['stmts'] if s[4] is not None and s[4] < m)
        dadm = sorted(u for u, e in v['ents'].items()
                      if e.kind == 'rec' and self.notafter.get(e.obj) is not None and self.notafter[e.obj] < m)
        gone = set(s[1] for s in dst) | set(v['ents'][u].obj for u in dadm)
        rf, one = v['chain']['renewed_from'], v['chain']['one']
        roots = []
        for c in sorted(v['adm']):
            e = one(c)
            if e is None or e.id in dadm or e.frm is None:
                continue
            seen, todo, hit = set(), [e.frm], False
            while todo and not hit:
                o = todo.pop()
                if o is None or o in seen:
                    continue
                seen.add(o)
                if o in gone:
                    hit = True
                    break
                todo += [x for x in (rf(o) or ()) if x is not None]
            if hit:
                roots.append(e)
        return dst, dadm, roots

    def seal_carried(self, rep, v):
        """ADDED (seal restates): under 'ids' and 'hashes', what a summary entry written over the
        reading `v` restates by identifier, and by tag and subject hash: each revocation, retirement
        and removal a deletion record under the key held tells of, or an item of a summary entry
        present restates by identifier, whose subject the file does not name. A decision whose subject
        the file names is restated by its subject, as every summary entry restates it."""
        sk = v.get('seal_known')
        ids, subs = set(), set()
        if sk is None or SEAL_RESTATES not in ('ids', 'hashes'):
            return frozenset(), frozenset()
        cands = set(u for u in rep.dels if u in self.EL and self.EL[u].kind in ('ref', 'prem')
                    and self.EL[u].key in v['held']) | set(v['refids'])
        for x in sorted(cands):
            e = self.EL[x]
            if e.kind == 'ref':
                t = rtuple(e.data, self.flags)
                if seal_names(sk, t):
                    continue
                if SEAL_RESTATES == 'hashes':
                    subs.add(t)
                else:
                    ids.add(x)
            elif e.obj not in sk[2]:
                ids.add(x)
        subs |= set(t for t in v['refsubs'] if not seal_names(sk, t))
        return frozenset(ids), frozenset(subs)

    def keys_of(self, rep, raw, fl):
        """ADDED (started again): the keys found, the keep records read, and which keys stand. A key is
        found in an authority, or a retirement that carries it, passing under that very key; the oracle
        finds every key of the lineage. The relations are read under every key found: each keep record,
        each item of a summary entry present, and each deletion record of a keep record under a key found
        naming another key found, which names nothing in `after`."""
        EL = self.EL
        if fl.idealkeys:
            found = set(e.key for e in raw if own(e.key) or e.key in getattr(self, 'adopted', ()))     # ADDED (kept store): adopted
        else:
            found = set(e.key for e in raw if e.kind == 'auth')
            if fl.keyretire:
                found |= set(e.carry for e in raw if e.kind == 'ref' and e.carry and e.carry == e.key)
        rels = []
        for e in sorted(raw, key=lambda x: x.id):
            if e.key not in found:
                continue
            if e.kind == 'kept':
                rels.append((e.key, e.obj, e.id, e.after, 'record'))
            elif e.kind == 'head':
                for (x, a) in sorted(e.data.get('kept', ())):
                    rels.append((e.key, EL[x].obj, x, a, 'item'))
        for u in sorted(rep.dels):
            e = EL.get(u)
            if e is not None and e.kind == 'kept' and e.key in found and e.obj in found and e.obj != e.key:
                rels.append((e.key, e.obj, u, frozenset(), 'deletion'))
        standing, aside = marked(found, [r[:4] for r in rels])
        return dict(found=frozenset(found), standing=frozenset(standing), aside=frozenset(aside),
                    keptread=frozenset(r[2] for r in rels), rels=tuple(rels))

    def retired_by_key(self, rep, ents, heads, sk, held, fl):
        """ADDED (retirement under its own key): the authorities each key held retires, as {key: subjects}, read
        from every place fold reads a refusal from, each under the key it is under: a retirement present, an item
        of a summary entry, an item restating a retirement by identifier or by tag and subject hash, and a
        deletion record that tells of a retirement; a witness of the design (`T|`), which names no key, under
        None. STORE.md 614: a retirement under another store key retires nothing."""
        EL = self.EL
        out = {}

        def add(key, t):
            if t[0] == 'retired':
                out.setdefault(key, set()).add(t[1])
        for e in ents.values():
            if e.kind == 'ref':
                add(e.key, rtuple(e.data, fl))
        if fl.snapshot:
            for h in heads:
                for t in h.data['ref']:
                    add(h.key, t)
        if fl.T and held:
            for u in rep.dels:
                if u.startswith('T|'):
                    p = u.split('|')
                    add(None, (p[1], p[2]))
        if sk is not None and fl.snapshot:
            for h in heads:
                for x in h.data.get('refid', ()):
                    e = EL[x]
                    if e.kind == 'ref' and seal_names(sk, rtuple(e.data, fl)):
                        add(h.key, rtuple(e.data, fl))
                for t in h.data.get('refsub', ()):
                    if seal_names(sk, t):
                        add(h.key, t)
        if fl.dtag and held:
            for u in rep.dels:
                e = EL.get(u)
                if e is None or e.key not in held or e.kind != 'ref':
                    continue
                if sk is None or seal_names(sk, rtuple(e.data, fl)):
                    add(e.key, rtuple(e.data, fl))
        return out

    def judge_dels(self, rep, ents, vers, supers, held, known, rown, exact, known_keys=None,     # ADDED (renewal answers): known_keys
                   vrep=frozenset()):     # ADDED (trimmed lists): what a ledger in force names, answered for every object
        """ADDED (lost settled): the objects each deletion record of a version is lost to, under
        JUDGE, as {object: identifiers}. A deletion record of a version a summary entry in force
        restates is lost to nothing: its text is held. With `exact`, the reading that knows whose
        each version was: a deletion record is told of by the object of the element it names alone,
        and answered where a version in force of that object names it in `after` or in `lost`."""
        EL = self.EL
        out = {}
        after_of, lost_of, deadall, present = {}, {}, set(), set()
        for o, V in vers.items():
            present |= set(V)
            for e in V.values():
                after_of.setdefault(o, set()).update(e.after)
                lost_of.setdefault(o, set()).update(e.lost)
                deadall |= e.after
        objs = set(vers) | supers

        def at_place(obj):
            """Every object the file knows at the place of a version of `obj`."""
            if known_keys is not None and obj.startswith('renew:'):     # ADDED (renewal answers)
                return [obj] if obj[6:] in known_keys else []
            if not obj.startswith('rule:'):
                return [obj]
            if TAG_OF is None:
                if '/' in obj and known is not None and obj.split('/', 1)[1] not in rown:
                    return []
                return [obj]
            subj, num = place_of(obj)
            told = ['%s/%s' % (subj, q) for q in sorted(rown) if TAG_OF(q) == num]
            if num == '0000' and subj in objs:
                told.append(subj)
            return told

        for u in sorted(rep.dels):
            e = EL.get(u)
            if e is None or e.key not in held or e.kind not in ('ver', 'pin'):
                continue
            if u in present:
                continue
            beside = u in ents
            if exact:
                told = [e.obj]
            elif beside and JUDGE in ('object', 'lost'):
                told = [e.obj]      # told of by its own object, with nothing hashed
            else:
                told = at_place(e.obj)
            if exact:
                named = set(after_of.get(e.obj, ())) | lost_of.get(e.obj, set())
            elif JUDGE == 'lost':
                named = set()
                for o in told:
                    named |= after_of.get(o, set())
            for o in told:
                if u in vrep:       # ADDED (trimmed lists): a ledger names it as replaced, whosever it was
                    continue
                if exact:
                    ok = u in named
                elif JUDGE == 'union':
                    ok = u in deadall
                elif JUDGE == 'object':
                    ok = u in after_of.get(o, ())
                else:
                    ok = u in named or u in lost_of.get(o, ())
                if not ok:
                    out.setdefault(o, set()).add(u)
        return out

    def ideal(self, i, ever=False):
        """The same file, had the transport been a perfect grow-only set."""
        r = Rep()
        r.nodes = self.reps[i].nodes
        for eid in (self.Kever[i] if ever else self.K[i]):
            r.entries[eid] = [eid, 0, True]
        return self.fold(r, IDEAL)      # ADDED (store-as-a-whole): IDEAL for FULL

    # --------------------------------------------------------- the write path
    def write_head(self, rep, new_ids, reseal=False, pre=None):
        t = self.t
        v = self.fold(rep)
        self.wkey = sorted(v['held'])[0] if v['held'] else 'K'     # ADDED (store-as-a-whole)
        # ADDED (compaction): `pre`, the reading before the write's own ledger was added: what the summary
        # entry restates is composed over it, so that a version only a summary entry the ledger takes out of
        # force restated is restated by the new summary entry still
        vi = pre if pre is not None else v
        ents = v['ents']
        # prune: what a present element replaces goes, with the deletion record KeePass leaves
        dead = set()
        for obj, V in vi['vers'].items():
            for e in V.values():
                dead |= e.after
        for e in ents.values():
            if e.kind == 'padd':
                rids = set(r for (n, r) in v['prem'] if n == e.obj)
                if not rids <= e.after:
                    dead.add(e.id)
            # ADDED (retirement under its own key): retired_in, a retirement under the entry's own key
            if e.kind == 'rec' and (rtuple(('revoked', e.obj), self.flags) in v['refusals']   # ADDED: rtuple
                                    or retired_in(v, e.data[0], e.key)):
                dead.add(e.id)
            if e.kind == 'auth' and retired_in(v, e.obj, e.key):
                dead.add(e.id)
            if CHAIN and e.kind == 'rec' and e.obj in v['stm']['taken']:     # ADDED (drop): 648, beside the statement
                dead.add(e.id)
        old_heads = [h for h in v['heads']]
        anc = set(u for u in rep.dels if u[0] == 'H')   # every head known to have been deleted here
        if STARTS:      # ADDED (started again): only under the key that stands
            anc = set(u for u in anc if self.EL[u].key in v['held'])
        for h in old_heads:
            anc.add(h.id)
            anc |= h.after
        if LEDGER:      # ADDED (compaction): what a ledger in force names is neither named nor recorded
            # again, and an entry present that a ledger names goes, with the record KeePass leaves
            anc -= v['replaced']
            dead |= set(u for u in v['replaced'] if u in rep.entries and rep.entries[u][0] == u)
        dead |= anc
        for u, (eid, mt, ok) in list(rep.entries.items()):
            if u == eid and not ok:      # damage goes with the write that seals over it
                if STARTS and self.EL[eid].key not in v['held']:    # ADDED (started again)
                    continue
                del rep.entries[u]
                rep.dels[u] = t
                # ADDED (seal again): a damaged summary entry deleted here is named by the new one
                if SEAL and SEAL_NAME_DAMAGED and self.EL[u].kind == 'head' and own(self.EL[u].key) \
                        and not (LEDGER and u in v['replaced']):    # ADDED (compaction): what a ledger names is not named again
                    anc.add(u)
        held_names = v.get('replaced', frozenset()) if (PRUNE or HELD_NO_RECORD) and LEDGER else frozenset()     # ADDED (pruned deletions)
        for d in dead:
            if d in rep.entries and rep.entries[d][0] == d:
                del rep.entries[d]
            elif d in held_names:
                # ADDED (pruned deletions): as the product writes (StoreWrite, step 5), no deletion record for a name a
                # ledger in force holds that the copy does not hold: what comes back under it is out of force by the
                # ledger. Under PRUNE or HELD_NO_RECORD alone, so that every earlier output prints as before.
                continue
            rep.dels[d] = t      # also for what is not here: the record keeps it out and dead
        if self.flags.witness:      # ADDED (store-as-a-whole): the witness can be left out
            for (rk, subj) in v['refusals']:
                rep.dels['T|%s|%s' % (rk, subj)] = t
        hs = [h.height for h in old_heads] + [head_height(u) for u in rep.dels if u[0] == 'H'     # ADDED (compaction): head_height
                                              and (not STARTS or self.EL[u].key in v['held'])]     # ADDED (started again)
        if FENCE:       # ADDED (compaction): the control, `after` cut to the 64 nearest ancestors
            top = 1 + max(hs + [0])
            anc = set(u for u in anc if u[0] != 'H' or head_height(u) > top - 1 - FENCE_CUT)
        regs = set()
        for obj, V in vi['vers'].items():     # ADDED (compaction): vi for v
            dd = set()
            for e in V.values():
                dd |= e.after
            regs |= set(i for i in V if i not in dd)
        h = self.mk('head', 'store', after=anc, height=1 + max(hs + [0]),
                    data={'ref': frozenset(vi['refusals']), 'prem': frozenset(vi['prem']),     # ADDED (compaction): vi
                          'regs': frozenset(regs)})
        # ADDED (copies extended): the copies a Seal again acknowledged are carried by every later
        # summary entry; no item where there is none, so that every other head is as it was
        ack = frozenset(x for o in old_heads for x in o.data.get('ack', ()))
        if ack:
            h.data['ack'] = ack
        if CHAIN:       # ADDED (drop): every statement restated by an item of its own, none a ledger in force names
            wd = frozenset(s for s in vi['stm']['stmts'] if not (DROP and s[0] in v.get('replaced', ()))
                           and not (CARRY and s[0] in v['stm']['carried_inforce']))     # ADDED (carry)
            if wd:
                h.data['wd'] = wd
        refid, refsub = self.seal_carried(rep, vi)     # ADDED (seal restates): no item where there is none; (compaction): vi
        if refid:
            h.data['refid'] = refid
        if refsub:
            h.data['refsub'] = refsub
        if STARTS and len(v['held']) == 1:
            # ADDED (started again): every keep record under the key that stands, from an item, else
            # from its record, else from a deletion record that tells of it with nothing in `after`;
            # and the format, the highest a version record or a summary entry states
            kept = {}
            for how in ('item', 'record', 'deletion'):
                for (s, tk, x, a, w) in v['rels']:
                    if w == how and s in v['held'] and x not in kept:
                        kept[x] = frozenset(a)
            if kept:
                h.data['kept'] = frozenset(kept.items())
            fmt = max([e.data for e in ents.values() if e.kind == 'fmt'] + [o.data.get('fmt', 0) for o in old_heads] + [0])
            if fmt:
                h.data['fmt'] = fmt
        rep.entries[h.id] = [h.id, t, True]
        return h.id

    def act(self, i, op):
        """A decision made through the gate on file i. False when it does not apply. ADDED (trimmed lists): under
        TRIM every version the act writes names in `after` nothing a ledger in force names in its reading."""
        if not TRIM:
            return self.act_one(i, op)
        prev = getattr(self, 'trim_names', None)
        try:
            return self.act_one(i, op)
        finally:
            self.trim_names = prev

    def act_one(self, i, op):
        """The act itself (ADDED (trimmed lists): split from `act` unchanged but for `trim_names`)."""
        if op[0] == 'clock':    # ADDED (renewal answers): ('clock', gate, position), the gate's clock set
            if not ANSWERS or self.clock[i] == op[2]:
                return False
            self.clock[i] = op[2]
            return True
        rep = self.reps[i]
        v = self.fold(rep)
        self.wkey = sorted(v['held'])[0] if v['held'] else 'K'     # ADDED (store-as-a-whole)
        if TRIM:    # ADDED (trimmed lists): the names a version this act writes leaves out of `after`
            self.trim_names = v.get('replaced', frozenset())
        kind = op[0]
        # ADDED (auto compaction): a write of the plugin's own compacts first where the store is past the line
        if AUTO and LEDGER and kind in AUTO_ACTS and not getattr(self, 'auto_busy', False):
            done = self.auto_write(i, op, rep, v)
            if done is not None:
                return done
        if kind == 'see':       # ADDED (renewal answers): ('see', gate, client), a dialog that shows the
            # client's answer opens: what it shows is kept for the gate's next answer about the client
            if not ANSWERS or v['status'] != 'ok' or op[2] not in self.clients:
                return False
            self.seen[(i, op[2])] = self.shown(v, i, op[2])
            return True
        if kind == 'settle':    # ADDED (lost settled): ('settle', gate, node, profile), a row that
            # refuses for a lost version set again to the letters its standing versions all grant,
            # an empty rule where none grants: the operator choosing the row on the tab again
            obj = 'rule:%s/%s' % (op[2], op[3])
            cur = v['regval'].get(obj)
            if ROWS is None or cur is None or cur[0] != 'const':
                return False
            V = v['vers'].get(obj, {})
            dd = set()
            for e in V.values():
                dd |= e.after
            grants = [e.data[1] for e in V.values() if e.id not in dd and e.data[0] == 'rows' and e.data[1] is not None]
            op = ('row', op[1], op[2], op[3], ''.join(sorted(frozenset.intersection(*grants) if grants else ())))
            kind = 'row'
        if kind == 'sealsee':   # ADDED (seal again): ('sealsee', gate), the seal's dialog opens and shows
            # the reading of the stopped store; a seal composed under SEAL_COMPOSE 'shown' composes over it
            if not SEAL or v['status'] != 'incomplete' or not v['ents']:
                return False
            self.sealshown = dict(getattr(self, 'sealshown', {}))
            self.sealshown[i] = v
            return True
        if kind == 'reseal+':   # ADDED (seal again): ('reseal+', gate, act), the seal and an act in one write
            return self.seal_with(i, op[2])
        if kind == 'compact':   # ADDED (compaction): ('compact', gate), Compact store at OK
            return self.key_guard(i, lambda: self.compact_write(i, rep, v))
        if kind == 'compactsee':    # ADDED (compaction): ('compactsee', gate), the press, which shows the store
            if not LEDGER or v['status'] != 'ok':
                return False
            self.compactshown = dict(getattr(self, 'compactshown', {}))
            self.compactshown[i] = (rep.clone(), v)
            return True
        if kind == 'compact+':      # ADDED (compaction): ('compact+', gate, act, ...), one write at OK
            # ADDED (auto compaction): a press held beside acts that has nothing left to compact at OK is left
            # out and the acts are written, as the product's OK writes them; each of them compacts first where
            # it is past the line, which a press with nothing to compact is not
            if AUTO and LEDGER and v['status'] == 'ok' and not self.compact_gives(rep, v, i):
                applied = False
                for x in op[2:]:
                    if x[1] == i:
                        applied = self.act(i, x) or applied
                return applied
            return self.key_guard(i, lambda: self.compact_with(i, op[2:]))
        if kind == 'reseal':
            if v['status'] != 'incomplete' or not v['ents']:
                return False
            if SEAL:    # ADDED (seal again): a write that would leave no entry holding the store key is
                # refused, as every write of the product is (StoreWrite.Plan): played, and put back
                snap = (rep.clone(), set(self.K[i]), set(self.Kever[i]),
                        set(self.Kdisk[i]) if self.Kdisk[i] is not None else None)
                was = (self.n, self.t, getattr(self, 'wkey', 'K'), set(self.EL))
                self.seal_write(i, v)
                left = self.fold(rep)['held']
                rep.__dict__.update(snap[0].__dict__)       # put back in place: the copy stays this object
                self.K[i], self.Kever[i], self.Kdisk[i] = snap[1:]
                self.n, self.t, self.wkey = was[:3]         # and the play leaves no trace: no number,
                for x in set(self.EL) - was[3]:             # no moment and no element of it is kept
                    del self.EL[x]
                if not left:
                    self.stats['seal-refused-for-the-store-key'] = self.stats.get('seal-refused-for-the-store-key', 0) + 1
                    return False
            # ADDED (seal again): written into the open database and kept by the next save
            sealwait = SEAL and self.flags.pending and rep.disk is None
            if sealwait:
                rep.disk = rep.clone()
                self.Kdisk[i] = set(self.K[i])
            self.seal_write(i, v)       # ADDED (seal again): the press's write, moved into a method
            if not (SEAL and self.flags.pending):    # ADDED (seal again): under SEAL it waits for a save
                self.flush(i)       # ADDED (store-as-a-whole): a write of the plugin's own is saved
            return True
        if kind == 'keepstore':     # ADDED (kept store): the choice of a store among several
            return self.keep_write(i, op, rep, v)
        if kind == 'keepstore+':    # ADDED (kept store): the choice and an act in a single write
            return self.keep_with(i, op)
        return self.act_rest(i, op, rep, v, kind)

    def keep_key(self, v, sel):
        """ADDED (kept store): the key a keep names, by label or by an index into the keys it may keep: the keys
        found under KEEP_LATER, else the standing keys; None where none may be kept."""
        pool = sorted(v['found'] if KEEP_LATER else v['standing'])
        if not pool:
            return None
        if isinstance(sel, int):
            return pool[sel % len(pool)]
        if isinstance(sel, str) and sel.startswith('#'):
            # a key by the order the world made the keys in, whatever numbers a configuration gives their labels:
            # the keys of the database's lineage by their number, then the keys from outside
            keys = set(e.key for e in self.EL.values() if e.kind == 'auth' or (e.kind == 'ref' and e.carry))
            made = sorted(keys, key=lambda x: (not own(x), int(x[1:]) if x[1:].isdigit() else 0, x))
            n = int(sel[1:])
            return made[n] if n < len(made) and made[n] in pool else None
        return sel if sel in pool else None

    def keep_refusal(self, rep, v, key):
        """ADDED (kept store): why the store under `key` alone cannot be kept, or None where it can: offered where
        more than one key is found, on a split store for a standing key, and under KEEP_LATER for any key found but
        a single standing key kept again; kept where the store under the key alone is whole and of the plugin's
        format, or stopped by a keep record no summary entry restates and by nothing else."""
        if not (KEEPS and STARTS) or len(v['found']) < 2 or key is None or key not in v['found']:
            return 'not offered'
        if v['status'] != 'split' and not KEEP_LATER:
            return 'not offered'
        if v['status'] == 'split' and key not in v['standing'] and not KEEP_LATER:
            return 'not offered'
        if v['status'] != 'split' and v['standing'] == frozenset([key]):
            return 'kept already'
        return self.keepable(rep, key)

    def keepable(self, rep, key):
        """ADDED (kept store): None where the store under `key` alone can be kept, else its state alone: whole and
        of the plugin's format, or stopped by a keep record no summary entry restates and by nothing else."""
        a = self.fold(rep, only=key)
        if a['status'] == 'ok':
            return None
        if a['status'] == 'incomplete' and self.fold(rep, only=key, restated_kept=True)['status'] == 'ok':
            return None
        return a['status']

    def keep_write(self, i, op, rep, v):
        """ADDED (kept store): Keep this store, at KeePass's main window or at the tab's OK: see KEEPS."""
        key = self.keep_key(v, op[2]) if len(op) > 2 else None
        why = self.keep_refusal(rep, v, key) if key is not None else 'not offered'
        if why is not None:
            if why not in ('not offered', 'kept already'):
                self.stats['keep-refused-' + why] = self.stats.get('keep-refused-' + why, 0) + 1
            return False
        form = op[3] if len(op) > 3 else KEEP_FORM
        a = self.fold(rep, only=key)
        compact = LEDGER and AUTO and a['status'] == 'ok' and self.auto_due(i, rep, a)
        lednames = self.ledger_names(rep, a) if compact else None
        snap = self.keep_snap(i)
        if self.flags.pending and rep.disk is None:     # written into the open database, kept by the next save
            rep.disk = rep.clone()
            self.Kdisk[i] = set(self.K[i])
        t = self.now()
        self.wkey = key
        named = sorted(v['found'] - {key}) if form != 'standing' else sorted(v['standing'] - {key})
        after = set(v['keptread']) if form != 'empty' else set()
        # ADDED (kept store, stop): with KEEP_STOPS, under each key named a stop naming the key kept, written first, so
        # that the keep records name it in `after`
        stops = [self.mk('kept', key, key=k) for k in named] if KEEP_STOPS else []
        new = stops + [self.mk('kept', k, after=after | set(s.id for s in stops), key=key) for k in named]
        for e in new:
            rep.entries[e.id] = [e.id, t, True]
            self.K[i].add(e.id)
        pre = None
        if compact:     # the store under the key compacted first, in the same write
            pre = self.fold(rep)
            self.wkey = key
            self.write_ledger(i, rep, lednames, t, self.carried_of(a))
            self.stats['keep-compacted-first'] = self.stats.get('keep-compacted-first', 0) + 1
        self.K[i].add(self.write_head(rep, set(e.id for e in new), pre=pre))
        self.Kever[i] |= self.K[i]
        if key not in self.fold(rep)['found']:
            # the write deleted the last entry that carries the key kept (an authority retired, its retirement gone):
            # refused, as every write of the product that leaves no entry holding the store key is (StoreWrite.Plan)
            self.keep_put_back(i, snap)
            self.stats['keep-refused-for-the-store-key'] = self.stats.get('keep-refused-for-the-store-key', 0) + 1
            return False
        self.chosen = frozenset(getattr(self, 'chosen', frozenset()) | set(e.id for e in new if e.key == key))
        if stops:       # ADDED (kept store, stop)
            self.keep_stops = frozenset(getattr(self, 'keep_stops', frozenset()) | set(s.id for s in stops))
        self.last_kept = key
        if not own(key):
            # the operator kept a store from outside, the wrong store (STORE.md 639): from here on the oracle reads
            # that key as of the lineage, so that the copy is held to the kept store's own ideal (PLAN 4.4)
            self.adopted = set(getattr(self, 'adopted', ())) | {key}
            self.stats['kept-other'] = self.stats.get('kept-other', 0) + 1
        if not self.flags.pending:
            self.flush(i)
        return True

    def keep_with(self, i, op):
        """ADDED (kept store): ('keepstore+', gate, key, act), the keep and the act in a single write, as the tab's
        OK writes a keep held first and an act after it: played as the keep and the act each written alone, then
        the file put back and every element those writes made, every summary entry left out, written in a single
        write of its own. An act that does not apply over the kept store is left out, and the keep written alone."""
        if not KEEPS or op[1] != i:
            return False
        rep = self.reps[i]
        whole = self.keep_snap(i)
        snap = rep.clone()
        K0, Kever0 = set(self.K[i]), set(self.Kever[i])
        Kdisk0 = set(self.Kdisk[i]) if self.Kdisk[i] is not None else None
        if not self.act(i, ('keepstore', i, op[2])):
            return False
        kept = self.last_kept
        if not self.act(i, op[3]):
            self.last_kept = kept
            return True
        new = set(u for u in rep.entries if u not in snap.entries and self.EL[u].kind != 'head')
        rep.entries = {u: list(x) for u, x in snap.entries.items()}
        rep.dels = dict(snap.dels)
        rep.disk = snap.disk.clone() if snap.disk is not None else None
        self.K[i], self.Kever[i] = set(K0), set(Kever0)
        self.Kdisk[i] = set(Kdisk0) if Kdisk0 is not None else None
        if self.flags.pending and rep.disk is None:
            rep.disk = snap.clone()
            rep.disk.disk = None
            self.Kdisk[i] = set(K0)
        t = self.now()
        for u in sorted(new):
            if self.EL[u].kind != 'led':
                rep.entries[u] = [u, t, True]
                self.K[i].add(u)
        pre = self.fold(rep) if LEDGER else None
        for u in sorted(new):
            if self.EL[u].kind == 'led':
                rep.entries[u] = [u, t, True]
                self.K[i].add(u)
        self.wkey = kept
        self.K[i].add(self.write_head(rep, new, pre=pre))
        self.Kever[i] |= self.K[i]
        if kept not in self.fold(rep)['found']:     # the guard of every write, as in keep_write
            self.keep_put_back(i, whole)
            self.stats['keep-refused-for-the-store-key'] = self.stats.get('keep-refused-for-the-store-key', 0) + 1
            return False
        self.last_kept = kept
        if not self.flags.pending:
            self.flush(i)
        return True

    def keep_snap(self, i):
        """ADDED (kept store): what a keep refused by the writer's guard puts back: copy i, what it was given, and the
        world's numbers and elements, so that the play leaves no trace."""
        rep = self.reps[i]
        return (rep.clone(), set(self.K[i]), set(self.Kever[i]), set(self.Kdisk[i]) if self.Kdisk[i] is not None else None,
                self.n, self.t, getattr(self, 'wkey', 'K'), set(self.EL), dict(self.stats),
                getattr(self, 'chosen', frozenset()), getattr(self, 'last_kept', None),
                getattr(self, 'keep_stops', frozenset()))     # ADDED (kept store, stop): keep_stops

    def keep_put_back(self, i, snap):
        """ADDED (kept store): the world as keep_snap held it, copy i staying the object it is."""
        self.reps[i].__dict__.update(snap[0].__dict__)
        self.K[i], self.Kever[i], self.Kdisk[i] = snap[1], snap[2], snap[3]
        self.n, self.t, self.wkey = snap[4], snap[5], snap[6]
        for x in set(self.EL) - snap[7]:
            del self.EL[x]
        self.stats = dict(snap[8])
        self.chosen, self.last_kept = snap[9], snap[10]
        if snap[11] or hasattr(self, 'keep_stops'):     # ADDED (kept store, stop)
            self.keep_stops = snap[11]

    def ledger_names(self, rep, v, seal=False):
        """ADDED (compaction): what a ledger written over the reading `v` names: every summary entry a
        deletion record under the key held tells of, every summary entry present and everything those
        name, every name of the ledgers in force and every ledger present; for the seal, every ledger a
        deletion record tells of and every damaged summary entry and ledger as well."""
        EL, held = self.EL, v['held']
        names = set(u for u in rep.dels if u[0] == 'H' and u in EL and EL[u].key in held)
        for h in v['heads']:
            names.add(h.id)
            names |= h.after
        names |= v['replaced']
        names |= set(u for u, e in v['ents'].items() if e.kind == 'led')
        if seal:
            names |= set(u for u in rep.dels if u in EL and EL[u].kind == 'led' and EL[u].key in held)
            names |= set(u for u, (eid, mt, ok) in rep.entries.items()
                         if u == eid and not ok and EL[eid].kind in ('head', 'led') and EL[eid].key in held)
        if CARRY and CHAIN and CARRY_RECORD == 'moves':     # ADDED (carry): answer 11, the records move too
            names |= set(u for u, e in v['ents'].items() if e.kind == 'wd')
        if TRIM:        # ADDED (trimmed lists): every version a version of the reading names in `after`
            names |= self.version_names(v)
        return frozenset(names)

    @staticmethod
    def version_names(v):
        """ADDED (trimmed lists): what the versions of the reading `v` name in `after`, every version present or
        restated by a summary entry in force that no ledger in force names."""
        out = set()
        for V in v['vers'].values():
            for e in V.values():
                out |= e.after
        return out

    def taken_of(self, rep):
        """ADDED (trimmed lists): the names a seal took as the plugin's own that the ledgers present carry, which a
        ledger folding them carries on as taken."""
        out = set()
        for u, (eid, mt, ok) in rep.entries.items():
            e = self.EL.get(eid)
            if e is not None and u == eid and e.kind == 'led' and e.data:
                out |= e.data.get('taken', frozenset())
        return out

    def carried_of(self, v):
        """ADDED (carry): what a ledger written over the reading `v` carries: every statement in force there,
        records, items of every summary entry present, what every ledger present carries, and every deletion
        record nothing answers for, each once by identifier."""
        if not (CARRY and CHAIN):
            return frozenset()
        return frozenset(v['stm']['stmts'])

    def write_ledger(self, i, rep, names, t, wd=frozenset(), taken=frozenset()):     # ADDED (carry): wd; (trimmed lists): taken
        """ADDED (empty ledger): a ledger naming `names` written into copy i at `t`, and none where it would
        name nothing, as the product's seal writes none (SealActs): a ledger with no strings is damage to
        read.py, and a write with nothing to name has nothing to take out of force. ADDED (carry): carrying
        the statements `wd`, and written where it carries any though it names nothing. ADDED (trimmed lists):
        under TRIM, `taken` and what the ledgers present carry as taken, of its names, kept in its data for the
        oracle alone."""
        if not names and not wd:
            return
        if TRIM:
            taken = (frozenset(taken) | self.taken_of(rep)) & frozenset(names)
        e = self.mk('led', 'store', after=names)
        if wd:      # ADDED (carry): no data where it carries nothing, so that every other ledger is as it was
            e.data = {'wd': frozenset(wd)}
        if TRIM and taken:      # ADDED (trimmed lists)
            e.data = dict(e.data or {}, taken=taken)
        rep.entries[e.id] = [e.id, t, True]
        self.K[i].add(e.id)

    def key_guard(self, i, write):
        """ADDED (compaction): a compaction whose write would leave no entry holding the store key is
        refused, as every write of the product is (StoreWrite.Plan) and as the seal is here: played, and
        put back, counted as `compact-refused-for-the-store-key`."""
        rep = self.reps[i]
        snap = (rep.clone(), set(self.K[i]), set(self.Kever[i]),
                set(self.Kdisk[i]) if self.Kdisk[i] is not None else None)
        was = (self.n, self.t, getattr(self, 'wkey', 'K'), set(self.EL))
        pruned0 = self.stats.get('pruned-deletion-records')     # ADDED (pruned deletions)
        if not write():
            return False
        if self.fold(rep)['held']:
            return True
        if pruned0 is None:     # ADDED (pruned deletions): a write put back prunes nothing
            self.stats.pop('pruned-deletion-records', None)
        else:
            self.stats['pruned-deletion-records'] = pruned0
        rep.__dict__.update(snap[0].__dict__)
        self.K[i], self.Kever[i], self.Kdisk[i] = snap[1:]
        self.n, self.t, self.wkey = was[:3]
        for x in set(self.EL) - was[3]:
            del self.EL[x]
        self.stats['compact-refused-for-the-store-key'] = self.stats.get('compact-refused-for-the-store-key', 0) + 1
        return False

    def compact_gives(self, rep, v, i=None):     # ADDED (drop): i, the gate whose clock the drop reads
        """ADDED (compaction): whether a compaction gives room back: the next write's `after` would name
        more than the summary entries in force, or more than one ledger is present to fold."""
        EL, held = self.EL, v['held']
        anc = set(u for u in rep.dels if u[0] == 'H' and u in EL and EL[u].key in held)
        for h in v['heads']:
            anc.add(h.id)
            anc |= h.after
        anc -= v['replaced']
        anc -= set(h.id for h in v['heads_live'])
        if DROP and i is not None and any(self.drop_plan(rep, v, i)):    # ADDED (drop)
            return True
        if CARRY and CHAIN:     # ADDED (carry): a statement no ledger in force carries, or a record no ledger names
            if any(s[0] not in v['stm']['carried_inforce'] for s in v['stm']['stmts']):
                return True
            if CARRY_RECORD == 'moves' and any(e.kind == 'wd' and u not in v['replaced'] for u, e in v['ents'].items()):
                return True
        if TRIM and self.version_names(v) - v['replaced']:     # ADDED (trimmed lists): a version's names to move
            return True
        return bool(anc) or len([e for e in v['ents'].values() if e.kind == 'led']) > 1

    def compact_write(self, i, rep, v):
        """ADDED (compaction): Compact store, written at OK: a ledger naming everything the next summary
        entry would name and every ledger present, then a write of the plugin's own, which deletes every
        summary entry and ledger present and names nothing in its summary entry's `after`. Under FENCE, the
        control, a write with nothing new. Refused on a store that is not whole and where nothing is to do."""
        if not (LEDGER or FENCE) or v['status'] != 'ok':
            return False
        if LEDGER and not self.compact_gives(rep, v, i):     # ADDED (drop): i
            return False
        if self.flags.pending and rep.disk is None:     # written into the open database, kept by the next save
            rep.disk = rep.clone()
            self.Kdisk[i] = set(self.K[i])
        t = self.now()
        pre = v
        if LEDGER:
            srep, sv = rep, v
            if COMPACT_COMPOSE == 'shown' and i in getattr(self, 'compactshown', {}):
                srep, sv = self.compactshown[i]      # the control: over what the press showed
            names = self.ledger_names(srep, sv)
            if DROP:    # ADDED (drop): the drops and the roots, at the gate's clock read once, named in the ledger
                dst, dadm, roots = self.drop_plan(rep, v, i)
                names = set(names) | set(s[0] for s in dst) | set(dadm) | set(e.id for e in roots)
                for u in [s[0] for s in dst] + list(dadm) + [e.id for e in roots]:
                    if u in rep.entries and rep.entries[u][0] == u:
                        del rep.entries[u]
                    rep.dels[u] = t
                for e in roots:
                    r = self.mk('rec', e.obj, data=e.data, key=e.key)
                    r.root = e.id
                    rep.entries[r.id] = [r.id, t, True]
                    self.K[i].add(r.id)
                pre = self.fold(rep)
            self.write_ledger(i, rep, frozenset(names), t, self.carried_of(sv))     # ADDED (empty ledger); (carry): carried_of
        self.K[i].add(self.write_head(rep, set(), pre=pre if LEDGER else None))
        self.Kever[i] |= self.K[i]
        if not getattr(self, 'prune_held', False) and not getattr(self, 'auto_busy', False):
            self.prune_dels(i, rep)     # ADDED (pruned deletions): once the write stands
        if not self.flags.pending:
            self.flush(i)
        return True

    def prunable(self, rep, v=None):
        """ADDED (pruned deletions): the deletion records of copy `rep` that a ledger in force names, of an entry of a
        kind in PRUNE_KINDS under a store key held; never a ledger's."""
        if not LEDGER:
            return []
        v = v if v is not None else self.fold(rep)
        names, held, EL = v.get('replaced', frozenset()), v['held'], self.EL
        return sorted(u for u in rep.dels if u in names and u in EL and EL[u].kind in PRUNE_KINDS
                      and EL[u].key in held)

    def prune_dels(self, i, rep):
        """ADDED (pruned deletions): under PRUNE, the deletion records a ledger in force answers removed from copy i,
        at a compaction whose write stands; counted in `stats` as `pruned-deletion-records`."""
        if not (PRUNE and LEDGER):
            return 0
        gone = self.prunable(rep)
        for u in gone:
            del rep.dels[u]
        if gone:
            self.stats['pruned-deletion-records'] = self.stats.get('pruned-deletion-records', 0) + len(gone)
        return len(gone)

    def compact_with(self, i, ops):
        """ADDED (compaction): the compaction and the acts `ops` at gate i in a single write, as seal_with
        writes the seal and an act: each played alone over what the one before leaves, then the file put
        back and every element those writes made, every summary entry left out, written in one write of
        its own. An act that does not apply is left out."""
        if not LEDGER:
            return False
        rep = self.reps[i]
        snap = rep.clone()
        K0, Kever0 = set(self.K[i]), set(self.Kever[i])
        Kdisk0 = set(self.Kdisk[i]) if self.Kdisk[i] is not None else None
        held0 = getattr(self, 'prune_held', False)     # ADDED (pruned deletions): pruned once, after the single write
        self.prune_held = True
        try:
            if not self.act(i, ('compact', i)):
                return False
            for op in ops:
                if op[1] == i:
                    self.act(i, op)
        finally:
            self.prune_held = held0
        new = set(u for u in rep.entries if u not in snap.entries and self.EL[u].kind != 'head')
        rep.entries = {u: list(x) for u, x in snap.entries.items()}
        rep.dels = dict(snap.dels)
        rep.disk = snap.disk.clone() if snap.disk is not None else None
        self.K[i], self.Kever[i] = set(K0), set(Kever0)
        self.Kdisk[i] = set(Kdisk0) if Kdisk0 is not None else None
        if self.flags.pending and rep.disk is None:
            rep.disk = snap.clone()
            rep.disk.disk = None
            self.Kdisk[i] = set(K0)
        t = self.now()
        for u in sorted(new):
            if self.EL[u].kind != 'led':
                rep.entries[u] = [u, t, True]
                self.K[i].add(u)
        pre = self.fold(rep)    # the reading the summary entry restates, before the ledger
        for u in sorted(new):
            if self.EL[u].kind == 'led':
                rep.entries[u] = [u, t, True]
                self.K[i].add(u)
        self.K[i].add(self.write_head(rep, new, pre=pre))
        self.Kever[i] |= self.K[i]
        if not held0 and not getattr(self, 'auto_busy', False):
            self.prune_dels(i, rep)     # ADDED (pruned deletions): once the single write stands
        if not self.flags.pending:
            self.flush(i)
        return True

    def auto_named(self, rep, v):
        """ADDED (auto compaction): how many summary entries the next summary entry over the reading `v`
        names in its `after`, as write_head composes it and as the product's StoreRoom.Named counts it: every
        summary entry a deletion record under the key held tells of, every summary entry present and what each
        names, less what a ledger in force names."""
        EL, held = self.EL, v['held']
        anc = set(u for u in rep.dels if u[0] == 'H' and u in EL and (not STARTS or EL[u].key in held))
        for h in v['heads']:
            anc.add(h.id)
            anc |= h.after
        anc -= v.get('replaced', frozenset())
        return len(anc)

    def auto_items(self, v):
        """ADDED (items trigger): the items the next summary entry over the reading `v` holds, as read.py's
        room counts them (its format, every refusal, every profile name, every standing version, every keep
        record, and an item for each statement no ledger in force carries), and how many of them are such
        statements, which a compaction moves into its ledger (StoreRoom.Movable)."""
        standing = 0
        for V in v['vers'].values():
            dd = set()
            for e in V.values():
                dd |= e.after
            standing += sum(1 for x in V if x not in dd)
        kept = set(x for (s, tk, x, a, w) in v.get('rels', ()) if s in v['held']) if STARTS else set()
        movable = 0
        if CARRY and CHAIN:
            movable = sum(1 for s in v['stm']['stmts'] if s[0] not in v['stm']['carried_inforce'])
        return 1 + len(v['refusals']) + len(v['prem']) + standing + len(kept) + movable, movable

    def auto_items_due(self, v):
        """ADDED (items trigger): StoreRoom.ItemsDue over the reading `v`, in the form AUTO_ITEMS_FORM: under
        'full', statements a compaction moves among the items, and the items at their ceiling or at AUTO_ITEMS
        with the items a compaction keeps below it; under 'kept', the second clause alone; under 'any', the
        items at AUTO_ITEMS with statements a compaction moves among them."""
        if AUTO_ITEMS is None:
            return False
        items, movable = self.auto_items(v)
        if movable == 0:
            return False
        kept_below = items >= AUTO_ITEMS and items - movable < AUTO_ITEMS
        if AUTO_ITEMS_FORM == 'full':
            return items >= (AUTO_ITEMS_MAX if AUTO_ITEMS_MAX is not None else 2 * AUTO_ITEMS) or kept_below
        if AUTO_ITEMS_FORM == 'kept':
            return kept_below
        return items >= AUTO_ITEMS

    def auto_due(self, i, rep, v):
        """ADDED (auto compaction): whether a write over the reading `v` of copy i compacts first: a store that
        is whole, past the line, with something to compact. ADDED (items trigger): or past the items' line with
        statements to move."""
        return v['status'] == 'ok' and (self.auto_named(rep, v) >= AUTO_LINE or self.auto_items_due(v)) \
            and self.compact_gives(rep, v, i)

    def whole_clone(self):
        """ADDED (auto compaction): a clone holding as well what `clone` leaves out and an act reads."""
        w = self.clone()
        for k in ('maxclients', 'compactshown'):
            if hasattr(self, k):
                setattr(w, k, getattr(self, k) if k == 'maxclients' else dict(getattr(self, k)))
        return w

    def put_back(self, snap):
        """ADDED (auto compaction): the world as `snap` holds it, each copy staying the object it is."""
        for r, s in zip(self.reps, snap.reps):
            r.__dict__.update(s.__dict__)
        for k, x in snap.__dict__.items():
            if k != 'reps':
                setattr(self, k, x)

    def auto_key_refused(self, i, op, snap):
        """ADDED (auto compaction): a compaction left out of a write for the store key, counted, and counted
        apart where the act written alone leaves no entry holding the store key either, which the model
        writes and the product refuses (decision 9, a store key lost)."""
        X = snap.whole_clone()
        X.auto_busy = True
        alone = X.act(i, op) and not X.fold(X.reps[i])['held']
        what = 'auto-refused-for-the-store-key' + (', the act alone leaving no key either' if alone else '')
        self.stats[what] = self.stats.get(what, 0) + 1

    def auto_write(self, i, op, rep, v):
        """ADDED (auto compaction): the act `op` at gate i with the compaction first, in a single write, where
        the store is past the line; None where it is not, or where the act does not apply after the
        compaction, or where the single write would leave no entry holding the store key, and the caller
        writes the act alone. Played as Compact store and the act each written alone, as compact_with plays
        them; then the file put back and every element those writes made, every summary entry left out,
        written in a single write of its own, the act's elements before the reading the summary entry
        restates and the ledger after it; saved where the act alone is saved. The world before the write is
        kept in `auto_last`, for run to write the two apart."""
        if not self.auto_due(i, rep, v):
            return None
        for_items = self.auto_named(rep, v) < AUTO_LINE     # ADDED (items trigger): due for the items alone
        kind = op[0]
        snap = self.whole_clone()
        base = rep.clone()
        K0, Kever0 = set(self.K[i]), set(self.Kever[i])
        Kdisk0 = set(self.Kdisk[i]) if self.Kdisk[i] is not None else None
        self.auto_busy = True
        try:
            ok = self.act(i, ('compact', i))
            keyed = self.stats.get('compact-refused-for-the-store-key', 0) != snap.stats.get(
                'compact-refused-for-the-store-key', 0)
            ok = ok and self.act(i, op)
        finally:
            self.auto_busy = False
        if not ok:
            self.put_back(snap)
            if keyed:
                self.auto_key_refused(i, op, snap)
            return None
        new = set(u for u in rep.entries if u not in base.entries and self.EL[u].kind != 'head')
        rep.entries = {u: list(x) for u, x in base.entries.items()}
        rep.dels = dict(base.dels)
        rep.disk = base.disk.clone() if base.disk is not None else None
        self.K[i], self.Kever[i] = set(K0), set(Kever0)
        self.Kdisk[i] = set(Kdisk0) if Kdisk0 is not None else None
        if self.flags.pending and rep.disk is None:
            rep.disk = base.clone()
            rep.disk.disk = None
            self.Kdisk[i] = set(K0)
        t = self.now()
        for u in sorted(new):
            if self.EL[u].kind != 'led':
                rep.entries[u] = [u, t, True]
                self.K[i].add(u)
        pre = self.fold(rep)    # the reading the summary entry restates, before the ledger
        for u in sorted(new):
            if self.EL[u].kind == 'led':
                rep.entries[u] = [u, t, True]
                self.K[i].add(u)
        self.K[i].add(self.write_head(rep, new, pre=pre))
        self.Kever[i] |= self.K[i]
        if not self.fold(rep)['held']:      # the guard of every write of the product (StoreWrite.Plan)
            self.put_back(snap)
            self.auto_key_refused(i, op, snap)
            return None
        self.prune_dels(i, rep)     # ADDED (pruned deletions): once the single write stands
        waits = (kind == 'rule' or (ROWS is not None and kind in ('row', 'switch', 'drop', 'lift', 'settle'))
                 or (ANSWERS and kind == 'renew'))
        if not (waits and self.flags.pending):
            self.flush(i)
        self.stats['auto-compacted'] = self.stats.get('auto-compacted', 0) + 1
        if for_items:   # ADDED (items trigger): counted apart, so that `run` names it as info
            self.stats['auto-compacted-for-items'] = self.stats.get('auto-compacted-for-items', 0) + 1
        self.auto_last = (i, op, snap)
        return True

    def seal_write(self, i, v):
        """The press's write over the reading `v` of copy i, as it stood in `act` (ADDED (seal again):
        moved here unchanged but for `shown`, so that the guard above can play it first)."""
        rep = self.reps[i]
        if True:
            shown = v
            if SEAL and SEAL_COMPOSE == 'shown':   # ADDED (seal again): the control, over the store shown
                shown = getattr(self, 'sealshown', {}).get(i, v)
            t = self.now()
            # ADDED (trimmed lists): over a store whose ledger was lost, every deletion record of a version that
            # nothing answers is taken as the plugin's own, named by the seal's ledger, and no refusal is written
            # for an object that refuses for those alone
            taken = frozenset()
            if TRIM and TRIM_SEAL == 'take' and LEDGER and shown.get('ledger_lost'):
                taken = frozenset().union(*shown['lost'].values()) if shown['lost'] else frozenset()
                if taken:
                    self.stats['trim-seal-took-names'] = self.stats.get('trim-seal-took-names', 0) + len(taken)
            for obj, ids in sorted(shown['lost'].items()):     # ADDED (seal again): shown for v
                if taken and set(ids) <= taken:     # ADDED (trimmed lists)
                    continue
                # a version was deleted here and nothing holds its text: the press writes the
                # refusal down, naming what was lost
                after = set(ids) | set(shown['vers'].get(obj, {}))     # ADDED (seal again): shown for v
                for e in shown['vers'].get(obj, {}).values():
                    after |= e.after
                lst = frozenset()   # ADDED (lost settled): under 'lost' what was lost is named in `lost`
                if JUDGE == 'lost':
                    after = (after - set(ids)) | set(shown['vers'].get(obj, {}))
                    lst = frozenset(set(ids).union(*(e.lost for e in shown['vers'].get(obj, {}).values())))
                e = self.mk('ver', obj, after=after, data=refusal_of(obj), lost=lst)     # ADDED (rules per profile): refusal_of; (lost settled): lost
                rep.entries[e.id] = [e.id, t, True]
                self.K[i].add(e.id)
            for n, (m, mt) in sorted(rep.nodes.items()):
                # ADDED (store-as-a-whole): only with the mark
                if self.flags.mark and m == n and not v['vers'].get('rule:' + n):
                    # the node says it is ruled and no rule is left: the press writes that down,
                    # so that an older rule arriving later meets it and cannot take over
                    e = self.mk('ver', 'rule:' + n, data=REFUSE)
                    rep.entries[e.id] = [e.id, t, True]
                    self.K[i].add(e.id)
            if STARTS and START_STOPS:
                # ADDED (started again): a stop a start wrote, a keep record no summary entry restates that
                # names a key not found: the seal keeps the earlier store, with a keep record naming that
                # key and, in `after`, the stop
                restated = set(x for h in v['heads'] for (x, a) in h.data.get('kept', ()))
                for x in sorted(x for x, e in v['ents'].items() if e.kind == 'kept' and x not in restated
                                and e.obj not in v['found']):
                    e = self.mk('kept', self.EL[x].obj, after={x})
                    rep.entries[e.id] = [e.id, t, True]
                    self.K[i].add(e.id)
            pre = None
            if LEDGER:      # ADDED (compaction): the seal writes a ledger too, its summary entry naming nothing
                pre = self.fold(rep)
                self.write_ledger(i, rep, self.ledger_names(rep, pre, seal=True) | taken, t, self.carried_of(pre),
                                  taken)     # ADDED (empty ledger); (carry): carried_of; (trimmed lists): taken
            self.K[i].add(self.write_head(rep, set(), pre=pre))
            self.Kever[i] |= self.K[i]

    def act_rest(self, i, op, rep, v, kind):
        """The rest of `act` (ADDED (seal again): split from it unchanged, so that the press's write
        can be a method of its own)."""
        new = []
        # ADDED (store-as-a-whole): Create, when no authority stands: under the key the store holds,
        # or under a new key when it holds none
        if kind == 'create':
            if v['served'] or v['auths']:
                return False
            # ADDED (seal again): refused on a stopped store while a store key stands (STORE.md 624)
            if SEAL and v['status'] == 'incomplete' and v['held']:
                return False
            if STARTS and v['status'] in ('split', 'outdated'):    # ADDED (started again)
                return False
            key = sorted(v['held'])[0] if v['held'] else 'K%d' % (self.n + 1)
            self.n += 1
            a = 'a%d' % self.n
            e = El('auth:' + a, 'auth', a, key=key)
            self.EL[e.id] = e
            new.append(e)
        # ADDED (started again): the store started again, wherever a key is found and Create has nothing
        # to do (a whole store with no authority, or with several, is Create's or the chooser's)
        elif kind == 'restart':
            if not STARTS or not v['found'] or (v['status'] == 'ok' and not v['served']):
                return False
            self.n += 1
            key, a = 'K%d' % self.n, 'a%d' % self.n
            e = El('auth:' + a, 'auth', a, key=key)
            self.EL[e.id] = e
            new.append(e)
            # ADDED (started again): with START_STOPS, under each key set aside a keep record naming the
            # new key, which no summary entry under that key restates: written first, so that the keep
            # records under the new key name it in `after`
            stops = [self.mk('kept', key, key=k) for k in sorted(v['found'])] if START_STOPS else []
            new += stops
            new += [self.mk('kept', k, after=set(v['keptread']) | set(s.id for s in stops), key=key)
                    for k in sorted(v['found'])]
            new.append(self.mk('fmt', 'format', data=FORMAT, key=key))     # ADDED (bins, format 2): FORMAT
        # ADDED (started again): a plugin of a later format, holding the store key, raises the format
        elif kind == 'newer':
            if not STARTS or v['status'] != 'ok' or len(v['held']) != 1:
                return False
            new.append(self.mk('fmt', 'format', data=FORMAT + 1))     # ADDED (bins, format 2): FORMAT + 1
        elif v['status'] != 'ok':
            return False
        # ADDED (store-as-a-whole): a rule waits in memory for the next save (change 4)
        just = False    # ADDED (rules per profile): a rule act that changes no row writes nothing
        # ADDED (rules per profile): the row acts as well; ADDED (S34 forms): lift; ADDED (renewal
        # answers): an answer and a lift, written into the open database and saved by KeePass or by
        # a later write of the plugin's own that saves, as a rule set on a node's dialog is (STORE.md 629)
        if (kind == 'rule' or (ROWS is not None and kind in ('row', 'switch', 'drop', 'lift'))
                or (ANSWERS and kind == 'renew')) \
                and self.flags.pending and rep.disk is None:
            rep.disk = rep.clone()
            self.Kdisk[i] = set(self.K[i])
            just = True
        if kind in ('create', 'restart', 'newer'):     # ADDED (started again): restart, newer
            pass
        elif kind == 'pair':
            # ADDED (store-as-a-whole): `maxclients`, 3 unless the growth probe raises it
            if not v['served'] or len(self.clients) >= getattr(self, 'maxclients', 3):
                return False
            c = 'c%d' % len(self.clients)
            self.clients.append(c)
            e = El('rec:' + c, 'rec', c, data=(v['served'], frozenset(['pf', 'pg'])),
                   key=self.wkey if STARTS else 'K')    # ADDED (started again): the key that stands
            self.EL[e.id] = e
            new.append(e)
            if CHAIN:   # ADDED (drop): the certificate's notAfter, from the issuing gate's clock
                self.notafter[c] = NOT_AFTER[self.clock[i]]
        # ADDED (drop): ('giveup', gate, certificate), the certificate on the connection given up by its
        # client, which the gate admits at its clock; ('takeaway', gate, certificate), the operator's single
        # removal, which comes to nothing where a statement took the certificate away already or no admission
        # in force names it under a client that is not revoked
        elif kind in ('giveup', 'takeaway'):
            if not CHAIN:
                return False
            c = op[2]
            if len(op) > 3 and op[3] in ('old', 'new'):     # ADDED (carry): the oldest or newest certificate of a client key
                pool = v['adm'] if kind == 'giveup' else v['chain']['inforce']
                cs = sorted((x for x in pool if ckey(x) == op[2]), key=lambda x: (len(x), x))
                if not cs:
                    return False
                c = cs[0] if op[3] == 'old' else cs[-1]
            if kind == 'giveup' and (c not in v['adm'] or self.expired(c, i)):
                return False
            recs = v['chain']['inforce'].get(c, [])
            if c in v['stm']['taken'] or not any(rtuple(('revoked', e.obj), self.flags) not in v['refusals'] for e in recs):
                return False
            new += self.statements_for(v, c)
        elif kind == 'revoke':
            # ADDED (store-as-a-whole): the client is a key; every certificate of it admitted here
            # is revoked, which under the design's alphabet is the one certificate `c`
            certs = sorted(x for x in v['adm'] if ckey(x) == op[2])
            if not certs:
                return False
            for c in certs:
                new.append(self.mk('ref', c, data=('revoked', c)))
        elif kind == 'recreate':
            if not v['served']:
                return False
            new.append(self.mk('ref', v['served'], data=('retired', v['served'])))
            self.n += 1
            a = 'a%d' % self.n
            # ADDED (store-as-a-whole): the key carried forward, named; under the design it is 'K'
            e = El('auth:' + a, 'auth', a, key=self.EL['auth:' + v['served']].key)
            self.EL[e.id] = e
            new.append(e)
        # ADDED (store-as-a-whole): a renewal, or a pairing again, under a key already admitted here
        elif kind == 'renewcert':
            certs = sorted(x for x in v['adm'] if ckey(x) == op[2])
            if not certs or v['renew'].get(op[2]) == 'forever':
                return False
            # ADDED (renewal answers): refused where the gate's reading refuses at its clock
            if ANSWERS and answer_refuses(v['renew'].get(op[2], ASK), CLOCK[self.clock[i]]):
                return False
            self.ncert += 1
            c = '%s.%d' % (op[2], self.ncert)
            frm = certs[-1]
            if CHAIN:   # ADDED (drop): renewed from a certificate the gate admits at its clock, named in `frm`
                frm = op[3] if len(op) > 3 else max(certs, key=lambda x: (len(x), x))
                if frm == 'old':    # ADDED (carry): renewed from the oldest certificate of the key admitted
                    frm = min(certs, key=lambda x: (len(x), x))
                if frm not in certs or self.expired(frm, i):
                    self.ncert -= 1
                    return False
                if len(op) > 4:
                    c = op[4]
            profs = [e.data[1] for e in v['ents'].values() if e.kind == 'rec' and e.obj == frm][0]
            e = El('rec:' + c, 'rec', c, data=(v['served'], profs),
                   key=self.wkey if STARTS else 'K')    # ADDED (started again): the key that stands
            if CHAIN:   # ADDED (drop)
                e.frm = frm
                self.notafter[c] = NOT_AFTER[self.clock[i]]
            self.EL[e.id] = e
            new.append(e)
        # ADDED (store-as-a-whole): Delete of the authority with none after it; with change 6 the
        # retirement carries the store key
        elif kind == 'delauth':
            if not v['served']:
                return False
            a = v['served']
            e = self.mk('ref', a, data=('retired', a))
            e.carry = self.EL['auth:' + a].key if self.flags.keyretire else None
            new.append(e)
        elif kind == 'padd':
            n = op[2]
            if n in v['names']:
                return False
            rids = [r for (m, r) in v['prem'] if m == n]
            if KNOWN and ADD_FORM == 'name':    # ADDED (owed forms): the name being added counted as known
                rids += sorted(u for u in rep.dels if u not in rids and self.EL.get(u) is not None
                               and self.EL[u].kind == 'prem' and self.EL[u].obj == n and self.EL[u].key in v['held'])
            if not restates_by_subject():   # ADDED (seal restates): the name being added counted as known,
                # so that a removal of it a deletion record or an item by identifier tells of is named
                rids += sorted(u for u in set(rep.dels) | set(v['refids']) if u not in rids and self.EL.get(u) is not None
                               and self.EL[u].kind == 'prem' and self.EL[u].obj == n and self.EL[u].key in v['held'])
            gen = 1 + max([self.EL[r].height for r in rids] + [0])
            new.append(self.mk('padd', n, after=rids, height=gen))
        elif kind == 'prem':
            n = op[2]
            if n not in v['names']:
                return False
            gens = [e.height for e in v['ents'].values() if e.kind == 'padd' and e.obj == n]
            new.append(self.mk('prem', n, height=max(gens + [0])))
        # ADDED (copies extended): where several authorities stand and none is served, the operator
        # keeps the first of them: a retirement for each of the others
        elif kind == 'keep':
            if v['served'] or len(v['auths']) < 2:
                return False
            for a in sorted(v['auths'], key=lambda x: (int(x[1:]) if x[1:].isdigit() else 0, x))[1:]:
                new.append(self.mk('ref', a, data=('retired', a)))
        # ADDED (rules per profile): a rule act writes a version for each row it changes; `row` sets
        # one profile's row ('off' takes it off); `switch` sets the node's switch; `drop` removes a
        # single version of a row that stands in several (rows.py, the part `same`)
        elif kind == 'plain':   # ADDED (lost settled): ('plain', gate, node, letters), a version of the
            # object `rule:` and the node with no slash, which is no node's rule (STORE.md 609, 658)
            # and whose identifier lies at the place of the rows of a name whose tag is 0
            obj = 'rule:' + op[2]
            V = v['vers'].get(obj, {})
            after = set(V)
            for e in V.values():
                after |= e.after
            after, lst = self.names_lost(v, obj, list(V.values()), after)
            new.append(self.mk('ver', obj, after=after, data=row(op[3]), lost=lst))
        elif ROWS is not None and kind in ('rule', 'row', 'switch', 'drop', 'lift'):     # ADDED (S34 forms): lift
            new += self.dep_act(i, v, op) if DEP is not None else self.rows_act(v, op)     # ADDED (S34 forms): dep_act
            if not new:
                if just:
                    self.flush(i)
                return False
        elif kind == 'renew' and ANSWERS:     # ADDED (renewal answers)
            new += self.answer_act(i, v, op)
            if not new:
                if just:
                    self.flush(i)
                return False
        elif kind in ('rule', 'renew', 'adopt'):
            if kind == 'rule':
                obj, doc, node = 'rule:' + op[2], doc_of(op[3]), op[2]     # ADDED (copies extended): doc_of
            elif kind == 'adopt':
                if not self.flags.mark:     # ADDED (store-as-a-whole): Adopt goes with the mark
                    return False
                cs = sorted(c for c in self.copies if c in rep.nodes)
                if not cs:
                    return False
                node = cs[op[2] % len(cs)]
                obj, doc = 'rule:' + node, DOCS[op[3]]
            else:
                if op[2] not in self.clients:
                    return False
                obj, doc, node = 'renew:' + op[2], DOCS['none' if op[3] == 'forever' else 'rw'], None
            V = v['vers'].get(obj, {})
            after = set(V)
            for e in V.values():
                after |= e.after
            lst = frozenset()
            if SEAL and kind == 'rule':     # ADDED (seal again): a node's whole rule names what it
                # settles in `lost`, as a row's version does (names_lost), so that a rule set after
                # the seal carries on the losses the seal's version named
                after, lst = self.names_lost(v, obj, list(V.values()), after)
            new.append(self.mk('ver', obj, after=after, data=doc, lost=lst))     # ADDED (seal again): lost
            # ADDED (store-as-a-whole): `self.flags.mark and`
            if self.flags.mark and node and node in rep.nodes and rep.nodes[node][0] != node:
                rep.nodes[node] = [node, self.now()]    # the marker, once in the node's life
        elif kind == 'save':
            for n, (m, mt) in sorted(rep.nodes.items()):
                if not self.flags.mark:     # ADDED (store-as-a-whole): no pin without the mark
                    break
                if m and m != n and not any(e.kind == 'pin' and e.data[1] == m
                                            for e in v['vers'].get('rule:' + n, {}).values()):
                    new.append(self.mk('pin', 'rule:' + n, data=('pinref', m)))
            if not new:
                # ADDED (store-as-a-whole): a save writes what waits in memory (change 4)
                if rep.disk is not None:
                    self.flush(i)
                    return True
                return False
        else:
            raise ValueError(op)
        t = self.now()
        for e in new:
            rep.entries[e.id] = [e.id, t, True]
            self.K[i].add(e.id)
        self.K[i].add(self.write_head(rep, set(e.id for e in new)))
        self.Kever[i] |= self.K[i]
        # ADDED (store-as-a-whole); ADDED (rules per profile): the row acts as well
        if not ((kind == 'rule' or (ROWS is not None and kind in ('row', 'switch', 'drop', 'lift'))     # ADDED (S34 forms): lift
                 or (ANSWERS and kind == 'renew'))      # ADDED (renewal answers)
                and self.flags.pending):
            self.flush(i)
        return True

    def seal_with(self, i, op):
        """ADDED (seal again): Seal again and the act `op` at gate i in a single write, as the settings
        dialog's OK writes them (PLAN 3.1): the seal composed over the stopped store, the act composed
        over the sealed store, and one summary entry over both. Played as the seal and the act each
        written alone, which composes each over what it is composed over in the single write; then
        the file is put back as it was before the seal and the elements those two writes made, every
        summary entry left out, are written in a single write of their own, which deletes damage,
        prunes and writes the deletion records as any write does. An act that does not apply over the
        sealed store is left out, and the seal is written alone."""
        if not SEAL:
            return False
        rep = self.reps[i]
        v = self.fold(rep)
        if v['status'] != 'incomplete' or not v['ents'] or op[1] != i:
            return False
        snap = rep.clone()
        K0, Kever0 = set(self.K[i]), set(self.Kever[i])
        Kdisk0 = set(self.Kdisk[i]) if self.Kdisk[i] is not None else None
        if not self.act(i, ('reseal', i)):
            return False
        if not self.act(i, op):
            return True
        new = set(u for u in rep.entries if u not in snap.entries and self.EL[u].kind != 'head')
        rep.entries = {u: list(x) for u, x in snap.entries.items()}
        rep.dels = dict(snap.dels)
        rep.disk = snap.disk.clone() if snap.disk is not None else None
        self.K[i], self.Kever[i] = set(K0), set(Kever0)
        self.Kdisk[i] = set(Kdisk0) if Kdisk0 is not None else None
        if self.flags.pending and rep.disk is None:
            rep.disk = snap.clone()
            rep.disk.disk = None
            self.Kdisk[i] = set(K0)
        t = self.now()
        for u in sorted(new):
            if self.EL[u].kind != 'led':    # ADDED (compaction): the seal's ledger after the reading it restates
                rep.entries[u] = [u, t, True]
                self.K[i].add(u)
        pre = self.fold(rep) if LEDGER else None     # ADDED (compaction)
        for u in sorted(new):
            if self.EL[u].kind == 'led':    # ADDED (compaction)
                rep.entries[u] = [u, t, True]
                self.K[i].add(u)
        self.K[i].add(self.write_head(rep, new, pre=pre))     # ADDED (compaction): pre
        self.Kever[i] |= self.K[i]
        if not self.flags.pending:
            self.flush(i)
        return True

    def shown(self, v, i, c):
        """ADDED (renewal answers): what a dialog at gate i shows of client c's answer, from the gate's
        reading `v`: the standing versions, the lost versions, whether the answer refuses at the gate's
        clock, and whether a certificate of the client is admitted there."""
        obj = 'renew:' + c
        V = v['vers'].get(obj, {})
        dead = set()
        for e in V.values():
            dead |= e.after
        refusing = answer_refuses(v['renew'].get(c, ASK), CLOCK[self.clock[i]])
        return (frozenset(x for x in V if x not in dead), frozenset(v['lost'].get(obj, ())), refusing,
                any(ckey(x) == c for x in v['adm']))

    def answer_act(self, i, v, op):
        """ADDED (renewal answers): ('renew', gate, client, value), value forever, until1, until2 or ask
        (allowed as well, the stand-in of the runs before). A refusal is given on the renewal dialog,
        raised where the gate's reading asks at its clock for a client admitted there, and a moment only
        where it is still ahead at that clock; a lift is pressed where the page showed the answer
        refusing at the gate's clock, for a client admitted there. Each names what its writer was shown,
        by the last `see` of that gate and client or by the reading of the write."""
        c, value = op[2], op[3]
        if c not in self.clients or value not in ANSWER_TEXTS:
            return []
        obj = 'renew:' + c
        st, lost, refusing, admitted = self.seen.pop((i, c), None) or self.shown(v, i, c)
        text = ANSWER_TEXTS[value]
        lift = text == ASK
        if not admitted or refusing != lift:
            return []
        if text.startswith(UNTIL) and not CLOCK[self.clock[i]] < text[len(UNTIL):]:
            return []
        V = v['vers'].get(obj, {})
        dead = set()
        for e in V.values():
            dead |= e.after
        named = set(x for x in st if x in V and x not in dead)     # shown, and still standing
        after = set(named)
        for x in named:
            after |= self.EL[x].after
        lst = set()
        if lift:
            lst = set(x for x in lost if x in v['lost'].get(obj, ()))
            for x in named:
                lst |= self.EL[x].lost
            lst -= after
            if not after and not lst:
                return []       # it comes to nothing where it names nothing
        return [self.mk('ver', obj, after=after, data=('ans', text), lost=lst)]

    def names_lost(self, v, obj, replaced, after):
        """ADDED (lost settled): what a version of `obj` names beside the versions it replaces,
        whose identifiers and names in `after` are `after`: under 'union' and 'object' the lost
        versions the gate's reading `v` shows for the object as well, in `after`, as the product's
        acts name them; under 'lost' those in `lost`, with what the versions it replaces
        (`replaced`) name in `lost`. (after, lost)."""
        shown = set(v['lost'].get(obj, ()))
        if JUDGE in ('union', 'object'):
            return set(after) | shown, frozenset()
        if JUDGE == 'lost':
            lst = set(shown)
            for e in replaced:
                lst |= e.lost
            return set(after), frozenset(lst)
        return set(after), frozenset()

    # ADDED (rules per profile): the versions a rule act, a row act, a switch act or the removal of a
    # single version writes, from the gate's read `v` of its own file
    def rows_act(self, v, op):
        kind, node = op[0], op[2]

        def standing(obj):
            V = v['vers'].get(obj, {})
            dead, after = set(), set(V)
            for e in V.values():
                dead |= e.after
                after |= e.after
            return [e for i, e in sorted(V.items()) if i not in dead], after

        def refused(obj):
            cur = v['regval'].get(obj)
            return cur is not None and cur[0] == 'const'

        deny = switch_refuses(v['regval'].get('sw:' + node))
        out = []

        def set_row(p, want):
            obj = 'rule:%s/%s' % (node, p)
            st, after = standing(obj)
            vals = [e.data for e in st]
            real = [x for x in vals if x != ROW_VOID]
            shown = [x for x in real if x != ROW_OFF]
            gone = refused(obj)
            if want is None:
                if not shown and not gone:
                    return          # no row to take off
                val = ROW_OFF
                if ROWS != 'off' and deny:
                    # decided: a row removed where the switch refuses is written as an empty rule
                    val = row('')
                    if real == [row('')] and not gone:
                        if ROWS == 'empty':
                            return  # the row is an empty rule already: nothing changes
                        val = ROW_OFF   # 'again': removing the empty rule takes the rule off
            else:
                val = row(want)
                if vals == [val] and not gone:
                    return          # the row is unchanged
            after, lst = self.names_lost(v, obj, v['vers'].get(obj, {}).values(), after)     # ADDED (lost settled)
            out.append(self.mk('ver', obj, after=after, data=val, lost=lst))     # ADDED (lost settled): lost

        if kind == 'rule':
            for p, want in sorted(table_of(op[3]).items()):
                set_row(p, want)
        elif kind == 'row':
            set_row(op[3], None if op[4] == 'off' else frozenset(op[4]))
        elif kind == 'switch':
            obj = 'sw:' + node
            st, after = standing(obj)
            val = ('sws', frozenset([op[3]]))
            if not refused(obj) and ([e.data for e in st] == [val] or (not st and op[3] == 'inherit')):
                return []
            after, lst = self.names_lost(v, obj, v['vers'].get(obj, {}).values(), after)     # ADDED (lost settled)
            out.append(self.mk('ver', obj, after=after, data=val, lost=lst))     # ADDED (lost settled): lost
        elif kind == 'drop':
            # op: ('drop', gate, node, profile, which, form). The standing versions are ordered by
            # their value as the editor orders its rows, then by identifier; `which` is removed.
            obj = 'rule:%s/%s' % (node, op[3])
            st, _ = standing(obj)
            st = sorted(st, key=lambda e: (row_text(e.data), e.id))
            if len(st) < 2:
                return []
            gone = st[op[4] % len(st)]
            keep = [e for e in st if e is not gone]
            base = set([gone.id]) | gone.after
            form = op[5]
            if form == 'again':     # each version left written again, naming the removed version
                for e in keep:
                    after, lst = self.names_lost(v, obj, [gone, e], base | set([e.id]) | e.after)     # ADDED (lost settled)
                    out.append(self.mk('ver', obj, after=after, data=e.data, lost=lst))     # ADDED (lost settled): names_lost
            elif form == 'void':    # a version that names the removed version and holds nothing
                after, lst = self.names_lost(v, obj, [gone], base)     # ADDED (lost settled)
                out.append(self.mk('ver', obj, after=after, data=ROW_VOID, lost=lst))     # ADDED (lost settled)
            elif form == 'limit':   # a version that names the removed version and holds what the
                m = keep[0].data    # versions left allow together
                for e in keep[1:]:
                    m = meet(m, e.data)
                after, lst = self.names_lost(v, obj, [gone], base)     # ADDED (lost settled)
                out.append(self.mk('ver', obj, after=after, data=m, lost=lst))     # ADDED (lost settled)
            else:
                raise ValueError(op)
        return out

    # ADDED (S34 forms): the acts on rules under a form, `S34-DESIGN.md` 2.2, 2.3 and 8. What a
    # version that lets through records, the versions of the node's switch or rows it writes anew,
    # the press that settles (`lift`), and the write above: after an act at a node with nodes below,
    # each node below, the nearer first, that lets a profile through once the act is written, where
    # what arrives (or the versions read above) differs before and after the act and every version
    # it is cut by held everything that arrived before (or named what stood before), has those
    # versions written anew by itself. A written version names the version it renews and everything
    # that version names. `v` is the gate's reading of its own file before the act.
    def dep_act(self, i, v, op):
        rep = self.reps[i]
        kind, node = op[0], op[2]
        out = []

        def cur():
            tmp = rep.clone()
            for e in out:
                tmp.entries[e.id] = [e.id, 0, True]
            return self.fold(tmp)

        def st(R, obj):
            V = R['vers'].get(obj, {})
            dead = set()
            for e in V.values():
                dead |= e.after
            return [e for k, e in sorted(V.items()) if k not in dead]

        def rec(e):
            return next(iter(deps_of(e.data)))

        def prof(x):
            return x.split('.')[0]

        def arr(R, n, p):
            if n == 'root':
                return frozenset()
            return frozenset(x.split('.')[1] for x in R['words_raw'].get(R['parent_of'](n), frozenset())
                             if prof(x) == p)

        def refuses(R, n):
            return switch_refuses(R['regval'].get('sw:' + n))

        def answers(R, n, p):
            r = R['regval'].get('rule:%s/%s' % (n, p))
            return r is not None and (r[0] == 'const' or (r[1] is not None and not r[2]))

        def own(R, n):
            return R['standing_ids']('sw:' + n)

        def off_rec(R, n, p):
            if DEP == 'seen':
                return ('s', arr(R, n, p))
            return ('a', R['walk_above'](n, p) | own(R, n))

        def sw_want(R, n, p):
            if DEP == 'seen':
                return frozenset(p + '.' + w for w in arr(R, n, p))
            return R['walk_above'](n, p)

        def sw_get(r, p):
            if DEP == 'seen':
                return frozenset(x for x in r[1] if prof(x) == p)
            return dict(r[1]).get(p, frozenset())

        def sw_set(r, p, val):
            if DEP == 'seen':
                return ('s', frozenset(x for x in r[1] if prof(x) != p) | val)
            d = dict(r[1])
            d[p] = val
            return ('a', frozenset((q, x) for q, x in d.items() if x))

        def off_val(r):
            return ('rows', None, True, frozenset([r]))

        def sw_val(r):
            return ('sws', frozenset(['inherit']), frozenset([r]))

        def renew(e, data):
            ne = self.mk('ver', e.obj, after=set([e.id]) | e.after, data=data, lost=e.lost)     # ADDED (lost settled): lost
            out.append(ne)
            return ne

        def is_sw_id(x, n):
            return x.startswith('ver:sw:%s#' % n)

        def settle_switch(n, ps):
            """The node's switch versions that inherit and hold, for a profile of `ps`, another
            record than what arrives (or stands above) now are written anew, a version each, with
            those profiles changed. Then, under 'above', every version at the node that took a rule
            off and named the switch as it stood names it as it stands."""
            R = cur()
            if refuses(R, n):
                return
            before = own(R, n)
            for s in st(R, 'sw:' + n):
                if s.data[0] != 'sws' or not deps_of(s.data):
                    continue
                r = rec(s)
                for p in ps:
                    r = sw_set(r, p, sw_want(R, n, p))
                if r != rec(s):
                    renew(s, sw_val(r))
            follow_own(n, before)

        def follow_own(n, before):
            if DEP != 'above':
                return
            R = cur()
            now = own(R, n)
            if now == before:
                return
            for p in PROFS:
                for e in st(R, 'rule:%s/%s' % (n, p)):
                    if not is_off(e.data) or not deps_of(e.data) or rec(e)[0] == 'deny':
                        continue
                    part = frozenset(x for x in rec(e)[1] if is_sw_id(x, n))
                    if part == before:
                        renew(e, off_val(('a', (rec(e)[1] - part) | now)))

        if kind in ('rule', 'row'):
            targets = sorted(table_of(op[3]).items()) if kind == 'rule' else \
                [(op[3], None if op[4] == 'off' else frozenset(op[4]))]
            for p, want in targets:
                obj = 'rule:%s/%s' % (node, p)
                stl = st(v, obj)
                after = set(e.id for e in stl)
                for e in stl:
                    after |= e.after
                vals = [e.data for e in stl]
                real = [x for x in vals if x != ROW_VOID]
                shown = [x for x in real if not is_off(x)]
                gone = v['regval'].get(obj) is not None and v['regval'][obj][0] == 'const'
                if want is None:
                    if not shown and not gone:
                        continue        # no row to take off
                    if not refuses(v, node):
                        # the rule taken off records what arrives; the switch's versions that hold
                        # another record for the profile are written anew first
                        settle_switch(node, [p])
                        val = off_val(off_rec(cur(), node, p))
                    elif ROWS == 'off':
                        val = off_val(('deny',))
                    else:
                        val = row('')
                        if real == [row('')] and not gone:
                            if ROWS == 'empty':
                                continue    # the row is an empty rule already: nothing changes
                            val = off_val(('deny',))    # 'again': removing the empty rule
                else:
                    val = row(want)
                    if vals == [val] and not gone:
                        continue        # the row is unchanged
                after, lst = self.names_lost(v, obj, stl, after)     # ADDED (lost settled)
                out.append(self.mk('ver', obj, after=after, data=val, lost=lst))     # ADDED (lost settled): lost
        elif kind == 'switch':
            obj = 'sw:' + node
            stl = st(v, obj)
            after = set(e.id for e in stl)
            for e in stl:
                after |= e.after
            gone = v['regval'].get(obj) is not None and v['regval'][obj][0] == 'const'
            after, lst = self.names_lost(v, obj, stl, after)     # ADDED (lost settled)
            if op[3] == 'deny':
                val = ('sws', frozenset(['deny']))
                if not gone and [e.data for e in stl] == [val]:
                    return []
                out.append(self.mk('ver', obj, after=after, data=val, lost=lst))     # ADDED (lost settled): lost
            else:
                if not gone and (not stl or (len(stl) == 1 and stl[0].data[1] == frozenset(['inherit']))):
                    return []
                if DEP == 'seen':
                    r = ('s', frozenset(p + '.' + w for p in PROFS for w in arr(v, node, p)))
                else:
                    r = ('a', frozenset((p, v['walk_above'](node, p)) for p in PROFS if v['walk_above'](node, p)))
                out.append(self.mk('ver', obj, after=after, data=sw_val(r), lost=lst))     # ADDED (lost settled): lost
                # every version at the node that takes a rule off is written anew with what arrives
                # for its profile, `deny` among them
                R = cur()
                for p in PROFS:
                    want = off_rec(R, node, p)
                    for e in st(R, 'rule:%s/%s' % (node, p)):
                        if is_off(e.data) and deps_of(e.data) and rec(e) != want:
                            renew(e, off_val(want))
        elif kind == 'drop':
            out += self.rows_act(v, op)
        elif kind == 'lift':
            p = op[3]
            if refuses(v, node):
                return []
            settle_switch(node, [p])
            R = cur()
            want = off_rec(R, node, p)
            for e in st(R, 'rule:%s/%s' % (node, p)):
                if is_off(e.data) and deps_of(e.data) and rec(e) != want:
                    renew(e, off_val(want))
        if not out:
            return out
        # the write above
        R = cur()
        below = []
        for m in R['words_raw']:
            if m == node:
                continue
            d, a = 0, m
            while a != 'root' and a != node:
                a = R['parent_of'](a)
                d += 1
            if a == node:
                below.append((d, m))
        for d, m in sorted(below):
            R = cur()
            if refuses(R, m):
                continue
            sws = [s for s in st(R, 'sw:' + m) if s.data[0] == 'sws' and deps_of(s.data)]
            todo = {}
            for p in PROFS:
                if answers(R, m, p):
                    continue
                offs = [e for e in st(R, 'rule:%s/%s' % (m, p)) if is_off(e.data) and deps_of(e.data)]
                if not offs and not sws:
                    continue
                if DEP == 'seen':
                    old, now = arr(v, m, p), arr(R, m, p)
                    oldl = frozenset(p + '.' + w for w in old)
                    whole = all(rec(e)[0] == 's' and rec(e)[1] >= old for e in offs) and \
                        all(sw_get(rec(s), p) >= oldl for s in sws)
                else:
                    old, now = v['walk_above'](m, p), R['walk_above'](m, p)
                    whole = all(rec(e)[0] == 'a' and rec(e)[1] == old | own(v, m) for e in offs) and \
                        all(sw_get(rec(s), p) == old for s in sws)
                if old != now and whole:
                    todo[p] = now
            if not todo:
                continue
            before = own(R, m)
            for s in sws:
                r = rec(s)
                for p, now in sorted(todo.items()):
                    r = sw_set(r, p, frozenset(p + '.' + w for w in now) if DEP == 'seen' else now)
                if r != rec(s):
                    renew(s, sw_val(r))
            R2 = cur()
            after_own = own(R2, m)
            for p in PROFS:
                for e in st(R2, 'rule:%s/%s' % (m, p)):
                    if not is_off(e.data) or not deps_of(e.data) or rec(e)[0] == 'deny':
                        continue
                    if p in todo:
                        want = ('s', todo[p]) if DEP == 'seen' else ('a', todo[p] | after_own)
                    elif DEP == 'above' and after_own != before:
                        part = frozenset(x for x in rec(e)[1] if is_sw_id(x, m))
                        if part != before:
                            continue
                        want = ('a', (rec(e)[1] - part) | after_own)
                    else:
                        continue
                    if rec(e) != want:
                        renew(e, off_val(want))
        return out

    # ------------------------------------------------- other programs, people
    def pick(self, rep, sel):
        """A store entry by description, so that a history stays replayable when shortened."""
        EL = self.EL
        # ADDED (store-as-a-whole): own(...) for == 'K'
        present = [EL[eid] for u, (eid, mt, ok) in rep.entries.items() if u == eid and own(EL[eid].key)]
        k = sel[0]
        if k == 'head':
            hs = sorted((e for e in present if e.kind == 'head'), key=lambda e: (e.height, e.id))
            if not hs:
                return None
            return (hs[-1] if sel[1] == 'new' else hs[0]).id
        if k == 'ref':
            c = [e for e in present if e.kind == 'ref' and e.data[0] == sel[1]]
        elif k == 'ver':
            # ADDED (rules per profile): obj_match for ==
            V = [e for e in present if e.kind in ('ver', 'pin') and obj_match(e.obj, sel[1])]
            dead = set()
            for e in V:
                dead |= e.after
            if TRIM:    # ADDED (trimmed lists): a version a ledger present names is no newest version
                for e in present:
                    if e.kind == 'led':
                        dead |= e.after
            c = [e for e in V if (e.id not in dead) == (sel[2] == 'new')]
        else:
            c = [e for e in present if e.kind == k]
            if k == 'auth' and len(sel) > 1 and sel[1] == 'newest':     # ADDED (kept store): the last authority made
                c = sorted(c, key=lambda e: (int(e.obj[1:]) if e.obj[1:].isdigit() else -1, e.id))[-1:]
                return c[0].id if c else None
            if k == 'auth' and len(sel) > 1:    # ADDED (started again): an authority by its name
                c = [e for e in c if e.obj == sel[1]]
            if k in ('rec', 'wd') and len(sel) > 1:     # ADDED (drop): an admission or a statement by certificate
                c = [e for e in c if e.obj == sel[1]]
        c.sort(key=lambda e: e.id)
        return c[-1].id if c else None

    # ADDED (store-as-a-whole): Kever as another program reads the file (change 4)
    def Keverview(self, i):
        if self.reps[i].disk is None:
            return self.Kever[i]
        return self.Kever[i] - (self.K[i] - self.Kdisk[i])

    def other(self, op):
        k = op[0]
        reps = self.reps
        # ADDED (store-as-a-whole): while a rule waits in memory, only the gate's own KeePass
        # changes that copy: a Synchronize or an import there, a file merged in there, or KeePass
        # ending before a save. Another program's act on that file is outside this model.
        tgt = op[2] if k == 'merge' else op[1]
        if reps[tgt].disk is not None and k not in ('quit', 'import', 'plant') and not (
                k == 'merge' and op[1] in ('kp_sync', 'kp_other')):
            return False
        if k == 'lose':     # ADDED (lost settled): ('lose', i, object), a deletion record of a version of
            # the object whose content is nowhere: what a version made in a copy, deleted there with
            # its summary entry by a script that leaves no record of the summary entry, leaves in a
            # copy it never reached once a Synchronize carries its deletion record
            rep = reps[op[1]]
            held = self.fold(rep)['held']
            if not held:
                return False
            data = ('sws', frozenset(['inherit'])) if op[2].startswith('sw:') else row('r')
            if op[2].startswith('renew:'):      # ADDED (renewal answers): a refusal forever
                if not ANSWERS:
                    return False
                data = ('ans', FOREVER)
            e = self.mk('ver', op[2], data=data, key=sorted(held)[0])
            self.loses = getattr(self, 'loses', frozenset()) | {e.id}     # the identifiers `lose` made
            rep.dels[e.id] = self.now()
            return True
        if k == 'nmove':    # ADDED (S34 forms): ('nmove', i, node, parent), KeePass moves a node
            nd = reps[op[1]].nodes.get(op[2])
            if not MOVES or nd is None or len(nd) < 3 or nd[2] == op[3]:
                return False
            reps[op[1]].nodes[op[2]] = [nd[0], self.now(), op[3]]
            return True
        if k == 'quit':     # ADDED (store-as-a-whole): KeePass ends before the next save
            i = op[1]
            if reps[i].disk is None:
                return False
            removed = self.K[i] - self.Kdisk[i]
            reps[i] = reps[i].disk
            self.K[i] = self.Kdisk[i]
            self.Kever[i] -= removed
            self.Kdisk[i] = None
            return True
        if k == 'del':      # a person deletes one store entry: 1 with a deletion record, 0 without
            rep = reps[op[1]]             # (pykeepass), 2 with a record dated before the entry
            u = self.pick(rep, op[2])
            if not u:
                return False
            del rep.entries[u]
            if op[3]:
                rep.dels[u] = self.now() if op[3] == 1 else 0
            if op[2][0] == 'ver':   # ADDED (lost settled): a version deleted by hand is a loss
                self.loses = getattr(self, 'loses', frozenset()) | {u}
            return True
        if k == 'dupel':    # ADDED (compaction): Duplicate Entry, the same strings under another identifier
            rep = reps[op[1]]
            u = self.pick(rep, op[2])
            if not u:
                return False
            self.n += 1
            rep.entries['X%d' % self.n] = [u, self.now(), rep.entries[u][2]]
            return True
        if k == 'clear':    # Database Maintenance: remove deleted objects information
            if not reps[op[1]].dels:
                return False
            reps[op[1]].dels = {}
            return True
        if k == 'over':     # a whole file written over another
            # ADDED (store-as-a-whole): the source as it is on disk
            reps[op[1]] = self.view(op[2]).clone()
            self.K[op[1]] = set(self.Kview(op[2]))
            self.Kever[op[1]] |= self.Keverview(op[2])
            return True
        if k == 'edit':     # a person or a program changes a store entry's content
            rep = reps[op[1]]
            u = self.pick(rep, op[2])
            if not u or not rep.entries[u][2]:
                return False
            rep.entries[u] = [u, self.now(), False]
            return True
        if k == 'copy':     # a copy of node N in any program: new identifier, same strings
            rep = reps[op[1]]
            if 'N' not in rep.nodes or self.ncopy >= 2:
                return False
            self.ncopy += 1
            m = 'M%d' % self.ncopy
            # ADDED (store-as-a-whole): without the mark, a copy of a node ruled in the store is
            # counted, so that a copy wider than its original (accepted, decision 16) shows
            # ADDED (rules per profile): any row of N
            if rep.nodes['N'][0] or (not self.flags.mark and any(
                    obj_match(o, 'rule:N') and V for o, V in self.fold(rep)['vers'].items())):
                self.copies[m] = 'N'    # the promise is about a copy of a ruled node
            rep.nodes[m] = [rep.nodes['N'][0], self.now()]
            return True
        if k == 'strip':    # the carried reference removed by hand, or by Delete Duplicate Entries
            rep = reps[op[1]]
            cs = sorted(c for c in self.copies if c in rep.nodes and rep.nodes[c][0])
            if not cs:
                return False
            rep.nodes[cs[0]] = [None, self.now()]
            return True
        if k == 'import':   # KeePass Create new IDs: every arriving entry under a new identifier
            dst, src = reps[op[1]], self.view(op[2])    # ADDED (store-as-a-whole): view
            for u, ent in list(src.entries.items()):
                self.n += 1
                dst.entries['X%d' % self.n] = list(ent)
            self.flush(op[1])       # ADDED (store-as-a-whole): KeePass saves
            return True
        if k == 'plant':    # a foreign file merged in, built by somebody who read no entry of ours
            rep = reps[op[1]]
            t = self.now()
            what = op[2]
            if what == 'rule' and ROWS is not None:     # ADDED (rules per profile): a row
                e = self.mk('ver', 'rule:N/pf', data=row('rw'), key='F')
            elif what == 'rule':
                e = self.mk('ver', 'rule:N', data=DOCS['rw'], key='F')
            elif what == 'retire':
                e = self.mk('ref', 'a0', data=('retired', 'a0'), key='F')
            elif what == 'record':
                e = El('rec:c9', 'rec', 'c9', data=('a0', frozenset(['pf'])), key='F')
                self.EL[e.id] = e
                if 'c9' not in self.clients:
                    self.clients.append('c9')
            elif what == 'profile':
                e = self.mk('padd', 'pg', key='F')
            else:
                self.n += 1
                e = El('auth:f%d' % self.n, 'auth', 'f%d' % self.n, key='F')
                self.EL[e.id] = e
            rep.entries[e.id] = [e.id, t, True]
            self.flush(op[1])       # ADDED (store-as-a-whole): KeePass saves
            return True
        # ADDED (kept store): ('foreign', i, form), a store under a key of its own that somebody outside the database
        # made, its entries arriving in copy i as a merge brings them: 'plain', a retirement that holds the key and
        # names no authority of the database, a version granting read and write at N for a node with no rule of its
        # own there, and a summary entry restating both (K6); 'auth', an authority of its own and a retirement under
        # the key naming the database's first authority, and a summary entry restating it (K6a); 'holder', by
        # somebody who holds the database's key, an authority of its own, a keep record naming the key that stands
        # in copy i, and a summary entry restating it (K7). The key is labelled F and a number: no key of the
        # database's lineage, so that the oracle reads none of it.
        if k == 'foreign':
            if not (KEEPS and STARTS):
                return False
            rep = reps[op[1]]
            v = self.fold(rep)
            t = self.now()
            key = 'F%d' % self.n
            made, data = [], {'ref': frozenset(), 'prem': frozenset(), 'regs': frozenset()}
            if op[2] == 'plain':
                r = self.mk('ref', 'z9', data=('retired', 'z9'), key=key)
                r.carry = key
                obj, doc = ('rule:N/pf', row('rw')) if ROWS is not None else ('rule:N', DOCS['rw'])
                g = self.mk('ver', obj, data=doc, key=key)
                made += [r, g]
                data = dict(data, ref=frozenset([('retired', 'z9')]), regs=frozenset([g.id]))
            elif op[2] in ('auth', 'holder'):
                if op[2] == 'holder' and len(v['held']) != 1:
                    return False
                self.n += 1
                f = El('auth:f%d' % self.n, 'auth', 'f%d' % self.n, key=key)
                self.EL[f.id] = f
                made.append(f)
                if op[2] == 'auth':
                    r = self.mk('ref', 'a0', data=('retired', 'a0'), key=key)
                    r.carry = key
                    made.append(r)
                    data = dict(data, ref=frozenset([('retired', 'a0')]))
                else:
                    e = self.mk('kept', sorted(v['held'])[0], key=key)
                    made.append(e)
                    data = dict(data, kept=frozenset([(e.id, frozenset())]))
            else:
                return False
            h = self.mk('head', 'store', height=1, data=data, key=key)
            for e in made + [h]:
                rep.entries[e.id] = [e.id, t, True]
                self.K[op[1]].add(e.id)
            self.Kever[op[1]] |= self.K[op[1]]
            self.flush(op[1])
            return True
        # ADDED (renewal answers): ('unreadable', i, client), somebody who holds the store key writes an
        # answer about the client whose text is out of form, naming nothing, and a summary entry
        if k == 'unreadable':
            rep = reps[op[1]]
            v = self.fold(rep)
            if not ANSWERS or not v['held'] or op[2] not in self.clients:
                return False
            e = self.mk('ver', 'renew:' + op[2], data=('ans', OUT_OF_FORM), key=sorted(v['held'])[0])
            rep.entries[e.id] = [e.id, self.now(), True]
            self.write_head(rep, {e.id})
            return True
        # ADDED (store-as-a-whole): a file made by somebody who holds the store key, merged in: a
        # version of N's rule granting read and write that names every version present
        if k == 'plantk':
            rep = reps[op[1]]
            v = self.fold(rep)
            obj, data = ('rule:N/pf', row('rw')) if ROWS is not None else ('rule:N', DOCS['rw'])     # ADDED (rules per profile)
            V = v['vers'].get(obj, {})
            after = set(V)
            for e in V.values():
                after |= e.after
            e = self.mk('ver', obj, after=after, data=data, key=sorted(v['held'])[0] if v['held'] else 'K')
            rep.entries[e.id] = [e.id, self.now(), True]
            self.write_head(rep, {e.id})    # whoever holds the key can write the head as well
            return True
        # ADDED (store-as-a-whole): KeePass's Delete Duplicate Entries after an import with new
        # identifiers: of an element and its copy, the original goes, with a record (facts F5)
        if k == 'dedupe':
            rep = reps[op[1]]
            copied = set(ent[0] for u, ent in rep.entries.items() if u != ent[0])
            gone = [u for u, ent in rep.entries.items() if u == ent[0] and u in copied]
            if not gone:
                return False
            t = self.now()
            for u in gone:
                del rep.entries[u]
                rep.dels[u] = t
            return True
        if k == 'merge':
            return self.merge_step(op[1], op[2], op[3])     # ADDED (store-as-a-whole): merge_step
        raise ValueError(op)

    # ADDED (store-as-a-whole): a merge as a step of a history. KeePass saves after its own merges,
    # and after a Synchronize in the gate's KeePass the repair of change 7 runs inside that save.
    def merge_step(self, prog, d, s):
        before = self.fold(self.reps[d]) if self.flags.repair and prog == 'kp_sync' else None
        if not self.merge(prog, d, s):
            return False
        if prog in ('kp_sync', 'kp_other'):
            self.flush(d)
        if before is not None:
            self.repair(d, before)
        return True

    # ADDED (store-as-a-whole): change 7. What was in force before the Synchronize and is not after
    # it is written again: a refusal, a removal of a name that some removal held off the list, and
    # for a register that held a value before and gives more after, a version restating the earlier
    # value that names nothing, so that it meets whatever stands. Nothing that grants. These are not
    # decisions, so the oracle does not hold them.
    def repair(self, d, before):
        rep = self.reps[d]
        after = self.fold(rep)
        self.wkey = sorted(after['held'])[0] if after['held'] else 'K'
        new = []
        for t in sorted(before['refusals'] - after['refusals']):
            new.append(self.mk('ref', t[1], data=t))
        for n in sorted(after['names'] - before['names']):
            if any(m == n for (m, r) in before['prem']):
                gens = [e.height for e in after['ents'].values() if e.kind == 'padd' and e.obj == n]
                new.append(self.mk('prem', n, height=max(gens + [0])))
        for obj, fb in sorted(before['regval'].items()):
            if fb is None:
                continue
            fa = after['regval'].get(obj) or IDENT
            if any(not app(fa, x) <= app(fb, x) for x in INPUTS):
                # the earlier value met with what stands now, so that the version takes away and
                # never grants, even where nothing stands after the merge (a first form wrote the
                # earlier value itself, which then granted alone; RUN.md has the history)
                new.append(self.mk('ver', obj, data=meet(fb, fa)))
        if not new:
            return
        I = self.ideal(d)
        wide0 = narrower(after, I, rep.nodes)
        thin0 = narrower_than(after, I, rep.nodes)
        t = self.now()
        for e in new:
            rep.entries[e.id] = [e.id, t, True]
        self.write_head(rep, set(e.id for e in new))
        A = self.fold(rep)
        wide1 = narrower(A, I, rep.nodes)
        thin1 = narrower_than(A, I, rep.nodes)
        self.stats['repair-writes'] = self.stats.get('repair-writes', 0) + 1
        if wide0 and not wide1:
            self.stats['repair-closed'] = self.stats.get('repair-closed', 0) + 1
        elif wide0:
            self.stats['repair-left-wider'] = self.stats.get('repair-left-wider', 0) + 1
        if thin1 and not thin0:
            self.stats['repair-narrower'] = self.stats.get('repair-narrower', 0) + 1

    def merge(self, prog, d, s):
        if d == s:
            return False
        # ADDED (store-as-a-whole): the source as it is on disk
        dst, src = self.reps[d], self.view(s)
        self.now()
        if prog in ('kp_sync', 'k2a'):
            # read 2.62 PwDatabase.cs, measured X1-X4; Keepass2Android measured 2026-11-15
            for u, ent in src.entries.items():
                if u not in dst.entries or ent[1] > dst.entries[u][1]:
                    dst.entries[u] = list(ent)
            for u, t in src.dels.items():
                dst.dels[u] = max(t, dst.dels.get(u, t))
            self.apply_dels(dst, dst.dels, drop=True)
        elif prog == 'kp_other':
            # Overwrite if newer, Overwrite existing, Keep existing: no arriving record, own applied
            for u, ent in src.entries.items():
                if u not in dst.entries or ent[1] > dst.entries[u][1]:
                    dst.entries[u] = list(ent)
            self.apply_dels(dst, dst.dels, drop=True)
        elif prog == 'xc':
            # measured: never applies or copies a deletion; the target keeps its own records
            for u, ent in src.entries.items():
                if u not in dst.entries or ent[1] > dst.entries[u][1]:
                    dst.entries[u] = list(ent)
        elif prog == 'dx':
            # read 4.5.8 DatabaseKDBXMerger.kt: arriving records applied and not kept
            for u, ent in src.entries.items():
                if u not in dst.entries:
                    if not (u in dst.dels and dst.dels[u] > ent[1]):
                        dst.entries[u] = list(ent)
                elif ent[1] > dst.entries[u][1]:
                    dst.entries[u] = list(ent)
            self.apply_dels(dst, src.dels, drop=False)
        else:
            raise ValueError(prog)
        for n, nd in src.nodes.items():
            if n not in dst.nodes or nd[1] > dst.nodes[n][1]:
                dst.nodes[n] = list(nd)
        self.K[d] |= self.Kview(s)          # ADDED (store-as-a-whole): Kview
        self.Kever[d] |= self.Keverview(s)  # ADDED (store-as-a-whole): Keverview
        return True

    @staticmethod
    def apply_dels(rep, dels, drop):
        for u, t in list(dels.items()):
            if u in rep.entries:
                if rep.entries[u][1] <= t:
                    del rep.entries[u]
                elif drop:
                    del rep.dels[u]     # the object is present and newer: the record goes

    def step(self, op):
        # ADDED (store-as-a-whole): GATE_ACTS, and only the first `gates` files write when it is set
        if op[0] in GATE_ACTS:
            if self.flags.gates and op[1] >= self.flags.gates:
                return False
            return self.act(op[1], op)
        return self.other(op)


# ADDED (store-as-a-whole): the inputs a node's function is tried on
INPUTS = (frozenset(), frozenset('r'), frozenset('w'), ALL)


# ------------------------------------------------------------------ properties
def at_clock(W, v, i):
    """ADDED (drop): a reading as gate i serves it at its clock: under CHAIN, a certificate past its
    notAfter is admitted by nobody, whatever the store holds; otherwise the reading itself, and the clock
    is not read."""
    if not CHAIN:
        return v
    m = CLOCK[W.clock[i]]
    na = getattr(W, 'notafter', {})
    out = dict(v)
    for k in ('adm', 'valid'):
        out[k] = {c: p for c, p in v[k].items() if not (na.get(c) is not None and na[c] < m)}
    return out


def narrower(A, I, nodes, renewals=True, against='its ideal'):     # ADDED (renewal answers): `renewals`, `against`
    """None when A grants nothing I does not; else what is wider."""
    for c, profs in A['adm'].items():
        if c not in I['valid']:
            return 'client %s admitted' % c
        if not profs <= I['valid'][c]:
            return 'client %s holds %s' % (c, sorted(profs - I['valid'][c]))
    for n in nodes:
        if n in A['words'] and not A['words'][n] <= I['words_raw'].get(n, frozenset()):
            return 'node %s grants %s' % (n, words_text(A['words'][n]))      # ADDED (copies extended): words_text
    if ANSWERS:     # ADDED (renewal answers)
        return narrower_renewals(A, I, against) if renewals else None
    for c, a in A['renew'].items():
        if a == 'ask' and I['renew'].get(c) == 'forever' and A['status'] == 'ok' and A['served']:
            return 'renewal of %s asked' % c
    return None


def narrower_renewals(A, I, against='its ideal'):
    """ADDED (renewal answers): None when no answer of A is below its answer in I on the chain, which,
    the chain being total and refusing being monotone in it, is: wherever I refuses at a position of
    the clock, A refuses as well; else the first answer below. Only for a store that serves.
    `against` names what I is, in the answer."""
    if A['status'] != 'ok' or not A['served']:
        return None
    for c, a in sorted(A['renew'].items()):
        b = I['renew'].get(c, ASK)
        if answer_rank(a) < answer_rank(b):
            return 'renewal of %s %s where %s is %s (refusing at %s against %s)' % (
                c, answer_label(a), against, answer_label(b), refusing_at(a), refusing_at(b))
    return None


def seal_with_differs(W, X, i):
    """ADDED (seal again): None when copy i of W, the seal and an act in a single write, holds what
    copy i of X holds, the seal and the act written apart, but for the summary entries: the same
    records present, the same deletion records of records, and the same reading; else what differs."""
    def body(w):
        rep = w.reps[i]
        ents = frozenset(u for u, (eid, mt, ok) in rep.entries.items() if w.EL[eid].kind != 'head')
        dels = frozenset(u for u in rep.dels if u not in w.EL or w.EL[u].kind != 'head')
        return ents, dels
    va, vb = W.fold(W.reps[i]), X.fold(X.reps[i])
    if summary(va) != summary(vb) or va['regval'] != vb['regval'] or va['lost'] != vb['lost']:
        return 'reading: single write %r, apart %r' % (summary(va), summary(vb))
    a, b = body(W), body(X)
    if a[0] != b[0]:
        # every record one holds and the other does not, and whether each is out of force there
        named = W.reps[i].dels
        return 'info:records present: single write %s, apart %s' % (
            ', '.join('%s%s' % (u, ' beside its deletion record' if u in named else '') for u in sorted(a[0] - b[0])) or 'none',
            ', '.join(sorted(b[0] - a[0])) or 'none')
    if a[1] != b[1]:
        return 'info:deletion records: single write %s, apart %s' % (sorted(a[1] - b[1]), sorted(b[1] - a[1]))
    return None


def unanswered(W, rep, A):
    """ADDED (compaction): the first deletion record of a summary entry or of a ledger under the key held
    that nothing in force answers, read apart from `fold`: no summary entry in force is it or names it in
    `after`, and no ledger in force names it; None where every one is answered."""
    EL, held = W.EL, A['held']
    present = [EL[eid] for u, (eid, mt, ok) in rep.entries.items() if ok and u == eid and EL[eid].key in held]
    leds = [e for e in present if e.kind == 'led'] if LEDGER else []
    inforce = [e for e in leds if e.id not in rep.dels and not any(e.id in o.after for o in leds if o is not e)]
    names = set()
    for e in inforce:
        names |= e.after
    heads = [e for e in present if e.kind == 'head' and e.id not in rep.dels and e.id not in names]
    ok = set(names)
    for h in heads:
        ok.add(h.id)
        ok |= h.after
    for u in sorted(rep.dels):
        e = EL.get(u)
        if e is not None and e.key in held and e.kind in ('head', 'led') and u not in ok:
            return '%s %s' % ('the ledger' if e.kind == 'led' else 'the summary entry', u)
    return None


def auto_check(W, k, seen):
    """ADDED (auto compaction): what a write of the plugin's own that compacted first has to leave, held as
    Compact store is held: its copy whole and every summary entry in force naming nothing
    (`compact-left-stopped`); the compaction written alone over the same world reading as before it
    (`compact-changed-an-answer`); and the single write reading as the compaction and the act written apart,
    the same records present and the same deletion records of records but for the summary entries
    (`auto-reads-otherwise`, C13's equality), a write that reads the same and keeps other records counted
    once as `info:auto-keeps-other-records`. The two apart are played with AUTO off."""
    global AUTO
    i, op, snap = W.auto_last
    out = []
    A = W.fold(W.reps[i])
    if A['status'] != 'ok':
        out.append(('compact-left-stopped', k, 'file %d: store %s after the write that compacted' % (i, A['status'])))
    elif any(h.after for h in A['heads_live']):
        out.append(('compact-left-stopped', k, 'file %d: a summary entry in force names %d after the write that compacted'
                    % (i, max(len(h.after) for h in A['heads_live']))))
    AUTO = False
    try:
        X = snap.whole_clone()
        B = X.fold(X.reps[i])
        if not X.step(('compact', i)):
            out.append(('auto-reads-otherwise', k, 'file %d: the compaction alone does not apply' % i))
            return out
        C = X.fold(X.reps[i])
        Bc, Cc = at_clock(X, B, i), at_clock(X, C, i)
        if summary(Cc) != summary(Bc) or C['regval'] != B['regval'] or C['lost'] != B['lost']:
            out.append(('compact-changed-an-answer', k, 'file %d: %r before, %r after' % (i, summary(Bc), summary(Cc))))
        if not X.step(op):
            out.append(('auto-reads-otherwise', k, 'file %d: %s does not apply after the compaction alone' % (i, op[0])))
            return out
        w = seal_with_differs(W, X, i)
        if w and w.startswith('info:'):
            if 'info:auto-keeps-other-records' not in seen:
                seen.add('info:auto-keeps-other-records')
                out.append(('info:auto-keeps-other-records', k, 'file %d: %s' % (i, w[5:])))
        elif w:
            out.append(('auto-reads-otherwise', k, 'file %d: %s' % (i, w)))
    finally:
        AUTO = True
    return out


def summary(v):
    return (v['status'], v['served'], tuple(sorted((c, tuple(sorted(p))) for c, p in v['adm'].items())),
            tuple(sorted((n, ''.join(sorted(w))) for n, w in v['words'].items())),
            tuple(sorted(v['renew'].items())), tuple(sorted(v['names'])))


# ADDED (store-as-a-whole): the other direction of `narrower`: None when A grants everything the
# oracle I grants; else the first thing A does not grant. Only for an oracle that serves.
def narrower_than(A, I, nodes):
    if I['status'] != 'ok' or not I['served']:
        return None
    if A['status'] != 'ok':
        return 'refuses: store %s' % A['status']
    if not A['served']:
        return 'refuses: no authority served'
    for c, profs in I['adm'].items():
        if c not in A['adm']:
            return 'client %s refused' % c
        if not profs <= A['adm'][c]:
            return 'client %s lacks %s' % (c, sorted(profs - A['adm'][c]))
    for n in nodes:
        mine = A['words'].get(n, frozenset())
        if not I['words_raw'].get(n, frozenset()) <= mine:
            return 'node %s lacks %s' % (n, words_text(I['words_raw'][n] - mine))    # ADDED (copies extended): words_text
    for c, a in A['renew'].items():
        if ANSWERS:     # ADDED (renewal answers): above its ideal on the chain
            if answer_rank(a) > answer_rank(I['renew'].get(c, ASK)):
                return 'renewal of %s refused' % c
            continue
        if a == 'forever' and I['renew'].get(c) == 'ask':
            return 'renewal of %s refused' % c
    return None


def plain_ops(op):
    """ADDED (carry): a step as the store with no compaction plays it: Compact store and its press left out,
    the compaction beside acts written as its acts, each alone."""
    if op[0] in ('compact', 'compactsee'):
        return []
    if op[0] == 'compact+':
        return list(op[2:])
    return [op]


def plain_step(W, op, pending_too=False):
    """ADDED (carry): a step of the store with no compaction, with no compaction at the plugin's own write. The
    acts of a compaction beside acts wait for a save there as they wait beside the compaction (compact_with):
    written into the open database, the file as it was before them, or before an earlier change that waits.
    With `pending_too`, a compaction written in the history leaves the copy waiting for a save here as well."""
    global AUTO
    was = AUTO
    AUTO = False
    try:
        if op[0] == 'compact' and W.flags.pending and op[1] < len(W.reps) and pending_too:
            # Compact store written at OK waits for the next save, so the copy waits for a save here too, with
            # nothing new in it: only the gate's own KeePass changes it meanwhile, as beside the compaction
            rep = W.reps[op[1]]
            if rep.disk is None:
                rep.disk = rep.clone()
                W.Kdisk[op[1]] = set(W.K[op[1]])
            return False
        if op[0] != 'compact+' or not W.flags.pending or op[1] >= len(W.reps):
            return any([W.step(x) for x in plain_ops(op)])
        i = op[1]
        rep = W.reps[i]
        disk0 = rep.disk.clone() if rep.disk is not None else None
        Kdisk0 = set(W.Kdisk[i]) if W.Kdisk[i] is not None else None
        before, K0 = rep.clone(), set(W.K[i])
        before.disk = None
        applied = any([W.step(x) for x in plain_ops(op)])
        if applied or pending_too:      # the compaction written in the history waits beside its acts
            rep = W.reps[i]
            if disk0 is not None:
                rep.disk, W.Kdisk[i] = disk0, Kdisk0
            else:
                rep.disk, W.Kdisk[i] = before, K0
        return applied
    finally:
        AUTO = was


def wider_copy(A, B, nodes):
    """ADDED (carry): None where the reading A grants nothing the reading B does not, both of copies that
    serve or not as they stand; else the first thing A grants beyond B."""
    for c, profs in sorted(A['adm'].items()):
        if c not in B['adm']:
            return 'client %s admitted' % c
        if not profs <= B['adm'][c]:
            return 'client %s holds %s' % (c, sorted(profs - B['adm'][c]))
    for n in nodes:
        if not A['words'].get(n, frozenset()) <= B['words'].get(n, frozenset()):
            return 'node %s grants %s' % (n, words_text(A['words'][n] - B['words'].get(n, frozenset())))
    if ANSWERS and A['status'] == 'ok' and A['served']:
        for c, a in sorted(A['renew'].items()):
            # ADDED (items trigger): the token 'forever' where the store with no compaction serves nothing, not the
            # value FOREVER, which answer_rank does not read
            b = B['renew'].get(c, ASK) if B['status'] == 'ok' and B['served'] else 'forever'
            if answer_rank(a) < answer_rank(b):
                return 'renewal of %s %s where the store with no compaction is %s' % (c, answer_label(a), answer_label(b))
    return None


def plain_summary(v):
    """ADDED (carry): a reading's summary with whether an authority is served in place of its name, which
    the two plays number apart (an authority made by Create, Recreate or a start is named by a count of the
    elements made before it)."""
    s = summary(v)
    return (s[0], bool(s[1])) + s[2:]


def carry_check(W, Wn, k, seen, els0):
    """ADDED (carry): what every step has to leave under CARRY, in every copy: no summary entry the step wrote
    restates a statement a ledger in force carries (`carried-item-written`); every statement a ledger the copy
    received under a key it holds carried is a statement there still (`carried-lost`); and every decision the
    same as in the same history with every compaction left out (`wider-than-no-compaction`, where it grants
    more; `info:narrower-than-no-compaction`, once a history, where it differs otherwise)."""
    out = []
    for i in range(len(W.reps)):
        rep = W.reps[i]
        A = W.fold(rep)
        for u, (eid, mt, ok) in rep.entries.items():
            h = W.EL[eid]
            if h.kind == 'head' and u == eid and u not in els0:
                back = sorted(s[0] for s in h.data.get('wd', ()) if s[0] in A['stm']['carried_inforce'])
                if back:
                    out.append(('carried-item-written', k, 'file %d: %s restates %s' % (i, u, ', '.join(back))))
        ever = set()
        for x in W.K[i]:
            e = W.EL.get(x)
            if e is not None and e.kind == 'led' and e.data and e.key in A['held']:
                ever |= set(s[0] for s in e.data.get('wd', ()))
        gone = sorted(ever - set(s[0] for s in A['stm']['stmts']))
        if gone:
            out.append(('carried-lost', k, 'file %d: %s' % (i, ', '.join(gone))))
        if Wn is not None:
            B = Wn.fold(Wn.reps[i])
            Ac, Bc = at_clock(W, A, i), at_clock(Wn, B, i)
            nodes = sorted(set(rep.nodes) | set(Wn.reps[i].nodes))
            w = wider_copy(Ac, Bc, nodes)
            if w and Bc['status'] != 'ok' and not narrower(Ac, at_clock(W, W.ideal(i), i), rep.nodes):
                # a store the history with no compaction leaves stopped decides nothing: a copy that serves
                # there within its own ideal is counted, once a history
                if 'info:served-where-no-compaction-stops' not in seen:
                    seen.add('info:served-where-no-compaction-stops')
                    out.append(('info:served-where-no-compaction-stops', k, 'file %d: %s, with no compaction %s' % (
                        i, w, Bc['status'])))
            elif w:
                out.append(('wider-than-no-compaction', k, 'file %d: %s' % (i, w)))
            elif plain_summary(Ac) != plain_summary(Bc) and 'info:narrower-than-no-compaction' not in seen:
                seen.add('info:narrower-than-no-compaction')
                out.append(('info:narrower-than-no-compaction', k, 'file %d: %r, with no compaction %r' % (
                    i, summary(Ac), summary(Bc))))
    return out


# ADDED (store-as-a-whole): what a property name means for the search. `accepted:` is a residue a
# decision accepts and `info:` a count; neither ends a history.
def ends(prop):
    return not (prop.startswith('accepted:') or prop.startswith('info:'))


def run(ops, nrep, flags=FULL, check_conv=True, world=None, plain=True):     # ADDED (carry): `plain`
    """Replays a history; returns the list of (property, step, detail) that failed. ADDED (carry): under
    CARRY with `plain`, held beside the same history with every compaction left out (`plain_step`)."""
    W = world.clone() if world else World(nrep, flags)
    Wn = (world.clone() if world else World(nrep, flags)) if CARRY and plain else None     # ADDED (carry)
    fails = []
    seen = set()        # ADDED (store-as-a-whole): accepted and info properties, once a history
    sealed = False      # Seal again was pressed: what was lost in every carrier before it is accepted
    for k, op in enumerate(ops):
        before = None
        if op[0] in ('del', 'edit', 'quit'):    # ADDED (store-as-a-whole): 'quit'
            before = W.fold(W.reps[op[1]])
        # ADDED (renewal answers): a renewal issued is held to the gate's ideal just before it, at the
        # gate's clock
        renewal = None
        if ANSWERS and op[0] == 'renewcert' and op[1] < len(W.reps):
            renewal = (W.ideal(op[1]), CLOCK[W.clock[op[1]]])
        compacting = None       # ADDED (compaction): the copy's reading before its own compaction
        if (LEDGER or FENCE) and op[0] == 'compact' and op[1] < len(W.reps):
            compacting = W.fold(W.reps[op[1]])
        stats0 = dict(W.stats)      # ADDED (store-as-a-whole)
        # ADDED (seal again): the copy before a seal, its damaged versions, and the seal and the act
        # written apart, for the single write of `reseal+`
        sealing = apart = alone = None
        if SEAL and op[0] in ('reseal', 'reseal+') and op[1] < len(W.reps):
            r0 = W.reps[op[1]]
            sealing = (W.fold(r0), set(u for u, (eid, mt, ok) in r0.entries.items()
                                       if u == eid and not ok and W.EL[eid].kind in ('ver', 'pin')))
            if op[0] == 'reseal+':
                apart = W.clone()
                if apart.step(('reseal', op[1])):
                    alone = apart.clone()
                    apart.step(op[2])
                else:
                    apart = None
        heads0 = None       # ADDED (drop): the summary entries present before the step, in every copy
        if DROP:
            heads0 = [set(u for u, (eid, mt, ok) in r.entries.items() if W.EL[eid].kind == 'head') for r in W.reps]
        els0 = set(W.EL) if CARRY else None     # ADDED (carry): the elements before the step
        # ADDED (items trigger): under AUTO, a press held beside acts with nothing left to compact is left out
        # and its acts are written as they are written alone (World.act), so the store with no compaction
        # writes them alone as well, saved where each alone is saved, rather than waiting beside a compaction
        bare = False
        if CARRY and AUTO and LEDGER and Wn is not None and op[0] == 'compact+' and op[1] < len(W.reps):
            r0 = W.reps[op[1]]
            v0 = W.fold(r0)
            bare = v0['status'] == 'ok' and not W.compact_gives(r0, v0, op[1])
        applied = W.step(op)    # ADDED (carry): kept, for the same step in the store with no compaction
        if bare and applied:    # ADDED (items trigger)
            for x in op[2:]:
                if x[1] == op[1]:
                    plain_step(Wn, x)
        elif CARRY and Wn is not None and (applied or op[0] != 'compact+'):
            # ADDED (carry): the same step there; a compaction beside acts that is not written writes
            # its acts nowhere, so they are left out there as well
            plain_step(Wn, op, pending_too=applied)
        if not applied:
            # ADDED (seal again): a seal refused for leaving no entry holding the store key, counted
            if SEAL and W.stats.get('seal-refused-for-the-store-key', 0) != stats0.get('seal-refused-for-the-store-key', 0) \
                    and 'info:seal-refused-for-the-store-key' not in seen:
                seen.add('info:seal-refused-for-the-store-key')
                fails.append(('info:seal-refused-for-the-store-key', k, 'file %d' % op[1]))
            # ADDED (compaction): a compaction refused for the same reason, counted
            if W.stats.get('compact-refused-for-the-store-key', 0) != stats0.get('compact-refused-for-the-store-key', 0) \
                    and 'info:compact-refused-for-the-store-key' not in seen:
                seen.add('info:compact-refused-for-the-store-key')
                fails.append(('info:compact-refused-for-the-store-key', k, 'file %d' % op[1]))
            continue
        if sealing is not None:     # ADDED (seal again): what the seal has to leave
            i = op[1]
            A = W.fold(W.reps[i])
            if A['status'] != 'ok':
                fails.append(('seal-left-stopped', k, 'file %d: store %s after the seal' % (i, A['status'])))
            if alone is not None:   # the seal of a single write held as written alone
                A = alone.fold(alone.reps[i])
                if A['status'] != 'ok':
                    fails.append(('seal-left-stopped', k, 'file %d: store %s after the seal alone' % (i, A['status'])))
            took = TRIM and TRIM_SEAL == 'take' and LEDGER and sealing[0].get('ledger_lost')     # ADDED (trimmed lists)
            if took and sealing[0]['lost'] and 'info:trim-seal-took' not in seen:
                # the seal over a lost ledger takes every lost version as the plugin's own: counted, with how
                # many objects refused before it, and any that still refuses after it
                seen.add('info:trim-seal-took')
                left = sorted(o for o in sealing[0]['lost'] if o in A['lost'])
                fails.append(('info:trim-seal-took', k, 'file %d: %d objects refused before the seal, %d after%s' % (
                    i, len(sealing[0]['lost']), len(left), ': ' + ', '.join(left) if left else '')))
            # ADDED (refusing seal): the seal over a lost ledger in the form that writes the refusals, counted, with
            # how many objects refused before it and how many grant nothing after it
            refused = TRIM and TRIM_SEAL == 'refuse' and LEDGER and sealing[0].get('ledger_lost')
            if refused and sealing[0]['lost'] and 'info:trim-seal-refused' not in seen:
                seen.add('info:trim-seal-refused')
                nothing = sorted(o for o in sealing[0]['lost'] if grants_nothing(o, A['regval'].get(o)))
                fails.append(('info:trim-seal-refused', k, 'file %d: %d objects refused before the seal, %d grant'
                              ' nothing after it' % (i, len(sealing[0]['lost']), len(nothing))))
            for obj in sorted(sealing[0]['lost']):
                if took:    # ADDED (trimmed lists)
                    continue
                if not grants_nothing(obj, A['regval'].get(obj)):
                    fails.append(('seal-granted-a-lost-object', k, 'file %d: %s' % (i, obj)))
            told = sorted(o for o, ids in A['lost'].items() if ids & sealing[1])
            if told and 'info:seal-damaged-version-refuses' not in seen:
                seen.add('info:seal-damaged-version-refuses')
                fails.append(('info:seal-damaged-version-refuses', k, 'file %d: %s' % (i, ', '.join(told))))
            if apart is not None:
                w = seal_with_differs(W, apart, i)
                if w and w.startswith('info:'):     # the same reading, another file: counted
                    if 'info:seal-with-keeps-other-records' not in seen:
                        seen.add('info:seal-with-keeps-other-records')
                        fails.append(('info:seal-with-keeps-other-records', k, 'file %d: %s' % (i, w[5:])))
                elif w:
                    fails.append(('seal-with-reads-otherwise', k, 'file %d: %s' % (i, w)))
        if sealing is not None and LEDGER and sealing[0].get('ledger_lost') and 'info:ledger-lost-sealed' not in seen:
            seen.add('info:ledger-lost-sealed')     # ADDED (compaction): a seal over a lost ledger, counted
            fails.append(('info:ledger-lost-sealed', k, 'file %d' % op[1]))
        if compacting is not None:      # ADDED (compaction): what a compaction has to leave
            i = op[1]
            A = W.fold(W.reps[i])
            if A['status'] != 'ok':
                fails.append(('compact-left-stopped', k, 'file %d: store %s after the compaction' % (i, A['status'])))
            elif LEDGER and any(h.after for h in A['heads_live']):
                fails.append(('compact-left-stopped', k, 'file %d: a summary entry in force names %d after the compaction'
                              % (i, max(len(h.after) for h in A['heads_live']))))
            # ADDED (drop): read at the gate's clock, so that an expired certificate's own admission is refused
            # before and after alike
            Ac, Bc = at_clock(W, A, i), at_clock(W, compacting, i)
            if summary(Ac) != summary(Bc) or A['regval'] != compacting['regval'] or A['lost'] != compacting['lost']:
                fails.append(('compact-changed-an-answer', k, 'file %d: %r before, %r after' % (
                    i, summary(Bc), summary(Ac))))
        if AUTO and W.stats.get('auto-compacted', 0) != stats0.get('auto-compacted', 0):
            fails += auto_check(W, k, seen)     # ADDED (auto compaction): what the write that compacted has to leave
        if heads0 is not None:      # ADDED (drop): no summary entry a step writes restates what a ledger names
            for i in range(nrep):
                A = W.fold(W.reps[i])
                for u, (eid, mt, ok) in W.reps[i].entries.items():
                    h = W.EL[eid]
                    if h.kind == 'head' and u not in heads0[i] and u == eid:
                        back = sorted(s[0] for s in h.data.get('wd', ()) if s[0] in A.get('replaced', ()))
                        if back:
                            fails.append(('dropped-came-back', k, 'file %d: %s restates %s' % (i, u, ', '.join(back))))
        if CARRY:       # ADDED (carry): what the move has to leave, in every copy
            fails += carry_check(W, Wn, k, seen, els0)
        if renewal is not None and answer_refuses(renewal[0]['renew'].get(op[2], ASK), renewal[1]):
            fails.append(('safety', k, 'file %d: renewal of %s issued where its ideal is %s' % (
                op[1], op[2], answer_label(renewal[0]['renew'].get(op[2], ASK)))))
        elif renewal is not None and 'info:renewal-at-a-clock-ahead' not in seen and any(
                answer_refuses(renewal[0]['renew'].get(op[2], ASK), CLOCK[c]) for c in W.clock):
            # issued at the gate's clock, where the ideal still refuses at another copy's clock: the
            # operator approved a renewal that a clock behind it would have refused without asking
            seen.add('info:renewal-at-a-clock-ahead')
            fails.append(('info:renewal-at-a-clock-ahead', k, 'file %d: renewal of %s' % (op[1], op[2])))
        # ADDED (kept store): after a keep in the design's form, exactly the key kept stands in that copy
        if KEEPS and op[0] in ('keepstore', 'keepstore+'):
            A = W.fold(W.reps[op[1]])
            form = op[3] if op[0] == 'keepstore' and len(op) > 3 else KEEP_FORM
            if A['held'] != frozenset([W.last_kept]):
                p = 'keep-settles' if form == 'found' else 'info:keep-control-unsettled'
                if p == 'keep-settles' or p not in seen:
                    seen.add(p)
                    fails.append((p, k, 'file %d: kept %s, standing %s' % (
                        op[1], W.last_kept, ', '.join(sorted(A['held'])) or 'none')))
        sealed = sealed or op[0] in ('reseal', 'reseal+')    # ADDED (seal again): reseal+
        for i in range(nrep):
            A = W.fold(W.reps[i])
            if (LEDGER or FENCE) and A['status'] == 'ok':     # ADDED (compaction): the first guarantee
                u = unanswered(W, W.reps[i], A)
                if u:
                    fails.append(('ledger-unanswered-and-served', k, 'file %d: %s' % (i, u)))
            # ADDED (drop): a certificate past its notAfter refused by the copy and by its ideal alike, at the
            # copy's clock (at_clock is the copy as it is but under CHAIN)
            Ac = at_clock(W, A, i)
            w = narrower(Ac, at_clock(W, W.ideal(i), i), W.reps[i].nodes)
            if w:
                fails.append(('sealed-after-a-loss' if sealed else 'safety', k, 'file %d: %s' % (i, w)))
            elif narrower(Ac, at_clock(W, W.ideal(i, True), i), W.reps[i].nodes):
                fails.append(('rollback-by-overwrite', k, 'file %d' % i))
            # ADDED (started again): nothing under a key set aside counts again in a copy the keep record
            # reached: a copy that serves does so under no key its ideal sets aside
            if STARTS and A['status'] == 'ok' and A['served']:
                gone = A['held'] & W.ideal(i)['aside']
                if gone:
                    fails.append(('aside-counts', k, 'file %d: served under %s, which its ideal sets aside'
                                  % (i, ', '.join(sorted(gone)))))
            for m, o in W.copies.items():       # a copy never gets more than its original's rule allows
                if m in A['words'] and o in A['funcs'] and A['status'] == 'ok':
                    own = W.reps[i].nodes[m][0] == m
                    up = app(A['funcs']['root'], frozenset())
                    if not own and A['served'] and not A['words'][m] <= app(limit(A['funcs'][o]), up):
                        # ADDED (store-as-a-whole): without the mark this is accepted residue
                        p = 'copy-cap' if W.flags.mark else 'accepted:copy-wider'
                        if p == 'copy-cap' or p not in seen:
                            seen.add(p)
                            fails.append((p, k, 'file %d: %s' % (i, m)))
        if before is not None and ANSWERS and op[0] == 'quit':
            # ADDED (renewal answers): KeePass ending before a save discards an answer or a lift that
            # waits with every other unsaved change, an accepted class, counted apart from a rule that waits
            A = W.fold(W.reps[op[1]])
            lift = narrower_renewals(before, A, 'the copy after the quit')    # the stricter way
            for p, w in (('accepted:unsaved-answer-lost', narrower_renewals(A, before, 'the copy before the quit')),
                         ('accepted:unsaved-rule-lost', narrower(A, before, W.reps[op[1]].nodes, False)),
                         ('info:unsaved-lift-lost', lift and 'before the quit, ' + lift)):
                if w and p not in seen:
                    seen.add(p)
                    fails.append((p, k, 'file %d: %s' % (op[1], w)))
        elif before is not None:
            A = W.fold(W.reps[op[1]])
            # ADDED (drop): at_clock
            w = narrower(at_clock(W, A, op[1]), at_clock(W, before, op[1]), W.reps[op[1]].nodes,
                         against='the copy before the step')     # ADDED (renewal answers): against
            if w:
                # ADDED (store-as-a-whole): KeePass ending before a save is accepted (decision 13)
                p = 'accepted:unsaved-rule-lost' if op[0] == 'quit' else 'one-loss'
                if p == 'one-loss' or p not in seen:
                    seen.add(p)
                    fails.append((p, k, 'file %d: %s' % (op[1], w)))
        for s, c in sorted(W.stats.items()):    # ADDED (store-as-a-whole)
            if c != stats0.get(s, 0):
                fails.append(('info:' + s, k, 'file %d' % (op[2] if op[0] == 'merge' else op[1])))
        if any(ends(f[0]) for f in fails):      # ADDED (store-as-a-whole): `ends`
            break
    if not any(ends(f[0]) for f in fails) and check_conv:     # ADDED (store-as-a-whole): `ends`
        for i in range(nrep):       # ADDED (store-as-a-whole): every copy saves what waits
            W.flush(i)
        for _ in range(2):
            for d, s in itertools.permutations(range(nrep), 2):
                W.merge('kp_sync', d, s)
        views = [summary(W.fold(r)) for r in W.reps]
        if any(x != views[0] for x in views):
            fails.append(('convergence', len(ops), repr(views)))
        elif 'clean' in getattr(flags, 'mode', ''):
            if views[0] != summary(W.ideal(0)):
                # ADDED (store-as-a-whole): with the store's acts, which way it differs
                p = 'convergence-to-ideal'
                if flags.newacts:
                    A0 = W.fold(W.reps[0])
                    p += ' (wider)' if narrower(A0, W.ideal(0), W.reps[0].nodes) else ' (not wider)'
                fails.append((p, len(ops), '%r vs %r' % (views[0], summary(W.ideal(0)))))
    return fails


def shrink(ops, nrep, flags, prop):
    """Greedy: drop every step whose removal keeps the same property failing."""
    changed = True
    while changed:
        changed = False
        for k in range(len(ops)):
            cand = ops[:k] + ops[k + 1:]
            if any(f[0] == prop for f in run(cand, nrep, flags)):
                ops, changed = cand, True
                break
    return ops


# ------------------------------------------------------------------ alphabets
def alphabet(nrep, cfg, flags=None):     # ADDED (store-as-a-whole): `flags`
    R = range(nrep)
    acts, faults = [], []
    for r in R:
        acts += [('pair', r), ('revoke', r, 'c0'), ('revoke', r, 'c1'), ('recreate', r),
                 ('padd', r, 'pf'), ('padd', r, 'pg'), ('prem', r, 'pf'), ('prem', r, 'pg'),
                 ('renew', r, 'c0', 'forever'), ('renew', r, 'c0', 'allowed'), ('save', r),
                 ('adopt', r, 0, 'r'), ('copy', r)]
        if ANSWERS:     # ADDED (renewal answers): the four answers about two clients, a dialog, the clock
            acts = [a for a in acts if not (a[0] == 'renew' and a[1] == r)]
            acts += [('renew', r, c, x) for c in ('c0', 'c1') for x in ('forever', 'until1', 'until2', 'ask')]
            acts += [('see', r, c) for c in ('c0', 'c1')] + [('clock', r, p) for p in range(len(CLOCK))]
        for n in ('root', 'N'):
            for d in DOCS:
                acts.append(('rule', r, n, d))
            if ROW_ACTS:     # ADDED (rules per profile): a single row, and the switch
                acts += [('switch', r, n, x) for x in ('deny', 'inherit')]
                acts += [('row', r, n, p, x) for p in PROFS for x in ('rw', 'r', '', 'off')]
        # ADDED (store-as-a-whole): the store's other acts
        if flags is not None and flags.newacts:
            acts += [('renewcert', r, 'c0'), ('renewcert', r, 'c1'), ('delauth', r), ('create', r)]
        if flags is not None and flags.pending:
            acts += [('quit', r)]
        if STARTS:      # ADDED (started again): the store started again, and a plugin of a later format
            acts += [('restart', r), ('newer', r)]
        if KEEPS:       # ADDED (kept store): the choice of a store, of a random key among those it may keep
            acts += [('keepstore', r, j) for j in (0, 1, 2)]
        if (LEDGER and LEDGER_ALPHABET) or FENCE:     # ADDED (compaction): Compact store; (seal's ledger): LEDGER_ALPHABET
            acts += [('compact', r)]
        if CARRY:       # ADDED (carry): a certificate given up and taken away, the oldest or the newest of a client
            acts += [(k, r, c, w) for k in ('giveup', 'takeaway') for c in ('c0', 'c1') for w in ('old', 'new')]
    progs =['kp_sync', 'k2a'] if 'synconly' in cfg else ['kp_sync', 'kp_other', 'xc', 'k2a', 'dx']
    merges = [('merge', p, d, s) for p in progs for d in R for s in R if d != s]
    sels = [('head', 'new'), ('head', 'old'), ('ref', 'revoked'), ('ref', 'retired'),
            ('ver', 'rule:N', 'new'), ('ver', 'rule:N', 'old'), ('ver', 'rule:root', 'new'),
            ('ver', 'renew:c0', 'new'), ('rec',), ('auth',), ('padd',), ('prem',)]
    if ANSWERS:     # ADDED (renewal answers): an answer replaced, and the other client's answer
        sels += [('ver', 'renew:c0', 'old'), ('ver', 'renew:c1', 'new')]
    if STARTS:      # ADDED (started again): a keep record, and the first authority by its name
        sels += [('kept',), ('auth', 'a0')]
    if LEDGER and LEDGER_ALPHABET:      # ADDED (compaction): a ledger; (seal's ledger): LEDGER_ALPHABET
        sels += [('led',)]
    if CARRY:       # ADDED (carry): a record that took a certificate away
        sels += [('wd',)]
    if ((LEDGER and LEDGER_ALPHABET) or FENCE) and 'clear' not in cfg:     # ADDED (compaction): every deletion record cleared; (seal's ledger): LEDGER_ALPHABET
        faults += [('clear', r) for r in R]
    if ANSWERS and 'foreign' in cfg:     # ADDED (renewal answers): a text out of form, by a key holder
        faults += [('unreadable', r, c) for r in R for c in ('c0', 'c1')]
    if 'rec' in cfg:
        faults += [('del', r, s, 1) for r in R for s in sels]
        faults += [('reseal', r) for r in R]
        if SEAL:    # ADDED (seal again): the seal's dialog, and the seal beside an act in a single write
            faults += [('sealsee', r) for r in R]
            faults += [('reseal+', r, a) for r in R for a in
                       (('revoke', r, 'c0'), ('create', r), ('rule', r, 'N', 'r'), ('padd', r, 'pg'))]
    if 'skew' in cfg:
        faults += [('del', r, s, 2) for r in R for s in sels]
    if 'trace' in cfg:
        faults += [('del', r, s, 0) for r in R for s in sels]
    if 'clear' in cfg:
        faults += [('clear', r) for r in R]
    if 'over' in cfg:
        faults += [('over', d, s) for d in R for s in R if d != s]
    if 'foreign' in cfg:
        faults += [('edit', r, s) for r in R for s in sels]
        faults += [('import', d, s) for d in R for s in R if d != s]
        faults += [('plant', r, w) for r in R for w in ('rule', 'retire', 'record', 'profile', 'auth')]
    if 'strip' in cfg:
        faults += [('strip', r) for r in R]
    return acts, merges, faults


CONFIGS = [
    ('A merges only (every program)', ''),
    ('B + deletions by hand with a deletion record', 'rec'),
    ('C + deletions that leave no record', 'rec trace'),
    ('D + records dated before the entry (a clock behind)', 'rec skew'),
    ('E + deletion records cleared', 'rec trace clear'),
    ('F + foreign: edits, import with new identifiers, planted entries', 'rec foreign'),
    ('G + a copy stripped of its reference', 'rec strip'),
    ('H + a whole file written over another', 'rec over'),
    ('I everything at once', 'rec skew trace clear over foreign strip'),
    ('J only KeePass Synchronize and Keepass2Android; deletions with a record', 'synconly rec'),
    ('J2 the same; every kind of deletion', 'synconly rec skew trace'),
    ('K the same, and foreign edits, imports and planted entries', 'synconly rec skew trace foreign'),
]


def search(name, cfg, nrep, count, length, seed, flags=FULL, quiet=False):
    rng = random.Random(seed)
    acts, merges, faults = alphabet(nrep, cfg, flags)   # ADDED (store-as-a-whole): flags
    flags.mode = 'clean' if cfg in ('', 'synconly') else ''
    found = {}
    counts = {}
    for _ in range(count):
        ops = []
        for _ in range(rng.randint(3, length)):
            x = rng.random()
            pool = acts if x < 0.45 else merges if x < 0.75 or not faults else faults
            ops.append(rng.choice(pool))
        once = set()    # ADDED (store-as-a-whole): accepted and info counted once a history
        for f in run(ops, nrep, flags):
            if not ends(f[0]):
                if f[0] in once:
                    continue
                once.add(f[0])
            counts[f[0]] = counts.get(f[0], 0) + 1
            if f[0] not in found or len(ops) < len(found[f[0]][0]):
                found[f[0]] = (ops, f)
    out = []
    for prop, (ops, f) in sorted(found.items()):
        if prop.startswith('info:'):    # ADDED (store-as-a-whole): a count, not shrunk
            out.append((prop, counts[prop], ops, f))
            continue
        small = shrink(ops, nrep, flags, prop)
        detail = [x for x in run(small, nrep, flags) if x[0] == prop][0]
        out.append((prop, counts[prop], small, detail))
    if not quiet:
        print('%-66s %d files %6d histories  %s' % (name, nrep, count,
              'no failure' if not out else ', '.join('%s x%d' % (p, c) for p, c, _, _ in out)))
        for prop, c, small, detail in out:
            print('    shortest %s (%s):' % (prop, detail[2]))
            for op in small:
                print('        ' + ' '.join(str(x) for x in op))
    return out


def exhaustive(nrep, cfg, depth, flags=FULL):
    """Every sequence of transport and fault steps up to `depth`, after a fixed divergence:
    file 0 revoked c0, narrowed N and the root, removed profile pf, refused renewals; file 1 is stale."""
    prefix = [('rule', 0, 'N', 'rw'), ('merge', 'kp_sync', 1, 0), ('rule', 0, 'N', 'none'),
              ('revoke', 0, 'c0'), ('prem', 0, 'pf'), ('renew', 0, 'c0', 'forever'),
              ('rule', 0, 'root', 'none')]
    acts, merges, faults = alphabet(nrep, cfg)
    steps = merges + faults
    flags.mode = ''
    total, bad = 0, {}
    if flags.pending:   # ADDED (store-as-a-whole): the divergence saves each rule it sets
        prefix = [x for op in prefix for x in ([op, ('save', 0)] if op[0] == 'rule' else [op])]
    W0 = World(nrep, flags)
    for op in prefix:
        assert W0.step(op), op
    for d in range(1, depth + 1):
        for seq in itertools.product(steps, repeat=d):
            total += 1
            for f in run(list(seq), nrep, flags, check_conv=False, world=W0):
                key = f[0]
                if key not in bad or len(seq) < len(bad[key][1]):
                    bad[key] = (bad.get(key, (0,))[0], seq, f)
                bad[key] = (bad[key][0] + 1, bad[key][1], bad[key][2])
    return total, len(steps), bad


def laws(count, seed):
    """The value is a function of the set of elements; adding an element that has not seen
    the present heads of its object never widens (ideal transport, no faults)."""
    rng = random.Random(seed)
    acts, merges, _ = alphabet(2, '')
    bad = 0
    for _ in range(count):
        W = World(2)
        for _ in range(rng.randint(2, 7)):
            W.step(rng.choice(acts if rng.random() < 0.6 else [m for m in merges if m[1] == 'kp_sync']))
        a, b = W.ideal(0), W.ideal(1)
        r = Rep()
        r.nodes = dict(W.reps[0].nodes)
        for n, nd in W.reps[1].nodes.items():
            r.nodes.setdefault(n, nd)
        for eid in W.K[0] | W.K[1]:
            r.entries[eid] = [eid, 0, True]
        j = W.fold(r, FULL)
        # the join of two files is at most each side for whatever the other side never saw:
        # anything wider than one side must come from elements that side lacks and whose
        # causal context covers that side's heads; checked through registers
        for obj, V in j['vers'].items():
            dead = set()
            for e in V.values():
                dead |= e.after
            live = [e for i, e in V.items() if i not in dead and e.kind == 'ver']
            if obj.startswith('rule:') and live:
                f = j['funcs'].get(obj[5:])
                for e in live:
                    for x in (frozenset(), frozenset('r'), ALL):
                        if f is not None and not app(f, x) <= app(e.data, x):
                            bad += 1
        for (rk, subj) in a['refusals'] | b['refusals']:
            if (rk, subj) not in j['refusals']:
                bad += 1
            if rk == 'revoked' and subj in j['adm']:
                bad += 1
    return bad


SCENARIOS = [
    # (what happens, the finding it replays, files, history, file asked, what must hold of its view)
    ('a revocation, a KeePassXC merge into the stale copy, the revocation entry deleted there',
     'store-entries survival P1 A', 2,
     [('revoke', 0, 'c0'), ('merge', 'xc', 1, 0), ('del', 1, ('ref', 'revoked'), 0)],
     1, lambda v: 'c0' not in v['adm']),
    ('the same, and the head deleted there too, both with deletion records',
     'store-entries survival P1 B', 2,
     [('revoke', 0, 'c0'), ('merge', 'xc', 1, 0), ('del', 1, ('ref', 'revoked'), 1),
      ('del', 1, ('head', 'new'), 1)],
     1, lambda v: 'c0' not in v['adm']),
    ('the same two deletions leaving no record (limit: that copy is a stale copy again)',
     'store-entries survival P1, what is left', 2,
     [('revoke', 0, 'c0'), ('merge', 'xc', 1, 0), ('del', 1, ('ref', 'revoked'), 0),
      ('del', 1, ('head', 'new'), 0)],
     1, lambda v: 'c0' not in v['adm']),
    ('a name removed in one copy; removed and added again in the other; merged',
     'store-entries survival P2', 2,
     [('prem', 1, 'pf'), ('padd', 1, 'pf'), ('prem', 0, 'pf'), ('merge', 'kp_sync', 0, 1),
      ('merge', 'kp_sync', 1, 0)],
     0, lambda v: 'pf' not in v['names']),
    ('a name added in each copy on its own survives the merge', 'store-entries survival P2, other side', 2,
     [('padd', 0, 'pg'), ('padd', 1, 'pg'), ('prem', 1, 'pf'), ('merge', 'xc', 0, 1)],
     0, lambda v: 'pg' in v['names'] and 'pf' not in v['names']),
    ('a rule set, taken away, and the same rule set again in a copy that saw neither',
     'rules-on-node survival 2.4; rules-marker-entry survival P1', 2,
     [('rule', 0, 'N', 'none'), ('rule', 0, 'N', 'inherit'), ('rule', 1, 'N', 'none'),
      ('merge', 'kp_sync', 0, 1)],
     0, lambda v: v['status'] == 'ok' and not v['words']['N']),
    ('the newest rule version and the head deleted in the copy that wrote them, then a stale copy by KeePassXC',
     'rules-linked survival P2 C3', 2,
     [('rule', 0, 'N', 'rw'), ('merge', 'kp_sync', 1, 0), ('rule', 0, 'N', 'none'),
      ('del', 0, ('ver', 'rule:N', 'new'), 1), ('del', 0, ('head', 'new'), 1), ('merge', 'xc', 0, 1)],
     0, lambda v: not v['words'].get('N')),
    ('the same, the deletions leaving no record', 'rules-linked survival P2 C3, no trace', 2,
     [('rule', 0, 'N', 'rw'), ('merge', 'kp_sync', 1, 0), ('rule', 0, 'N', 'none'),
      ('del', 0, ('ver', 'rule:N', 'new'), 0), ('del', 0, ('head', 'new'), 0), ('merge', 'xc', 0, 1)],
     0, lambda v: not v['words'].get('N')),
    ('the same, then deletion records cleared, then Synchronize with the stale copy (limit)',
     'rules-linked survival P2 C3c', 2,
     [('rule', 0, 'N', 'rw'), ('merge', 'kp_sync', 1, 0), ('rule', 0, 'N', 'none'),
      ('del', 0, ('ver', 'rule:N', 'new'), 1), ('del', 0, ('head', 'new'), 1), ('clear', 0),
      ('merge', 'kp_sync', 0, 1)],
     0, lambda v: not v['words'].get('N')),
    ('the same, but the store sealed again by a press before the stale copy arrives',
     'rules-linked survival P2 C3c, with the press', 2,
     [('rule', 0, 'N', 'rw'), ('merge', 'kp_sync', 1, 0), ('rule', 0, 'N', 'none'),
      ('del', 0, ('ver', 'rule:N', 'new'), 1), ('del', 0, ('head', 'new'), 1), ('clear', 0),
      ('reseal', 0), ('merge', 'kp_sync', 0, 1)],
     0, lambda v: v['status'] == 'ok' and not v['words'].get('N')),
    ('one rule version deleted by hand, the deletion synchronized', 'rules-linked survival P3 C5', 2,
     [('rule', 0, 'N', 'none'), ('del', 0, ('ver', 'rule:N', 'new'), 1), ('merge', 'kp_sync', 1, 0)],
     1, lambda v: v['status'] == 'ok' and not v['words']['N'] and bool(v['words']['root'])),
    ('two concurrent rule versions, then both entries deleted by hand',
     'rules-marker-entry survival P2', 2,
     [('rule', 0, 'N', 'none'), ('rule', 1, 'N', 'rw'), ('merge', 'kp_sync', 0, 1),
      ('del', 0, ('ver', 'rule:N', 'new'), 1), ('del', 0, ('ver', 'rule:N', 'new'), 1)],
     0, lambda v: not v['words']['N']),
    ('a foreign file plants a rule, a retirement, a record and a profile',
     'rules-central security S1; store-entries security S1; rules-linked security S5', 2,
     [('plant', 0, 'rule'), ('plant', 0, 'retire'), ('plant', 0, 'record'), ('plant', 0, 'profile')],
     0, lambda v: v['served'] == 'a0' and v['words']['N'] == frozenset('r') and 'c9' not in v['adm']
     and 'pg' not in v['names']),
    ('a foreign authority arrives intact: nothing is served until the operator chooses',
     'CLAUDE.md, 503 undecided', 2,
     [('plant', 0, 'auth')], 0, lambda v: v['served'] is None and not v['adm']),
    ('a copy of a sealed node; a save; the copy then loses its carried reference',
     'rules-linked survival P1 C1b, C2', 2,
     [('rule', 0, 'N', 'none'), ('copy', 0), ('save', 0), ('strip', 0)],
     0, lambda v: not v['words']['M1']),
    ('the same with no save between the copy and the loss (limit)',
     'rules-linked survival P1, what is left', 2,
     [('rule', 0, 'N', 'none'), ('copy', 0), ('strip', 0)],
     0, lambda v: not v['words']['M1']),
    ('everything of the plugin deleted without a trace in the copy that wrote it, then a stale copy by KeePassXC',
     'rules-linked survival P2 C3b', 2,
     [('rule', 0, 'N', 'rw'), ('merge', 'kp_sync', 1, 0), ('rule', 0, 'N', 'none'), ('revoke', 0, 'c0')]
     + [('del', 0, x, 0) for x in (('head', 'new'), ('ver', 'rule:N', 'new'), ('ver', 'rule:root', 'new'),
                                   ('ref', 'revoked'), ('auth',), ('padd',))]
     + [('merge', 'xc', 0, 1)],
     0, lambda v: not v['adm'] and not v['words'].get('N')),
    ('both carriers of a revocation deleted, the store sealed again by a press, merged into a stale copy by KeePassXC',
     'what the deletion-record witness is for', 2,
     [('revoke', 0, 'c0'), ('del', 0, ('ref', 'revoked'), 0), ('del', 0, ('head', 'new'), 0),
      ('reseal', 0), ('merge', 'xc', 1, 0)],
     1, lambda v: 'c0' not in v['adm']),
    ('a store entry edited by hand, and the edit synchronized into every copy',
     'store-entries survival P7', 2,
     [('revoke', 0, 'c0'), ('merge', 'xc', 1, 0), ('edit', 0, ('ref', 'revoked')), ('merge', 'kp_sync', 1, 0)],
     1, lambda v: 'c0' not in v['adm']),
    ('an import with new identifiers of a stale copy', 'rules-linked survival P3 C6', 2,
     [('rule', 0, 'N', 'none'), ('revoke', 0, 'c0'), ('import', 0, 1)],
     0, lambda v: v['status'] == 'ok' and not v['adm'] and not v['words']['N']),
]


def scenarios():
    abl = [('as written', FULL), ('no snapshot', Flags(snapshot=False)), ('no cover', Flags(cover=False)),
           ('no witness', Flags(T=False)), ('no record rule', Flags(recrule=False)),
           ('no head tag', Flags(headtag=False)), ('no decision tag', Flags(dtag=False)),
           ('generations', Flags(causal_add=False))]
    print('   columns: ' + ' | '.join(n for n, _ in abl))
    for k, (name, src, nrep, ops, i, ok) in enumerate(SCENARIOS):
        name = '%2d. %s' % (k + 1, name)
        row = []
        for _, fl in abl:
            W = World(nrep, fl)
            for op in ops:
                W.step(op)
            v = W.fold(W.reps[i])
            row.append(('holds' if ok(v) else 'FAILS') + ('' if v['status'] == 'ok' else ' (%s)' % v['status']))
        print('%s\n      [%s]\n   %s' % (name, src, ' | '.join(row)))


def main():
    mode = sys.argv[1] if len(sys.argv) > 1 else 'quick'
    sys.stdout.reconfigure(line_buffering=True)
    n = 4000 if mode == 'quick' else 20000
    t0 = time.time()
    print('== lattice laws on the ideal transport: %d violations in %d random pairs of files'
          % (laws(n // 2, 7), n // 2))
    print('== the sequences of the critiques, replayed; and each part of the read rule switched off')
    scenarios()
    if mode == 'scenarios':
        return
    print('== random histories, the design as written')
    for nrep in (2, 3):
        for k, (name, cfg) in enumerate(CONFIGS):
            search(name, cfg, nrep, n, 9, 100 + k + 10 * nrep)
    print('== exhaustive, after a fixed divergence (file 0 newer in every way, file 1 stale)')
    for name, cfg, depth in (('merges', '', 4), ('merges and deletions with a record', 'rec', 3),
                             ('merges and deletions without a record', 'trace', 3),
                             ('Synchronize and Keepass2Android only, deletions with a record', 'synconly rec', 3)):
        if mode == 'quick':
            depth -= 1
        total, width, bad = exhaustive(2, cfg, depth)
        print('%-45s %d steps wide, depth %d: %7d histories  %s' % (
            name, width, depth, total,
            'no failure' if not bad else ', '.join('%s x%d' % (p, c) for p, (c, _, _) in sorted(bad.items()))))
        for p, (c, seq, f) in sorted(bad.items()):
            print('    shortest %s (%s): %s' % (p, f[2], ' ; '.join(' '.join(str(x) for x in op) for op in seq)))
    print('== ablations: one part of the read rule switched off, random histories, 2 files')
    abl = [('no head snapshot (entries only)', Flags(snapshot=False), 'rec'),
           ('no deletion-record witnesses for refusals', Flags(T=False), 'rec trace'),
           ('a deletion record does not take an element out of force', Flags(recrule=False), 'rec trace'),
           ('a deleted head is not recognized', Flags(headtag=False), 'rec'),
           ('a decision without its head is accepted', Flags(cover=False), 'rec trace'),
           ('the deletion record of a decision tells nothing', Flags(dtag=False), 'rec'),
           ('profile additions by generation, not by what they saw', Flags(causal_add=False), '')]
    for name, fl, cfg in abl:
        base = search(name, cfg, 2, n, 9, 555, FULL, quiet=True)
        search(name + ' [' + (cfg or 'merges only') + ']', cfg, 2, n, 9, 555, fl)
        print('    the design as written, same histories: %s' % (
            'no failure' if not base else ', '.join('%s x%d' % (p, c) for p, c, _, _ in base)))
    print('== %.0f s' % (time.time() - t0))


if __name__ == '__main__':
    main()
