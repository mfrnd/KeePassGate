"""ADDED (write families): the files `vectors.py --writes --split DIR` writes, held to the single file
`--writes` prints.

  uv run --no-project python -I -X utf8 compare_families.py FAMILIES SINGLE

FAMILIES is a directory of the files `StoreWrite<Family>Vectors.json`, SINGLE the file of the writes as a
whole (`recorded-restates\\vectors\\StoreWriteVectors.json`, `recorded-compaction\\vectors\\
StoreWriteVectors.json`). It holds every sequence of SINGLE to be in exactly one file of FAMILIES, in the
file of the family its name begins with, its lines the same bytes in both files but the line ends; no file
to hold a sequence SINGLE does not; each file to hold the members `about` and `sequences` alone, written
in the form `--writes` prints them; and the `about` of each file to be the text SINGLE's `about` holds
before the first family's part followed by the family's own part, those parts joined in their order after
that text being SINGLE's `about`.
"""
import json
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
FAMILY_ORDER = ('Acts', 'Rules', 'Form', 'Lost', 'Answers', 'Seal', 'Starts', 'Restates', 'Compaction')
PREFIXES = {'Rules': 'rules, ', 'Form': 'form, ', 'Lost': 'lost, ', 'Answers': 'answers, ', 'Seal': 'seal, ',
            'Starts': 'starts, ', 'Restates': 'restates, ', 'Compaction': 'compaction, '}


def text(path):
    with open(path, 'rb') as f:
        return f.read().replace(b'\r\n', b'\n').decode('utf-8')


def blocks(content):
    """Each sequence's lines in a file the form `--writes` prints, by name: from the line that opens it,
    indented by four spaces, to the line that closes it at the same indent."""
    made, name, lines = {}, None, []
    for line in content.split('\n'):
        if name is None:
            if line.startswith('    "') and line.endswith('{'):
                name, lines = json.loads(line.strip()[:-1].rstrip().rstrip(':')), [line]
        else:
            lines.append(line)
            if line in ('    }', '    },'):
                lines[-1] = '    }'
                made[name] = '\n'.join(lines)
                name = None
    return made


def family_of(name):
    return next((f for f, prefix in PREFIXES.items() if name.startswith(prefix)), 'Acts')


def main():
    sys.stdout.reconfigure(newline='\n')
    target, single = sys.argv[1], sys.argv[2]
    whole_text = text(single)
    whole = json.loads(whole_text)
    whole_blocks = blocks(whole_text)
    assert set(whole_blocks) == set(whole['sequences']), 'the blocks of the single file'
    names = sorted(n for n in os.listdir(target) if n.startswith('StoreWrite') and n.endswith('Vectors.json'))
    families = [n[len('StoreWrite'):-len('Vectors.json')] for n in names]
    print('files: %s' % ', '.join(names))
    wrong = 0
    seen = {}
    parts = {}
    for name, family in zip(names, families):
        content = text(os.path.join(target, name))
        held = json.loads(content)
        if sorted(held) != ['about', 'sequences']:
            print('%s: members %s' % (name, ', '.join(sorted(held))))
            wrong += 1
        if content != json.dumps(held, indent=2, sort_keys=True) + '\n':
            print('%s: not in the form --writes prints' % name)
            wrong += 1
        held_blocks = blocks(content)
        same = 0
        for sequence in held['sequences']:
            if family_of(sequence) != family:
                print('%s: holds %s, of the family %s' % (name, sequence, family_of(sequence)))
                wrong += 1
            if sequence in seen:
                print('%s: holds %s, held by %s as well' % (name, sequence, seen[sequence]))
                wrong += 1
            seen[sequence] = name
            if sequence not in whole['sequences']:
                print('%s: holds %s, which the single file does not' % (name, sequence))
                wrong += 1
            elif held_blocks.get(sequence) != whole_blocks[sequence]:
                print('%s: %s DIFFERS' % (name, sequence))
                wrong += 1
            else:
                same += 1
        parts[family] = held['about']
        print('%s: %d sequences, each the same bytes as in the single file' % (name, same))
    missing = sorted(set(whole['sequences']) - set(seen))
    for sequence in missing:
        print('not in any file: %s' % sequence)
    wrong += len(missing)
    shared = parts.get('Acts', '')
    joined = shared
    for family in FAMILY_ORDER[1:]:
        if family in parts:
            if not parts[family].startswith(shared):
                print('%s: its about does not begin with the shared text' % family)
                wrong += 1
            joined += parts[family][len(shared):]
    print('about: %s' % ('the shared text and the families\' parts, joined in their order, are the single file\'s'
                         if joined == whole['about'] else 'DIFFERS'))
    wrong += joined != whole['about']
    print('%d sequences in %d files; %s' % (len(seen), len(names), 'nothing differs' if not wrong else
                                            '%d things differ' % wrong))
    sys.exit(1 if wrong else 0)


if __name__ == '__main__':
    main()
