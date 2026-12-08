# cspell:ignore fnmatch fnmatchcase sverdicts mexpect
"""What a run's record is meant to hold of the ground: the scope the comparisons hold a record to,
so that a file, verdict key or step log of the ground with no counterpart in the run is a failure,
and so is one of the run with no counterpart in the ground unless named (RUN.md 5.6).

    uv run --no-project python -I -X utf8 scope.py <family> <batch file>[:<tag regex>]...
        [--tag <fresh suffix>=<recorded suffix>]... [--unit <glob>]...

prints the scope of the part of a record that a family's cases are laid out in (`layout.py`'s
families, and `store`, the k2a-store measurement's `k2a-store\\`): for every case of the batch lines whose tag the
regex matches, the run directory and the step log `layout.py` gives it, its verdict keys, and in the
KeePassDX measurement's part its way back (`sync\\back-<tag>-*`); `--tag` maps a tag as the
comparisons' own `--tag` does, for a later run of a case held to an earlier one; `--unit` adds a
directory a console step makes (a step 8 label, a set of `mexpect.sh`). A scope file holds lines of
four kinds:

    expect <glob>              a recorded path (below the part, `/` between names) that a fresh
                               path must answer: a dump, a diff, a verdict file, a step log
    key <file>:<glob>          a key of that recorded verdict file the fresh one must hold
    not <glob> <why>           an expected recorded path or key the run does not make, by name
    unrecorded <glob> <why>    a path or key of the run the recorded record holds nothing for

and `#` remarks. A glob is fnmatch's, `*` matching across `/`; a key is named `<file>:<key>`. The
comparisons read a scope with `--scope <file>`; without one, every recorded file, key and step log
of the part compared is expected and every fresh one must have a record. `reread.py` writes the
scopes of the batches a run ran, with the console steps' labels of `scopes\\`.
"""
import os
import re
import sys
from fnmatch import fnmatchcase

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)


class Scope:
    """The scope files given read as one, for a tool whose root is `under` below the part (`logs`
    for the tools given a part's step logs); none given, everything is expected."""

    def __init__(self, paths=(), under=''):
        paths = [paths] if isinstance(paths, str) else list(paths or ())
        self.every = not paths
        self.under = under.strip('/')
        self.expects, self.keys, self.nots, self.no_record = [], [], [], []
        self.used = set()
        for path in paths:
            self.read(path)

    def read(self, path):
        with open(path, encoding='utf-8') as fh:
            for n, ln in enumerate(fh.read().splitlines(), 1):
                ln = '' if ln.lstrip().startswith('#') else ln.strip()
                if not ln:
                    continue
                word, _, rest = ln.partition(' ')
                glob, _, why = rest.strip().partition(' ')
                if word == 'expect':
                    self.expects.append(glob)
                elif word == 'key':
                    self.keys.append(glob)
                elif word == 'not':
                    self.nots.append((glob, why.strip() or '(no reason given)'))
                elif word == 'unrecorded':
                    self.no_record.append((glob, why.strip() or '(no reason given)'))
                else:
                    raise SystemExit(f'{path}:{n}: no such line kind {word!r}')

    def path(self, rel):
        rel = rel.replace(os.sep, '/')
        return f'{self.under}/{rel}' if self.under else rel

    def expected(self, rel):
        """Whether a recorded path below the tool's root must have a fresh counterpart."""
        p = self.path(rel)
        return self.every or any(fnmatchcase(p, g) for g in self.expects)

    def key_expected(self, vfile, key):
        k = f'{self.path(vfile)}:{key}'
        return self.every or any(fnmatchcase(k, g) for g in self.keys)

    def _named(self, pairs, name):
        for glob, why in pairs:
            if fnmatchcase(name, glob):
                self.used.add(glob)
                return why
        return None

    def not_made(self, rel, key=None):
        """The reason an expected recorded path (or key) has no fresh counterpart, when named."""
        return self._named(self.nots, self.path(rel) + (f':{key}' if key is not None else ''))

    def unrecorded(self, rel, key=None):
        """The reason a fresh path (or key) has no recorded counterpart, when named."""
        return self._named(self.no_record, self.path(rel) + (f':{key}' if key is not None else ''))

    def unused(self):
        """The `not` and `unrecorded` lines no path or key met: a stale name, or a name for a tool
        that reads other paths."""
        return [g for g, _ in self.nots + self.no_record if g not in self.used]


def cases():
    import k2a_bg_cases
    import k2a_cases
    import kpd_cases
    import kpdx_cases
    return {**k2a_cases.CASES, **k2a_bg_cases.CASES, **kpdx_cases.CASES, **kpd_cases.CASES}


# run.py's: the program a state drives, and the directory a kind's step logs go to.
PROGRAM = {'dx': 'kpdx', 'kpd': 'kpd'}
PROG = {'dav': 'k2a-dav', 'sy': 'k2a-sy', 'sftp': 'k2a-sy'}


def lines(family, batch, rx, tags, every):
    """The scope lines of one batch file's cases in the family's part."""
    import layout
    out = [f'# {os.path.basename(batch)}' + (f' (tags matching {rx})' if rx else '')]
    with open(batch, encoding='utf-8') as fh:
        rows = [x.split() for x in fh.read().splitlines() if x.strip() and not x.startswith('#')]
    for w in rows:
        case, tag = w[0], w[3]
        if rx and not re.search(rx, tag):
            continue
        for a, b in tags:
            tag = re.sub(re.escape(a) + '$', b, tag)
        kind, state, _ = every[case]
        prog = PROGRAM.get(state, 'k2a')
        if family == 'store':
            out.append(f'expect logs/{PROG.get(kind, prog)}/{tag}.log')
            continue
        run, log = layout.places(family, prog, tag)
        log = log.replace(os.sep, '/')
        if run:
            run = run.replace(os.sep, '/')
            out.append(f'expect {run}/*')
        out.append(f'expect {log}')
        if family == 'overwrite' and run:
            name = 'verdicts-not-counted.txt' if '/not-counted/' in run else 'verdicts.txt'
            out.append(f'key logs/{name}:{run.rsplit("/", 1)[1]}/*')
        elif family in ('synchronize', 'background'):
            name = 'sverdicts-not-counted.txt' if '/sync-not-counted/' in f'/{run}' else 'sverdicts.txt'
            out.append(f'key logs/{name}:{tag}/*')
        elif family == 'keepassdx':
            out += [f'expect sync/back-{tag}/*', f'expect sync/back-{tag}-*']
    return out


def main(argv):
    import layout
    family, specs, tags, units = argv[0], [], [], []
    if family not in (*layout.FAMILIES, 'store'):
        raise SystemExit(f'no family {family}')
    i = 1
    while i < len(argv):
        if argv[i] == '--tag':
            tags.append(tuple(argv[i + 1].split('=', 1)))
            i += 2
        elif argv[i] == '--unit':
            units.append(argv[i + 1])
            i += 2
        else:
            specs.append(argv[i])
            i += 1
    every = cases()
    out = [f'# the scope of a fresh record\'s {family} part: scope.py {" ".join(argv)}']
    for spec in specs:
        # <batch file>[:<tag regex>], a drive's colon kept with the file.
        drive, spec = (spec[:2], spec[2:]) if re.match(r'^[A-Za-z]:[\\/]', spec) else ('', spec)
        batch, _, rx = spec.partition(':')
        batch = drive + batch
        if not os.path.isabs(batch) and not os.path.exists(batch):
            batch = os.path.join(HERE, 'batches', batch)
        out += lines(family, batch, rx, tags, every)
    if units:
        out.append('# console steps')
        out += [f'expect {u}' for u in units]
    print('\n'.join(out))
    return 0


if __name__ == '__main__':
    sys.exit(main(sys.argv[1:]))
