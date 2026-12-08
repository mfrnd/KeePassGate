"""The claims a check expects not to hold on the ground: its list in `scripts\\expect\\<name>.txt`, a
line per claim or per fnmatch glob of claims, `<id or glob> <why>`, and `#` remarks (RUN.md 3, 5.6).
A check exits 0 when exactly the claims its list names do not hold; `scripts\\claims.py` holds a
check's output to the same list."""
import os
from fnmatch import fnmatchcase

LISTS = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'scripts', 'expect')


def known(name, ids):
    """The claim ids of `ids` the list `name` names."""
    path = os.path.join(LISTS, name + '.txt')
    if not os.path.exists(path):
        return set()
    with open(path, encoding='utf-8') as fh:
        globs = [x.strip().partition(' ')[0] for x in fh.read().splitlines() if x.strip() and not x.startswith('#')]
    return {c for c in ids if any(fnmatchcase(c, g) for g in globs)}
