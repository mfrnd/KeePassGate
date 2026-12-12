"""The recommended store's records as real entries: what store.py writes, read.py reads.

An element of the model becomes an ordinary entry in the plugin's group (design 3.2): `KPG.Kind`,
`KPG.Data` as one flat JSON object of strings, `KPG.Mac` an HMAC-SHA256 under the store key over the
kind, a line feed, the data and, for a head, every `KPG.S.` string by name in ordinal order. The
identifier is 3 bytes of the kind's keyed tag, 5 bytes of a keyed hash of what the element is about,
2 bytes of height and the first 6 bytes of the MAC. Lists (`after`, `profiles`) are space-separated
identifiers or names inside a string, as the design writes them. A revocation is about the client's
key (change 5); a retirement that carries the store key holds it in a protected `KPG.Data`
(change 6); the authority's document holds the store key, protected. Nothing is written on a user's
node (decision 11).

The store keys are invented: SHA-256 of a fixed text and the model's key label.
"""
import hashlib
import hmac
import json

KINDS = ('authority', 'retired', 'revoked', 'client', 'profile', 'removed', 'version', 'head')


def keybytes(label):
    k = hashlib.sha256(('kpg-store-as-a-whole/store-key/' + label).encode()).digest()
    KEYLABEL[k] = label     # ADDED (started again): each key written, to the model's label
    return k


# ADDED (started again): the keep record and the version record of STORE.md 649 and 650, as kinds of
# their own, read only where the configuration adds them to KINDS (STARTED). A key's name is the
# HMAC-SHA256 under that key over the three characters `key`, as 64 lowercase hexadecimal characters;
# a keep record is about `key:` and the name of the key it names; a version record, in the product's
# form, holds `format` and `plugin`, is about `format:` and its number, and carries the number in its
# identifier where a summary entry carries its height.
KEYLABEL = {}
STARTED = ('kept', 'format')
PLUGIN = {1: '0.3.0', 2: '0.4.0', 3: '0.5.0'}     # the plugin that writes each format; ADDED (bins, format 2): 3


def keyname(key):
    """ADDED (started again): the name of a store key."""
    return hm(key, 'key').hex()


def hm(key, text):
    return hmac.new(key, text.encode('utf-8'), hashlib.sha256).digest()


def tag(key, kind):
    return hm(key, 'tag\n' + kind)[:3].hex()


def subject_hash(key, subject):
    return hm(key, 'subject\n' + subject)[:5].hex()


def mac(key, kind, data, extra):
    text = kind + '\n' + data + ''.join('\n%s\n%s' % (n, extra[n]) for n in sorted(extra))
    return hm(key, text).hex()


# ADDED (rules per profile): the identifier of a row's version. 'pair', the form run: the subject
# hash over the object, the node and the profile together. 'split', the form measured beside it for
# the cost of a deletion record (rows.py, the part `dels`): the subject hash over the node's rule
# alone, 'rule:<node>', and the two bytes of the height, which are 0 for a version, a keyed tag of
# the profile's name.
ID_FORM = 'pair'
# ADDED (tag label): what the tag of a profile's name is keyed over, before a line feed and the
# name. It was 'profile', which is also the label of the check of a record of kind `profile`
# (`mac`). 'name' is the name of no kind and of nothing else keyed under a store key here: the
# check under each kind's name, 'tag' for a kind's tag, 'subject' for a subject's hash and 'key'
# for a key's name.
PROFILE_TAG_LABEL = 'name'


def profile_tag(key, name):
    return hm(key, PROFILE_TAG_LABEL + '\n' + name)[:2].hex()     # ADDED (tag label): the label


def ident(key, kind, subject, height, m):
    if ID_FORM == 'split' and kind == 'version' and subject.startswith('rule:') and '/' in subject:
        node, _, p = subject.partition('/')         # ADDED (rules per profile)
        return tag(key, kind) + subject_hash(key, node) + profile_tag(key, p) + m[:12]
    return tag(key, kind) + subject_hash(key, subject) + int(height).to_bytes(2, 'big').hex() + m[:12]


def dumps(d):
    return json.dumps(d, sort_keys=True, separators=(',', ':'), ensure_ascii=False)


def subject_of(kind, d):
    """What an element is about, from its data: the keyed hash in its identifier is over this."""
    if kind in ('authority',):
        return 'authority:' + d['id']
    if kind == 'retired':
        return 'authority:' + d['authority']
    if kind in ('revoked', 'client'):
        return 'client:' + d['client']
    if kind in ('profile', 'removed'):
        return 'profile:' + d['name']
    if kind == 'version':
        return d['object']
    if kind == 'head':
        return 'store'
    if kind == 'kept':      # ADDED (started again)
        return 'key:' + d['key']
    if kind == 'format':    # ADDED (started again)
        return 'format:' + d['format']
    if kind == 'replaced':  # ADDED (compaction): the ledger tells of this store and nothing more
        return 'store'
    if kind == 'withdrawn':     # ADDED (carry): a certificate taken away, STORE.md 648, about its certificate
        return 'certificate:' + d['certificate']
    raise ValueError(kind)


# ADDED (carry): the statements of certificates taken away, STORE.md 648 and drop-plan PLAN-DROP 2.1. A record of
# kind `withdrawn` holds `certificate`, `renewed` (admission keys separated by single spaces, sorted, empty where it
# names none) and, where the statement holds an origin, `from`; an admission renewed from another holds `from`; a summary
# entry restates a statement by an item of kind `withdrawn` holding the record's identifier as `id` and the same
# members text for text; a ledger carries statements in strings `KPG.W.nnnn` of its own, numbered from
# `KPG.W.0001`, each a flat JSON object whose names are statement identifiers and whose values are arrays of
# strings, the certificate, `renewed` and, where the statement holds an origin, `from`, packed in ascending order of
# identifier across the whole record, each string at most LEDGER_STRING characters. The kind is read only where the
# configuration adds it to KINDS (bridge.carry()).
WITHDRAWN = 'withdrawn'


def statement_fields(s):
    """ADDED (carry): the members of a model statement (identifier, certificate, renewed, from, notAfter) as the
    file holds them, the certificate and every key as cert_hex writes them."""
    m = {'certificate': cert_hex(s[1]), 'renewed': ' '.join(sorted(cert_hex(x) for x in s[2]))}
    if s[3]:
        m['from'] = cert_hex(s[3])
    return m


def statement_members(enc, s):
    """ADDED (carry): a model statement as an item or a ledger holds it: its identifier and its members."""
    return enc.u(s[0]), statement_fields(s)


def carried_strings(statements):
    """ADDED (carry): a ledger's `KPG.W` strings over its statements, [(identifier, members)]."""
    out, cur, size = {}, {}, 2
    for u, m in sorted(statements):
        val = [m['certificate'], m['renewed']] + ([m['from']] if 'from' in m else [])
        piece = len(dumps({u: val})) - 2 + (1 if cur else 0)
        if cur and size + piece > LEDGER_STRING:
            out['KPG.W.%04d' % (len(out) + 1)] = dumps(cur)
            cur, size = {}, 2
            piece = len(dumps({u: val})) - 2
        cur[u] = val
        size += piece
    if cur:
        out['KPG.W.%04d' % (len(out) + 1)] = dumps(cur)
    return out


# ADDED (compaction): the ledger of replaced entries, PLAN 2.1 of the compaction, a kind of its own read only
# where the configuration adds it to KINDS. `KPG.Data` holds `v` and `nonce`; its strings `KPG.S.nnnn`,
# numbered from `KPG.S.0001`, each hold identifiers ascending by ordinal across the whole record, separated
# by single spaces, at most LEDGER_STRING characters a string.
LEDGER_KIND = 'replaced'
LEDGER_STRING = 262144
LEDGER_PER = (LEDGER_STRING + 1) // 33      # identifiers a string holds: 7,943


def ledger_strings(ids):
    """ADDED (compaction): a ledger's strings over its identifiers."""
    ids = sorted(ids)
    out = {}
    for k in range(0, len(ids), LEDGER_PER):
        out['KPG.S.%04d' % (k // LEDGER_PER + 1)] = ' '.join(ids[k:k + LEDGER_PER])
    return out


PROFS = ('pf', 'pg')    # ADDED (copies extended): the profiles a rule may name
LETTERS = 'rw'          # ADDED (owed forms): the letters a row's version may hold
# ADDED (S34 forms): the texts of `S34-DESIGN.md` 2.2 and 2.3, with the probe's letters. 'seen': a
# rule taken off is 'off:' and the letters that arrived ('off:' alone, nothing), or 'off:deny'; the
# switch inheriting is 'sw:inherit' and, for each profile something arrived for, ' pf=rw'. 'above':
# a rule taken off is 'off:@' and the identifiers named, separated by commas, or 'off:deny'; the
# switch inheriting is 'sw:inherit' and, for each profile with a version above, ' pf=@' and its
# identifiers. The design puts the identifiers in a member `above`; the probe keeps them in `doc`,
# which its summary items restate whole as well.
DEP = None


# ADDED (renewal answers): the certificates and client keys of the model, `c0` and `c0.1`, written as
# the product writes them: each certificate as 64 lowercase hexadecimal characters, the SHA-256 of a
# fixed text and its name, and a client's key as its first certificate's, as the product's client key
# is the digest of the certificate the client paired with. Off, the model's names as they are.
HEX = False
NAMES = {}      # each hexadecimal name written, to the model's name


def cert_hex(name):
    """ADDED (renewal answers): a certificate's name, or a client's key, as the file holds it."""
    if not HEX:
        return name
    h = hashlib.sha256(('kpg-store-as-a-whole/certificate/' + name).encode()).hexdigest()
    NAMES[h] = name
    return h


def rec_doc(rec, uid=None):
    """ADDED (S34 forms): a record of a rule taken off, as text."""
    if rec[0] == 'deny':
        return 'deny'
    if rec[0] == 's':
        return ''.join(sorted(rec[1]))
    return '@' + ','.join(sorted(uid(i) if uid else i for i in rec[1]))


def doc(f, uid=None):       # ADDED (S34 forms): `uid`, an element's identifier on the file
    # ADDED (rules per profile): a row's version: 'row:<letters>' (an empty rule is 'row:'), 'off:'
    # the rule taken off, 'void:' a version holding nothing of its own, 'cut:<letters>' letters
    # granted and the rule taken off together; a switch's version: 'sw:deny' or 'sw:inherit'
    if f[0] == 'ans':   # ADDED (renewal answers): an answer's text, as the model holds it
        return f[1]
    if f[0] == 'rows':
        if f[1] is None:
            if f[2] and len(f) > 3 and DEP is not None:     # ADDED (S34 forms): a written version's record
                return 'off:' + '|'.join(sorted(rec_doc(r, uid) for r in f[3]))
            return 'off:' if f[2] else 'void:'
        return ('cut:' if f[2] else 'row:') + ''.join(sorted(f[1]))
    if f[0] == 'sws':
        if len(f) > 2 and DEP is not None:      # ADDED (S34 forms): the switch's record
            out = []
            for r in sorted(f[2], key=repr):
                if r[0] == 's':
                    per = {}
                    for x in r[1]:
                        p, w = x.split('.')
                        per.setdefault(p, []).append(w)
                    out.append(''.join(' %s=%s' % (p, ''.join(sorted(per[p]))) for p in sorted(per)))
                else:
                    out.append(''.join(' %s=@%s' % (p, ','.join(sorted(uid(i) if uid else i for i in ids)))
                                       for p, ids in sorted(r[1])))
            return 'sw:' + '/'.join(sorted(f[1])) + '|'.join(out)
        return 'sw:' + '/'.join(sorted(f[1]))
    if f[0] == 'pp':    # ADDED (copies extended): 'pp:pf=rw,pg=', a profile left out inheriting
        named = [p for p in PROFS if not any(x.startswith(p + '.') for x in f[2])]
        return 'pp:' + ','.join('%s=%s' % (p, ''.join(sorted(x[-1] for x in f[1] if x.startswith(p + '.'))))
                                for p in named)
    return '%s:%s' % (f[0], ''.join(sorted(f[1])))


def undoc(s):
    k, w = s.split(':', 1)
    if k == 'off' and DEP is not None:      # ADDED (S34 forms): what a rule taken off recorded
        if w == 'deny':
            return ('rows', None, True, frozenset([('deny',)]))
        if DEP == 'above':
            if not w.startswith('@'):
                raise ValueError(s)
            return ('rows', None, True, frozenset([('a', frozenset(x for x in w[1:].split(',') if x))]))
        if not set(w) <= set(LETTERS):
            raise ValueError(s)
        return ('rows', None, True, frozenset([('s', frozenset(w))]))
    if k == 'sw' and DEP is not None and w.split(' ')[0] == 'inherit':     # ADDED (S34 forms)
        items = w.split(' ')[1:]
        if DEP == 'seen':
            letters = set()
            for x in items:
                p, ws = x.split('=')
                if not ws or not set(ws) <= set(LETTERS):
                    raise ValueError(s)
                letters |= set(p + '.' + c for c in ws)
            return ('sws', frozenset(['inherit']), frozenset([('s', frozenset(letters))]))
        pairs = []
        for x in items:
            p, ids = x.split('=')
            if not ids.startswith('@'):
                raise ValueError(s)
            pairs.append((p, frozenset(i for i in ids[1:].split(',') if i)))
        return ('sws', frozenset(['inherit']), frozenset([('a', frozenset(pairs))]))
    if k in ('row', 'cut', 'off', 'void'):      # ADDED (rules per profile)
        if not set(w) <= set(LETTERS) or (k in ('off', 'void') and w):     # ADDED (owed forms): LETTERS
            raise ValueError(s)
        if k == 'off':
            return ('rows', None, True)
        if k == 'void':
            return ('rows', None, False)
        return ('rows', frozenset(w), k == 'cut')
    if k == 'sw':       # ADDED (rules per profile)
        vals = frozenset(w.split('/'))
        if not vals or not vals <= {'deny', 'inherit'}:
            raise ValueError(s)
        return ('sws', vals)
    if k == 'pp':       # ADDED (copies extended)
        named = dict(part.split('=') for part in w.split(',')) if w else {}
        if not set(named) <= set(PROFS) or not all(set(x) <= set('rw') for x in named.values()):
            raise ValueError(s)
        return ('pp', frozenset(p + '.' + v for p, x in named.items() for v in x),
                frozenset(p + '.' + v for p in PROFS if p not in named for v in 'rw'))
    if k not in ('const', 'cap') or not set(w) <= set('rw'):
        raise ValueError(s)
    return (k, frozenset(w))


class Encoder:
    """Model elements as entries. `nodes` maps the model's node names to real identifiers."""

    def __init__(self, W, nodes):
        self.W, self.nodes = W, nodes
        self.uuid, self.eid = {}, {}

    def obj(self, o):
        if o.startswith('rule:'):
            n = o[5:]
            # ADDED (rules per profile): 'rule:<node>/<profile>', a row; the node mapped, the
            # profile's name as it is
            n, sep, p = n.partition('/')
            return 'rule:' + self.nodes.get(n, n) + sep + p
        if o.startswith('sw:'):     # ADDED (rules per profile): the node's switch
            n = o[3:]
            return 'switch:' + self.nodes.get(n, n)
        if o.startswith('renew:'):  # ADDED (renewal answers): the client's key as the file holds it
            return 'renew:' + cert_hex(o[6:])
        return o

    def key(self, e):
        return keybytes(e.key)

    def u(self, eid):
        if eid not in self.uuid:
            self.entry(eid)
        return self.uuid[eid]

    def entry(self, eid):
        """(uuid, title, {name: value}, protected names)."""
        W = self.W
        e = W.EL[eid]
        key = self.key(e)
        nonce = hashlib.sha256(('nonce/' + eid).encode()).hexdigest()[:32]
        extra, prot, height = {}, set(), 0
        if e.kind == 'auth':
            kind, d = 'authority', {'v': '2', 'id': e.obj, 'storeKey': key.hex(), 'nonce': nonce}
            prot.add('KPG.Data')
        elif e.kind == 'ref' and e.data[0] == 'revoked':
            from crdt_model import ckey
            # ADDED (renewal answers): cert_hex
            kind, d = 'revoked', {'v': '2', 'certificate': cert_hex(e.data[1]), 'client': cert_hex(ckey(e.data[1])),
                                  'nonce': nonce}
        elif e.kind == 'ref':
            kind, d = 'retired', {'v': '2', 'authority': e.data[1], 'nonce': nonce}
            if e.carry:
                d['storeKey'] = keybytes(e.carry).hex()
                prot.add('KPG.Data')
        elif e.kind == 'rec':
            from crdt_model import ckey
            kind, d = 'client', {'v': '2', 'certificate': cert_hex(e.obj), 'client': cert_hex(ckey(e.obj)),
                                 'issuer': e.data[0], 'profiles': ' '.join(sorted(e.data[1])),
                                 'nonce': nonce}     # ADDED (renewal answers): cert_hex
            if getattr(e, 'frm', None):     # ADDED (carry): the certificate it was renewed from
                d['from'] = cert_hex(e.frm)
        elif e.kind == 'wd':        # ADDED (carry): a certificate taken away
            kind, d = WITHDRAWN, dict(statement_fields((eid, e.obj, e.ren, e.frm, e.na)), v='2', nonce=nonce)
        elif e.kind == 'padd':
            kind, d = 'profile', {'v': '2', 'name': e.obj, 'after': ' '.join(sorted(self.u(x) for x in e.after)),
                                  'nonce': nonce}
        elif e.kind == 'prem':
            kind, d = 'removed', {'v': '2', 'name': e.obj, 'nonce': nonce}
        elif e.kind == 'ver':
            kind, d = 'version', {'v': '2', 'object': self.obj(e.obj), 'after': ' '.join(sorted(self.u(x) for x in e.after)),
                                  'doc': doc(e.data, self.u), 'nonce': nonce}     # ADDED (S34 forms): self.u
            if getattr(e, 'lost', None):    # ADDED (lost settled): `lost`, absent where empty
                d['lost'] = ' '.join(sorted(self.u(x) for x in e.lost))
        elif e.kind == 'head':
            height = e.height
            kind, d = 'head', {'v': '2', 'height': str(e.height), 'after': ' '.join(sorted(self.u(x) for x in e.after)),
                               'nonce': nonce}
            items = []
            for t in sorted(e.data['ref']):
                # ADDED (renewal answers): cert_hex
                items.append({'kind': 'revoked', 'client': cert_hex(t[1])} if t[0] == 'revoked'
                             else {'kind': 'retired', 'authority': t[1]})
            for (n, pid) in sorted(e.data['prem']):
                items.append({'kind': 'removed', 'name': n, 'id': self.u(pid)})
            for vid in sorted(e.data['regs']):
                v = W.EL[vid]
                items.append({'kind': 'version', 'id': self.u(vid), 'object': self.obj(v.obj),
                              'after': ' '.join(sorted(self.u(x) for x in v.after)), 'doc': doc(v.data, self.u)})     # ADDED (S34 forms): self.u
                if getattr(v, 'lost', None):    # ADDED (lost settled): the item restates `lost` as well
                    items[-1]['lost'] = ' '.join(sorted(self.u(x) for x in v.lost))
            # ADDED (copies extended): the copies a Seal again acknowledged, by the identifier
            # each copy's content gives
            for cid in sorted(e.data.get('ack', ())):
                items.append({'kind': 'copy', 'id': cid})
            # ADDED (started again): the keep records restated, each with its `after`, and the format
            for x, a in sorted(e.data.get('kept', ()), key=lambda p: p[0]):
                items.append({'kind': 'kept', 'id': self.u(x), 'key': keyname(keybytes(W.EL[x].obj)),
                              'after': ' '.join(sorted(self.u(y) for y in a))})
            if 'fmt' in e.data:
                items.append({'format': str(e.data['fmt']), 'kind': 'format', 'plugin': PLUGIN[e.data['fmt']]})
            # ADDED (seal restates): a decision whose subject the file does not name, restated by the
            # identifier of its deletion record, or by that identifier's keyed tag and subject hash,
            # each with its kind and no subject
            for x in sorted(e.data.get('refid', ())):
                r = W.EL[x]
                items.append({'id': self.u(x), 'kind': 'removed' if r.kind == 'prem' else r.data[0]})
            for t in sorted(e.data.get('refsub', ())):
                about = 'client:' + cert_hex(t[1]) if t[0] == 'revoked' else 'authority:' + t[1]
                items.append({'hash': tag(key, t[0]) + subject_hash(key, about), 'kind': t[0]})
            for s in sorted(e.data.get('wd', ()), key=lambda s: s[0]):     # ADDED (carry): each statement restated
                u_, m = statement_members(self, s)
                items.append(dict(m, id=u_, kind=WITHDRAWN))
            for k, it in enumerate(sorted(items, key=dumps)):
                extra['KPG.S.%04d' % (k + 1)] = dumps(it)
        elif e.kind == 'kept':      # ADDED (started again): a keep record, naming a key by its name
            kind, d = 'kept', {'v': '2', 'key': keyname(keybytes(e.obj)),
                               'after': ' '.join(sorted(self.u(x) for x in e.after)), 'nonce': nonce}
        elif e.kind == 'fmt':       # ADDED (started again): a version record
            kind, d = 'format', {'v': '2', 'format': str(e.data), 'plugin': PLUGIN[e.data], 'nonce': nonce}
            height = e.data
        elif e.kind == 'led':       # ADDED (compaction): a ledger, its names in strings of their own
            kind, d = LEDGER_KIND, {'v': '2', 'nonce': nonce}
            extra = ledger_strings(self.u(x) for x in e.after)
            if e.data and e.data.get('wd'):     # ADDED (carry): the statements it carries
                extra.update(carried_strings([statement_members(self, s) for s in e.data['wd']]))
        else:
            raise ValueError(e.kind)
        data = dumps(d)
        m = mac(key, kind, data, extra)
        u = ident(key, kind, subject_of(kind, d), height, m)
        strings = {'KPG.Kind': kind, 'KPG.Data': data, 'KPG.Mac': m}
        strings.update(extra)
        self.uuid[eid], self.eid[u] = u, eid
        return u, 'KPG %s %s' % (kind, u[:8]), strings, prot
