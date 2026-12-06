# cspell:ignore kdbx confpassword
"""Writes the record as the old flows meant it where the old driver's keys went elsewhere, so that
the port of each of those steps, which makes the edit its flow meant, is held to the intended outcome
(RUN.md 18.10 and 18.11).

    uv run --no-project python -I -X utf8 intended.py <recorded record> <intended record>

Each record cell put right is superseded by the port's case, and the record stays what the old
driver did. The intended record is the record with exactly those lines put right and nothing else,
every other file copied unchanged (the first measurement's KeePassDX and KeePassDroid runs, their
logs, the bases and step 8's labels at the root, the KeePassDX measurement's record whole below
`keepassdx\\`), so that `compare_dumps.py`, `compare_dialogs.py --all` and `compare_screens.py` read
it as a record:

- **A-X07**, the first measurement's KeePassDX step 2: `kpdx-edit-e1.flow` appended `-phone` to E1's
  password and the keys landed in E1's title. In run `edit-e1`'s dump and diff and in step 8's label
  `kpdx-edit-e1`, E1's title back to `E1` and its password `pw-e1-not-real-phone` (E1's own lines;
  its history items are as recorded); in the step log the group view listed after the save, and the
  append's message, naming E1 by `E1`. 20 lines.
- **A-D09**, the first measurement's KeePassDroid step 2 in the attempt it did not count:
  `kpd-edit-e1.flow` appended `-phone` to E1's password and its confirmation and the keys went to a
  label, so the editor was saved with nothing typed. In that attempt's dump E1's password
  `pw-e1-not-real-phone`, and in its diff the change of the password, as the counted run's diff has
  it; in its step log the entry shown after the save with the password's 20 characters, and the
  appends' messages counting the 14 characters the field held. 4 lines, and the diff's hunk of 4.
- **D10**, the KeePassDX measurement's chain G, s02: `-n` appended to G's notes landed before the
  notes' last two characters, the old driver's MOVE_END having gone to the end of the visible line
  of the wrapping field; put at the end of the notes in the step's dump and diff, the chain's last
  file and the two synchronize labels of those files, and the append's message and the next
  listing of the dialog in the step log. 25 lines.
- **D11**, the same measurement's chain G2, s04: `added,` appended to G's tags left `team` out; G's
  tags `[added;kpg.reader;team]` in the step's dump and diff, the chain's last file and
  `final-verdicts.txt`, and the append's message and the next listing of the dialog in the step
  log. 6 lines.

Prints each line changed and the count of each, and exits 1 when a count is not the one named.
"""
import os
import shutil
import sys

X07_DUMP = [('E E1 S Title p=0 "E1-phone"', 'E E1 S Title p=0 "E1"'),
            ('E E1 S Password p=1 "pw-e1-not-real"', 'E E1 S Password p=1 "pw-e1-not-real-phone"')]
# The diff's lines, `< ` the base's and `> ` the run's: the title kept, the password changed.
X07_DIFF = [('< E E1 S Title p=0 "E1"', '< E E1 S Password p=1 "pw-e1-not-real"'),
            ('> E E1 S Title p=0 "E1-phone"', '> E E1 S Password p=1 "pw-e1-not-real-phone"')]
X07_LOG = [("text='E1-phone' desc=", "text='E1' desc="),
           ("appended '-phone': 'E1-phone'", "appended '-phone': 'pw-e1-not-real-phone'")]
D09_DUMP = [('E E1 S Password p=1 "pw-e1-not-real"', 'E E1 S Password p=1 "pw-e1-not-real-phone"')]
# The counted run's hunk of the password, put before the hunk of E1's history count.
D09_HUNK = ['57c73', '< E E1 S Password p=1 "pw-e1-not-real"', '---', '> E E1 S Password p=1 "pw-e1-not-real-phone"']
D09_LOG = [("appended to the focused field (was 0 characters)", "appended to the focused field (was 14 characters)")]
D09_LIST = ("id=entry_password               text='" + '•' * 14 + "'",
            "id=entry_password               text='" + '•' * 20 + "'")
D10 = [('\\"CRU..L..\\"-n}}"', '\\"CRU..L..\\"}}-n"'), ('"CRU..L.."-n}}', '"CRU..L.."}}-n')]
D11 = [('[added;kpg.reader]', '[added;kpg.reader;team]'), ("'kpg.reader, added, '", "'kpg.reader, team, added, '"),
       ("text='added, kpg.reader, '", "text='added, kpg.reader, team, '")]


def rewrite(path, pairs, whole_line):
    with open(path, encoding='utf-8', newline='') as fh:
        lines = fh.read().split('\n')
    n = 0
    for i, x in enumerate(lines):
        for a, b in pairs:
            if (x.rstrip('\r') == a) if whole_line else (a in x):
                print(f'{os.path.basename(path)}:{i + 1}: {x.strip()[:90]}  ->  {x.replace(a, b).strip()[:90]}')
                lines[i] = x.replace(a, b)
                n += 1
    with open(path, 'w', encoding='utf-8', newline='') as fh:
        fh.write('\n'.join(lines))
    return n


def insert_before(path, before, new):
    with open(path, encoding='utf-8', newline='') as fh:
        lines = fh.read().split('\n')
    i = next(i for i, x in enumerate(lines) if x.rstrip('\r') == before)
    cr = '\r' if lines[i].endswith('\r') else ''
    lines[i:i] = [x + cr for x in new]
    print(f'{os.path.basename(path)}:{i + 1}: {len(new)} lines put before {before}')
    with open(path, 'w', encoding='utf-8', newline='') as fh:
        fh.write('\n'.join(lines))
    return len(new)


def everywhere(top, pairs):
    """Every line holding a text of pairs, in a file or every file below a directory."""
    n = 0
    paths = [top] if os.path.isfile(top) else [os.path.join(d, f) for d, _, fs in os.walk(top) for f in sorted(fs)]
    for p in paths:
        if True:
            with open(p, encoding='utf-8', errors='replace') as fh:
                body = fh.read()
            if any(a in body for a, _ in pairs):
                n += rewrite(p, pairs, False)
    return n


def x07(out):
    run = os.path.join(out, 'runs', 'kpdx', 'edit-e1', 'kpdx-edit-e1.kdbx.')
    n = rewrite(run + 'dump.txt', X07_DUMP, True) + rewrite(run + 'diff.txt', X07_DIFF, True)
    n += rewrite(os.path.join(out, 'logs', 'runs', 'kpdx', 'edit-e1.log'), X07_LOG, False)
    label = os.path.join(out, 'sync', 'kpdx-edit-e1')
    for name in ('phone', 'into-kp', 'into-phone'):
        n += rewrite(os.path.join(label, name + '.dump.txt'), X07_DUMP, True)
    for name in ('into-kp', 'into-phone'):
        for other in ('base', 'keepass'):
            n += rewrite(os.path.join(label, f'{name}.vs-{other}.diff.txt'), X07_DIFF, True)
    return n


def d09(out):
    run = os.path.join(out, 'runs', 'kpd', 'not-counted', 'edit-e1-password-not-typed', 'kpd-edit-e1.kdbx.')
    n = rewrite(run + 'dump.txt', D09_DUMP, True)
    n += insert_before(run + 'diff.txt', '62c78', D09_HUNK)
    log = os.path.join(out, 'logs', 'runs', 'kpd', 'not-counted', 'edit-e1-password-not-typed.log')
    n += rewrite(log, D09_LOG, False)
    # The entry shown after the save, the last listing of the log, its password's 20 characters.
    with open(log, encoding='utf-8', newline='') as fh:
        lines = fh.read().split('\n')
    i = max(i for i, x in enumerate(lines) if D09_LIST[0] in x)
    lines[i] = lines[i].replace(*D09_LIST)
    print(f'{os.path.basename(log)}:{i + 1}: the password listed with 20 characters')
    with open(log, 'w', encoding='utf-8', newline='') as fh:
        fh.write('\n'.join(lines))
    return n + 1


def main(argv):
    rec, out = argv[:2]
    for part in (os.path.join('runs', 'kpdx'), os.path.join('runs', 'kpd'), os.path.join('logs', 'runs', 'kpdx'),
                 os.path.join('logs', 'runs', 'kpd'), 'base', 'sync', 'keepassdx'):
        shutil.copytree(os.path.join(rec, part), os.path.join(out, part), dirs_exist_ok=True)
    counts = {'A-X07': (x07(out), 20), 'A-D09': (d09(out), 8)}
    kpdx = os.path.join(out, 'keepassdx')
    counts['D10'] = (sum(everywhere(os.path.join(kpdx, *p), D10) for p in (
        ('runs', 'kpdx', 'ch-group'), ('sync', 'back-ch-group-kpdx-ch-group'), ('sync', 'back-ch-group-s02-notes'),
        ('logs', 'runs', 'kpdx', 'ch-group.log'))), 25)
    counts['D11'] = (sum(everywhere(os.path.join(kpdx, *p), D11) for p in (
        ('runs', 'kpdx', 'ch-group2'), ('logs', 'final-verdicts.txt'), ('logs', 'runs', 'kpdx', 'ch-group2.log'))), 6)
    bad = 0
    for k, (n, want) in counts.items():
        print(f'{k}: {n} lines changed' + ('' if n == want else f', NOT the {want} named'))
        bad += n != want
    return 1 if bad else 0


if __name__ == '__main__':
    sys.exit(main(sys.argv[1:]))
