"""The cells of Keepass2Android's background synchronization, read from the ground's part of that
measurement: `spikes\\storage\\android\\ground\\k2a-background\\` (that directory's RUN.md 5.5), the
set `k2a-bg` of calibrate.py.

A run of that measurement leaves the server's file and the cache at several named points; its
`logs\\sverdicts.txt` holds a line per file with the file's hash and, for a file that is a given
copy, `=SOLD`, `=SNEW-fixed` or `=SNEW`. A given copy is no write of the program's and no cell
holds it. Every other file is one of the program's writes, and the files of a run that share a
hash are one write; each is held to the harness's file for that write, named by what the verdict
line reads in it:

  phone.kdbx    the phone's save of P2 alone (the desktop's items absent, P2 the phone's)
  server.kdbx   the merge with SNEW-fixed (the desktop's items present, P2 the phone's, Q1 the
                desktop's)
  second.kdbx   the second save after it (Q1 the phone's over the desktop's)

The phone's steps are its cases': an entry shown, its password appended `-phone` and saved, the
entry shown again when the editor returns. Shown again, it is touched on the screen's thread while
the save runs on a worker thread, so whether the save holds that touch is a race, which the
variant names (as for the synchronize measurement's cells); a merge started later, by the background
synchronization or by "Synchronize database...", holds it in every run.

  item 1, setting off (bg-*-amcoff): the phone's save, which the cache holds at every point until a
          second save
  item 1, setting on (bg-*-amcon): the phone's save, the merge, the second save; in state c the
          process is killed after the save and the merge is of the file opened again
  item 2 (cancel-A, cancel-B): the phone's save, which Cancel leaves; the merge at the next
          "Synchronize database...", answered "Yes, merge"
  item 3 (adv): the six turns, the desktop's run by the probe's `deskstep` (dumper-bg\\) between
          the harness's steps, every turn's file held
  item 4 (sftp-s4): the synchronize measurement's case 4, over SFTP: four passwords and an entry saved
          to the cache, this run's SNEW made from the phone's file by `newsync`, the merge

Not cells: `sftp-s2`, which writes nothing of the database code's own (the cache is SOLD and the
local backup the server's file), and what only the device shows: whether and when the program
wrote, what stood on the screen, a crash. A script line holding `{out}` or
`{base}` is filled in by calibrate.py with str.format, so those lines are joined with `+`.
"""
# cspell:ignore amcoff amcon
import re

import common as c
from cells_android import Cell

REC = c.GROUND / "k2a-background"
PROBE_BG = c.HERE / "dumper-bg" / "bin" / "Release" / "net48" / "StoreProbeBg.exe"


def _name(run):
    return run if run.startswith("bg-") else "bg-" + run


def _pw(x, outname):
    return [f"view {x}", f"edit {x} Password append -phone", "save {out}/" + outname, f"view {x}"]


def _verdicts():
    out = {}
    for line in (REC / "logs" / "sverdicts.txt").read_text(encoding="utf-8").splitlines():
        m = re.match(r"^(\S+)/(\S+): (.*) \| (\w{12})( =(\S+))?$", line)
        if m:
            out.setdefault(m.group(1), []).append((m.group(2), m.group(3), m.group(6)))
    return out


def _write_of(items):
    """Which of the writes of items 1 and 2 a verdict line reads as: the three above, or the phone's
    second save with nothing of the desktop's, `second-phone.kdbx`."""
    if "Q1=q1-desktop-phone" in items:
        return "second.kdbx"
    if "KG3:yes" in items and "P2=p2-old-phone" in items:
        return "server.kdbx"
    if "KG3:NO" in items and "P2=p2-old-phone" in items and "Q1=q1-old-phone" in items:
        return "second-phone.kdbx"
    if "KG3:NO" in items and "P2=p2-old-phone" in items:
        return "phone.kdbx"
    return None


def _point(run, point):
    return REC / "runs" / run / (point + ".kdbx.dump.txt")


def _item1_and_2(run, lines):
    head = ["open {base}/SOLD.kdbx", "view P2", "edit P2 Password append -phone"]
    if "amcoff" in run:
        script = [*head, "save {out}/phone.kdbx"]
        variant = [*head, "view P2", "save {out}/phone.kdbx"]
        kind = "bg-phone-only"
    else:
        sync = "merge {base}/SNEW-fixed.kdbx {out}/server.kdbx"
        second = []
        if any(_write_of(items) == "second.kdbx" for _, items, _ in lines):
            second = ["view Q1", "edit Q1 Password append -phone", "save {out}/second.kdbx"]
            raced_second = ["view Q1", "edit Q1 Password append -phone", "view Q1", "save {out}/second.kdbx"]
        if "bg-c-" in run:
            # The process killed after the save: the merge is of the cache's file, opened again,
            # which holds the touch of the entry shown again only where the save did.
            script = [*head, "save {out}/phone.kdbx", "open {out}/phone.kdbx", sync, *second]
            variant = [*head, "view P2", "save {out}/phone.kdbx", "open {out}/phone.kdbx", sync]
        else:
            script = [*head, "save {out}/phone.kdbx", "view P2", sync, *second]
            variant = [*head, "view P2", "save {out}/phone.kdbx", sync]
        if second:
            variant += raced_second
        kind = "bg-cancel-merge" if run.startswith("cancel-") else "bg-save-merge"
    # The phone's second save with the setting off, where no question stood (state b), is not held:
    # its file holds the touches the group list's screens make of its groups, which no harness step
    # makes.
    files = [(_write_of(items), _point(run, point)) for point, items, given in lines
             if not given and _write_of(items) not in (None, "second-phone.kdbx")]
    return Cell(_name(run), kind, script, files, (("re-shown entry written", variant),))


# Each named point of the alternating sequence, by the turn whose write it holds.
ADV_AT = {"desk-a": "desk-a.kdbx", "server-turn-1": "desk-a.kdbx",
          "cache-turn-2": "turn-2.kdbx", "server-turn-2": "turn-2.kdbx", "cache-turn-3": "turn-2.kdbx",
          "desk-b-in": "turn-2.kdbx",
          "desk-b": "desk-b.kdbx", "server-turn-3": "desk-b.kdbx", "server-turn-4": "desk-b.kdbx",
          "desk-c-in": "desk-b.kdbx",
          "cache-turn-4": "turn-4.kdbx", "cache-turn-5": "turn-4.kdbx", "phone-before-c": "turn-4.kdbx",
          "desk-c": "desk-c.kdbx", "server-turn-5": "desk-c.kdbx", "SNEW": "desk-c.kdbx",
          "phone-before-sync": "phone-before-sync.kdbx", "server": "server.kdbx", "cache": "server.kdbx"}


def _adv(run, lines):
    # The desktop's turns a and b are applied to the server's file as it is then; c reads the
    # phone's edit times from its cached copy (deskstep.sh). The phone's save of turn 2 meets the
    # desktop's file and merges it, "Always merge on conflict" being on; turns 4 and 6 are saved to
    # the cache with the server stopped; the last "Synchronize database..." merges turn 5's file.
    deskstep = "exec " + str(PROBE_BG) + " | deskstep | "
    script = ["open {base}/SOLD.kdbx", deskstep + "{base}/SOLD.kdbx | {out}/desk-a.kdbx | a",
              "view P2", "edit P2 Password append -phone", "merge {out}/desk-a.kdbx {out}/turn-2.kdbx", "view P2",
              deskstep + "{out}/turn-2.kdbx | {out}/desk-b.kdbx | b"]
    for x in ("Q1", "Q2", "Q3"):
        script += _pw(x, "turn-4.kdbx")
    script += [deskstep + "{out}/desk-b.kdbx | {out}/desk-c.kdbx | c | {out}/turn-4.kdbx",
               "add Root phone-new", "save {out}/phone-before-sync.kdbx",
               "merge {out}/desk-c.kdbx {out}/server.kdbx"]
    files = [(ADV_AT[point], _point(run, point)) for point, _, given in lines
             if point in ADV_AT and given in (None, "SNEW")]
    # The save of turn 2 meets the desktop's file and merges it: the entry shown again before that
    # save is written is the race the synchronize measurement's merging saves have.
    turn2 = "merge {out}/desk-a.kdbx {out}/turn-2.kdbx"
    i = script.index(turn2)
    variant = [*script[:i], "view P2", turn2, *script[i + 2:]]
    return Cell(_name(run), "bg-turns", script, files, (("re-shown entry written", variant),))


SFTP_AT = {"phone-before-sync": "phone-before-sync.kdbx", "SNEW": "SNEW.kdbx", "server": "server.kdbx",
           "cache": "server.kdbx", "cache-after-sync-cache-copy": "server.kdbx"}


def _sftp_s4(run, lines):
    script = ["open {base}/SOLD.kdbx"]
    for x in ("P2", "Q1", "Q2", "Q3"):
        script += _pw(x, "phone-before-sync.kdbx")
    script += ["add Root phone-new", "save {out}/phone-before-sync.kdbx",
               "exec " + str(c.DUMPER) + " | newsync | {base}/SOLD.kdbx | {out}/SNEW.kdbx | {out}/phone-before-sync.kdbx",
               "merge {out}/SNEW.kdbx {out}/server.kdbx"]
    files = [(SFTP_AT[point], _point(run, point)) for point, _, given in lines
             if point in SFTP_AT and given in (None, "SNEW")]
    return Cell(_name(run), "bg-both-merge", script, files)


def cells():
    verdicts = _verdicts()
    out = []
    for log in sorted((REC / "logs" / "sync").glob("*.log")):
        run = log.stem
        flow = re.search(r"flow=(\S+)", log.read_text(encoding="utf-8").splitlines()[0]).group(1)
        lines = verdicts.get(run, [])
        if flow == "k2a-sftp-s2.flow":
            continue  # writes nothing of the database code's own
        if flow == "k2a-adv-run.flow":
            out.append(_adv(run, lines))
        elif flow == "k2a-sftp-s4.flow":
            out.append(_sftp_s4(run, lines))
        else:
            out.append(_item1_and_2(run, lines))
    return out
