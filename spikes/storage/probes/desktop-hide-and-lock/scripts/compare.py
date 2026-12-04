"""Holds the second run of each window guard case to its first.

    uv run --no-project python -I -X utf8 compare.py <runs directory> <case> [<case> ...]

For each case, `<case>-1` and `<case>-2` under the runs directory are compared after masking what
differs between two runs by its nature: clock times, the date of the run, process numbers, window
handles, picture sizes, the identifiers KeePass draws for a copy, the file's hash and size, and how
many `DragOver` events a drag raised (the pointer's path). What is compared:

- `run.log`: every line the driver wrote (each step, each window read, each menu item read);
- `plugin.log`: the lines that say what the plugin saw and did (windows added and removed, saves
  cancelled, keys swallowed, drags refused, the store's fingerprint), counted where they repeat;
- `diff.txt`: what the file held afterwards against what it held before.

Lines that differ only in their order count as the same: a copy's identifier is drawn anew,
and the dump lists entries in identifier order.

Prints `same` or the differing lines, per file and case, and exits 1 if anything differs.
"""

import re
import sys
from collections import Counter
from pathlib import Path

MASKS = [
    (re.compile(r"^﻿"), ""),
    (re.compile(r"\bcase (\S+) run \d+\b"), r"case \1 run N"),
    (re.compile(r" H2026-12-\d{2}T\d{2}:\d{2}:\d{2}Z"), " H-DATE"),
    # Find, All was opened through UI automation in the first runs of g1 and through the place
    # the plugin gives in every later run: the same click, logged in other words.
    (re.compile(r"^(\S+ )menu: <<All>>$"), r"\1FIND-ALL"),
    (re.compile(r"^(\S+ )\[find-all\] menu <<All>> \(m_menuFindAll\) enabled=True$"), r"\1FIND-ALL"),
    (re.compile(r"\b\d{2}:\d{2}:\d{2}(\.\d+)?\b"), "T"),
    (re.compile(r"\b\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}Z"), "DATE"),
    (re.compile(r"\b0?4\.12\.2026 \d{2}:\d{2}:\d{2}"), "DATE"),
    (re.compile(r"\b\d{2}\.12\.2026 \d{2}:\d{2}:\d{2}"), "DATE"),
    (re.compile(r"t=2026120\d{7}"), "t=DATE"),
    (re.compile(r"pid=\d+"), "pid=N"),
    (re.compile(r"done in \d+ s"), "done in N s"),
    (re.compile(r"\(\d+ x \d+\)"), "(W x H)"),
    (re.compile(r"~[0-9a-f]{8}"), "~ID"),
    (re.compile(r"size=\d+ sha256=[0-9a-f]+"), "size=N sha256=H"),
    (re.compile(r"\b\d{1,4},\d{1,4}(\.\d)?\b"), "X,Y"),
    (re.compile(r"(median|p90|max)_us=[\d.]+"), r"\1_us=N"),
    (re.compile(r"calls=\d+"), "calls=N"),
    (re.compile(r"foundEnabled=\d+ changed=\d+"), "foundEnabled=N changed=N"),
    (re.compile(r"window \d+"), "window N"),
]

PLUGIN_KEEP = re.compile(
    r" (WindowAdded|WindowRemoved|EntrySaving|KeySwallowed|DragBlocked|Store|ProbeFailed|"
    r"DefaultEntryAction|ReadOnly|DisableOk|Initialize|Terminate) "
)


def mask(line: str) -> str:
    for pattern, replacement in MASKS:
        line = pattern.sub(replacement, line)
    return line.rstrip()


def read(path: Path) -> list[str]:
    if not path.exists():
        return [f"(no {path.name})"]
    return [mask(line) for line in path.read_text(encoding="utf-8", errors="replace").splitlines()]


def driver_lines(path: Path) -> list[str]:
    # The token report and the started process's line name a process; the shot lines carry sizes.
    return [line for line in read(path) if "token:" not in line]


def plugin_lines(path: Path) -> list[str]:
    kept = [line for line in read(path) if PLUGIN_KEEP.search(line)]
    # A drag raises one DragOver per pointer move, so what is compared is which kinds of refusal
    # came, not how many; the other lines keep their order.
    # The fingerprint lists the store's entries by identifier, and a copy's identifier is drawn
    # anew, so its place in the list is not compared: the entries are sorted.
    def entries_sorted(line: str) -> str:
        m = re.match(r"^(.* Store .*\[)(.*)\]$", line)
        if not m:
            return line
        return m.group(1) + "; ".join(sorted(x for x in m.group(2).split("; ") if x)) + "]"

    kept = [entries_sorted(line) for line in kept]
    out: list[str] = []
    for line in kept:
        if " DragBlocked " in line:
            if not out or out[-1] != line:
                out.append(line)
        else:
            out.append(line)
    return out


def compare(name: str, first: list[str], second: list[str]) -> list[str]:
    if first == second:
        return []
    a, b = Counter(first), Counter(second)
    only_first = sorted((a - b).elements())
    only_second = sorted((b - a).elements())
    if not only_first and not only_second:
        # A copy's identifier is drawn anew and the dump is in identifier order.
        return []
    return [f"  {name}: only in run 1: {x}" for x in only_first] + [
        f"  {name}: only in run 2: {x}" for x in only_second
    ]


def main() -> int:
    runs = Path(sys.argv[1])
    differs = False
    for case in sys.argv[2:]:
        one, two = runs / f"{case}-1", runs / f"{case}-2"
        report: list[str] = []
        report += compare("run.log", driver_lines(one / "run.log"), driver_lines(two / "run.log"))
        report += compare("plugin.log", plugin_lines(one / "plugin.log"), plugin_lines(two / "plugin.log"))
        report += compare("diff.txt", read(one / "diff.txt"), read(two / "diff.txt"))
        if report:
            differs = True
            print(f"{case}: differs")
            print("\n".join(report))
        else:
            print(f"{case}: same")
    return 1 if differs else 0


if __name__ == "__main__":
    sys.exit(main())
