# cspell:ignore sha
"""Keeps a fresh record without a second copy of what is the record's byte for byte, and puts it
back for a comparison to be made again (RUN.md 18.11).

    uv run --no-project python -I -X utf8 thin.py thin <fresh record> [<recorded root>]
    uv run --no-project python -I -X utf8 thin.py fill <fresh record> [<recorded root>]

A fresh record lays each family out below its root as the families' records are laid out below
`recorded\\` (`layout.py`), so a fresh file and the recorded file of the same place have the same
path below the two roots. `thin` takes away every fresh file whose text is the recorded file's byte
for byte, line ends read as the repository holds them (LF), and writes its path and SHA-256 into
`same.sha256` at the fresh record's root, in `sha256sum`'s form, sorted; a file that differs, and a
file the record does not have, stay whole. `fill` copies each file `same.sha256` names back from the
record, holding it to its hash first, so that `compare_dumps.py` and the checks read the fresh
record whole again. <recorded root> is `recorded\\` beside this directory when not given.

Prints the files and lines taken away or put back, and exits 1 when a file named does not hold its
hash.
"""
import hashlib
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
RECORDED = os.path.join(os.path.dirname(HERE), 'recorded')
MANIFEST = 'same.sha256'


def text(path):
    """A file's bytes, its line ends LF, as the repository holds a text file."""
    with open(path, 'rb') as f:
        return f.read().replace(b'\r\n', b'\n')


def thin(fresh, rec):
    same, lines, kept = [], 0, 0
    for d, _, files in os.walk(fresh):
        for f in files:
            p = os.path.join(d, f)
            rel = os.path.relpath(p, fresh)
            r = os.path.join(rec, rel)
            if rel == MANIFEST or not os.path.isfile(r):
                kept += 1
                continue
            mine = text(p)
            if mine != text(r):
                kept += 1
                continue
            same.append((hashlib.sha256(mine).hexdigest(), rel.replace(os.sep, '/')))
            lines += mine.count(b'\n')
            os.remove(p)
    old = []
    if os.path.exists(os.path.join(fresh, MANIFEST)):
        with open(os.path.join(fresh, MANIFEST), encoding='utf-8') as f:
            old = [tuple(x.split('  ', 1)) for x in f.read().splitlines() if x]
    named = sorted(set(old + same), key=lambda x: x[1])
    if named:
        with open(os.path.join(fresh, MANIFEST), 'w', encoding='utf-8', newline='\n') as f:
            f.writelines(f'{h}  {rel}\n' for h, rel in named)
    print(f'{len(same)} files the record\'s byte for byte, {lines} lines, taken away and named in {MANIFEST}; '
          f'{kept} kept whole')
    return 0


def fill(fresh, rec):
    bad = n = lines = 0
    with open(os.path.join(fresh, MANIFEST), encoding='utf-8') as f:
        for x in f.read().splitlines():
            if not x:
                continue
            h, rel = x.split('  ', 1)
            body = text(os.path.join(rec, rel))
            if hashlib.sha256(body).hexdigest() != h:
                print(f'NOT THE HASH NAMED: {rel}')
                bad += 1
                continue
            p = os.path.join(fresh, rel)
            os.makedirs(os.path.dirname(p), exist_ok=True)
            with open(p, 'wb') as out:
                out.write(body)
            n += 1
            lines += body.count(b'\n')
    print(f'{n} files put back from the record, {lines} lines; {bad} not')
    return 1 if bad else 0


def main(argv):
    what, fresh = argv[0], os.path.abspath(argv[1])
    rec = os.path.abspath(argv[2]) if len(argv) > 2 else RECORDED
    return {'thin': thin, 'fill': fill}[what](fresh, rec)


if __name__ == '__main__':
    sys.exit(main(sys.argv[1:]))
