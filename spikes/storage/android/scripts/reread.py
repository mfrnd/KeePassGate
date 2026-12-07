# cspell:ignore sverdicts mfPD extrPD keepassdx amcon amcoff
"""Reads the kept fresh records again with the comparisons and checks as they stand, from the branch
(RUN.md 18.13): each record copied into a scratch directory and filled (`thin.py fill`), its parts
held to the record by `compare_dumps.py`, `compare_dialogs.py --all`, `compare_screens.py`,
`compare_classes.py`, `compare_times.py` and `compare_read.py`, each with the scope files of the
batches the record ran (`scopes\\`), and the checks pointed at it with `--root`. Every output is
written to `<out>\\<record>\\<name>.txt`, and a line per output gives its last line and exit.

    uv run --no-project python -I -X utf8 reread.py <out> [<record>...]

<record> is a name of `RECORDS` below, `readings` (every kept reading of section 17's batch),
`tags` (the runs held to another run's record, by their logs), `paced` (the pace measurement's
runs, each read in its recorded run's place, RUN.md 18.14), `restart` (state c's two more runs of
RUN.md 18.15, read the same way) or `crashes` (E8's runs of RUN.md 18.15, read so), every one when
none is given. `<out>` holds the outputs alone: the copies of the records, and the intended record,
are made below a directory of their own in the system's temporary directory and taken away at the
end, since a copy below a long directory meets paths over 260 characters, which Python's file calls
fail on a Windows without long paths (RUN.md 18.16). Nothing below `scripts\\recorded\\` is written. A
check's output is also held to the claims expected not to hold on that record (`claims.py`,
`expect\\`) where a list is kept.
"""
import os
import re
import shutil
import subprocess
import sys
import tempfile

HERE = os.path.dirname(os.path.abspath(__file__))
A = os.path.dirname(HERE)
FR = os.path.join(HERE, 'recorded')
REC = os.path.join(A, 'recorded')
SUBS = ('overwrite', 'k2a-synchronize', 'k2a-background', 'keepassdx')
# The directory the copies are made below (`main`), short whatever `<out>` is.
SHORT = ''


def sc(*names):
    return [os.path.join(HERE, 'scopes', n + '.txt') for n in names]


# A comparison: (output, tool, fresh below the copy (FIRST: the first measurement's part alone),
# recorded below the android directory (INTENDED: the intended record), scope files, more words).
FIRST, INTENDED = '<first>', '<intended>'
K1 = [
    ('dumps-first', 'compare_dumps', FIRST, 'recorded', sc('k2a-device-first'), []),
    ('dumps-ow', 'compare_dumps', 'overwrite', 'recorded/overwrite', sc('k2a-device-overwrite'), []),
    ('dialogs-first', 'compare_dialogs', FIRST + '/logs', 'recorded/logs', sc('k2a-device-first'), ['--all']),
    ('dialogs-ow', 'compare_dialogs', 'overwrite/logs', 'recorded/overwrite/logs', sc('k2a-device-overwrite'), ['--all']),
    ('screens-first', 'compare_screens', FIRST + '/logs', 'recorded/logs', sc('k2a-device-first'), []),
    ('screens-ow', 'compare_screens', 'overwrite/logs', 'recorded/overwrite/logs', sc('k2a-device-overwrite'), []),
    ('tables', 'check:tables', '', None, [], []),
    ('overwrite', 'check:overwrite', 'overwrite', None, [], []),
    ('tables-expected', 'claims', 'tables', 'k1-tables', [], []),
    ('overwrite-expected', 'claims', 'overwrite', 'k1-overwrite', [], []),
]
OW23 = sc('k2a-device-overwrite', 'k2a-settings-overwrite', 'k2a-webdav-overwrite')
SY23 = sc('k2a-settings-synchronize', 'k2a-webdav-synchronize')
# The attempts RUN.md 18.14 ported, which the records kept before it were made without (kpdx-3, k2a-bg).
BEFORE = sc('made-before-1814')
DX = sc('kpdx-bases-keepassdx', 'kpdx-hang-keepassdx', 'kpdx-merge-keepassdx', 'kpdx-k2a-keepassdx',
        'kpdx-hang-keepassdx-console', 'kpdx-merge-keepassdx-console', 'kpdx-k2a-keepassdx-console') + BEFORE
DX34 = sc('kpdx-overwrite-keepassdx', 'kpdx-chains-keepassdx', 'kpdx-overwrite-keepassdx-console',
          'kpdx-chains-keepassdx-console')
X1 = sc('kpdx-first-first', 'kpdx-first-first-console')
R1 = sc('kpd-first', 'kpd-first-console')
K1C = sc('k2a-device-first', 'k2a-device-first-console')
BG = sc('k2a-background-background', 'k2a-desk-background', 'k2a-sftp-background') + BEFORE
BG_SY = sc('k2a-background-synchronize', 'k2a-desk-synchronize') + BEFORE
ASIDE = ['--aside', 'database_modified,nav_database_modified,desc:Navigation drawer']
# RUN.md 18.14's final runs, part 1: K1 to K3, R1 and the write-protected opening as one record.
F1 = sc('k2a-device-first', 'k2a-device-first-console', 'kpd-first', 'kpd-first-console')
F1I = F1 + sc('rr-part1-intended')
O1 = sc('k2a-device-overwrite', 'k2a-settings-overwrite', 'k2a-webdav-overwrite', 'kpd-overwrite')
X1R = sc('k2a-device-keepassdx-console', 'kpdx-ro-keepassdx')
# RUN.md 18.15's final runs, part 2: every KeePassDX batch but the write-protected opening, and K4 to K6.
DX2 = sc('kpdx-bases-keepassdx', 'kpdx-hang-keepassdx', 'kpdx-merge-keepassdx', 'kpdx-k2a-keepassdx',
         'kpdx-hang-keepassdx-console', 'kpdx-merge-keepassdx-console', 'kpdx-k2a-keepassdx-console') + DX34
BG2 = sc('k2a-background-background', 'k2a-desk-background', 'k2a-sftp-background')
BG2_SY = sc('k2a-background-synchronize', 'k2a-desk-synchronize')
PARTS = [('first', '', 'logs'), ('ow', 'overwrite', 'overwrite/logs'), ('sy', 'k2a-synchronize', 'k2a-synchronize/logs'),
         ('kpdx', 'keepassdx', 'keepassdx/logs'), ('bg', 'k2a-background', 'k2a-background/logs')]
RECORDS = {
    # The record held to itself, every file, key and log of each part expected (no scope).
    'self': (None, [(f'{t}-{p}', t2, f'recorded/{d}', f'recorded/{d}', [], more)
                    for p, part, logs in PARTS
                    for t, t2, d, more in (('dumps', 'compare_dumps', part, []),
                                           ('dialogs', 'compare_dialogs', logs, ['--all']),
                                           ('screens', 'compare_screens', logs, []))] +
             [('classes', 'compare_classes', 'recorded/keepassdx', 'recorded/keepassdx', [], []),
              ('times', 'compare_times', 'recorded/k2a-background', 'recorded/k2a-background', [], [])] +
             # The checks on the record itself, as changed here: each holds as before.
             [(c, 'check:' + c, 'recorded/' + d, None, [], []) for c, d in (
                 ('tables', ''), ('overwrite', 'overwrite'), ('k2a_synchronize', 'k2a-synchronize'),
                 ('keepassdx', 'keepassdx'), ('k2a_background', 'k2a-background'))]),
    # 18.8's record of K1, written before the old flows' lines (18.9): the gate's list of the claims
    # expected not to hold, which those lines decide, is not for it.
    'k2a-device-2': ('k2a-device-2/record', K1[:-2]),
    'kpdx-1-k1': ('kpdx-1/k1/record', K1),
    'kpdx-5-k1': ('kpdx-5/k1/record', K1),
    'h4-gate-k1': ('h4-gate/k1/record', K1),
    'k2a-device-4': ('k2a-device-4/record', [
        ('dumps-first', 'compare_dumps', FIRST, 'recorded', K1C, []),
        ('dumps-ow', 'compare_dumps', 'overwrite', 'recorded/overwrite', OW23, []),
        ('dumps-sy', 'compare_dumps', 'k2a-synchronize', 'recorded/k2a-synchronize', SY23, ['--reads']),
        ('dumps-sy-no-reads', 'compare_dumps', 'k2a-synchronize', 'recorded/k2a-synchronize', SY23, []),
        ('dialogs-first', 'compare_dialogs', FIRST + '/logs', 'recorded/logs', sc('k2a-device-first'), ['--all']),
        ('dialogs-ow', 'compare_dialogs', 'overwrite/logs', 'recorded/overwrite/logs', OW23, ['--all']),
        ('dialogs-sy', 'compare_dialogs', 'k2a-synchronize/logs', 'recorded/k2a-synchronize/logs', SY23, ['--all']),
        ('screens-first', 'compare_screens', FIRST + '/logs', 'recorded/logs', sc('k2a-device-first'), []),
        ('screens-ow', 'compare_screens', 'overwrite/logs', 'recorded/overwrite/logs', OW23, []),
        ('screens-sy', 'compare_screens', 'k2a-synchronize/logs', 'recorded/k2a-synchronize/logs', SY23, []),
        ('dumps-kpdx', 'compare_dumps', 'keepassdx', 'recorded/keepassdx', sc('k2a-device-keepassdx-console'), []),
        ('tables', 'check:tables', '', None, [], []),
        ('overwrite', 'check:overwrite', 'overwrite', None, [], []),
        ('k2a_synchronize', 'check:k2a_synchronize', 'k2a-synchronize', None, [], []),
        ('keepassdx', 'check:keepassdx', 'keepassdx', None, [], []),
    ]),
    # The source harness makes a case's every change in one moment, where the emulator took
    # seconds between them: its files are held with every moment of a run one (RUN.md 18.13).
    'source-1': ('source-1/record', [
        ('dumps-first', 'compare_dumps', FIRST, 'recorded', sc('source-first') + R1, ['--near', '1e12']),
        ('dumps-first-equal', 'compare_dumps', FIRST, 'recorded', sc('source-first') + R1, []),
        ('dumps-kpdx', 'compare_dumps', 'keepassdx', 'recorded/keepassdx', sc('source-keepassdx'), ['--near', '1e12']),
        ('tables', 'check:tables', '', None, [], []),
        ('keepassdx', 'check:keepassdx', 'keepassdx', None, [], []),
    ]),
    'kpdx-3': ('kpdx-3/record', [
        ('dumps-first', 'compare_dumps', FIRST, 'recorded', X1, []),
        ('dumps-first-intended', 'compare_dumps', FIRST, INTENDED, X1, []),
        ('dumps-kpdx', 'compare_dumps', 'keepassdx', 'recorded/keepassdx', DX, []),
        ('dialogs-first', 'compare_dialogs', FIRST + '/logs', 'recorded/logs', X1, ['--all']),
        ('dialogs-first-intended', 'compare_dialogs', FIRST + '/logs', INTENDED + '/logs', X1,
         ['--all']),
        ('dialogs-kpdx', 'compare_dialogs', 'keepassdx/logs', 'recorded/keepassdx/logs', DX, ['--all']),
        ('screens-first-aside', 'compare_screens', FIRST + '/logs', 'recorded/logs', X1, ASIDE),
        ('screens-first-intended-aside', 'compare_screens', FIRST + '/logs', INTENDED + '/logs',
         X1, ASIDE),
        ('screens-kpdx-aside', 'compare_screens', 'keepassdx/logs', 'recorded/keepassdx/logs', DX, ASIDE),
        ('classes', 'compare_classes', 'keepassdx', 'recorded/keepassdx', [], []),
        ('tables', 'check:tables', '', None, [], []),
        ('keepassdx', 'check:keepassdx', 'keepassdx', None, [], []),
    ]),
    'kpdx-6': ('kpdx-6/record', [
        ('dumps-first', 'compare_dumps', FIRST, 'recorded', R1, []),
        ('dumps-first-intended', 'compare_dumps', FIRST, INTENDED, R1, []),
        ('dumps-ow', 'compare_dumps', 'overwrite', 'recorded/overwrite', sc('kpd-overwrite'), []),
        ('dialogs-first', 'compare_dialogs', FIRST + '/logs', 'recorded/logs', R1, ['--all']),
        ('dialogs-ow', 'compare_dialogs', 'overwrite/logs', 'recorded/overwrite/logs', sc('kpd-overwrite'), ['--all']),
        ('screens-first-aside', 'compare_screens', FIRST + '/logs', 'recorded/logs', R1, ASIDE),
        ('screens-first-intended-aside', 'compare_screens', FIRST + '/logs', INTENDED + '/logs', R1,
         ASIDE),
        ('screens-ow-aside', 'compare_screens', 'overwrite/logs', 'recorded/overwrite/logs', sc('kpd-overwrite'), ASIDE),
        ('tables', 'check:tables', '', None, [], []),
        ('overwrite', 'check:overwrite', 'overwrite', None, [], []),
    ]),
    'kpdx-7': ('kpdx-7/record', [
        ('dumps-kpdx', 'compare_dumps', 'keepassdx', 'recorded/keepassdx', DX34, []),
        ('dumps-kpdx-intended', 'compare_dumps', 'keepassdx', INTENDED + '/keepassdx', DX34, []),
        ('dialogs-kpdx', 'compare_dialogs', 'keepassdx/logs', 'recorded/keepassdx/logs', DX34, ['--all']),
        ('dialogs-kpdx-intended', 'compare_dialogs', 'keepassdx/logs', INTENDED + '/keepassdx/logs', DX34, ['--all']),
        ('screens-kpdx-aside', 'compare_screens', 'keepassdx/logs', 'recorded/keepassdx/logs', DX34, ASIDE),
        ('screens-kpdx-intended-aside', 'compare_screens', 'keepassdx/logs', INTENDED + '/keepassdx/logs', DX34, ASIDE),
        ('keepassdx', 'check:keepassdx', 'keepassdx', None, [], []),
    ]),
    # RUN.md 18.14: every comparison with no set-aside but the password field below, each check held
    # to its list (`expect\\`).
    'rr-part1': ('rr-part1/record', [
        ('dumps-first', 'compare_dumps', FIRST, 'recorded', F1, []),
        ('dumps-first-intended', 'compare_dumps', FIRST, INTENDED, F1I, []),
        ('dumps-ow', 'compare_dumps', 'overwrite', 'recorded/overwrite', O1, []),
        ('dumps-sy', 'compare_dumps', 'k2a-synchronize', 'recorded/k2a-synchronize', SY23, ['--reads']),
        ('dumps-sy-no-reads', 'compare_dumps', 'k2a-synchronize', 'recorded/k2a-synchronize', SY23, []),
        ('dumps-kpdx', 'compare_dumps', 'keepassdx', 'recorded/keepassdx', X1R, []),
        ('dialogs-first', 'compare_dialogs', FIRST + '/logs', 'recorded/logs', F1, ['--all']),
        ('dialogs-first-intended', 'compare_dialogs', FIRST + '/logs', INTENDED + '/logs', F1I, ['--all']),
        ('dialogs-ow', 'compare_dialogs', 'overwrite/logs', 'recorded/overwrite/logs', O1, ['--all']),
        ('dialogs-sy', 'compare_dialogs', 'k2a-synchronize/logs', 'recorded/k2a-synchronize/logs', SY23, ['--all']),
        ('dialogs-kpdx', 'compare_dialogs', 'keepassdx/logs', 'recorded/keepassdx/logs', X1R, ['--all']),
        ('screens-first', 'compare_screens', FIRST + '/logs', 'recorded/logs', F1, []),
        ('screens-first-intended', 'compare_screens', FIRST + '/logs', INTENDED + '/logs', F1I, []),
        ('screens-ow', 'compare_screens', 'overwrite/logs', 'recorded/overwrite/logs', O1, []),
        ('screens-sy', 'compare_screens', 'k2a-synchronize/logs', 'recorded/k2a-synchronize/logs', SY23, []),
        # The write-protected opening's unlock screen shows the password typed, which the kept log
        # writes as `<the password>` where the record keeps the throwaway file's: its field set
        # aside (the run's log before it was kept read 1 of 1 with nothing set aside, RUN.md 18.14).
        ('screens-kpdx', 'compare_screens', 'keepassdx/logs', 'recorded/keepassdx/logs', X1R,
         ['--aside', 'password_text_view']),
        ('tables', 'check:tables', '', None, [], []),
        ('overwrite', 'check:overwrite', 'overwrite', None, [], []),
        ('k2a_synchronize', 'check:k2a_synchronize', 'k2a-synchronize', None, [], []),
        ('keepassdx', 'check:keepassdx', 'keepassdx', None, [], []),
        ('tables-expected', 'claims', 'tables', 'rr-part1-tables', [], []),
        ('overwrite-expected', 'claims', 'overwrite', 'rr-part1-overwrite', [], []),
        ('k2a_synchronize-expected', 'claims', 'k2a_synchronize', 'rr-part1-synchronize', [], []),
        ('keepassdx-expected', 'claims', 'keepassdx', 'rr-part1-keepassdx', [], []),
    ]),
    # RUN.md 18.15's final runs, part 2: X1 to X6, K4 to K6 as one record, every comparison with the
    # scopes of the batches it ran and none set aside, KeePassDX's screens held as well with 18.10's
    # set-aside, which the records of X1, X2, X5 and X6 vary in (RUN.md 18.14, M1); each check held
    # to its list (`expect\\`).
    'rr-part2': ('rr-part2/record', [
        ('dumps-first', 'compare_dumps', FIRST, 'recorded', X1, ['-v']),
        ('dumps-first-intended', 'compare_dumps', FIRST, INTENDED, X1, ['-v']),
        ('dumps-kpdx', 'compare_dumps', 'keepassdx', 'recorded/keepassdx', DX2, ['-v']),
        ('dumps-kpdx-intended', 'compare_dumps', 'keepassdx', INTENDED + '/keepassdx', DX2, ['-v']),
        ('dumps-bg', 'compare_dumps', 'k2a-background', 'recorded/k2a-background', BG2, ['-v']),
        ('dumps-bg-reads', 'compare_dumps', 'k2a-background', 'recorded/k2a-background', BG2, ['--reads', '-v']),
        ('dumps-sy', 'compare_dumps', 'k2a-synchronize', 'recorded/k2a-synchronize', BG2_SY, ['-v']),
        ('dumps-sy-reads', 'compare_dumps', 'k2a-synchronize', 'recorded/k2a-synchronize', BG2_SY, ['--reads', '-v']),
        ('dialogs-first', 'compare_dialogs', FIRST + '/logs', 'recorded/logs', X1, ['--all']),
        ('dialogs-first-intended', 'compare_dialogs', FIRST + '/logs', INTENDED + '/logs', X1, ['--all']),
        ('dialogs-kpdx', 'compare_dialogs', 'keepassdx/logs', 'recorded/keepassdx/logs', DX2, ['--all']),
        ('dialogs-kpdx-intended', 'compare_dialogs', 'keepassdx/logs', INTENDED + '/keepassdx/logs', DX2, ['--all']),
        ('dialogs-bg', 'compare_dialogs', 'k2a-background/logs', 'recorded/k2a-background/logs', BG2, ['--all']),
        ('dialogs-sy', 'compare_dialogs', 'k2a-synchronize/logs', 'recorded/k2a-synchronize/logs', BG2_SY, ['--all']),
        ('screens-first', 'compare_screens', FIRST + '/logs', 'recorded/logs', X1, []),
        ('screens-first-aside', 'compare_screens', FIRST + '/logs', 'recorded/logs', X1, ASIDE),
        ('screens-first-intended-aside', 'compare_screens', FIRST + '/logs', INTENDED + '/logs', X1, ASIDE),
        ('screens-kpdx', 'compare_screens', 'keepassdx/logs', 'recorded/keepassdx/logs', DX2, []),
        ('screens-kpdx-aside', 'compare_screens', 'keepassdx/logs', 'recorded/keepassdx/logs', DX2, ASIDE),
        ('screens-kpdx-intended', 'compare_screens', 'keepassdx/logs', INTENDED + '/keepassdx/logs', DX2, []),
        ('screens-bg', 'compare_screens', 'k2a-background/logs', 'recorded/k2a-background/logs', BG2, []),
        ('screens-bg-aside', 'compare_screens', 'k2a-background/logs', 'recorded/k2a-background/logs', BG2,
         ['--aside', 'sftp_password']),
        ('screens-sy', 'compare_screens', 'k2a-synchronize/logs', 'recorded/k2a-synchronize/logs', BG2_SY, []),
        ('classes', 'compare_classes', 'keepassdx', 'recorded/keepassdx', [], []),
        ('times', 'compare_times', 'k2a-background', 'recorded/k2a-background', [], []),
        ('tables', 'check:tables', '', None, [], []),
        ('keepassdx', 'check:keepassdx', 'keepassdx', None, [], []),
        ('k2a_background', 'check:k2a_background', 'k2a-background', None, [], []),
        ('k2a_synchronize', 'check:k2a_synchronize', 'k2a-synchronize', None, [], []),
        ('tables-expected', 'claims', 'tables', 'rr-part2-tables', [], []),
        ('keepassdx-expected', 'claims', 'keepassdx', 'rr-part2-keepassdx', [], []),
        ('k2a_background-expected', 'claims', 'k2a_background', 'rr-part2-background', [], []),
        ('k2a_synchronize-expected', 'claims', 'k2a_synchronize', 'rr-part2-synchronize', [], []),
    ]),
    'k2a-bg': ('k2a-bg/record', [
        ('dumps-bg', 'compare_dumps', 'k2a-background', 'recorded/k2a-background', BG, []),
        ('dumps-bg-reads', 'compare_dumps', 'k2a-background', 'recorded/k2a-background', BG, ['--reads']),
        ('dumps-sy', 'compare_dumps', 'k2a-synchronize', 'recorded/k2a-synchronize', BG_SY, []),
        ('dumps-sy-reads', 'compare_dumps', 'k2a-synchronize', 'recorded/k2a-synchronize', BG_SY, ['--reads']),
        ('dialogs-bg', 'compare_dialogs', 'k2a-background/logs', 'recorded/k2a-background/logs', BG, ['--all']),
        ('dialogs-sy', 'compare_dialogs', 'k2a-synchronize/logs', 'recorded/k2a-synchronize/logs', BG_SY, ['--all']),
        ('screens-bg', 'compare_screens', 'k2a-background/logs', 'recorded/k2a-background/logs', BG, []),
        ('screens-bg-aside', 'compare_screens', 'k2a-background/logs', 'recorded/k2a-background/logs', BG,
         ['--aside', 'sftp_password']),
        ('screens-sy', 'compare_screens', 'k2a-synchronize/logs', 'recorded/k2a-synchronize/logs', BG_SY, []),
        ('times', 'compare_times', 'k2a-background', 'recorded/k2a-background', [], []),
        ('k2a_background', 'check:k2a_background', 'k2a-background', None, [], []),
        ('k2a_synchronize', 'check:k2a_synchronize', 'k2a-synchronize', None, [], []),
    ]),
}


# RUN.md 18.15: part 1's record with R1's cases and the write-protected opening run again after the
# correction of tapuntil's order, in place of part 1's runs of them; read as part 1's record was, each
# file named in the file comparisons' outputs (`-v`).
RECORDS['rr-part1-r1'] = ('rr-part1-r1/record', [
    (label, tool, fresh, rec, scopes, more + ['-v'] if tool == 'compare_dumps' else more)
    for label, tool, fresh, rec, scopes, more in RECORDS['rr-part1'][1]])


def py(script, *args, out):
    """A script of the branch run with this Python, its output written to out; (exit, last line)."""
    r = subprocess.run([sys.executable, '-I', '-X', 'utf8', script, *args], capture_output=True, encoding='utf-8',
                       errors='replace', check=False)
    with open(out, 'w', encoding='utf-8', newline='\n') as fh:
        fh.write(r.stdout + (('\n' + r.stderr) if r.stderr.strip() else ''))
    printed = r.stdout.strip().splitlines()
    # A check's count is its `== N claims, ...` line, which a list of what was not expected follows.
    last = next((x for x in reversed(printed) if x.startswith('== ') and ' claims, ' in x), None) or \
        (printed or [r.stderr.strip()[-200:]])[-1]
    return r.returncode, last


def prepare(name, where, out):
    """The record copied below SHORT and filled, its first measurement's part alone beside it; the
    outputs' directory below out."""
    work = os.path.join(out, name)
    shutil.rmtree(work, ignore_errors=True)
    os.makedirs(work)
    copy = os.path.join(SHORT, name, 'record')
    shutil.copytree(os.path.join(FR, where), copy)
    if os.path.exists(os.path.join(copy, 'same.sha256')):
        py(os.path.join(HERE, 'thin.py'), 'fill', copy, REC, out=os.path.join(work, 'fill.txt'))
    first = os.path.join(SHORT, name, 'first')
    os.makedirs(first)
    for n in os.listdir(copy):
        if n not in SUBS and n != 'same.sha256':
            src = os.path.join(copy, n)
            (shutil.copytree if os.path.isdir(src) else shutil.copy)(src, os.path.join(first, n))
    return work, copy, first


def readings(out, rows):
    """Every kept reading of section 17's batch (a run's `read.txt`, a gate's `gate\\read.txt`) held
    to the record's readings, each block the batch's cases were meant to leave expected."""
    store = os.path.join(A, 'k2a-store', 'recorded')
    work = os.path.join(out, 'readings')
    os.makedirs(work, exist_ok=True)
    for name in sorted(os.listdir(FR)):
        for sub in ('', 'gate'):
            got = os.path.join(FR, name, sub, 'read.txt')
            if not os.path.exists(got):
                continue
            label = name + ('-gate' if sub else '')
            rc, last = py(os.path.join(HERE, 'compare_read.py'), got, os.path.join(store, 'read-main.txt'),
                          os.path.join(store, 'read-dav.txt'), '--batch', 'k2a-store.txt',
                          out=os.path.join(work, label + '.txt'))
            rows.append(f'{"readings":<14} {label:<30} exit {rc}  {last[:200]}')
            print(rows[-1], flush=True)


# The runs of a tag held to the recorded run of their outcome (RUN.md 18.12, `k2a-bg\\tags\\`): the
# fresh tag, the recorded one. Their files were laid out alone in a scratch directory and not kept;
# their step logs are, in the record's logs.
TAGS = [('adv-r4', 'adv-r1'), ('bg-c-amcon-r2', 'bg-c-amcon-r1'), ('bg-c-amcon-r3', 'bg-c-amcon-r1'),
        ('bg-d-amcon-r1', 'bg-d-amcon-r2'), *((f'bg-d-amcon-r{n}', 'bg-d-amcon-r2') for n in range(4, 9))]


def tags(out, rows):
    """Each run of `TAGS`, its step log alone, held to the recorded run's log by the questions and
    the screens, that log expected."""
    work = os.path.join(out, 'tags')
    os.makedirs(work, exist_ok=True)
    for fresh, rec in TAGS:
        d = os.path.join(SHORT, 'tags', fresh)
        shutil.rmtree(d, ignore_errors=True)
        os.makedirs(os.path.join(d, 'sync'))
        shutil.copy(os.path.join(FR, 'k2a-bg', 'logs', 'k2a-sy', fresh + '.log'), os.path.join(d, 'sync'))
        scope = os.path.join(d, 'scope.txt')
        with open(scope, 'w', encoding='utf-8', newline='\n') as fh:
            fh.write(f'expect logs/sync/{rec}.log\n')
        suffix = (re.search(r'-r\d+$', fresh).group(0), re.search(r'-r\d+$', rec).group(0))
        mapped = ['--tag', f'{fresh}={rec}'] if suffix[0] == suffix[1] else ['--tag', f'{suffix[0]}={suffix[1]}']
        for label, tool, more in (('dialogs', 'compare_dialogs', ['--all']), ('screens', 'compare_screens', [])):
            rc, last = py(os.path.join(HERE, tool + '.py'), d, os.path.join(REC, 'k2a-background', 'logs'), '--scope',
                          scope, *mapped, *more, out=os.path.join(work, f'{fresh}-{label}.txt'))
            rows.append(f'{"tags":<14} {fresh + " " + label:<30} exit {rc}  {last[:200]}')
            print(rows[-1], flush=True)


# The pace measurement's runs (RUN.md 18.14, `rr-pace\\`): each fresh tag and the recorded run it is
# read in place of, E11's four in adv-r1's, E8's first three in the record's three and the others in
# the second's, whose flow they ran.
PACED = {**{f'adv-r{n}': 'adv-r1' for n in range(1, 5)},
         **{f'bg-d-amcon-r{n}': f'bg-d-amcon-r{n if n <= 3 else 2}' for n in range(1, 9)}}
# State c's two more runs of RUN.md 18.15 (`rr-part2\\restart\\`), read in the place of the record's
# only run of the state, whose pace they ran at.
RESTART = {'bg-c-amcon-r2': 'bg-c-amcon-r1', 'bg-c-amcon-r3': 'bg-c-amcon-r1'}


# E8's three runs of RUN.md 18.15 (`rr-part2\\`), each read in the place of a recorded run of the
# state that did not crash, and a run whose process was gone at `unattended` in the place of the
# record's run that crashed as well (paced's rule).
CRASHES = {'bg-d-amcon-r1': 'bg-d-amcon-r2', 'bg-d-amcon-r2': 'bg-d-amcon-r2', 'bg-d-amcon-r3': 'bg-d-amcon-r3'}


def restart(out, rows):
    paced(out, rows, 'rr-part2/restart/k2a-background', 'restart', RESTART)


def crashes(out, rows):
    paced(out, rows, 'rr-part2/record/k2a-background', 'crashes', CRASHES)


def paced(out, rows, where='rr-pace/record/k2a-background', name='paced', table=None):
    """Each run of the pace measurement read in its recorded run's place: a copy of the record's
    background part with the recorded run's directory, step log, verdict lines and expect lines
    replaced by the fresh run's under the recorded run's tag, as 18.12 read adv-r4 in adv-r1's place;
    then the background check over it, `compare_times.py`, and the comparisons held to the record
    with that run alone expected. A run of E8's state whose process was gone at `unattended`, the
    record's crash, is read in the place of the record's run that crashed as well, whose claims read
    the crash (RUN.md 18.14, M8)."""
    rec = os.path.join(REC, 'k2a-background')
    table = table or PACED
    work = os.path.join(out, name)
    os.makedirs(work, exist_ok=True)
    # The background part alone, with its lines of the record's manifest, filled (`thin.py`).
    src = os.path.join(SHORT, name, 'record')
    shutil.rmtree(src, ignore_errors=True)
    kept, sub = os.path.join(FR, os.path.dirname(where.rstrip('/'))), os.path.basename(where.rstrip('/'))
    shutil.copytree(os.path.join(kept, sub), os.path.join(src, sub))
    if os.path.exists(os.path.join(kept, 'same.sha256')):
        with open(os.path.join(kept, 'same.sha256'), encoding='utf-8') as fh:
            mine = [x for x in fh.read().splitlines() if x.split('  ', 1)[-1].startswith(sub + '/')]
        with open(os.path.join(src, 'same.sha256'), 'w', encoding='utf-8', newline='\n') as fh:
            fh.write('\n'.join(mine) + '\n')
        py(os.path.join(HERE, 'thin.py'), 'fill', src, REC, out=os.path.join(work, 'fill.txt'))
    fresh = os.path.join(src, sub)
    readings = []
    for f, t in table.items():
        log = os.path.join(fresh, 'logs', 'sync', f + '.log')
        if not os.path.exists(log):
            continue
        readings.append((f, t))
        with open(log, encoding='utf-8', errors='replace') as fh:
            gone = re.search(r'\| device unattended: \S+, pid ,', fh.read())
        if f.startswith('bg-d-amcon-') and t != 'bg-d-amcon-r1' and gone:
            # A run whose process was gone at `unattended`, the record's crash: read in the place
            # of the record's run that crashed as well, whose claims read the crash (M8).
            readings.append((f, 'bg-d-amcon-r1'))
    for f, t in readings:
        d = os.path.join(SHORT, name, f if t == table[f] else f'{f}-as-{t}')
        shutil.rmtree(d, ignore_errors=True)
        part = os.path.join(d, 'k2a-background')
        shutil.copytree(rec, part)
        shutil.rmtree(os.path.join(part, 'runs', t))
        shutil.copytree(os.path.join(fresh, 'runs', f), os.path.join(part, 'runs', t))

        def moved(text, f=f, t=t):
            return re.sub(re.escape(f) + r'(?!\d)', t, text)

        def put(path, text):
            with open(path, 'w', encoding='utf-8', newline='\n') as fh:
                fh.write(text)
        with open(os.path.join(fresh, 'logs', 'sync', f + '.log'), encoding='utf-8') as fh:
            put(os.path.join(part, 'logs', 'sync', t + '.log'), moved(fh.read()))
        with open(os.path.join(part, 'logs', 'sverdicts.txt'), encoding='utf-8') as fh:
            held = [x for x in fh.read().splitlines() if x and not x.startswith(t + '/')]
        with open(os.path.join(fresh, 'logs', 'sverdicts.txt'), encoding='utf-8') as fh:
            mine = [moved(x) for x in fh.read().splitlines() if x.startswith(f + '/')]
        put(os.path.join(part, 'logs', 'sverdicts.txt'), '\n'.join(held + mine) + '\n')
        if os.path.exists(os.path.join(fresh, 'logs', f'expect-{f}.txt')):
            with open(os.path.join(fresh, 'logs', f'expect-{f}.txt'), encoding='utf-8') as fh:
                put(os.path.join(part, 'logs', f'expect-{t}.txt'), moved(fh.read()))
        scope = os.path.join(d, 'scope.txt')
        put(scope, f'expect runs/{t}/*\nexpect logs/sync/{t}.log\nkey logs/sverdicts.txt:{t}/*\n')
        for label, tool, args in (
                ('k2a_background', os.path.join(A, 'checks', 'k2a_background.py'), ['--root', part]),
                ('times', os.path.join(HERE, 'compare_times.py'), [part, rec]),
                ('dumps', os.path.join(HERE, 'compare_dumps.py'), [part, rec, '--scope', scope]),
                ('dumps-reads', os.path.join(HERE, 'compare_dumps.py'), [part, rec, '--scope', scope, '--reads']),
                ('dialogs', os.path.join(HERE, 'compare_dialogs.py'),
                 [os.path.join(part, 'logs'), os.path.join(rec, 'logs'), '--scope', scope, '--all']),
                ('screens', os.path.join(HERE, 'compare_screens.py'),
                 [os.path.join(part, 'logs'), os.path.join(rec, 'logs'), '--scope', scope])):
            rc, last = py(tool, *args, out=os.path.join(work, f'{os.path.basename(d)}-{label}.txt'))
            rows.append(f'{name:<14} {f + " as " + t + " " + label:<40} exit {rc}  {re.sub(r"^== ", "", last)[:180]}')
            print(rows[-1], flush=True)


def main(argv):
    global SHORT
    out = os.path.abspath(argv[0])
    names = argv[1:] or [*RECORDS, 'readings', 'tags', 'paced', 'restart', 'crashes']
    os.makedirs(out, exist_ok=True)
    SHORT = tempfile.mkdtemp(prefix='reread-')
    try:
        return read(out, names)
    finally:
        shutil.rmtree(SHORT, ignore_errors=True)


def read(out, names):
    intended = os.path.join(SHORT, 'intended')
    py(os.path.join(HERE, 'intended.py'), REC, intended, out=os.path.join(out, 'intended.txt'))
    rows = []
    for name in names:
        if name in ('readings', 'tags', 'paced', 'restart', 'crashes'):
            {'readings': readings, 'tags': tags, 'paced': paced, 'restart': restart, 'crashes': crashes}[name](out, rows)
            continue
        where, recipe = RECORDS[name]
        if where is None:
            work, copy, first = os.path.join(out, name), A, None
            os.makedirs(work, exist_ok=True)
        else:
            work, copy, first = prepare(name, where, out)
        for label, tool, fresh, rec, scopes, more in recipe:
            f = fresh.replace(FIRST, first) if fresh.startswith(FIRST) else os.path.join(copy, fresh)
            target = os.path.join(work, label + '.txt')
            if tool == 'claims':
                # A check's output of this reading held to the claims expected not to hold (`expect\\`).
                rc, last = py(os.path.join(HERE, 'claims.py'), os.path.join(work, fresh + '.txt'),
                              os.path.join(HERE, 'expect', rec + '.txt'), out=target)
            elif tool.startswith('check:'):
                rc, last = py(os.path.join(A, 'checks', tool[6:] + '.py'), '--root', f, out=target)
            else:
                r = rec.replace(INTENDED, intended) if rec.startswith(INTENDED) else os.path.join(A, rec)
                words = [x for s in scopes for x in ('--scope', s)]
                rc, last = py(os.path.join(HERE, tool + '.py'), f, r, *words, *more, out=target)
            rows.append(f'{name:<14} {label:<30} exit {rc}  {re.sub(r"^== ", "", last)[:200]}')
            print(rows[-1], flush=True)
            if tool == 'compare_dumps' and '--near' not in more:
                # The same with the moments' equality held to the second, which the pace of a run
                # decides at a second's distance (RUN.md 18.13): what NEAR sets aside.
                rc, last = py(os.path.join(HERE, tool + '.py'), f, r, *words, *more, '--near', '0',
                              out=os.path.join(work, label + '-near0.txt'))
                rows.append(f'{name:<14} {label + "-near0":<30} exit {rc}  {last[:200]}')
                print(rows[-1], flush=True)
    with open(os.path.join(out, 'summary.txt'), 'w', encoding='utf-8', newline='\n') as fh:
        fh.write('\n'.join(rows) + '\n')
    return 0


if __name__ == '__main__':
    sys.exit(main(sys.argv[1:]))
