"""The cells of the second KeePassDX emulator measurement (2026-11-16) that the calibration of
cells_kpdx2.py does not hold, read from that record as the branch carries it.

    spikes\\storage\\android\\recorded\\keepassdx\\   the record (`RUN.md` 15 of that family)
    work\\base-dx\\                                    the bases, made by dumper2's `makedx`

Two sets, each a program of calibrate.py:

  kpdx-dx  KeePassDX 4.5.8: the plain saves (`kpdx-save.flow`), the refusal of the base with
           unknown elements, every chain (one cell each: its steps and their saves in order, the
           file of every step the record counted), the overwrites whose file was read back (the
           copy the program held, or the arriving copy where it read the file again), and the
           runs of the merge paths the earlier calibration did not have (its record was frozen
           before them); and a cell that makes DXMFPD, the record's `mfPD-r1` result, which a
           later merge opens
  k2a-dx   Keepass2Android 1.15-r6 on four files KeePassDX wrote (the record's DX* bases), each
           the harness's own KeePassDX output of the same run, held to the base's dump first

Every file is dumped by dumper2 (a cell named `r2-...`), whose dump names this record's nodes.
A node with an identifier the probe drew (AD1, GR1, MR) is named by those 32 hexadecimal digits,
since its title holds spaces. A script line holding `{out}` or `{work}` is filled in by
calibrate.py with str.format, so those lines are joined with `+` and not formatted here.

What no cell holds: the overwrites whose file has no read-back in the record (`ow-lock-*`,
`ow-noauto-save-plus60-r2`) and the one that wrote nothing (`ow-noauto-merge-plus60-r1`); the
chains' steps after a failed one; and the storage layer's own facts (that the arriving copy of a
"Merge from" stayed byte for byte, when a write happened). Those stay with the emulator.
"""
# cspell:ignore DXAES DXEDIT DXMFPD DXSAVE dxmfpd nochange
import hashlib
import re

import common as c
from cells_android import Cell
from cells_kpdx2 import merge_path_cells

REC = c.RECORDED_ANDROID / "keepassdx"
BASES = c.WORK / "base-dx"
DX = "{work}/calibrate/kpdx-dx"


def _run_dump(tag, name=None):
    name = name or f"kpdx-{tag}.kdbx"
    return (name, REC / "runs" / "kpdx" / tag / (name + ".dump.txt"))


def _base(name):
    return f"{BASES}/{name}.kdbx"


def _base_dump(name):
    return REC / "base" / (name + ".kdbx.dump.txt")


def _held():
    """The cells the recorded calibration of KeePassDX already holds."""
    text = (c.HERE / "recorded" / "calibrate-kpdx.txt").read_text(encoding="utf-8").splitlines()
    return {x.split()[1] for x in text if x.startswith("kpdx ")}


# ---------------------------------------------------------------------- KeePassDX

# The saves of item 1: open, the root shown, Save data with nothing else done. Two of them are
# the record's DXSAVE and DXAES bases, which Keepass2Android's cells open.
SAVES = (("B41", "DXSAVE"), ("B41id", None), ("B41aes", "DXAES"), ("B40", None), ("B40id", None),
         ("B40aes", None), ("HATT", None))


def _saves():
    out = []
    for base, dx in SAVES:
        runs = [f"save-{base}-r1", f"save-{base}-r2"] if base == "HATT" else [f"save-{base}"]
        for tag in runs:
            name = f"kpdx-{tag}.kdbx"
            files = [_run_dump(tag)]
            if dx:
                files.append((name, _base_dump(dx)))
            out.append(Cell("r2-" + tag, "r2-save", ["open " + _base(base), "view-group Root",
                                                     "save {out}/" + name], files))
    return out


def _refusal():
    # B41unk: the unlock goes through and the reader refuses the first unknown element, so nothing
    # is written; the cell agrees when the harness's open fails and writes nothing.
    return [Cell("r2-save-B41unk", "r2-refused", ["open " + _base("B41unk"), "view-group Root",
                                                  "save {out}/kpdx-save-B41unk.kdbx"], [])]


def _drawn(alias):
    """The identifier the probe drew for an alias (DX.cs, RandId), as 32 hexadecimal digits."""
    return hashlib.sha256(("kpdx-measure-2026-11-16:" + alias).encode("utf-8")).hexdigest()[:32]


# The chains of item 1: each step an editor session or a dialog validated, then autosave, the file
# pulled after it. An entry is selected by a long press, which shows nothing; a group is shown when
# its screen opens and again when the screen comes back (TouchGroupRunnable). A chain is one cell:
# every step and its save in order, and the file of every step the record counted.
#
# The device's steps were a minute or more apart, the harness's a few milliseconds: two versions
# of an entry made in the same second have the same time, which the history keeps (KDBX times are
# whole seconds) and which a later merge by time takes for one version. So the harness waits a
# little over a second before each step after the first, as the device's pace did.
PAUSE = "exec powershell.exe | -NoProfile | -Command | Start-Sleep -Milliseconds 1100"


def _chain(tag, base, steps):
    script = ["open " + _base(base), "view-group Root"]
    files = []
    for i, (label, step) in enumerate(steps):
        name = label + ".kdbx"
        script += [*([PAUSE] if i else []), *step, "save {out}/" + name]
        files.append((name, REC / "runs" / "kpdx" / tag / (name + ".dump.txt")))
    return [Cell("r2-" + tag, "r2-chain", script, files)]


GROUP_NOTES = '{"kpg.rules":{"reader":".R...L..","writer":"CRU..L.."-n}}'


def _chains():
    out = []
    out += _chain("ch-entry", "B41", [
        ("s01-nochange", ["view-group G", "edit E1 Title append"]),
        ("s02-title", ["view-group G", "edit E1 Title append -t"]),
        ("s03-password", ["view-group G", "edit E1 Password append -p"]),
        ("s04-notes", ["view-group G", "edit E1 Notes append -n"]),
    ])
    out += _chain("ch-records", "B41", [
        ("s01-ad1-title", ["view-group KG", f"edit {_drawn('AD1')} Title append -phone"]),
        ("s02-gr1-title", ["view-group KG", f"edit {_drawn('GR1')} Title append -phone"]),
        ("s03-e3-title", ["view-group Root", "view-group G", "edit E3 Title append -phone"]),
        ("s04-mr-title", ["view-group Root", "view-group PS", "view-group HE",
                          f"edit {_drawn('MR')} Title append -phone"]),
    ])
    # s02 typed `-n` at the end of the field, and the record holds it before the last two
    # characters of G's JSON, where the end key left the cursor in a field that wraps (the paper's
    # 2.4): the step sets the notes the record holds, its braces doubled for str.format.
    out += _chain("ch-group", "B41", [
        ("s01-rename", ["rename-group G -r"]),
        ("s02-notes", ["group-notes G set " + GROUP_NOTES.replace("{", "{{").replace("}", "}}")]),
    ])
    # The second part, from the base again: the tags field read back `added;kpg.reader`, the tag
    # `team` lost to the driver's keystrokes (the paper's 2.4); the step sets what the record holds.
    out += _chain("ch-group2", "B41", [
        ("s04-tags", ["group-tags G set added,kpg.reader"]),
    ])
    out += _chain("ch-delete", "B41", [
        ("s01-e2-recycled", ["view-group G", "recycle E2"]),
        ("s02-ad1-recycled", ["view-group Root", "view-group KG", f"recycle {_drawn('AD1')}"]),
        ("s03-gd-recycled", ["view-group Root", "recycle-group GD"]),
        ("s04-e2-deleted", ["view-group Bin", "purge E2"]),
        ("s05-bin-emptied", ["empty-bin"]),
    ])
    out += _chain("ch-move", "B41", [
        ("s01-e1-into-n", ["view-group G", "move-entry E1 N", "view-group N"]),
    ])
    # The paste meant for N landed in G itself: the flow pasted before it had entered N (the
    # paper's 2.7), which the record's file holds.
    out += _chain("ch-copy", "B41", [
        ("s01-e1-copied", ["view-group G", "copy-entry E1 G"]),
        ("s02-new-entry-kg", ["view-group Root", "view-group KG", "add KG phone-entry-in-kg"]),
    ])
    out += _chain("ch-copy2", "B41", [
        ("s03-new-group-kg", ["view-group KG", "add-group KG phone-group-in-kg"]),
        ("s04-new-group-root", ["view-group Root", "add-group Root phone-group-root"]),
        ("s05-new-entry-root", ["add Root phone-entry-root"]),
    ])
    out += _chain("ch-history-r1", "HL", [
        ("s01-hl1-a", ["view-group HG", "edit HL1 Password append -a"]),
        ("s02-hl1-b", ["edit HL1 Password append -b"]),
        ("s03-hl2-a", ["edit HL2 Password append -a"]),
    ])
    return out


# The overwrite of item 3 (`run-ow.sh`): OLD opened, the arriving copy put over the file, then
# the phone's change saved by autosave. By the paper's 4.1, the change was written over the
# arriving copy from the copy the program held in every case but a new process, which read the
# arriving copy first. A run's file is read back in `runs\\kpdx\\<tag>\\` or as the phone's file of
# its synchronize label `sync\\back-<tag>-kpdx-<tag>\\`, or both.
def _overwrites():
    out = []
    held = set()
    for d in sorted((REC / "sync").glob("back-ow-*")):
        held.add(re.match(r"back-(ow-\S+?)-kpdx-", d.name).group(1))
    for d in sorted((REC / "runs" / "kpdx").glob("ow-*")):
        held.add(d.name)
    for tag in sorted(held):
        lines = (REC / "logs" / "runs" / "kpdx" / (tag + ".log")).read_text(encoding="utf-8").splitlines()
        if not any(x.startswith("### flow rc=0") for x in lines):
            continue  # an attempt the record does not count, its flow failed (`ow-fg-diff-plus11-r1`)
        flow = re.search(r"flow=(\S+)", lines[0]).group(1)
        arriving = re.search(r"ARR=(\S+)", lines[0]).group(1)
        # The entry's title is the one the run typed: `phone-<run>` in the earlier runs, `phone-ow`
        # in the later ones, as the flow then stood.
        typed = [m.group(1) for m in (re.search(r"type \^Title\$ (\S+)", x) for x in lines) if m]
        entry = typed[-1] if typed else "phone-ow"
        name = f"kpdx-{tag}.kdbx"
        files = []
        run = REC / "runs" / "kpdx" / tag / (name + ".dump.txt")
        if run.exists():
            files.append((name, run))
        back = REC / "sync" / f"back-{tag}-kpdx-{tag}" / "phone.dump.txt"
        if back.exists():
            files.append((name, back))
        if flow == "kpdx-ow-kill.flow":
            # A new process: the file opened again is the arriving copy.
            script = ["open " + _base(arriving), "view-group Root", "add Root " + entry]
        elif flow == "kpdx-ow-inplace.flow":
            script = ["open " + _base("OLD"), "view-group Root", "view-group G", "recycle E2"]
        elif flow == "kpdx-ow-bg.flow":
            script = ["open " + _base("OLD"), "view-group Root", "view-group Root", "add Root " + entry]
        elif flow == "kpdx-ow-fg.flow":
            script = ["open " + _base("OLD"), "view-group Root", "add Root " + entry]
        else:
            continue
        out.append(Cell("r2-" + tag, "r2-overwrite", [*script, "save {out}/" + name], files))
    return out


def _merge_paths():
    given = {"DXMFPD": DX + "/r2-dx-mfPD/kpdx-mfPD.kdbx"}
    held = _held()
    return [x for x in merge_path_cells(REC / "logs" / "B" / "kpdx", REC / "B" / "kpdx", BASES, REC / "base", given)
            if x.name not in held]


def _dxmfpd():
    # The record's DXMFPD is its `mfPD-r1` result, which the merge of the stale copy opens; the
    # harness makes it the same way and holds it to that base's dump first.
    return [Cell("r2-dx-mfPD", "r2-dx-base", ["open " + _base("PHONE"), "view-group Root",
                                               "merge " + _base("DESK") + " {out}/kpdx-mfPD.kdbx"],
                 [("kpdx-mfPD.kdbx", _base_dump("DXMFPD"))])]


def kpdx_cells():
    merges = _merge_paths()
    # A merge with the phone's copy open can loop for good, and does so most of all as the first
    # job of a fresh JVM (RUN.md 7.3); a job that does not end starts a fresh JVM for the next. So
    # the jobs that end come first, DXMFPD early among them, and the merges whose run never ended
    # on the device come last.
    ended = [x for x in merges if x.kind != "r2-merge-did-not-end"]
    stale = [x for x in ended if "r2-dx-mfPD" in " ".join(x.script)]
    ended = [x for x in ended if x not in stale]
    hung = [x for x in merges if x.kind == "r2-merge-did-not-end"]
    return _saves() + _dxmfpd() + stale + _chains() + _overwrites() + _refusal() + ended + hung


# ---------------------------------------------------------------------- Keepass2Android

# Item 7 (the paper's 8.2): Keepass2Android's `k2a-A.flow` (open, an entry added, save) on four of
# KeePassDX's files, and its `k2a-merge.flow` (open, DESK put over the file, an entry added, the
# save's question answered "Yes, merge") on one. Each file is the harness's own KeePassDX output
# of the same run, held to the record's base in the kpdx-dx set.
DX_FILES = {
    "DXMFPD": DX + "/r2-dx-mfPD/kpdx-mfPD.kdbx",
    "DXSAVE": DX + "/r2-save-B41/kpdx-save-B41.kdbx",
    "DXAES": DX + "/r2-save-B41aes/kpdx-save-B41aes.kdbx",
    "DXEDIT": DX + "/r2-ch-entry/s04-notes.kdbx",
}


def k2a_cells():
    out = []
    runs = REC / "runs" / "k2a"
    for dx in ("DXMFPD", "DXSAVE", "DXAES", "DXEDIT"):
        tag = "k2a-" + dx
        name = f"k2a-{tag}.kdbx"
        out.append(Cell("r2-" + tag, "r2-k2a-save", ["open " + DX_FILES[dx], "add Root k2a-added",
                                                    "save {out}/" + name],
                        [(name, runs / tag / (name + ".dump.txt"))]))
    tag = "k2a-merge-DXEDIT-DESK"
    name = f"k2a-{tag}.kdbx"
    out.append(Cell("r2-" + tag, "r2-k2a-merge", ["open " + DX_FILES["DXEDIT"], "add Root k2a-merged",
                                                  "merge " + _base("DESK") + " {out}/" + name],
                    [(name, runs / tag / (name + ".dump.txt"))]))
    return out
