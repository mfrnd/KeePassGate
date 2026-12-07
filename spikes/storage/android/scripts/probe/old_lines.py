# cspell:ignore textre sname tapb typepwck typepwdx appendpw appendto longpressuntil tapuntil tapxy tapor
# cspell:ignore devsaved kunzisoft
"""Holds the cases' steps to the old flows' lines they carry (steps.py) and to the record's step
lines, before any run: each batch line's case unrolled, the steps inside an `ifthen` taken where
the record's log has the wait answered, and held in two ways.

- **The lines**: the old flow's lines the steps would log, held line by line, in order, to the step
  lines of the recorded log of the same tag (`<flow>.flow:<n> <command>`), the record's password
  written `<the password>` as the cases write it, every open flow's start of the program among
  them, since every legacy case starts the program as its flow did (RUN.md 18.14); a chain ported
  to its last counted step is held up to that step. Every batch's cases are held but section 17's
  (the kinds `main` and `dav`), which carry no old lines and were held to their flows by hand (RUN.md
  18.4).
- **What each step does** (RUN.md 18.13): every step carrying an old line, its kind, its target and
  its numbers against the old line's `k.py` command: the kind one `k.py` command may become
  (`KINDS`), the target a name among those the command names (an id, a text, a description, read as
  letters and digits), and the same numbers (seconds, places, counts). A step that differs from its
  line in any of the three, and a step that carries no old line between steps that do, must be one
  of the substitutions the port makes on purpose (`SUBSTITUTIONS`), each named; any other fails.
  The table of substitutions, with how many steps of how many cases each covers, is printed last.

    uv run --no-project python -I -X utf8 old_lines.py <batch file>...

Prints a line per case, the lines that differ and the steps that are no substitution under a case
that differs, the table, and exits 0 when every case's lines are the record's and every step is its
line's or a named substitution.
"""
import difflib
import os
import re
import sys
from collections import defaultdict

SCRIPTS = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
sys.path.insert(0, SCRIPTS)
import k2a_bg_cases
import k2a_cases
import kpd_cases
import kpdx_cases
import layout
import steps

REC = os.path.join(os.path.dirname(SCRIPTS), 'recorded')
CASES = {**k2a_cases.CASES, **k2a_bg_cases.CASES, **kpdx_cases.CASES, **kpd_cases.CASES}
SY = ('sy', 'sftp')
# The flows whose last fixed sleep after a save is the wait for the write: the first measurement's
# and the KeePassDX measurement's Keepass2Android flows, which measure the file written and not the
# moment (RUN.md 18.14).
WAITED = re.compile(r'^(k2a-(rename-g|delete|merge|A|add)|kpd-(A|edit-e1|edit-carriers|delete))\.flow:')

# The kinds of step each of k.py's commands is, as steps.py's vocabulary stands for it. k.py's
# typepwck and typepwdx typed a password by adb's keys and read the field back (typepwdx emptying it
# first and showing its text), which the session's `typepw` does not: each is a kind of its own, and
# the session's typing in their place a named substitution (RUN.md 18.16).
KINDS = {
    'tap': {'tap', 'pick'}, 'maybe': {'maybe'}, 'waitfor': {'waitfor'}, 'sleep': {'sleep'},
    'ifthen': {'ifthen'}, 'ifnot': {'ifnot'}, 'type': {'type'}, 'text': {'type'}, 'typepw': {'typepw'},
    'typepwck': {'typepwck'}, 'typepwdx': {'typepwdx'}, 'appendpw': {'appendpw'}, 'append': {'append'},
    'appendto': {'append'}, 'dialog': {'dialog'}, 'list': {'list'}, 'longpress': {'longpress'},
    'key': {'key'}, 'gone': {'gone'}, 'assert': {'assert'}, 'fail': {'fail'}, 'host': {'host'},
    'sh': {'adb', 'raw'}, 'adb': {'adb', 'raw'}, 'scrollto': {'scrollto'}, 'checkstate': {'checkstate'},
    'tapuntil': {'tapuntil'}, 'longpressuntil': {'longpressuntil'}, 'drawer': {'drawer'},
    'pick': {'pick'}, 'mark': {'mark'}, 'waitchange': {'waitchange'}, 'pull': {'pull'},
    'clear': {'clear'}, 'tapxy': {'tapxy'}, 'tapor': {'tapor'}, 'log': {'log'},
}
# Commands whose words after the verb name no element (a password typed names its field by the
# command itself): their kind is held, and the numbers of those that wait or press at a place.
FREE = ('host', 'sh', 'adb', 'log', 'key', 'sleep', 'mark', 'waitchange', 'pull', 'tapxy', 'typepw', 'typepwck',
        'typepwdx')
NUM = re.compile(r'^\d+(\.\d+)?$')


def names(text):
    """The names a k.py pattern or a steps.py spec stands for: each alternative's letters and
    digits, an id with its package and `:id/` taken away, a UiSelector's quoted values."""
    out = set()
    for one in re.split(r' \|\| |\|', text):
        one = re.sub(r'^(?:id|rid|text|textre|desc|ui):', '', one)
        quoted = re.findall(r'"([^"]*)"', one)
        for x in quoted or [one]:
            x = re.sub(r'^.*:id/', '', x)
            x = re.sub(r'\(\?[a-z]+\)', '', x)
            x = re.sub(r'#\d+$', '', x)
            for part in x.split('@'):
                k = re.sub(r'[^0-9a-z]', '', part.lower())
                if k:
                    out.add(k)
    return out


def nums(xs):
    return sorted(float(x) for x in xs if isinstance(x, (int, float)) or (isinstance(x, str) and NUM.match(x)))


def same(old, st):
    """Whether a step does what its old line's command did: its kind, its target and its numbers
    (`KINDS`, `names`, `nums`)."""
    w = old.split()[1:]
    verb, args = (w[0] if w else ''), w[1:]
    if st[0] not in KINDS.get(verb, {verb}):
        return False
    if verb in FREE or verb == 'include':
        return verb not in ('sleep', 'waitchange', 'tapxy') or nums(args) == nums(st[1:])
    plain = [x for x in st[1:] if isinstance(x, str)]
    if verb in ('ifthen', 'ifnot'):
        return bool(names(args[0]) & names(plain[0])) and nums(args[1:2]) == nums(st[2:3])
    if args and plain and not (names(args[0]) & set().union(*(names(x) for x in plain))):
        return False
    return nums(args) == nums([x for x in st[1:] if not isinstance(x, (list, tuple))])


def target(w, st):
    """Whether a step's target is a name the old line's command names."""
    return bool(w[1:2]) and isinstance(st[1], str) and bool(names(w[1]) & names(st[1]))


# The substitutions the port makes on purpose, each by name: (name, the section naming it, a test of the
# old line's words, the step and the old line's flow and line).
SUBSTITUTIONS = [
    (('the first measurement\'s fixed sleep after a save waits for the file written, the file and not the moment '
      'being what it measures (the KeePassDX measurement\'s Keepass2Android flows alike)'), 'RUN.md 18.4, 18.14',
     lambda w, st, f: w[:1] == ['sleep'] and st[0] == 'devsaved' and bool(WAITED.match(f))),
    ('the wait for the write bounded at 150 s, or its own seconds, watched', 'RUN.md 18.10',
     lambda w, st, f: w[:1] == ['waitchange'] and st[0] == 'waitchange' and len(st) == 4
     and nums(w[2:3]) == nums(st[2:3])),
    ('KeePassDroid\'s bottom button pressed as the element, the old place kept', 'RUN.md 18.11',
     lambda w, st, f: w[:1] == ['tapxy'] and st[0] == 'tapor' and nums(w[1:]) == nums(st[2:])),
    ('a text appended by keys typed whole, its value known', 'RUN.md 18.8, 18.9',
     lambda w, st, f: w[:1] in (['append'], ['appendto'], ['appendpw']) and st[0] in ('type', 'typepw') and target(w, st)
     and (st[0] == 'typepw' or str(st[2]).endswith(w[-1]))),
    ('KeePassDX\'s title typed by keys at its end, the field holding the focus', 'RUN.md 18.10',
     lambda w, st, f: w[:1] == ['type'] and st[0] == 'append' and target(w, st) and st[2] == w[2]),
    ('a row of the settings pressed by its title, where k.py\'s tapb pressed it', 'RUN.md 18.9',
     lambda w, st, f: w[:1] == ['tapb'] and st[0] == 'tap' and target(w, st)),
    ('events.sh read by the events step', 'RUN.md 18.9',
     lambda w, st, f: w[:1] == ['host'] and any('events.sh' in x for x in w) and st[0] == 'events'
     and nums(w[1:]) == nums(st[1:])),
    ('the file pressed in the picker, where k.py walked its list by keys', 'RUN.md 18.10',
     lambda w, st, f: w[:1] in (['pick'], ['tap']) and (st[0] == 'pick' or (st[0] == 'tap' and '.kdbx' in str(st[1])))),
    ('Keepass2Android\'s Add entry pressed by its text, where k.py pressed its id fabAddNewEntry', 'RUN.md 18.4',
     lambda w, st, f: w[:2] == ['tap', 'fabAddNewEntry'] and tuple(st[:2]) == ('tap', 'text:Add entry')),
    ('an assert of a text no screen holds, the attempt\'s failure, a fail', 'RUN.md 18.9',
     lambda w, st, f: w[:1] == ['assert'] and st[0] == 'fail' and w[1:2] and w[1] in ' '.join(st[1:])),
    (("a password typed whole by the session and held to its length, where k.py's typepwck and typepwdx "
      "typed it by adb's keys and read the field back"), 'RUN.md 18.15, 18.16',
     lambda w, st, f: w[:1] in (['typepwck'], ['typepwdx']) and st[0] == 'typepw'),
]
# The steps the port puts between the old flows' lines, each by name: (name, the section naming it, a
# test of the step).
INSERTED = [
    (('a pause of 2.5 s before a listing the old flow took that much later, after a dump of its own or '
      'after the write'), 'RUN.md 18.8, 18.14',
     lambda st: st[0] == 'sleep' and nums(st[1:]) == [2.5]),
    ('the file marked before the merge, for the bounded watch', 'RUN.md 18.10',
     lambda st: st[0] == 'mark'),
    ('the bounded watch after a merge the old flow waited a fixed time for', 'RUN.md 18.10',
     lambda st: st[0] == 'watch'),
]


class Given(dict):
    """A case's context, a value the run sets (`${PW}`, `${OUT}`, a hash) standing as its name."""

    def __missing__(self, key):
        return f'<{key}>'


def record_of(case, tag):
    if case in kpd_cases.CASES:
        # KeePassDroid's (RUN.md 18.11): the first measurement's runs (op), its attempt not counted
        # that a case makes as meant, and the overwrite measurement's (ow).
        if kpd_cases.CASES[case][0] == 'ow':
            return os.path.join(REC, 'overwrite', 'logs', 'runs', 'kpd', tag + '.log')
        counted = os.path.join(REC, 'logs', 'runs', 'kpd', tag + '.log')
        return counted if os.path.exists(counted) else os.path.join(REC, 'logs', 'runs', 'kpd', 'not-counted', tag + '.log')
    if case in kpdx_cases.CASES:
        # The first measurement's KeePassDX runs (op), the KeePassDX measurement's merge paths (B),
        # its other runs (ow), its attempts a case makes (RUN.md 18.14), and Keepass2Android's on its
        # files (state none).
        kind, state, _ = kpdx_cases.CASES[case]
        if tag in layout.KEEPASSDX_NOT_COUNTED:
            return os.path.join(REC, 'keepassdx', layout.KEEPASSDX_NOT_COUNTED[tag][1])
        if state == 'none':
            return os.path.join(REC, 'keepassdx', 'logs', 'runs', 'k2a', tag + '.log')
        if kind == 'B':
            return os.path.join(REC, 'keepassdx', 'logs', 'B', 'kpdx', tag + '.log')
        if kind == 'ow':
            return os.path.join(REC, 'keepassdx', 'logs', 'runs', 'kpdx', tag + '.log')
        return os.path.join(REC, 'logs', 'runs', 'kpdx', tag + '.log')
    if CASES[case][0] in SY:
        # The background measurement's runs (RUN.md 16) or the synchronize measurement's (12), an
        # attempt either did not count where it keeps them (RUN.md 18.14).
        sub = 'sync-not-counted' if layout.SYNC_NOT_COUNTED.search(tag) else 'sync'
        bg = os.path.join(REC, 'k2a-background', 'logs', sub, tag + '.log')
        return bg if os.path.exists(bg) else os.path.join(REC, 'k2a-synchronize', 'logs', sub, tag + '.log')
    if tag.startswith('x-'):
        return os.path.join(REC, 'overwrite', 'logs', 'explore', 'k2a-' + tag[2:] + '.log')
    if re.search(r'-attempt\d+$', tag):
        return os.path.join(REC, 'overwrite', 'logs', 'not-counted', 'k2a-' + tag + '.log')
    if CASES[case][0] == 'op':
        # The first measurement's Keepass2Android runs (RUN.md 18.8).
        return os.path.join(REC, 'logs', 'runs', 'k2a', tag + '.log')
    return os.path.join(REC, 'overwrite', 'logs', 'runs', 'k2a', tag + '.log')


def unroll(seq, ctx, there, out):
    """The steps as they would run, each (old line or None, the step with ctx put in), the steps of
    a wait taken where the record answered it."""
    r = steps.Runner(None, None, None)
    for st in seq:
        old = None
        if st and isinstance(st[0], str) and steps.OLD_LINE.match(st[0]):
            old, st = r.sub(st[0], ctx), st[1:]
        if st and st[0] in ('ifthen', 'ifnot'):
            out.append((old, (st[0], *r.sub(list(st[1:3]), ctx))))
            if there and there.pop(0) == (st[0] == 'ifthen'):
                unroll(st[3], ctx, there, out)
            continue
        out.append((old, r.sub(st, ctx) if st else st))
    return out


def judge(pairs, used, run):
    """The steps that are no substitution: a step unlike its line, or a step with no line among
    steps that have one. Each substitution met is counted in used."""
    bad = []
    for old, st in pairs:
        if not st:
            continue
        if old is not None and same(old, st):
            continue
        w = old.split()[1:] if old is not None else None
        hit = next((s for s in SUBSTITUTIONS if s[2](w, st, old.split()[0])), None) if w is not None else \
            next((s for s in INSERTED if s[2](st)), None)
        if hit:
            used[hit[0]][0] += 1
            used[hit[0]][1].add(run)
            continue
        bad.append(f'{old or "(no old line)"}  ->  {" ".join(str(x) for x in st if not isinstance(x, (list, tuple)))}')
    return bad


def main(argv):
    bad = n = 0
    used = defaultdict(lambda: [0, set()])
    for batch in argv:
        with open(batch, encoding='utf-8') as fh:
            batch_lines = fh.read().splitlines()
        for ln in batch_lines:
            if not ln.strip() or ln.startswith('#'):
                continue
            w = ln.split()
            case, _, arriving, tag = w[:4]
            kind, state, flow = CASES[case]
            if kind in ('main', 'dav'):
                continue
            given = dict(x.split('=', 1) for x in w[4:])
            prog = 'kpd' if case in kpd_cases.CASES else 'kpdx' if case in kpdx_cases.CASES and state != 'none' else 'k2a'
            name = given.get('NAME') or (f'kpg-{tag}' if kind in SY else f'{prog}-{tag}')
            ctx = Given({'NAME': name, 'SNAME': name + '.kdbx', 'TAG': tag, 'ARRIVING': arriving,
                         'ENTRY': 'phone-entry', 'PKG': 'keepass2android.keepass2android', **given})
            with open(record_of(case, tag), encoding='utf-8', errors='replace') as fh:
                lines = fh.read().splitlines()
            want = [re.sub(r'dummy-password-for-a-throwaway-file|<invented>', '<the password>', m.group(1))
                    for m in (re.match(r'^\[[^]]+\] (\S+\.flow:\d+ .*)$', x) for x in lines) if m]
            there = [not re.search(r'is not there', lines[i + 1]) for i, x in enumerate(lines)
                     if re.match(r'^\[[^]]+\] \S+\.flow:\d+ if(then|not) ', x) and i + 1 < len(lines)]
            pairs = unroll(flow(ctx) if callable(flow) else flow, ctx, there, [])
            got = [old for old, _ in pairs if old is not None]
            # A recorded case that failed stopped at its failing step, as the case stops at it; a
            # case that ports a failed run's counted steps alone (a chain) stops at its last.
            if any('FAILED' in x for x in lines) and want and want[-1] in got:
                stop = got.index(want[-1]) + 1
                got = got[:stop]
                cut = [i for i, (old, _) in enumerate(pairs) if old is not None][stop - 1] + 1
                pairs = pairs[:cut]
            elif any('FAILED' in x for x in lines) and got and got[-1] in want:
                want = want[:want.index(got[-1]) + 1]
            diff = [d for d in difflib.unified_diff(want, got, lineterm='', n=0)
                    if not d.startswith(('---', '+++', '@@'))]
            unlike = judge(pairs, used, f'{case} {tag}')
            n += 1
            bad += bool(diff or unlike)
            print(f'{"DIFFERS " if diff or unlike else "same    "} {case} {tag}: {len(got)} lines, the record {len(want)}'
                  + (f'; {len(unlike)} steps no substitution' if unlike else ''))
            for d in diff:
                print('    ' + d[:170])
            for u in unlike:
                print('    step: ' + u[:170])
    print(f'{n} cases, {n - bad} the same, {bad} not')
    print('\nThe substitutions the port makes on purpose, and the steps and case runs each covers:')
    print('| Substitution | Named in | Steps | Case runs |')
    print('| --- | --- | --- | --- |')
    for name, where, _ in SUBSTITUTIONS + INSERTED:
        k, cs = used[name]
        print(f'| {name}{" (a step with no old line)" if (name, where, _) in INSERTED else ""} | {where} | {k} | {len(cs)} |')
    return 0 if n and not bad else 1


if __name__ == '__main__':
    sys.exit(main(sys.argv[1:]))
