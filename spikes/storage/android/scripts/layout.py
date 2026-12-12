# cspell:ignore cygpath sverdict logcat hostkey DXAES DXEDIT DXMFPD DXSAVE
"""Lays a run's files and step logs out as a family's record, and has the family's own
scripts read them back, so that the checks and the comparisons read a record laid out from any
run as they read the ground (RUN.md 5.4, 5.5).

    uv run --no-project python -I -X utf8 layout.py <run work> <fresh record>
        --family <family>[:<tag regex>]... [--dump]

<run work> is a run's work directory as `run.py` leaves it (`KPG_EMULATOR_WORK`, copied to Windows):
the files each case left in `work\\runs\\<program>\\<tag>\\` and its step log in
`out\\runs\\<program>\\<tag>.log`. <fresh record> is laid out as the ground is: each family
writes below it where its part of the ground is, so that a record of every family is one
directory, and each family's check is pointed at its part with `--root`:

- first, at the record's root: a case's files in `runs\\<program>\\<tag>\\`, its step log in
  `logs\\runs\\<program>\\<tag>.log`, and an attempt the measurement did not count
  (`FIRST_NOT_COUNTED`) below `not-counted\\` in both;
- overwrite, below `overwrite\\`: the same, and an exploration's step log (a tag `x-<name>`, a
  case that pulls no file) in `logs\\explore\\<program>-<name>.log`;
- synchronize, below `k2a-synchronize\\`: `runs\\<tag>\\` and `logs\\sync\\<tag>.log`, with the
  device log's exceptions the case kept beside it (`<tag>.logcat.txt`), an attempt the measurement
  did not count (`SYNC_NOT_COUNTED`) in `runs\\sync-not-counted\\` and `logs\\sync-not-counted\\`,
  its verdicts in `logs\\sverdicts-not-counted.txt`;
- keepassdx, below `keepassdx\\`: a merge path's case (`mf...`, `ext...`) in `B\\<program>\\<tag>\\`
  and `logs\\B\\<program>\\<tag>.log`, an attempt the measurement did not count where its record
  keeps it (`KEEPASSDX_NOT_COUNTED`), any other as the first;
- background, below `k2a-background\\`: as synchronize;
- bins, below `bins\\`: as the first, with a WebDAV case's device-log excerpt beside its step log;
  no base dumps and nothing read back here, its files being read by the store-as-a-whole family's
  `bins_phone.py read` (RUN.md 5.4).

A case goes to the first family whose regex matches its tag (`.*` when none is given). The bases'
dumps of the family's record are copied from where `run.ps1` makes them (`work\\base\\`,
`sync\\base\\`, `work\\keepassdx\\base\\`) into the family's `base\\`. A base no probe makes (the
four `DX*` of the KeePassDX measurement) is taken from the run when a case of it made the base
(`work\\bases\\`, run.py's KEEP), and read back into `base\\` by that family's probe; else it is
named as missing. For the KeePassDX measurement, whose check reads a summary line of each case,
each case's line is written to `logs\\batch-run.txt` from the case's step log (`summaries`), and a
device log a case kept (`out\\logcat-*.txt`) goes into `logs\\`.

With `--dump`, the family's own Windows-side scripts read every file back in Git Bash, as each
measurement did: `collect.sh <run> <opened base>` (first); `verdict.sh` over the runs into
`logs\\verdicts.txt` (overwrite); `sverdict.sh` into `logs\\sverdicts.txt` (synchronize, and the
background measurement's own `sverdict.sh`); the KeePassDX measurement's `chain.sh <base> <run>`
for a run that pulled a file after each step (`sNN-*.kdbx`) and its `collect.sh <base> <run>` for
any other. The opened base is read off the step log's first line (`opened=`, `target=` or
`base=`).
"""
import os
import re
import shutil
import subprocess
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
ANDROID = os.path.dirname(HERE)
SCRIPTS = os.path.join(ANDROID, 'scripts')
BASH = os.environ.get('KPG_BASH', r'C:\Program Files\Git\bin\bash.exe')

FAMILIES = {
    'first': {'dir': '', 'bases': os.path.join(ANDROID, 'work', 'base'),
              'names': ('S-argon', 'S-aes', 'S-aes-nocd', 'S-aes-plain', 'C', 'P')},
    'overwrite': {'dir': 'overwrite', 'bases': os.path.join(ANDROID, 'work', 'base'),
                  'names': ('OLD', 'NEW-same', 'NEW-diff', 'NEW-ident')},
    'synchronize': {'dir': 'k2a-synchronize', 'bases': os.path.join(ANDROID, 'sync', 'base'),
                    'names': ('SOLD', 'SNEW-fixed')},
    'keepassdx': {'dir': 'keepassdx', 'bases': os.path.join(ANDROID, 'work', 'keepassdx', 'base'),
                  'names': None},
    'background': {'dir': 'k2a-background', 'bases': os.path.join(ANDROID, 'sync', 'base'),
                   'names': ('SOLD', 'SNEW-fixed')},
    # The recycle bin's cases: their bases are bins_phone.py's, which keeps no dumps, and their files
    # are read by `bins_phone.py read` (RUN.md 5.4).
    'bins': {'dir': 'bins', 'bases': None, 'names': ()},
}
# The KeePassDX measurement's bases its own cases make of the files they leave (`KEEP`), beside the
# probe's.
KEPT_BASES = ('DXAES', 'DXEDIT', 'DXMFPD', 'DXSAVE')
# The first measurement's deliberate cases, which a record keeps under not-counted\: KeePassDroid's
# step 2, the attempt the measurement did not count (`measured-android.md` 3.3), and E1's editor
# saved with nothing changed, twice (3.4).
FIRST_NOT_COUNTED = ('edit-e1-password-not-typed', 'edit-e1-unchanged-r1', 'edit-e1-unchanged-r2')
# The KeePassDX measurement's attempts a case makes, where its record keeps them: the
# write-protected opening's first attempt, its step log alone, and the first Merge from PD pulled
# before its save, its files under a name of their own.
KEEPASSDX_NOT_COUNTED = {
    'ro-r1-a1': (None, os.path.join('logs', 'not-counted', 'runs', 'ro-r1-a1.log')),
    'mfPD-r3': (os.path.join('not-counted', 'mfPD-r3-pulled-before-the-save'),
                os.path.join('logs', 'not-counted', 'B', 'mfPD-r3.log')),
}
# The synchronize and background measurements' attempts a case makes: a tag ending so goes below
# `sync-not-counted`, as a record keeps them.
SYNC_NOT_COUNTED = re.compile(r'-(attempt\d+|hostkey)$')


def places(family, prog, tag):
    """Where a case's files and its step log go, below the family's part of the record."""
    if family in ('synchronize', 'background') and SYNC_NOT_COUNTED.search(tag):
        return os.path.join('runs', 'sync-not-counted', tag), os.path.join('logs', 'sync-not-counted', tag + '.log')
    if family in ('synchronize', 'background'):
        return os.path.join('runs', tag), os.path.join('logs', 'sync', tag + '.log')
    if family == 'keepassdx' and tag in KEEPASSDX_NOT_COUNTED:
        return KEEPASSDX_NOT_COUNTED[tag]
    if family == 'overwrite' and tag.startswith('x-'):
        return None, os.path.join('logs', 'explore', f'{prog}-{tag[2:]}.log')
    if family == 'overwrite' and re.search(r'-attempt\d+$', tag):
        return (os.path.join('runs', 'not-counted', f'{prog}-{tag}'),
                os.path.join('logs', 'not-counted', f'{prog}-{tag}.log'))
    if family == 'first' and tag in FIRST_NOT_COUNTED:
        return (os.path.join('runs', prog, 'not-counted', tag),
                os.path.join('logs', 'runs', prog, 'not-counted', tag + '.log'))
    top = 'B' if family == 'keepassdx' and re.match(r'^(mf|ext)', tag) else 'runs'
    return os.path.join(top, prog, tag), os.path.join('logs', top, prog, tag + '.log')


def opened(log):
    with open(log, encoding='utf-8', errors='replace') as fh:
        first = fh.readline()
    m = re.search(r'\b(?:opened|base|target)=(\S+)', first)
    return m.group(1) if m else None


def posix(path):
    path = os.path.abspath(path)
    return '/' + path[0].lower() + path[2:].replace('\\', '/')


def bash(script, *args, out=None):
    cmd = [BASH, posix(script), *[posix(a) if os.path.isabs(a) else a for a in args]]
    r = subprocess.run(cmd, stdin=subprocess.DEVNULL, capture_output=True, encoding='utf-8', errors='replace',
                       check=False)
    if out:
        with open(out, 'a', encoding='utf-8', newline='\n') as fh:
            fh.write(r.stdout)
    print(f'  {os.path.basename(script)} {" ".join(os.path.basename(a) for a in args)}: exit {r.returncode}'
          + (f', {len(r.stdout.splitlines())} lines' if out else ''))
    if r.returncode:
        print('    ' + (r.stderr or r.stdout).strip()[:400])
    return r.returncode


def copy_bases(family, part, work):
    f = FAMILIES[family]
    names = f['names']
    if names is None:
        names = sorted([n[:-len('.kdbx.dump.txt')] for n in os.listdir(f['bases']) if n.endswith('.kdbx.dump.txt')]
                       + list(KEPT_BASES))
    base = os.path.join(part, 'base')
    os.makedirs(base, exist_ok=True)
    missing, made = [], []
    for n in names:
        src = os.path.join(f['bases'], n + '.kdbx.dump.txt')
        kept = os.path.join(work, 'work', 'bases', n + '.kdbx')
        if os.path.exists(src):
            shutil.copy(src, base)
        elif os.path.exists(kept):
            shutil.copy(kept, base)
            made.append(n)
        else:
            missing.append(n)
    if made:
        # The family's own probe, as its collect.sh reads a file back.
        probe = os.path.join(ANDROID, 'probe', 'keepassdx', 'bin', 'Release', 'net48', 'StoreProbe.exe')
        r = subprocess.run([probe, 'dumpdir', base], capture_output=True, encoding='utf-8', errors='replace', check=False)
        print(f'  StoreProbe dumpdir base: exit {r.returncode}')
    print(f'{family}: {len(names) - len(missing) - len(made)} base dumps copied from {f["bases"]}'
          + (f'; made by the run and read back: {", ".join(made)}' if made else '')
          + (f'; not made there: {", ".join(missing)}' if missing else ''))


def dump(family, part, runs):
    print(f'{family}: reading back {len(runs)} runs')
    if family == 'first':
        for run, base in runs:
            bash(os.path.join(SCRIPTS, 'collect.sh'), os.path.join(part, run), base)
    elif family == 'overwrite':
        for name, rs in (('verdicts.txt', [r for r, _ in runs if 'not-counted' not in r]),
                         ('verdicts-not-counted.txt', [r for r, _ in runs if 'not-counted' in r])):
            if rs:
                bash(os.path.join(SCRIPTS, 'verdict.sh'), *[os.path.join(part, r) for r in rs],
                     out=os.path.join(part, 'logs', name))
    elif family in ('synchronize', 'background'):
        script = os.path.join(SCRIPTS, 'k2a-background' if family == 'background' else '', 'sverdict.sh')
        for name, rs in (('sverdicts.txt', [r for r, _ in runs if 'sync-not-counted' not in r]),
                         ('sverdicts-not-counted.txt', [r for r, _ in runs if 'sync-not-counted' in r])):
            if rs:
                bash(script, *[os.path.join(part, r) for r in rs], out=os.path.join(part, 'logs', name))
    else:
        # The family's scripts read the bases from KPDX_WORK's base\, here the fresh record's own,
        # which holds the bases a case of the run made beside the probe's.
        os.environ['KPDX_WORK'] = posix(part)
        for run, base in runs:
            d = os.path.join(part, run)
            chain = any(re.match(r'^s\d\d-.*\.kdbx$', n) for n in os.listdir(d))
            bash(os.path.join(SCRIPTS, 'keepassdx', 'chain.sh' if chain else 'collect.sh'), base, d)


def summaries(part, logs):
    """The KeePassDX measurement's summary line of each case, from its step log: `<program> <op>
    r<n>: <rc line>, <failures> failures, <files>` (a merge path's case) or `<program> <tag>: ...`
    (any other), the files those the case left."""
    out = []
    for prog, tag, log, run in logs:
        with open(log, encoding='utf-8', errors='replace') as fh:
            lines = fh.read().splitlines()
        rc = [x for x in lines if x.startswith('### case rc=')]
        failures = sum('FAILED' in x for x in lines)
        d = os.path.join(part, run) if run else ''
        files = ' '.join(sorted(n for n in os.listdir(d) if n.endswith('.kdbx'))) if d and os.path.isdir(d) else ''
        m = re.match(r'^(.*)-(r\d+)$', tag)
        name = f'{m.group(1)} {m.group(2)}' if m and run and run.startswith('B') else tag
        out.append(f'{prog} {name}: {rc[-1] if rc else "### case rc=?"}, {failures} failures, {files}')
    # A second run laid out into the same record keeps the lines of the cases it did not run.
    path = os.path.join(part, 'logs', 'batch-run.txt')
    os.makedirs(os.path.dirname(path), exist_ok=True)
    mine = {x.split(':', 1)[0] for x in out}
    if os.path.exists(path):
        with open(path, encoding='utf-8') as fh:
            out = [x for x in fh.read().splitlines() if x and x.split(':', 1)[0] not in mine] + out
    with open(path, 'w', encoding='utf-8', newline='\n') as fh:
        fh.write('\n'.join(out) + '\n')


def main(argv):
    fams, args, do_dump = [], [], '--dump' in argv
    i = 0
    while i < len(argv):
        if argv[i] == '--family':
            name, _, rx = argv[i + 1].partition(':')
            if name not in FAMILIES:
                raise SystemExit(f'no family {name}: the families are {", ".join(FAMILIES)}')
            fams.append((name, rx or '.*'))
            i += 2
            continue
        if not argv[i].startswith('--'):
            args.append(argv[i])
        i += 1
    work, fresh = (os.path.abspath(a) for a in args[:2])
    logs = os.path.join(work, 'out', 'runs')
    laid, each = {}, {}
    for prog in sorted(os.listdir(logs)):
        for name in sorted(os.listdir(os.path.join(logs, prog))):
            if not name.endswith('.log'):
                continue
            tag = name[:-4]
            family = next((f for f, rx in fams if re.search(rx, tag)), None)
            if family is None:
                print(f'no family for {prog} {tag}: left out')
                continue
            part = os.path.join(fresh, FAMILIES[family]['dir'])
            run, log = places(family, prog, tag)
            src = os.path.join(work, 'work', 'runs', prog, tag)
            if run and os.path.isdir(src):
                # A tag laid out again replaces its directory: an earlier layout's files of the tag
                # are not kept beside this run's.
                shutil.rmtree(os.path.join(part, run), ignore_errors=True)
                shutil.copytree(src, os.path.join(part, run))
            os.makedirs(os.path.dirname(os.path.join(part, log)), exist_ok=True)
            shutil.copy(os.path.join(logs, prog, name), os.path.join(part, log))
            # The device log's exceptions a synchronize or background case keeps (run.py's
            # `<tag>.logcat.txt`), beside its step log.
            excerpt = os.path.join(logs, prog, tag + '.logcat.txt')
            if family in ('synchronize', 'background', 'bins') and os.path.exists(excerpt):
                shutil.copy(excerpt, os.path.join(part, log[:-len('.log')] + '.logcat.txt'))
            runs = laid.setdefault(family, [])
            if run:
                runs.append((run, opened(os.path.join(logs, prog, name))))
            each.setdefault(family, []).append((prog, tag, os.path.join(logs, prog, name), run))
    for family, runs in laid.items():
        part = os.path.join(fresh, FAMILIES[family]['dir'])
        print(f'{family}: {len(runs)} cases laid out below {part}')
        if family == 'bins':
            continue
        copy_bases(family, part, work)
        if family == 'keepassdx':
            summaries(part, each[family])
            # A device log a case kept (LOGCAT on its batch line, run.py), where a record keeps the
            # refusal's (logs\logcat-B41unk.txt).
            for f in sorted(os.listdir(os.path.join(work, 'out'))):
                if re.match(r'^logcat-.*\.txt$', f):
                    shutil.copy(os.path.join(work, 'out', f), os.path.join(part, 'logs', f))
                    print(f'{family}: {f} laid out in logs\\')
        if family in ('synchronize', 'background'):
            # The server's log and the SHA256SUMS its archive was held to, where the record keeps
            # its own (`server\\`), as run.py leaves them in `out\\`; the log of a second run laid
            # out into the same record after the first's, as the record's log holds every start.
            # The background measurement's record keeps the SFTP server's log beside it, and no
            # SHA256SUMS.
            pairs = (('rclone.log', 'rclone.log'), ('rclone-SHA256SUMS', 'SHA256SUMS')) if family == 'synchronize' \
                else (('rclone.log', 'rclone.log'), ('rclone-sftp.log', 'rclone-sftp.log'))
            for src, dst in pairs:
                if os.path.exists(os.path.join(work, 'out', src)):
                    os.makedirs(os.path.join(part, 'server'), exist_ok=True)
                    with open(os.path.join(work, 'out', src), 'rb') as fi:
                        body = fi.read()
                    target = os.path.join(part, 'server', dst)
                    held = b''
                    if dst.endswith('.log') and os.path.exists(target):
                        with open(target, 'rb') as fh:
                            held = fh.read()
                    # A run's log laid out again is not appended twice.
                    if body and body in held:
                        continue
                    with open(target, 'ab' if dst.endswith('.log') else 'wb') as fo:
                        fo.write(body)
        if do_dump:
            dump(family, part, runs)
    return 0 if laid else 1


if __name__ == '__main__':
    sys.exit(main(sys.argv[1:]))
