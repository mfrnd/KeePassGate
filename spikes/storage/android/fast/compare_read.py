"""Holds a fresh reading to the recorded one, block by block.

    uv run --no-project python -I -X utf8 compare_read.py <fresh read.txt> <recorded read.txt>...

Each reading is the product's `K2aStoreFilesTests.Read_the_runs` output: a block per file, headed
`== <program> <tag>: opened ...`. A fresh block is compared with the recorded block of the same
header, line for line, with one thing set aside: the file's size on the line `file N bytes`, which
the random IVs of every save move by a 16-byte block now and then (`RUN.md` 8.5). `--as
<program>=<recorded program>` reads a fresh program's blocks against another program's record, and
`--tag <fresh suffix>=<recorded suffix>` a tag ending in one run number against another, so that a
second run is held to the first run's record as well. Prints a line per fresh block and exits 0 when
every fresh block has a recorded block and every one is the same.
"""
import re
import sys


def blocks(path):
    out, cur, head = {}, None, None
    with open(path, encoding='utf-8') as f:
        for line in f.read().splitlines():
            if line.startswith('== '):
                head = line
                cur = out.setdefault(head, [])
                continue
            if cur is not None:
                cur.append(re.sub(r'^(  file )\d+( bytes)', r'\1N\2', line))
    return out


def main(argv):
    renames, tags, files = {}, [], []
    i = 0
    while i < len(argv):
        if argv[i] == '--as':
            a, b = argv[i + 1].split('=', 1)
            renames[a] = b
            i += 2
        elif argv[i] == '--tag':
            a, b = argv[i + 1].split('=', 1)
            tags.append((a, b))
            i += 2
        else:
            files.append(argv[i])
            i += 1
    fresh = blocks(files[0])
    recorded = {}
    for f in files[1:]:
        recorded.update(blocks(f))
    bad = 0
    for head, lines in fresh.items():
        m = re.match(r'== (\S+) (\S+):(.*)$', head)
        prog, tag, rest = m.group(1), m.group(2), m.group(3)
        prog = renames.get(prog, prog)
        for a, b in tags:
            tag = re.sub(re.escape(a) + r'(-cache)?$', lambda x, b=b: b + (x.group(1) or ''), tag)
        want = f'== {prog} {tag}:{rest}'
        if want not in recorded:
            print(f'NO RECORD {head} (looked for {want})')
            bad += 1
            continue
        rec = recorded[want]
        if rec == lines:
            print(f'same      {head}  ~  {want} ({len(lines)} lines)')
            continue
        bad += 1
        print(f'DIFFERS   {head}  ~  {want}')
        for k in range(max(len(rec), len(lines))):
            r = rec[k] if k < len(rec) else '<none>'
            n = lines[k] if k < len(lines) else '<none>'
            if r != n:
                print(f'   line {k + 1}: recorded {r!r}')
                print(f'   line {k + 1}: fresh    {n!r}')
    print(f'{len(fresh)} blocks, {len(fresh) - bad} the same, {bad} not')
    return 0 if bad == 0 and fresh else 1


if __name__ == '__main__':
    sys.exit(main(sys.argv[1:]))
