# cspell:ignore BNOBIN BPURGED pmake dxmf dxext
"""ADDED (bins on the phones): the recycle bin as a record of the store, review 4's T049, on the phone
programs: the bases their emulator cases open, and the reading of the files those cases leave.

Run:  uv run --no-project python -I -X utf8 bins_phone.py make <bases dir>
      uv run --no-project python -I -X utf8 bins_phone.py read <run> <bases dir>

`make` writes the bases into <bases dir> and the state of the model beside each pair of copies under
this family's `work\\phone-bins\\`, which `read` takes back. `read` reads the files a session of the
Android harness left (<run>: `work\\runs\\<program>\\<tag>\\` and `out\\runs\\<program>\\<tag>.log`, as the
harness's collect leaves them, or the bins part of a record laid out from it) and prints, for each
case of `batches\\*-bins.txt`, what `papers/ground/measured-bins.md` reads.

The bases are those of `bins.py`, with the password of the Android harness (`run.py`'s PW, given to
Store.cs as KPG_STORE_PASSWORD) so that its routines open them as they open every other base:

  BNOBIN   the tree of Store.cs `new` without its bin, the database keeping a bin (RecycleBinEnabled),
           NA and NB in General: a database that never had a bin
  BPURGED  the same tree with the bin `new` makes, NA deleted into it by KeePass and the bin then
           deleted for good by KeePass (Store.cs `kppurge`), RecycleBinUuid left naming it
  BN-<cell><x|w>-<d>o and -<d>a
           the copy a phone program opens (o) and the copy that arrives (a) for the cell `cell` of
           `bins.py` `design`, x without the design's second item and w with it, the program opening
           copy d. The steps before the merge are `bins.py`'s, but for a first delete in the copy the
           program opens, which the program makes in the case (`pmake` below), and KeePass on the
           host for the other copy.

Nothing here shows a window. Every database is invented.
"""
import hashlib
import os
import pickle
import re
import sys
from datetime import UTC, datetime

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import kp

ANDROID = os.path.normpath(os.path.join(kp.FAMILY, '..', '..', 'android'))
# Outside `work\bn-*`, which `run.ps1 -Bins` empties: the state outlives a run of the family's parts.
STATE = os.path.join(kp.FAMILY, 'work', 'phone-bins')


def harness_password():
    """The password the Android harness types (`run.py`'s PW), read where the harness keeps it."""
    with open(os.path.join(ANDROID, 'scripts', 'run.py'), encoding='utf-8') as fh:
        return re.search(r"^PW = '([^']*)'$", fh.read(), re.MULTILINE).group(1)


os.environ['KPG_STORE_PASSWORD'] = harness_password()
import bins

# (cell, item2 values, what, steps). A step ('pmake', i, title) is copy i's delete of title, made by
# the phone program where it opens copy i, and by KeePass on the host where it does not.
CELLS = [
    ('2kk', (False,), 'copy 0 deletes NA by KeePass, copy 1 NB by KeePass, each copy then writes',
     [('make', 'kp', 0, 'NA'), ('make', 'kp', 1, 'NB'), ('write', 0), ('write', 1)]),
    ('2kx', (False,), 'copy 0 deletes NA by KeePass, copy 1 NB by KeePassXC 2.8.0, each copy then writes',
     [('make', 'kp', 0, 'NA'), ('make', 'xc', 1, 'NB'), ('write', 0), ('write', 1)]),
    ('3', (False, True), ('copy 0 deletes NA by KeePass and writes, synchronized both ways; copy 0 deletes '
                          'its bin for good'),
     [('make', 'kp', 0, 'NA'), ('write', 0), ('sync', 1, 0), ('purge', 0)]),
    ('4a', (False, True), 'the first deletes of each copy, merged before any write',
     [('pmake', 0, 'NA'), ('pmake', 1, 'NB')]),
    ('4b', (False, True), 'copy 0 deletes NA by KeePass and writes; copy 1 deletes NB',
     [('make', 'kp', 0, 'NA'), ('write', 0), ('pmake', 1, 'NB')]),
    ('4d', (False, True), ('copy 0 deletes NA by KeePass and writes, synchronized; both delete the bin for '
                           'good, then each deletes NB by KeePass into a new bin and writes'),
     [('make', 'kp', 0, 'NA'), ('write', 0), ('sync', 1, 0), ('purge', 0), ('purge', 1), ('make', 'kp', 0, 'NB'),
      ('make', 'kp', 1, 'NB'), ('write', 0), ('write', 1)]),
    ('4e', (False, True), '4d with no write between the new bins and the merge, each copy deleting NB',
     [('make', 'kp', 0, 'NA'), ('write', 0), ('sync', 1, 0), ('purge', 0), ('purge', 1), ('pmake', 0, 'NB'),
      ('pmake', 1, 'NB')]),
]
PENDING = 'pending'     # the key of the letter kept for the bin a phone program's delete makes


def configs():
    """(name, cell, item2, d, what, steps) for every pair of copies."""
    for cell, item2s, what, steps in CELLS:
        for item2 in item2s:
            for d in (0, 1):
                yield f'BN-{cell}{"w" if item2 else "x"}-{d}', cell, item2, d, what, steps


def sha(path):
    with open(path, 'rb') as fh:
        return hashlib.sha256(fh.read()).hexdigest()


def make(host, out):
    os.makedirs(out, exist_ok=True)
    os.makedirs(STATE, exist_ok=True)
    nobin = os.path.join(out, 'BNOBIN.kdbx')
    bins.base(host, nobin, False)
    purged = os.path.join(out, 'BPURGED.kdbx')
    bins.base(host, purged, True)
    host.run('kpdel', purged, bins.NA, bins.T_A, '0')
    host.run('kppurge', purged, bins.T_A + 10)
    print(f'BNOBIN {sha(nobin)}')
    print(f'BPURGED {sha(purged)}')
    bins.design_setup()
    for name, cell, item2, d, _what, steps in configs():
        fs = bins.Files(host, 'phone-' + name[3:], item2)
        for op in steps:
            if op[0] == 'pmake':
                i, title = op[1], op[2]
                if i == d:
                    # the phone program's delete, in the case: its bin, if it makes a bin, takes the
                    # next letter, as KeePass's would have
                    fs.known[PENDING] = bins.LETTERS[len([x for x in fs.known.values() if x != '0'])]
                else:
                    fs.step(('make', 'kp', i, title))
            else:
                fs.step(op)
        kp.copy(fs.b.files[d], os.path.join(out, name + 'o.kdbx'))
        kp.copy(fs.b.files[1 - d], os.path.join(out, name + 'a.kdbx'))
        with open(os.path.join(STATE, name + '.pkl'), 'wb') as fh:
            pickle.dump(fs.save(), fh)
        print(f'{name}o {sha(os.path.join(out, name + "o.kdbx"))}')
        print(f'{name}a {sha(os.path.join(out, name + "a.kdbx"))}')
        if fs.b.disagree or fs.b.readdiff:
            print(f'   {name}: the model and the files disagreed at {len(fs.b.disagree)} steps, read.py and '
                  f'the model at {len(fs.b.readdiff)}')


# ------------------------------------------------------------------ reading a run

def moment(changed, span):
    """RecycleBinChanged as words: T0 (the base's), or the UTC moment and whether it falls in the case."""
    if changed == 0:
        return 'T0'
    at = datetime.fromtimestamp(bins.T0_EPOCH + changed, UTC)
    inside = span and span[0] <= at <= span[1]
    return '{} ({})'.format(at.strftime('%H:%M:%S'), 'during the case' if inside else 'not during the case')


def span_of(log):
    """The case's first and last moments, from its step log's `### <utc>` lines."""
    if not os.path.exists(log):
        return None
    ts = []
    with open(log, encoding='utf-8', errors='replace') as fh:
        for ln in fh:
            m = re.match(r'### (?:case rc=\d+ )?(\d{4}-\d\d-\d\dT\d\d:\d\d:\d\d)', ln)
            if m:
                ts.append(datetime.strptime(m.group(1), '%Y-%m-%dT%H:%M:%S').replace(tzinfo=UTC))
    return (ts[0], ts[-1]) if len(ts) > 1 else None


def case_paths(run, prog, tag):
    """A case's files and its step log: in a run's work directory as the harness's collect leaves it,
    or in the bins part of a record as layout.py lays it out (`runs\\<program>\\<tag>\\` and
    `logs\\runs\\<program>\\<tag>.log`)."""
    if os.path.isdir(os.path.join(run, 'logs', 'runs')):
        return os.path.join(run, 'runs', prog, tag), os.path.join(run, 'logs', 'runs', prog, tag + '.log')
    return os.path.join(run, 'work', 'runs', prog, tag), os.path.join(run, 'out', 'runs', prog, tag + '.log')


def rc_of(log):
    if not os.path.exists(log):
        return None
    with open(log, encoding='utf-8', errors='replace') as fh:
        m = re.findall(r'^### case rc=(\d+)', fh.read(), re.MULTILINE)
    return int(m[-1]) if m else None


def tree(info, base_names):
    """Each group the file holds that the base did not, and where NA and NB are, as words. A group
    first seen here is given the next label `new group <k>` in base_names, so that the files of a case
    read in their order name a group alike."""
    out = []
    for u in sorted(info['groups']):
        if u not in base_names:
            k = 1 + sum(1 for v in base_names.values() if v.startswith('new group'))
            base_names[u] = f'new group {k}'
    names = {u: base_names[u] for u in info['groups']}
    for u, (parent, name, icon, _titles) in sorted(info['groups'].items(), key=lambda x: names[x[0]]):
        if names[u].startswith('new group'):
            out.append('{} "{}" icon {} under {}'.format(names[u], name, icon, names.get(parent, 'the root')))
    where = []
    for title in ('NA', 'NB'):
        at = [names[u] for u, g in info['groups'].items() if title in g[3]]
        where.append('{} in {}'.format(title, ', '.join(at) if at else 'no group'))
    if not info['bin']:
        named = 'none'
    elif info['bin'] in names:
        named = names[info['bin']]
    else:
        named = (base_names[info['bin']] + ', which the file does not hold' if info['bin'] in base_names
                 else 'a group the file does not hold')
    return named, out, where


STAMPS = {'bn-k2a-stamp-nobin': 'k2a', 'bn-k2a-stamp-purged': 'k2a', 'bn-dx-stamp-nobin': 'kpdx',
          'bn-dx-stamp-purged': 'kpdx', 'bn-kpd-stamp-nobin': 'kpd', 'bn-kpd-stamp-purged': 'kpd'}
# The files a stamp case leaves, in the order it wrote them (the routines in the harness's cases).
STAMP_FILES = ('after-first-delete', 'after-bin-deleted', 'after-second-delete')


def read_stamps(host, run, bases):
    print('== who stamps: each program\'s delete in a database that keeps a bin and has none (BNOBIN), and in a')
    print('   database whose bin KeePass deleted for good, RecycleBinUuid left naming it (BPURGED); each file the')
    print('   case pulled, in the order it was written')
    for tag, prog in STAMPS.items():
        work, log = case_paths(run, prog, tag)
        if not os.path.isdir(work):
            print(f'-- {tag}: not run')
            continue
        base = os.path.join(bases, 'BNOBIN.kdbx' if tag.endswith('nobin') else 'BPURGED.kdbx')
        b0 = bins.bins(host, base)
        base_names = {u: f'"{g[1]}"' for u, g in b0['groups'].items()}
        if b0['bin'] is not None:
            base_names[b0['bin']] = 'bin 0'
        span = span_of(log)
        named, _new, _where = tree(b0, base_names)
        print(f'-- {tag} (case rc={rc_of(log)}); the base: RecycleBinUuid {named}, '
              f'RecycleBinChanged {moment(b0["changed"], span)}')
        for f in STAMP_FILES:
            p = os.path.join(work, f + '.kdbx')
            if not os.path.exists(p):
                continue
            info = bins.bins(host, p)
            named, new, where = tree(info, base_names)
            print(f'   {f}: RecycleBinUuid {named}, RecycleBinChanged {moment(info["changed"], span)}, '
                  f'RecycleBinEnabled {"yes" if info["enabled"] else "no"}; '
                  + '; '.join(new + where))


def store_entries(fs, i):
    """The store's entries of copy i as the model names them, with whether each passes its check, and
    the entries of the store its deletion records name."""
    ents, _loc, dels, _d = fs.b.real(i)
    return {u: v[2] for u, v in ents.items()}, set(dels)


def case_tags():
    """(tag, program directory, kind of merge, config name) of every design case."""
    for name, cell, item2, d, _w, _s in configs():
        x = name[3:]
        yield f'bn-k2a-{x}', 'k2a-sy', 'k2a', name
        yield f'bn-dxmf-{x}', 'kpdx', 'mf', name
        yield f'bn-dxext-{x}', 'kpdx', 'ext', name


def read_design(host, run, bases):
    print()
    print('== the design over the phone merges: each case\'s merged file put in place of every copy it wrote')
    print('   (Keepass2Android: the server\'s file and the cache, both copies; KeePassDX: the file it opened, copy d),')
    print('   then a write of the plugin\'s own in each copy, as bins.py `design` has it after every merge')
    tally = {}
    arrivals = []
    for tag, prog, how, name in case_tags():
        work, log = case_paths(run, prog, tag)
        if not os.path.isdir(work):
            continue
        cfg = next(c for c in configs() if c[0] == name)
        _n, cell, item2, d, what, _steps = cfg
        s = 1 - d
        with open(os.path.join(STATE, name + '.pkl'), 'rb') as fh:
            saved = pickle.load(fh)
        fs = bins.Files.__new__(bins.Files)
        fs.h = host
        fs.restore(saved)
        opened = os.path.join(bases, name + 'o.kdbx')
        arriving = os.path.join(bases, name + 'a.kdbx')
        if how == 'k2a':
            merged = os.path.join(work, 'server.kdbx')
            cache = os.path.join(work, 'cache.kdbx')
            same = os.path.exists(cache) and os.path.exists(merged) and sha(cache) == sha(merged)
            note = 'the cache the same file' if same else 'the cache another file'
            written = [d, s]
            unwritten = (not os.path.exists(merged)) or sha(merged) in (sha(opened), sha(arriving))
        else:
            merged = os.path.join(work, f'kpdx-{tag}.kdbx')
            after = os.path.join(work, 'after-delete.kdbx')
            note = ''
            written = [d]
            # the opened copy as given, as the program's delete left it, or the arriving copy pushed over
            # it (the external change): a merge that never ended
            stale = {sha(opened), sha(arriving)} | ({sha(after)} if os.path.exists(after) else set())
            unwritten = (not os.path.exists(merged)) or sha(merged) in stale
        print(f'-- {tag} (case rc={rc_of(log)}): cell {cell} {"with" if item2 else "without"} the second item, the '
              f'program opening copy {d}: {what}')
        if unwritten:
            print('   the merge wrote nothing: no file of the merge to read')
            tally.setdefault((how, item2, cell), {'open': 0, 'closed': 0, 'none': 0})['none'] += 1
            continue
        before = {i: store_entries(fs, i) for i in (0, 1)}
        known_groups = set()
        for i in (0, 1):
            known_groups |= set(bins.bins(host, fs.b.files[i])['groups'])
        info = bins.bins(host, merged)
        new = [u for u, g in info['groups'].items() if u not in known_groups and
               (g[2] == bins.TRASH or u == info['bin'])]
        if PENDING in fs.known:
            letter = fs.known.pop(PENDING)
            if len(new) == 1:
                fs.known[new[0]] = letter
            elif new:
                print(f'   {len(new)} new groups that could be the program\'s bin: none labeled')
        cs = [bins.bins(host, fs.b.files[i])['changed'] for i in (0, 1)]
        marks = [('copy 0\'s', cs[0]), ('copy 1\'s', cs[1])] if cs[0] != cs[1] else [('both copies\'', cs[0])]
        print(f'   the bases: copy 0 {fs.state(0)[0]} | copy 1 {fs.state(1)[0]}')
        print('   the merged file: {}{}'.format(bins.describe(info, fs.known, marks), '; ' + note if note else ''))
        # where the operator's two entries are: a bin's label, another group's name, or no group
        where = []
        for title in ('NA', 'NB'):
            at = sorted(fs.known.get(u, f'"{g[1]}"') for u, g in info['groups'].items() if title in g[3])
            where.append(f'{title} in {", ".join(at) or "no group"}')
        print('   the operator\'s entries: ' + '; '.join(where))
        for i in written:
            kp.copy(merged, fs.b.files[i])
            fs.b.sync_file(i)
        # the records: every entry of the store either copy held and neither copy's deletion records name
        # (a write of the plugin's own takes entries out under a deletion record), in the merged file and
        # passing its check
        got, _gone = store_entries(fs, d)
        removed = before[0][1] | before[1][1]
        held = set(before[0][0]) | set(before[1][0])
        union = held - removed
        lost = sorted(u for u in union if u not in got)
        broken = sorted(u for u in union if u in got and not got[u])
        back = sorted(u for u in got if u in removed)
        extra = sorted(u for u in got if u not in held and u not in removed)
        arrivals.append((tag, len(union), len(lost), len(broken), len(back) + len(extra)))
        print(f'   the store\'s entries: {len(union) - len(lost) - len(broken)} of {len(union)} arrived intact'
              + (f', {len(lost)} missing' if lost else '') + (f', {len(broken)} failing the check' if broken else '')
              + (f', {len(back)} back that a deletion record of a copy names' if back else '')
              + (f', {len(extra)} under identifiers neither copy gave' if extra else ''))
        for i in (d, s):
            fs.record(i)
        texts, bad = [], False
        for i in written:
            t, o = fs.state(i)
            texts.append(f'copy {i} {t}')
            bad = bad or o
        c = 'open' if bad else 'closed'
        tally.setdefault((how, item2, cell), {'open': 0, 'closed': 0, 'none': 0})[c] += 1
        print(f'   after a write in each copy: {c}: ' + ' | '.join(texts))
        if fs.b.disagree or fs.b.readdiff:
            print(f'   the model and the files disagreed at {len(fs.b.disagree)} steps, read.py and the model at '
                  f'{len(fs.b.readdiff)}')
    print()
    print('== cells, by merge and measurement: closed, open, and merges that wrote nothing')
    for how in ('k2a', 'mf', 'ext'):
        word = {'k2a': 'Keepass2Android Synchronize', 'mf': 'KeePassDX Merge from', 'ext': 'KeePassDX external change'}[how]
        rows = sorted((k, v) for k, v in tally.items() if k[0] == how)
        if not rows:
            continue
        tot = {'open': 0, 'closed': 0, 'none': 0}
        for (h, item2, cell), v in rows:
            form = 'with the second item   ' if item2 else 'without the second item'
            print(f'   {word:<28} {form} {cell:<4} {v["closed"]} closed, {v["open"]} open'
                  + (f', {v["none"]} wrote nothing' if v['none'] else ''))
            for k in tot:
                tot[k] += v[k]
        print(f'   {word:<28} in all: {tot["closed"]} closed, {tot["open"]} open'
              + (f', {tot["none"]} wrote nothing' if tot['none'] else ''))
    print()
    print('== the records through each merge: entries of the store either copy held, and how many arrived intact')
    n = sum(a[1] for a in arrivals)
    print(f'   {len(arrivals)} merged files, {n} entries in all: {sum(a[2] for a in arrivals)} missing, '
          f'{sum(a[3] for a in arrivals)} failing the check, {sum(a[4] for a in arrivals)} that neither copy '
          'held or that a deletion record names')


def main():
    cmd = sys.argv[1]
    host = kp.Host()
    try:
        if cmd == 'make':
            make(host, sys.argv[2])
        elif cmd == 'read':
            run = sys.argv[2]
            bases = sys.argv[3] if len(sys.argv) > 3 else os.path.join(run, 'work', 'bases')
            bins.design_setup()
            read_stamps(host, run, bases)
            read_design(host, run, bases)
        else:
            raise SystemExit('unknown command ' + cmd)
    finally:
        host.close()


if __name__ == '__main__':
    main()
