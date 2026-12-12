"""ADDED (bins): the recycle bin as a record of the store, review 4's T049, on real files.

Run:  uv run --no-project python -I -X utf8 bins.py PART

A database keeps a single `RecycleBinUuid`. Two copies that each made a first bin before they are merged
hold two bins, and a merge keeps a single bin: the other is an ordinary group from then on, holding what
was deleted into it. These parts measure which bin each program keeps (measurement 1 of
`papers/ground/measured-bins.md`), then the design that records every bin the plugin sees in the store
(measurements 2 to 4), and the rest of the store with the new kind (measurement 6).

Parts:
  stamps    whether a program stamps `RecycleBinChanged` when it makes a database's first bin: KeePass
            2.62's own `MainForm.EnsureRecycleBin`, the step of the main window's delete that makes the
            bin, called by reflection with no window (Store.cs `kpensure`); the imitation of the whole
            delete that the other parts use (Store.cs `kpdel`) with and without a stamp; and
            `keepassxc-cli rm` in 2.4.2, 2.6.6, 2.7.12 and 2.8.0, each on a database that never had a bin
  programs  two copies of a database, merged: KeePassLib's five methods in both directions, Synchronize
            writing the merged database to both files as KeePass's window does, and `keepassxc-cli merge
            -s` in the four releases in both directions; for each, which group `RecycleBinUuid` names in
            every file the merge wrote, with `RecycleBinChanged`, and where each copy's bin went and what
            it holds. Four series: each copy making its own first bin by KeePass or by KeePassXC 2.8.0
            (four pairs of makers); a single copy making a first bin; a bin made with the store, both copies
            deleting into it; and that bin deleted for good in a single copy, then a new bin made there
  design    the design over real files: the store of bridge.compaction() on both copies, a bin recorded
            at a write of the plugin's own as a version of the object `bin:<group>` out of reach (read.py
            with BINS), the sequences of measurements 2 to 4 (bin_runs.py `cells`), then every merge of
            `programs` in both directions, then a write of the plugin's own in each file; for each file the
            merge wrote, which group is the bin, what the store holds of each group that was a bin, and
            which entry deleted into such a group the API reaches. With the design's second item and without it
  parts     the other parts of the store with the new kind, measurement 6: a summary entry restating
            the record, the record deleted by hand with and without a deletion record and Seal again after,
            the record edited and read by its history, Compact store keeping it, a bin and a release that
            neither saw meeting, and a plugin that knows no object of type `bin` reading the store

Every database is invented: password "test", the tree of Store.cs `new` without its bin, two operator's
entries `NA` and `NB` in the group General. Nothing here shows a window.
"""
import copy
import os
import shutil
import sys
import time

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import kp

WORK = os.path.join(kp.FAMILY, 'work', 'bn-programs')
TREE = 'ab112233445566778899aabbccddeeff'
SUFFIX = '5a17c0de00000001'
NA = 'a1' + '00' * 15
NB = 'b1' + '00' * 15
METHODS = ('Synchronize', 'OverwriteIfNewer', 'OverwriteExisting', 'KeepExisting', 'CreateNewUuids')
RELEASES = ('2.4.2', '2.6.6', '2.7.12', '2.8.0')
MAKER_XC = '2.8.0'
T_A, T_B = 100, 200     # the moments KeePassLib's deletes are dated at, from T0
T0_EPOCH = 1767225600   # Store.cs T0, 2026-01-01 00:00:00 UTC, in seconds from 1970
TRASH = 43              # PwIcon.TrashBin, the icon both programs give a bin they make


def bins(host, path):
    """Store.cs `bins`: {'enabled', 'bin', 'changed', 'groups': {uuid: (parent, name, icon, [titles])}}."""
    out = {'groups': {}}
    for line in host.run('bins', path).split('\n'):
        p = line.split('\t')
        if p[0] == 'B':
            out['enabled'], out['bin'], out['changed'] = p[1] == '1', (None if p[2] == '-' else p[2]), int(p[3])
        elif p[0] == 'G':
            out['groups'][p[1]] = (p[2], kp.unb64(p[3]), int(p[4]), [kp.unb64(x) for x in p[5:]])
    return out


def fresh(path):
    if os.path.exists(path):
        os.remove(path)


def base(host, path, with_bin=False):
    """A database with no bin, or with the single bin a store's Create would make, and NA and NB in General."""
    fresh(path)
    host.run('new', path, SUFFIX, 'fast', TREE)
    if not with_bin:
        host.run('nobin', path)
    host.run('adduser', path, NA, 'NA', 'General', 10)
    host.run('adduser', path, NB, 'NB', 'General', 10)


def xc_rm(version, path, title):
    """keepassxc-cli rm: an entry deleted by KeePassXC, into its bin where the database keeps a bin."""
    import subprocess
    # ADDED (bins on the phones): the password Store.cs is given, "test" unless the environment
    # names a password
    pw = os.environ.get('KPG_STORE_PASSWORD', 'test')
    p = subprocess.run([kp.XC[version], 'rm', path, '/General/' + title], input=pw + '\n', capture_output=True,
                       text=True, creationflags=kp.NOWIN, cwd=os.path.dirname(path), timeout=600, check=False)
    return p.returncode, (p.stdout + p.stderr).strip()


def make_bin(host, maker, path, entry, title, t, stamp):
    """The first delete in a copy, by KeePass (the window's delete as Store.cs imitates it) or KeePassXC."""
    if maker == 'kp':
        r = host.run('kpdel', path, entry, t, '1' if stamp else '0')
        return r
    code, text = xc_rm(MAKER_XC, path, title)
    if code != 0:
        raise RuntimeError('rm: ' + text)
    return 'xc'


def when(changed, marks):
    """A moment of RecycleBinChanged as a label: T0, a moment named in `marks`, or 'later'."""
    for name, t in marks:
        if changed == t:
            return name
    return 'T0' if changed == 0 else ('later' if changed > 0 else 'earlier')


def label_of(uuid, known):
    if uuid is None:
        return '-'
    return known.get(uuid, '?')


def describe(info, known, marks):
    """`bin <label> changed <moment>` and where each bin of either copy went, with what it holds."""
    named = label_of(info['bin'], known)
    if info['bin'] is not None and info['bin'] not in info['groups']:
        named += ' (absent)'
    parts = ['bin {} changed {}'.format(named, when(info['changed'], marks))]
    seen = []
    for u, (parent, name, icon, titles) in sorted(info['groups'].items(), key=lambda x: known.get(x[0], 'z' + x[0])):
        lab = known.get(u)
        if lab is None and icon == TRASH and ('NA' in titles or 'NB' in titles):
            # a group under a new identifier that holds what a copy deleted: the copy of that copy's bin
            # (KeePassXC names its bin in the language of its interface, so the icon marks it here)
            lab = ('a' if 'NA' in titles else 'b') + "'"
        if lab is None:
            continue
        where = 'the bin' if u == info['bin'] else 'a group'
        seen.append('{} {} holding {}'.format(lab, where, ','.join(sorted(titles)) or 'nothing'))
    for lab in sorted(set(known.values()) - {known.get(u) for u in info['groups']}):
        seen.append(f'{lab} gone')
    return parts[0] + '; ' + '; '.join(seen)


def part_stamps(host):
    work = os.path.join(kp.FAMILY, 'work', 'bn-stamps')
    os.makedirs(work, exist_ok=True)
    print('Whether a program stamps RecycleBinChanged when it makes a first bin; the database\'s own moment is T0.')
    f = os.path.join(work, 'stamp.kdbx')
    # KeePass's own step of the window's delete that makes the bin, MainForm.EnsureRecycleBin, by reflection
    # (Store.cs kpensure): with no bin, again with the bin it made, and with a bin deleted for good
    base(host, f, False)
    seen = {}

    def ensure(label):
        # 'group [made] named group icon N changed S -> S', the identifiers as letters in order of appearance
        p = host.run('kpensure', f).split(' ')
        for k in (0, p.index('named') + 1):
            if p[k] != '-':
                p[k] = seen.setdefault(p[k], 'group ' + LETTERS[len(seen)])
        print('KeePass 2.62 MainForm.EnsureRecycleBin, {}: {}'.format(label, ' '.join(p)))
    ensure('no bin')
    ensure('again')
    host.run('kppurge', f, 400)
    ensure('the bin deleted for good')
    for stamp in (0, 1):
        base(host, f)
        host.run('kpdel', f, NA, 300, str(stamp))
        info = bins(host, f)
        print(f'KeePassLib, the window\'s delete imitated with stamp {stamp}: bin made, RecycleBinChanged '
              f'{when(info["changed"], [("the delete", 300)])}')
    for v in RELEASES:
        base(host, f)
        t0 = int(time.time()) - T0_EPOCH
        code, _text = xc_rm(v, f, 'NA')
        t1 = int(time.time()) - T0_EPOCH + 1
        info = bins(host, f)
        made = info['bin'] is not None and info['bin'] in info['groups'] and 'NA' in info['groups'][info['bin']][3]
        moment = 'T0' if info['changed'] == 0 else ('the moment of the rm' if t0 <= info['changed'] <= t1 else 'other')
        print(f'keepassxc-cli {v} rm: exit {code}, NA in a bin it made: {"yes" if made else "no"}, '
              f'RecycleBinChanged {moment}')


SERIES = (
    ('apart', ('Two copies of a database that never had a bin, each making its own first bin: A deletes NA into '
              'bin a, B deletes NB into bin b; the maker named first is A\'s.'),
     [('kp', 'kp'), ('kp', 'xc'), ('xc', 'kp'), ('xc', 'xc')]),
    ('one', ('Two copies of a database that never had a bin, A alone making a first bin a by deleting NA; B keeps no '
            'bin.'), [('kp', None), ('xc', None)]),
    ('store', 'With a bin made with the store: the base holds bin 0, A deletes NA into it, B deletes NB.',
     [('kp', 'kp'), ('xc', 'xc')]),
    ('gone', ('The base holds bin 0. A deletes NA into it by KeePass and deletes the bin for good (RecycleBinUuid '
             'left naming it); B deletes NB into it. Then, second row, A deletes NB as well, into a new bin a.'),
     [('purge', 'kp'), ('purge-new', 'kp')]),
)


def first(host, maker, path):
    """What a copy does before the merge in a series: a delete making or filling a bin, or the purges."""
    if maker is None:
        return
    if maker in ('purge', 'purge-new'):
        make_bin(host, 'kp', path, NA, 'NA', T_A, False)
        host.run('kppurge', path, T_A + 10)
        if maker == 'purge-new':
            make_bin(host, 'kp', path, NB, 'NB', T_A + 20, False)
        return
    make_bin(host, maker, path, NA, 'NA', T_A, False)


def cells(host, series):
    """Yield (makers, program, method, direction, {file: info}, known, marks) for every cell."""
    os.makedirs(WORK, exist_ok=True)
    b0 = os.path.join(WORK, 'base.kdbx')
    _name, _what, makers_all = next(s for s in SERIES if s[0] == series)
    with_bin = series in ('store', 'gone')
    for makers in makers_all:
        base(host, b0, with_bin)
        a = os.path.join(WORK, 'A.kdbx')
        b = os.path.join(WORK, 'B.kdbx')
        kp.copy(b0, a)
        kp.copy(b0, b)
        known = {}
        if with_bin:
            known[bins(host, b0)['bin']] = '0'
        first(host, makers[0], a)
        time.sleep(1.1)     # so that two stamps by KeePassXC fall in different seconds
        if makers[1] is not None:
            make_bin(host, makers[1], b, NB, 'NB', T_B, False)
        ia, ib = bins(host, a), bins(host, b)
        for info, lab in ((ia, 'a'), (ib, 'b')):
            if info['bin'] is not None and info['bin'] not in known and info['bin'] in info['groups']:
                known[info['bin']] = lab
        marks = [('A\'s', ia['changed']), ('B\'s', ib['changed'])] if ia['changed'] != ib['changed'] else \
            [('A\'s and B\'s', ia['changed'])]
        yield makers, 'before', '', '', {'A': ia, 'B': ib}, known, marks
        for direction, (tgt, src) in (('into A', (a, b)), ('into B', (b, a))):
            for method in METHODS:
                t = os.path.join(WORK, 't.kdbx')
                s = os.path.join(WORK, 's.kdbx')
                shutil.copyfile(tgt, t)
                shutil.copyfile(src, s)
                host.run('merge', t, s, method, t)
                files = {'target': bins(host, t)}
                if method == 'Synchronize':
                    # KeePass's window writes the merged database to the other file as well
                    shutil.copyfile(t, s)
                    files['source'] = bins(host, s)
                else:
                    files['source'] = bins(host, s)
                yield makers, 'KeePassLib', method, direction, files, known, marks
            for v in RELEASES:
                t = os.path.join(WORK, 't.kdbx')
                s = os.path.join(WORK, 's.kdbx')
                shutil.copyfile(tgt, t)
                shutil.copyfile(src, s)
                code, text = kp.xc_merge(v, t, s)
                if code != 0:
                    raise RuntimeError(f'merge {v}: {text}')
                yield makers, 'keepassxc-cli', v, direction, {'target': bins(host, t), 'source': bins(host, s)}, known, marks


def part_programs(host):
    print('A KeePass delete stamps nothing (KeePass\'s own EnsureRecycleBin, `stamps`); a KeePassXC 2.8.0 delete stamps the')
    print('moment it runs, B\'s a second after A\'s. For each merge: the file the merge wrote (target), and the other')
    print('file (source), which Synchronize writes as well; a label with a prime is a group under a new identifier')
    print('holding what that copy deleted.')
    for series, what, makers_all in SERIES:
        print()
        print(f'== {what}')
        tally = {}
        for makers, prog, method, direction, files, known, marks in cells(host, series):
            m = '{}+{}'.format(makers[0], makers[1] or 'none')
            if prog == 'before':
                print()
                print('{} before: A {} | B {}'.format(m, describe(files['A'], known, marks), describe(files['B'], known, marks)))
                continue
            t = describe(files['target'], known, marks)
            s = describe(files['source'], known, marks)
            print(f'{m} {prog:<13} {method:<17} {direction}: target {t} | source {s}')
            key = (prog, method)
            tally.setdefault(key, []).append(label_of(files['target']['bin'], known))
        print()
        print(f'Which bin the target names, by merge (cells: {sum(len(v) for v in tally.values())}):')
        for (prog, method), labs in sorted(tally.items()):
            print(f'  {prog:<13} {method:<17} {" ".join(labs)}')


# ------------------------------------------------------------------ the design on files
B = RD = M = None


def design_setup():
    """The configuration of the compaction (bridge.compaction()), with read.py's reading of the bin."""
    global B, RD, M
    sys.path.insert(0, os.path.join(os.path.dirname(HERE), 'model'))
    import bridge
    import crdt_model
    import read
    B, RD, M = bridge, read, crdt_model
    B.compaction()
    B.PREFIX = 'bn-' + B.PREFIX
    RD.BINS = True


HIDDEN = ('const', frozenset())
RELEASED = ('const', frozenset('rw'))
LETTERS = 'abcdefgh'


class Files:
    """Two copies of a database holding the store, played on real files beside the model's writer."""

    def __init__(self, host, tag, item2):
        self.h = host
        self.b = B.Bridge(host, 2, tag)
        self.known = {}
        for f in self.b.files:
            if not item2:
                host.run('nobin', f)
            host.run('adduser', f, NA, 'NA', 'General', 10)
            host.run('adduser', f, NB, 'NB', 'General', 10)
        if item2:
            info = bins(host, self.b.files[0])
            self.known[info['bin']] = '0'
            self.record(0)          # Create's write: the bin made with the store, recorded with it
            self.fork()
        for i in range(2):
            self.b.sync_file(i)

    def fork(self):
        """Copy 1 made a copy of copy 0, in the file and in the model."""
        b = self.b
        kp.copy(b.files[0], b.files[1])
        W = b.W
        W.reps[1] = W.reps[0].clone()
        W.K[1], W.Kever[1] = set(W.K[0]), set(W.Kever[0])

    def save(self):
        """The state of both copies, to be put back before each merge."""
        h, self.b.h = self.b.h, None
        try:
            snap = copy.deepcopy(self.b)
        finally:
            self.b.h = h
        blobs = []
        for f in self.b.files:
            with open(f, 'rb') as fh:
                blobs.append(fh.read())
        return snap, blobs, dict(self.known)

    def restore(self, saved):
        snap, blobs, known = saved
        self.b = copy.deepcopy(snap)
        self.b.h = self.h
        for f, data in zip(self.b.files, blobs):
            with open(f, 'wb') as fh:
                fh.write(data)
        self.known = dict(known)

    def read(self, i):
        return B.rd(self.b.dump(i), B.DECIDED)

    def record(self, i, doc=HIDDEN, group=None):
        """A write of the plugin's own in copy i: the current bin's version out of reach where none stands
        for it. With `group`, a version `doc` of that group's object whatever stands (a release, or a
        version written by hand for measurement 6)."""
        b = self.b
        info = bins(self.h, b.files[i])
        if group is None:
            if info['bin'] is None or info['bin'] not in info['groups']:
                return 'no bin'
            val = self.read(i).get('bins', {}).get(info['bin'])
            if val in ('hidden', 'lost'):
                return 'in force'
            group = info['bin']
        W = b.W
        rep = W.reps[i]
        before = rep.clone()
        v = W.fold(rep)
        if not v['held']:
            return 'no store key'
        obj = 'bin:' + group
        V = v['vers'].get(obj, {})
        after = set(V)
        for e in V.values():
            after |= e.after
        W.wkey = min(v['held'])
        e = W.mk('ver', obj, after=after, data=doc)
        t = W.now()
        rep.entries[e.id] = [e.id, t, True]
        W.K[i].add(e.id)
        W.K[i].add(W.write_head(rep, {e.id}))
        W.Kever[i] |= W.K[i]
        b.gate_write(i, before)
        return 'recorded'

    def make(self, maker, i, entry, title):
        f = self.b.files[i]
        before = bins(self.h, f)['bin']
        make_bin(self.h, maker, f, entry, title, 100 + 10 * i, False)
        if maker == 'xc':
            time.sleep(1.1)     # so that a later stamp by KeePassXC falls in a later second, as in `programs`
        after = bins(self.h, f)['bin']
        if after != before or after not in self.known:
            self.known.setdefault(after, LETTERS[len([x for x in self.known.values() if x != '0'])])
        self.b.sync_file(i)

    def purge(self, i):
        self.h.run('kppurge', self.b.files[i], 300 + 10 * i)
        self.b.sync_file(i)

    def merge(self, prog, method, d, s):
        b = self.b
        t, src = b.files[d], b.files[s]
        if prog == 'KeePassLib':
            self.h.run('merge', t, src, method, t)
            if method == 'Synchronize':
                kp.copy(t, src)     # KeePass's window writes the merged database to both files
                b.sync_file(s)
        else:
            code, text = kp.xc_merge(method, t, src)
            if code != 0:
                raise RuntimeError(f'merge {method}: {text}')
        b.sync_file(d)

    def step(self, op):
        k = op[0]
        if k == 'make':
            self.make(op[1], op[2], NA if op[3] == 'NA' else NB, op[3])
        elif k == 'write':
            self.record(op[1])
        elif k == 'sync':
            self.merge('KeePassLib', 'Synchronize', op[1], op[2])
        elif k == 'purge':
            self.purge(op[1])
        else:
            raise ValueError(op)

    def state(self, i):
        """(text, open): the file as the design reads it, and whether an entry deleted into a group that
        was a bin is reachable."""
        f = self.b.files[i]
        info = bins(self.h, f)
        r = self.read(i)
        serving = r['status'] == 'ok' and bool(r['served'])
        vals = r.get('bins', {})
        label = dict(self.known)
        for u, (parent, name, icon, titles) in info['groups'].items():
            if u not in label and icon == TRASH and ('NA' in titles or 'NB' in titles):
                label[u] = ('a' if 'NA' in titles else 'b') + "'"
        groups = []
        bad = []
        for u, lab in sorted(label.items(), key=lambda x: x[1]):
            if u not in info['groups']:
                if lab in self.known.values():
                    groups.append('{} gone{}'.format(lab, ' (recorded)' if vals.get(u) else ''))
                continue
            titles = info['groups'][u][3]
            what = 'the bin' if u == info['bin'] else {'hidden': 'out of reach', 'lost': 'lost: out of reach',
                                                         'released': 'released'}.get(vals.get(u), 'unrecorded')
            reach = [x for x in titles if serving and u != info['bin'] and vals.get(u) not in ('hidden', 'lost')]
            bad += reach
            groups.append('{} {} [{}]{}'.format(lab, what, ','.join(sorted(titles)),
                                            ' REACHABLE ' + ','.join(sorted(reach)) if reach else ''))
        if info['bin'] is not None and info['bin'] not in label:
            groups.append('bin unknown')
        if info['bin'] is not None and info['bin'] not in info['groups']:
            groups.append('bin {} absent'.format(label.get(info['bin'], '?')))
        text = 'store {}; {}'.format(r['status'], '; '.join(groups) or 'no bin')
        return text, bool(bad)


def design_cells():
    """(measurement, label, steps before the merge): the sequences of bin_runs.py `cells`, the writes after
    the merge in every cell."""
    def mk(maker, i, title):
        return ('make', maker, i, title)
    out = []
    for m0, m1 in (('kp', 'kp'), ('kp', 'xc'), ('xc', 'kp'), ('xc', 'xc')):
        out.append(('2', f'copy 0 deletes NA by {m0}, copy 1 NB by {m1}, each copy then writes',
                    [mk(m0, 0, 'NA'), mk(m1, 1, 'NB'), ('write', 0), ('write', 1)]))
    out.append(('3', ('copy 0 deletes NA by KeePass and writes, synchronized both ways; copy 0 deletes its bin '
                     'for good'), [mk('kp', 0, 'NA'), ('write', 0), ('sync', 1, 0), ('purge', 0)]))
    out.append(('4a', 'the operator\'s first deletes in KeePass, each copy, merged before any write',
                [mk('kp', 0, 'NA'), mk('kp', 1, 'NB')]))
    out.append(('4b', 'copy 0 deletes NA by KeePass and writes; copy 1 deletes NB by KeePassXC',
                [mk('kp', 0, 'NA'), ('write', 0), mk('xc', 1, 'NB')]))
    out.append(('4c', 'copy 0 deletes NA by KeePass and writes; copy 1 untouched', [mk('kp', 0, 'NA'), ('write', 0)]))
    out.append(('4d', ('copy 0 deletes NA by KeePass and writes, synchronized; both delete the bin for good, then each '
                      'deletes NB by KeePass into a new bin and writes'),
                [mk('kp', 0, 'NA'), ('write', 0), ('sync', 1, 0), ('purge', 0), ('purge', 1), mk('kp', 0, 'NB'),
                 mk('kp', 1, 'NB'), ('write', 0), ('write', 1)]))
    out.append(('4e', '4d with no write between the new bins and the merge',
                [mk('kp', 0, 'NA'), ('write', 0), ('sync', 1, 0), ('purge', 0), ('purge', 1), mk('kp', 0, 'NB'),
                 mk('kp', 1, 'NB')]))
    return out


def all_merges():
    out = []
    for d, s in ((0, 1), (1, 0)):
        out += [('KeePassLib', m, d, s) for m in METHODS] + [('keepassxc-cli', v, d, s) for v in RELEASES]
    return out


def part_design(host, only=None):
    design_setup()
    print('The design on files: the store of bridge.compaction() in both copies, a bin recorded at a write of the')
    print('plugin\'s own (a version of `bin:<group>` out of reach), every merge in both directions, then a write in')
    print('each file. Each file the merge wrote: the store\'s state, then each group that was a bin, labeled as')
    print('bins.py `programs` labels them: what the store holds of it, what it holds, and what the API reaches in it.')
    print('A cell is open where an entry deleted into a group that was a bin is reachable in a file the merge wrote.')
    tally = {}
    for item2 in (False, True):
        print()
        print('== ' + ('with the second item: the base holds bin 0, made with the store and recorded' if item2
                       else 'without the second item: the base keeps no bin'))
        for m, label, pre in design_cells():
            if only and m not in only:
                continue
            fs = Files(host, 'design', item2)
            for op in pre:
                fs.step(op)
            print(f'-- {m}: {label}')
            print(f'   before the merge: copy 0 {fs.state(0)[0]} | copy 1 {fs.state(1)[0]}')
            saved = fs.save()
            for prog, method, d, s in all_merges():
                fs.restore(saved)
                fs.merge(prog, method, d, s)
                written = [d, s] if method == 'Synchronize' else [d]
                for i in (d, s):
                    fs.record(i)
                texts, bad = [], False
                for i in written:
                    t, o = fs.state(i)
                    texts.append(f'copy {i} {t}')
                    bad = bad or o
                cell = 'open' if bad else 'closed'
                key = (item2, m)
                tally.setdefault(key, {'open': 0, 'closed': 0})[cell] += 1
                print(f'   {prog:<13} {method:<17} into {d} {cell:<6} {" | ".join(texts)}')
    print()
    print('== cells, by measurement: closed and open')
    for (item2, m), t in sorted(tally.items()):
        form = 'with the second item   ' if item2 else 'without the second item'
        print(f'   {form} {m}: {t["closed"]} closed, {t["open"]} open')


def bin_value(fs, i, group):
    r = fs.read(i)
    return '{}, {}'.format(r['status'], r.get('bins', {}).get(group, 'no version'))


def part_parts(host):
    design_setup()
    print('Measurement 6 on files, the configuration of `design`. Copy 0 deletes NA by KeePass into its first bin a,')
    print('a write of the plugin\'s own records it, and the operator then names no bin in Database Settings, so')
    print('that a is a former bin and its record alone keeps NA out of reach; each row starts from there. Each')
    print('value: the store\'s state, then what read.py reads of a\'s object (`bins`), and the file as `design`')
    print('reads it.')
    fs = Files(host, 'parts', False)
    fs.step(('make', 'kp', 0, 'NA'))
    fs.step(('write', 0))
    a = next(u for u, lab in fs.known.items() if lab == 'a')
    sel = ('ver', 'bin:' + a, 'new')
    print(f'   recorded: {bin_value(fs, 0, a)}; {fs.state(0)[0]}')
    host.run('setbin', fs.b.files[0], '-', 150)
    fs.b.sync_file(0)
    print(f'   no bin named: {bin_value(fs, 0, a)}; {fs.state(0)[0]}')
    saved = fs.save()
    rows = [
        ('the record deleted by hand with a deletion record, then Seal again',
         [('del', 0, sel, 1), ('reseal', 0)]),
        ('the record deleted by hand with no deletion record, then Seal again',
         [('del', 0, sel, 0), ('reseal', 0)]),
        (('the record and the summary entry that restates it deleted by hand, each with a deletion record, then Seal '
         'again'), [('del', 0, sel, 1), ('del', 0, ('head', 'new'), 1), ('reseal', 0)]),
        (('the record and the summary entry that restates it deleted by hand with no deletion record, then Seal '
         'again'), [('del', 0, sel, 0), ('del', 0, ('head', 'new'), 0), ('reseal', 0)]),
        ('the record edited by hand (its history keeps the version written)', [('edit', 0, sel)]),
        ('Compact store', [('compact', 0)]),
    ]
    for label, ops in rows:
        fs.restore(saved)
        print(f'-- {label}')
        for k, op in enumerate(ops):
            ok = fs.b.step(100 + k, op)
            what = (' '.join(str(x) for x in op[:2]) + (' ' + str(op[2][0]) if len(op) > 2 else '')
                    + (' ' + str(op[3]) if len(op) > 3 else ''))
            print(f'   {what:<28} {"applies" if ok else "refused":<9} {bin_value(fs, 0, a)}; {fs.state(0)[0]}')
    print('-- a release and a version out of reach, each naming the record and neither the other, written in two')
    print('   copies synchronized before; then Synchronize')
    for both in (False, True):
        fs.restore(saved)
        fs.merge('KeePassLib', 'Synchronize', 1, 0)
        fs.record(0, RELEASED, group=a)
        if both:
            fs.record(1, HIDDEN, group=a)
        fs.merge('KeePassLib', 'Synchronize', 1, 0)
        what = 'the release alone' if not both else 'the release and the version out of reach'
        print(f'   {what:<41} copy 1 {bin_value(fs, 1, a)}; {fs.state(1)[0]}')
    print(f'== the model and the files disagreed at {len(fs.b.disagree)} steps, read.py and the model at '
          f'{len(fs.b.readdiff)}')
    for x in fs.b.disagree[:5] + fs.b.readdiff[:5]:
        print(f'   {x!r}')
    print('-- a plugin that knows no object of type bin (read.py TYPES: rule, switch, renew), reading copy 0;')
    print('   the model knows the type, so read.py and the model disagree here by construction')
    fs.restore(saved)
    RD.BINS, RD.TYPES = False, ('rule', 'switch', 'renew')
    try:
        r = fs.read(0)
        print('   the store holding the record: {}, served {}'.format(r['status'], r['served'] or 'nothing'))
        fs.b.step(200, ('del', 0, sel, 1))
        r = fs.read(0)
        print('   the record deleted by hand with a deletion record: {}, served {}'.format(r['status'], r['served'] or 'nothing'))
    finally:
        RD.BINS, RD.TYPES = True, None


def main():
    part = sys.argv[1]
    host = kp.Host()
    try:
        if part == 'stamps':
            part_stamps(host)
        elif part == 'programs':
            part_programs(host)
        elif part == 'design':
            part_design(host, sys.argv[2:] or None)
        elif part == 'parts':
            part_parts(host)
        else:
            raise SystemExit('unknown part ' + part)
    finally:
        host.close()


if __name__ == '__main__':
    main()
