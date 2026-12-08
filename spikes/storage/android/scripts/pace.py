"""A case's pace (RUN.md 5.2): the moments a case whose outcome is a race inside the program keeps
its steps apart by (PACE on its batch line, run.py, and steps.Runner's `pace`). A pace file below
`pace\\` holds a line a step, `<moment> <step label> <command>`, the moment in seconds from the
case's first step; `#` lines are remarks. Before each step whose label and command come next in the
file, the case waits until as long has passed since its last paced step as the file has between the
two, and a step that takes longer is not made up for, so that every interval is at least the
file's. A step the file does not have is not paced; the steps are matched in order.
"""


def load(path):
    """A pace file as steps.Runner takes it: [(moment, key)]."""
    with open(path, encoding='utf-8') as fh:
        return [(float(x.split(' ', 1)[0]), x.split(' ', 1)[1]) for x in fh.read().splitlines()
                if x and not x.startswith('#')]
