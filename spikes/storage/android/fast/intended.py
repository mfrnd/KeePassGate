# cspell:ignore kdbx
"""Writes the first measurement's KeePassDX record as its step 2 meant it, so that the port of that
step, which makes the edit the flow meant, is held to the intended outcome (RUN.md 18.10).

    uv run --no-project python -I -X utf8 intended.py <recorded record> <intended record>

`kpdx-edit-e1.flow` appended `-phone` to E1's password; the old driver's keystrokes landed in E1's
title (RUN.md 5, `measured-android.md` 4.4), and the record holds that title edit. The port types
the password, as the maintainer ruled, so the record's cell is superseded and stays as what the old
driver did. The intended record is the record with exactly that put right and nothing else:
in run `edit-e1`'s dump and diff, E1's title back to `E1` and its password `pw-e1-not-real-phone`
(E1's own lines; its history items are as recorded), and in its step log the group view listed after
the save, and the append's message, naming E1 by `E1`; and in step 8's label `kpdx-edit-e1`, which
synchronizes that file with KeePass's copy, the same two lines of E1 in its three dumps and in the
four diffs against the base and against KeePass's copy (the diffs against the phone's file hold no
line of E1's). Every other file of KeePassDX's runs, every other label, and the bases, are copied
unchanged, so that `compare_dumps.py`, `compare_dialogs.py --all` and `compare_screens.py` read the
intended record as a record. Prints each line changed.
"""
import os
import shutil
import sys

DUMP = [('E E1 S Title p=0 "E1-phone"', 'E E1 S Title p=0 "E1"'),
        ('E E1 S Password p=1 "pw-e1-not-real"', 'E E1 S Password p=1 "pw-e1-not-real-phone"')]
# The diff's lines, `< ` the base's and `> ` the run's: the title kept, the password changed.
DIFF = [('< E E1 S Title p=0 "E1"', '< E E1 S Password p=1 "pw-e1-not-real"'),
        ('> E E1 S Title p=0 "E1-phone"', '> E E1 S Password p=1 "pw-e1-not-real-phone"')]
LOG = [("text='E1-phone' desc=", "text='E1' desc="),
       ("appended '-phone': 'E1-phone'", "appended '-phone': 'pw-e1-not-real-phone'")]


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


def main(argv):
    rec, out = argv[:2]
    for part in (os.path.join('runs', 'kpdx'), os.path.join('logs', 'runs', 'kpdx'), 'base', 'sync'):
        shutil.copytree(os.path.join(rec, part), os.path.join(out, part), dirs_exist_ok=True)
    run = os.path.join(out, 'runs', 'kpdx', 'edit-e1', 'kpdx-edit-e1.kdbx.')
    n = rewrite(run + 'dump.txt', DUMP, True) + rewrite(run + 'diff.txt', DIFF, True)
    n += rewrite(os.path.join(out, 'logs', 'runs', 'kpdx', 'edit-e1.log'), LOG, False)
    label = os.path.join(out, 'sync', 'kpdx-edit-e1')
    for name in ('phone', 'into-kp', 'into-phone'):
        n += rewrite(os.path.join(label, name + '.dump.txt'), DUMP, True)
    for name in ('into-kp', 'into-phone'):
        for other in ('base', 'keepass'):
            n += rewrite(os.path.join(label, f'{name}.vs-{other}.diff.txt'), DIFF, True)
    print(f'{n} lines changed')
    return 0 if n == 20 else 1


if __name__ == '__main__':
    sys.exit(main(sys.argv[1:]))
