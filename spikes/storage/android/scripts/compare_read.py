"""Holds a fresh reading to the recorded one, block by block, in both directions: the k2a-store measurement's
reading of a run to the ground's (RUN.md 5.6), or any two readings alike.

    uv run --no-project python -I -X utf8 compare_read.py <fresh read.txt> <recorded read.txt>...
        [--batch <batch file>]...

Each reading is the product's `K2aStoreFilesTests.Read_the_runs` output: a block per file, headed
`== <program> <tag>: opened ...`. A fresh block is compared with the recorded block of the same
header, line for line, with one thing set aside: the file's size on the line `file N bytes`, which
the random IVs of every save move by a 16-byte block now and then (`RUN.md` 8). `--as
<program>=<recorded program>` reads a fresh program's blocks against another program's record, and
`--tag <fresh suffix>=<recorded suffix>` a tag ending in one run number against another, so that a
second run is held to the first run's record as well. And every recorded block of the cases the run
was meant to make must have its fresh block: with `--batch`, the blocks of each batch line's tag
(the tag, and its `-cache` where the record holds one), else every recorded block. A case that
left no file has no block (`run.py` takes away an earlier run's file of the tag when a case
starts), and its recorded block with no fresh block is a failure. Prints a line per fresh block and
per recorded block with no fresh one, and exits 0 when every fresh block has a recorded block,
every one is the same, and every expected recorded block has its fresh block.
"""
import os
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


def batch_tags(path):
    with open(path, encoding='utf-8') as f:
        return {x.split()[3] for x in f.read().splitlines() if x.strip() and not x.startswith('#')}


def main(argv):
    renames, tags, files, batches = {}, [], [], []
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
        elif argv[i] == '--batch':
            b = argv[i + 1]
            batches.append(b if os.path.exists(b) else os.path.join(os.path.dirname(os.path.abspath(__file__)),
                                                                    'batches', b))
            i += 2
        else:
            files.append(argv[i])
            i += 1
    fresh = blocks(files[0])
    recorded = {}
    for f in files[1:]:
        recorded.update(blocks(f))
    meant = set().union(*(batch_tags(b) for b in batches)) if batches else None
    bad, answered = 0, set()
    for head, lines in fresh.items():
        m = re.match(r'== (\S+) (\S+):(.*)$', head)
        prog, tag, rest = m.group(1), m.group(2), m.group(3)
        prog = renames.get(prog, prog)
        for a, b in tags:
            tag = re.sub(re.escape(a) + r'(-cache)?$', lambda x, b=b: b + (x.group(1) or ''), tag)
        want = f'== {prog} {tag}:{rest}'
        answered.add(want)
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
    missing = 0
    for head in recorded:
        tag = re.match(r'== \S+ (\S+):', head).group(1)
        if head in answered or (meant is not None and re.sub(r'-cache$', '', tag) not in meant):
            continue
        print(f'MISSING   {head}')
        missing += 1
    print(f'{len(fresh)} blocks, {len(fresh) - bad} the same, {bad} not; {missing} recorded with no fresh block')
    return 0 if bad == 0 and fresh and not missing else 1


if __name__ == '__main__':
    sys.exit(main(sys.argv[1:]))
