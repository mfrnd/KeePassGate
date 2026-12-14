# Measured: Keepass2Android 1.16-r2 through the ground's cases

<!-- cspell:ignore DXAES DXEDIT DXMFPD DXSAVE TOTP amcoff amcon hostkey mexpect -->

Measured on an Android emulator on 2026-12-14, for the list of programs a KeePassGate database may
be shared with. The papers of the emulator's ground measured Keepass2Android at release 1.15-r6:
`measured-android.md` 2, `measured-overwrite.md` 2, `measured-k2a-synchronize.md`,
`measured-k2a-background.md`, `measured-k2a-store.md`, `measured-keepassdx.md` 8.2 and
`measured-bins.md` 3.1, 3.3 and 4.4, with the program's own database code at tag `v1.15-r6` in
`measured-source-harness.md`. Release 1.16-r2 followed on 2026-11-30 and was the newest on
2026-12-06. The question is whether what those papers report of 1.15-r6 holds on 1.16-r2. Every
batch of the ground that drives Keepass2Android (`spikes\storage\android\RUN.md` 5.3) ran once on
1.16-r2, case for case and in the ground's order; the source harness ran the program's code at tag
`v1.16-r2`; and the record was held to the ground with the tools that hold any run to it (RUN.md
5.6), both ways.

**Everything in the tables is measured**: each row is a case run on 1.16-r2, held to the same case
on the ground by its outcome, the files it left (read back with KeePassLib 2.62, and for the
k2a-store measurement by the product's reader at `7a728d2d`), every question it met and every
listing of a screen it made. What is read from the program's source, at both tags, is marked
**read** in the prose (section 3.1); nothing read is in a table.

**The evidence** is `spikes\storage\android\ground-k2a-1.16-r2\`, laid out as the ground
`spikes\storage\android\ground\` is and holding the same parts for the batches it ran: `runs\` and
`logs\runs\` the first measurement's, `overwrite\`, `k2a-synchronize\`, `k2a-background\` with
`repeats\` beside it, `k2a-store\` (`read.txt`, `source\read.txt`, `made.txt` and the cases' step
logs), `k2a-crash\`, `keepassdx\` (its section 8.2 and KeePass's own Synchronize of the merge case's
two copies, `expect\K2AM\`), `bins\` and `sync\`; `sessions\` the sessions' run logs `n1.log` to
`n4.log` with the layout's and the console steps' output, and `crashes.txt` every line of every
crash from the device log. The source harness's record is
`spikes\storage\probes\source-harness\recorded\calibrate-k2a-1.16-r2.txt` and
`calibrate-k2a-bg-1.16-r2.txt`. Machine paths in the logs are written `<home>`, the password
`<the password>`. The record holds no database.

**The answer, in short.** On 1.16-r2 every case ended as on the ground, but where the crash of
section 4 fell, which is the ground's crash, at the same place and with the same exception, in
other runs: 2 of the crash batch's 12 as on the ground, and 1 of the k2a-store measurement's four
WebDAV cases as on the ground, each a different case. Every file every case left is the ground's,
dump for dump, diff for diff and verdict for verdict, both ways: 1,218 dumps over the five parts the
emulator's reading covers, the k2a-store reading's 14 blocks and the bins reading's 26. The one
exception is state b of the background measurement with the merge setting off, whose three runs
went the way 41 of the ground's 43 runs of that state went and its first and third did not; each of
the three holds that run's files and questions both ways. Every question every case met is the
ground's but at the crash and in that state. Every other difference is on the screens, and each
is traced: the descriptions seven views carry at `v1.16-r2` and the group menu's "Donate a
beer..." come from the program's source (3.1); Android's own screens, the place a list lands, a
window a step catches or not and the activity in front after a kill vary on the ground already
(3.2). Nothing is left untraced. Each statement those papers make of Keepass2Android 1.15-r6
holds of 1.16-r2 but for what section 5 names, the group menu's new item and the ways that vary
among them, and the program's own database code at `v1.16-r2` is that of `v1.15-r6`, file for file
(1.3).

## 1. What ran

### 1.1 The release and its pins

Keepass2Android 1.16-r2 (versionCode 257), published on GitHub on 2026-11-30 and the newest release
on 2026-12-06, `keepass2android.keepass2android-Signed-x64.apk`, SHA-256
`e04052118bf2303503f49f7e39fb9167390cc8e00eead288f03117264ab7f7ef`, the digest GitHub reports for
the asset, signed by the certificate that signed 1.15-r6,
`0bf8056d3a394ed7c77173c4b42c800565b4f0a42977569cf3472c271c562939` (1.16-r2 is signed with the v3
scheme as well; the certificate is the same). Its line is in the root `android.sha256` and in the
copies of the families that drive Keepass2Android without KeePassDroid (`scripts\k2a\` and
`scripts\kpdx\`); KeePassDroid's family pins 1.15-r6 alone. The release is a session's choice
(RUN.md 5.1): `session.sh <user> --k2a 1.16-r2 <batch>...` hands it to `run.py`, which holds the
pinned APK to its SHA-256, a verifying signature and the one pinned signer through
`verify-apks.sh`, and installs it from the pinned file where the device runs another, uninstalling
the other first; nothing else a run does changes. At the start of every session of this report both
held (`SIGNER MATCH`), the installed package was versionName 1.16-r2, versionCode 257, from the
pinned file, and the run log's first line names the release (`sessions\n1.log` to `n4.log`).
KeePassDX 4.5.8, which the same sessions hold to its pin, held the same way. After the last
session, `scripts\probe\k2a-release.sh` put 1.15-r6 back on the device from its own pinned file.

The emulator, its image, its tools and the WebDAV and SFTP servers are the ground's, pinned as
RUN.md 5.1 has them: `kpg30`, Android 11, API 30, the `google_apis` x86_64 image, emulator
37.2.13.0 (build 16740729), under WSL 2. Every session started the emulator cold, without wiping,
and made its states and their snapshots afresh, so every snapshot a case loaded held 1.16-r2.
Windows' page combining was off for every session. The harness ran at `8eab6316` of this branch,
the ground's harness with the release a session's choice; no routine changed, since every step found
its control on 1.16-r2's screens.

### 1.2 The sessions

Four sessions back to back on 2026-12-14, named `n1` to `n4`, each started the emulator cold, held
the programs to their pins, prepared the states its batches name and saved their snapshots, and ran
its batches' cases in order; WSL's page cache was dropped before and after each (RUN.md 5.7). Every
case is a line of its batch in `spikes\storage\android\scripts\batches\`, its steps those of the
ground's case.

| Session | UTC | Batches | Cases | Failed, and why |
| --- | --- | --- | ---: | --- |
| n1 | 14:28 to 16:42 | `k2a-store`, `k2a-device`, `k2a-settings`, `k2a-webdav`, `k2a-crash`, `kpdx-k2a` | 89 | `dav-BA-r1`, the crash of section 4, run again in n4; the four attempts at the setting of `measured-overwrite.md` 2.5 and `x-webdav`, the program's refusal of cleartext, as on the ground; `crash-BA-06` and `crash-AB-07`, the crash |
| n2 | 16:42 to 18:36 | `k2a-background`, `k2a-bg-restart` | 17 | 5 B's attempt, as on the ground (`measured-k2a-synchronize.md` 2) |
| n3 | 18:38 to 21:06 | `k2a-desk`, `k2a-sftp`, `k2a-race` | 18 | the two first runs of the SFTP cases, the second host key question left standing, as on the ground |
| n4 | 21:07 to 22:05 | `k2a-bg-off`, `k2a-bins`, and the line of `dav-BA-r1` in `k2a-store.txt` again | 29 | none |

The ground ran the same cases in its sessions g1, g4, g5, `again`, g6 and g11 (RUN.md 5.5). In all,
152 cases, 153 runs with the case run again, in 7.6 hours of sessions; before them, from 14:14 to
14:26 UTC, the k2a-store batch at the default release, 1.15-r6, as the gate of the harness's change
(RUN.md 5.9), not laid out and not counted here. The emulator booted in 41 or 42 s in each session
and never needed starting again; the 153 loads of a state's snapshot took 2.5 to 9.5 s. The watch
of RUN.md 5.7 item 6 marked a slow read during one case, `s4-both-cacheonly-merge-r2` in n3, and the
case was not run again: its files and questions held (section 2), and nothing in it is timed.

### 1.3 The source harness at `v1.16-r2`

The cells of the first measurement that the emulator does not run (`measured-android.md` 1.4) and
the k2a-store measurement's edit and record edited by hand come from Keepass2Android's own database
code run on Windows (`measured-source-harness.md`), whose calibration holds that code to the
emulator's cases, the background measurement's among them. At
`v1.16-r2` that code is the same as at `v1.15-r6`: `git diff v1.15-r6 v1.16-r2 --
src/KeePassLib2Android src/Kp2aBusinessLogic/database/KdbxDatabaseFormat.cs` is empty. The harness
was built from the 1.16-r2 tree beside 1.15-r6's (`spikes\storage\probes\source-harness\RUN.md`
7.4) and run as the ground's was, and section 2.8 holds its cells. They are laid out in this record
in the place of the 1.15-r6 harness's (`source_work.py --k2a 1.16-r2`, RUN.md 5.10).

### 1.4 How the record is held to the ground

The sessions were laid out into `spikes\storage\android\ground-k2a-1.16-r2\` as the ground was
(RUN.md 5.4 and 5.10): the source harness's cells of 1.16-r2 first, then each session's cases in
turn, a later session's tag in the place of an earlier session's with the earlier step log beside it
(`k2a-store\logs\k2a-dav\dav-BA-r1.log.n1`), the runs beyond the batches into `repeats\`, the bins
family apart and read over the bases its session was given, and the console steps over the whole.
Beside the KeePassDX part, KeePass's own Synchronize of the two copies the merge case of
`measured-keepassdx.md` 8.2 merged (`expect\K2AM`, `mexpect.sh` over the ground's DXEDIT and DESK).
The k2a-store part holds the product's reading of every file its cases left, read by the product's
reader at `7a728d2d` as the ground's was (`read.txt`), and the source harness's reading at
`v1.16-r2` (`source\read.txt`); its `made.txt` is the ground's, the same two files.

`reread.py <out> ground-k2a-1.16-r2 --batch <each batch run>` holds it to the ground with the tools
that hold any run to it (RUN.md 5.6), both ways and within the scope of the batches run: every
dump, diff and verdict line (`compare_dumps.py`, and again with the touches of an entry set aside,
`--reads`); every question a case met, by its title, message and buttons, and every wait with its
answer (`compare_dialogs.py --all`); every listing of a screen, node by node, every check box,
preference, device state and notification (`compare_screens.py`); the background measurement's
times (`compare_times.py`); the k2a-store reading block by block (`compare_read.py`); and every
check of `checks\`, each claim of the papers read off this record. The runs of `repeats\` are each
read in the place of the ground's run of their case. The crash batch's questions were held to the
ground's with `compare_dialogs.py` both ways, the bins measurement's step logs with
`compare_dialogs.py --all` both ways, its reading block by block, and the crashes to
`ground\crashes.txt` line by line.

## 2. The record held to the ground, case by case

A table per paper, a row per case of its batches, in the paper's order of sections. **On the
ground** and **On 1.16-r2** are the case's outcome: "ended" for a last run that ended without a
failure, "failed, deliberate" for an attempt whose failure is the case's question, "failed, the
crash (4)" for the crash of section 4, and a session named for a run before the last that the crash
ended. **Files** counts the dump, diff and verdict files the record holds for the case, each held to
the ground's at the same path both ways ("none" where the case leaves no file it reads back); for
the k2a-store measurement it counts the product reader's blocks, and for the bins measurement its
reading's block, each held to the ground's line for line. **Questions** holds every question the
case met and every wait's answer to the ground's; **Screens** holds every listing node by node with
every check box, preference, device state and notification. "The same" is the ground's, both ways;
a section number names the section that traces every difference of the cell, 3.1 the program's
source and 3.2 what the ground already counts as varying; "(4)" the crash. A repeat is a case's run
beyond its batch, laid out in `repeats\` and read in the place of its case's run.

### 2.1 `measured-android.md`, the first measurement

| Section | Case | On the ground | On 1.16-r2 | Files | Questions | Screens |
| --- | --- | --- | --- | --- | --- | --- |
| 2.1 | `rename-g` | ended | ended | 2, the same | the same | 3.1 |
| 2.1 | `delete` | ended | ended | 4, the same | the same | 3.1 |
| 2.2 | `merge-CP-r1` | ended | ended | 2, the same | the same | 3.1 |
| 2.2 | `merge-PC-r1` | ended | ended | 2, the same | the same | 3.1 |
| 2.2 | `merge-CP-r2` | ended | ended | 2, the same | the same | 3.1 |
| 2.2 | `merge-PC-r2` | ended | ended | 2, the same | the same | 3.1 |
| 2.2 | `merge-CP-r3` | ended | ended | 2, the same | the same | 3.1 |
| 2.2 | `merge-PC-r3` | ended | ended | 2, the same | the same | 3.1 |

### 2.2 `measured-overwrite.md`, the overwrite measurement

| Section | Case | On the ground | On 1.16-r2 | Files | Questions | Screens |
| --- | --- | --- | --- | --- | --- | --- |
| 1.4 | `x-webdav` | failed, deliberate | failed, deliberate | none | the same | the same |
| 2.1 | `x-storages` | ended | ended | none | the same | the same |
| 2.1 | `fg-later-diff-overwrite-r1` | ended | ended | 3, the same | the same | 3.1 |
| 2.1 | `fg-later-diff-overwrite-r2` | ended | ended | 3, the same | the same | 3.1 |
| 2.1 | `fg-later-diff-overwrite-r3` | ended | ended | 3, the same | the same | 3.1 |
| 2.1 | `fg-later-diff-merge-r1` | ended | ended | 3, the same | the same | 3.1 |
| 2.1 | `fg-later-diff-merge-r2` | ended | ended | 3, the same | the same | 3.1 |
| 2.1 | `fg-later-diff-merge-r3` | ended | ended | 3, the same | the same | 3.1 |
| 2.1 | `fg-later-diff-cancel-r1` | ended | ended | 3, the same | the same | 3.1 |
| 2.1 | `fg-equal-same-overwrite-r1` | ended | ended | 3, the same | the same | 3.1 |
| 2.1 | `fg-equal-same-overwrite-r2` | ended | ended | 3, the same | the same | 3.1 |
| 2.1 | `fg-equal-same-overwrite-r3` | ended | ended | 3, the same | the same | 3.1 |
| 2.1 | `fg-later-ident-r1` | ended | ended | 3, the same | the same | 3.1 |
| 2.1 | `fg-later-ident-r2` | ended | ended | 3, the same | the same | 3.1 |
| 2.1 | `fg-later-ident-r3` | ended | ended | 3, the same | the same | 3.1 |
| 2.1 | `fg-earlier-same-overwrite-r1` | ended | ended | 3, the same | the same | 3.1 |
| 2.1 | `fg-earlier-diff-overwrite-r1` | ended | ended | 3, the same | the same | 3.1 |
| 2.1 | `fg-equal-diff-overwrite-r1` | ended | ended | 3, the same | the same | 3.1 |
| 2.1 | `fg-later-same-overwrite-r1` | ended | ended | 3, the same | the same | 3.1 |
| 2.1 | `bg-later-diff-overwrite-r1` | ended | ended | 3, the same | the same | 3.1 |
| 2.1 | `bg-later-diff-overwrite-r2` | ended | ended | 3, the same | the same | 3.1 |
| 2.1 | `bg-later-diff-overwrite-r3` | ended | ended | 3, the same | the same | 3.1 |
| 2.1 | `bg-equal-same-overwrite-r1` | ended | ended | 3, the same | the same | 3.1 |
| 2.2 | `close-later-diff-r1` | ended | ended | 3, the same | the same | 3.1 |
| 2.2 | `close-later-diff-r2` | ended | ended | 3, the same | the same | 3.1 |
| 2.2 | `close-later-diff-r3` | ended | ended | 3, the same | the same | 3.1 |
| 2.2 | `openclose-later-diff-r1` | ended | ended | 3, the same | the same | 3.1 |
| 2.3 | `look-later-diff-r1` | ended | ended | 3, the same | the same | 3.1 |
| 2.3 | `look-later-diff-r2` | ended | ended | 3, the same | the same | 3.1 |
| 2.4 | `x-menu` | ended | ended | none | the same | 3.1 |
| 2.4 | `sync-later-diff-r1` | ended | ended | 3, the same | the same | 3.1 |
| 2.5 | `nocheck-later-diff-r1-attempt1` | failed, deliberate | failed, deliberate | 3, the same | the same | the same |
| 2.5 | `nocheck-later-diff-r2-attempt1` | failed, deliberate | failed, deliberate | 3, the same | the same | the same |
| 2.5 | `nocheck-later-diff-r1-attempt2` | failed, deliberate | failed, deliberate | 3, the same | the same | 3.2 |
| 2.5 | `nocheck-later-diff-r2-attempt2` | failed, deliberate | failed, deliberate | 3, the same | the same | 3.2 |
| 2.5 | `nocheck-later-diff-overwrite-r1` | ended | ended | 3, the same | the same | 3.1, 3.2 |
| 2.5 | `nocheck-reopen-later-diff-r1` | ended | ended | 3, the same | the same | 3.1, 3.2 |
| 2.6 | `qu-later-diff-overwrite-r1` | ended | ended | 3, the same | the same | 3.1, 3.2 |
| 2.6 | `qu-later-diff-overwrite-r2` | ended | ended | 3, the same | the same | 3.1, 3.2 |

### 2.3 `measured-k2a-synchronize.md`, the synchronize measurement

| Section | Case | On the ground | On 1.16-r2 | Files | Questions | Screens |
| --- | --- | --- | --- | --- | --- | --- |
| 2 | `s1-nothing-r1` | ended | ended | 9, the same | the same | 3.1 |
| 2 | `s2-server-r1` | ended | ended | 9, the same | the same | 3.1 |
| 2 | `s2-server-r2` | ended | ended | 9, the same | the same | 3.1 |
| 2 | `s3a-phone-reachable-r1` | ended | ended | 9, the same | the same | 3.1 |
| 2 | `s3c-phone-cacheonly-r1` | ended | ended | 15, the same | the same | 3.1 |
| 2 | `s3c-phone-cacheonly-r2` | ended | ended | 15, the same | the same | 3.1 |
| 2 | `s3b-phone-serverstopped-r1` | ended | ended | 9, the same | the same | 3.1 |
| 2 | `s4-both-cacheonly-merge-r1` | ended | ended | 33, the same | the same | 3.1 |
| 2 | `s4-both-cacheonly-merge-r2` | ended | ended | 33, the same | the same | 3.1 |
| 2 | `s4-both-cacheonly-overwrite-r1` | ended | ended | 33, the same | the same | 3.1 |
| 2 | `s4b-both-serverstopped-merge-r1` | ended | ended | 27, the same | the same | 3.1 |
| 2 | `s4B-both-cacheonly-bgsync-merge-r1` | ended | ended | 33, the same | the same | 3.1 |
| 3 | `s6-alwaysmerge-r1` | ended | ended | 9, the same | the same | 3.1 |
| 3 | `s7-nocheck-r1` | ended | ended | 9, the same | the same | 3.1 |
| 3 | `s5-save-merge-r1` | ended | ended | 9, the same | the same | 3.1 |
| 3 | `s5-save-merge-r2` | ended | ended | 9, the same | the same | 3.1 |
| 3 | `s5-save-overwrite-r1` | ended | ended | 9, the same | the same | 3.1 |
| 3 | `s5B-save-bgsync-r1-attempt1` | failed, deliberate | failed, deliberate | 9, the same | the same | 3.1 |
| 3 | `s5B-save-bgsync-merge-r1` | ended | ended | 9, the same | the same | 3.1 |
| 4 | `s9-quickunlock-merge-r1` | ended | ended | 9, the same | the same | 3.1, 3.2 |
| 4 | `s8-reopen-r1` | ended | ended | 15, the same | the same | 3.1 |
| 4 | `s8-reopen-r2` | ended | ended | 15, the same | the same | 3.1 |

### 2.4 `measured-k2a-background.md`, the background measurement

| Section | Case | On the ground | On 1.16-r2 | Files | Questions | Screens |
| --- | --- | --- | --- | --- | --- | --- |
| 2 | `bg-b-amcoff-r1` | ended | ended | 28, the same as `r2`'s (3.2) | the same as `r2`'s (3.2) | 3.1 |
| 2 | `bg-b-amcon-r1` | ended | ended | 27, the same | the same | 3.1 |
| 2 | `bg-a-amcoff-r1` | ended | ended | 27, the same | the same | 3.1 |
| 2 | `bg-a-amcon-r1` | ended | ended | 27, the same | the same | 3.1 |
| 2 | `bg-c-amcoff-r1` | ended | ended | 27, the same | the same | 3.1, 3.2 |
| 2 | `bg-c-amcon-r1` | ended | ended | 27, the same | the same | 3.1, 3.2 |
| 2 | `bg-d-amcoff-r1` | ended | ended | 27, the same | the same | 3.1 |
| 2 | `bg-d-amcon-r1` | ended | ended | 27, the same | the same | 3.1 |
| 2 | `bg-d-amcon-r2` | ended | ended | 27, the same | the same | 3.1 |
| 2 | `bg-d-amcon-r3` | ended | ended | 27, the same | the same | 3.1 |
| 2 | `bg-b-amcon-r2` | ended | ended | 27, the same | the same | 3.1 |
| 2 | `bg-c-amcon-r2`, a repeat | ended | ended | 27, the same | the same | 3.1 |
| 2 | `bg-c-amcon-r3`, a repeat | ended | ended | 27, the same | the same | 3.1 |
| 2 | `bg-d-amcon-r4`, a repeat | ended | ended | 27, the same | the same | 3.1 |
| 2 | `bg-d-amcon-r5`, a repeat | ended | ended | 27, the same | the same | 3.1 |
| 2 | `bg-d-amcon-r6`, a repeat | ended | ended | 27, the same | the same | 3.1 |
| 2 | `bg-d-amcon-r7`, a repeat | ended | ended | 27, the same | the same | 3.1 |
| 2 | `bg-d-amcon-r8`, a repeat | ended | ended | 27, the same | the same | 3.1 |
| 2 | `bg-b-amcoff-r2`, a repeat | ended | ended | 28, the same as `r2`'s (3.2) | the same as `r2`'s (3.2) | 3.1 |
| 2 | `bg-b-amcoff-r3`, a repeat | ended | ended | 28, the same as `r2`'s (3.2) | the same as `r2`'s (3.2) | 3.1 |
| 3 | `cancel-A-r1` | ended | ended | 21, the same | the same | 3.1 |
| 3 | `cancel-B-r1` | ended | ended | 15, the same | the same | 3.1 |
| 4 | `adv-r1` | ended | ended | 78, the same | the same | 3.1 |
| 4 | `adv-r2`, a repeat | ended | ended | 78, the same | the same | 3.1 |
| 4 | `adv-r3`, a repeat | ended | ended | 78, the same | the same | 3.1 |
| 4 | `adv-r4`, a repeat | ended | ended | 78, the same | the same | 3.1 |
| 5 | `sftp-s2-r1-hostkey` | failed, deliberate | failed, deliberate | 3, the same | the same | the same |
| 5 | `sftp-s4-merge-r1-hostkey` | failed, deliberate | failed, deliberate | 3, the same | the same | the same |
| 5 | `sftp-s2-r1` | ended | ended | 9, the same | the same | 3.1 |
| 5 | `sftp-s4-merge-r1` | ended | ended | 33, the same | the same | 3.1 |

### 2.5 `measured-k2a-store.md`, the k2a-store measurement

| Section | Case | On the ground | On 1.16-r2 | Files | Questions | Screens |
| --- | --- | --- | --- | --- | --- | --- |
| 2 | `add-r1` | ended | ended | 1 block, the same | the same | the same |
| 2 | `add-r2` | ended | ended | 1 block, the same | the same | the same |
| 3 | `merge-AB-r1` | ended | ended | 1 block, the same | the same | the same |
| 3 | `merge-BA-r1` | ended | ended | 1 block, the same | the same | the same |
| 3 | `dav-AB-r1` | ended | ended | 2 blocks, the same | the same | the same |
| 3 | `dav-BA-r1` | ended | ended; n1 the crash (4), run again | 2 blocks, the same | the same | the same |
| 3 | `merge-AB-r2` | ended | ended | 1 block, the same | the same | the same |
| 3 | `merge-BA-r2` | ended | ended | 1 block, the same | the same | the same |
| 3 | `dav-AB-r2` | ended; g1 the crash (4), run again | ended | 2 blocks, the same | the same | the same |
| 3 | `dav-BA-r2` | ended | ended | 2 blocks, the same | the same | the same |
| 3, RUN.md 5.8 | `crash-AB-01` | ended | ended | none | the same | the same |
| 3, RUN.md 5.8 | `crash-BA-02` | ended | ended | none | the same | the same |
| 3, RUN.md 5.8 | `crash-AB-03` | ended | ended | none | the same | the same |
| 3, RUN.md 5.8 | `crash-BA-04` | failed, the crash (4) | ended | none | the crash (4) | the same |
| 3, RUN.md 5.8 | `crash-AB-05` | ended | ended | none | the same | the same |
| 3, RUN.md 5.8 | `crash-BA-06` | ended | failed, the crash (4) | none | the crash (4) | the same |
| 3, RUN.md 5.8 | `crash-AB-07` | ended | failed, the crash (4) | none | the crash (4) | the same |
| 3, RUN.md 5.8 | `crash-BA-08` | failed, the crash (4) | ended | none | the crash (4) | the same |
| 3, RUN.md 5.8 | `crash-AB-09` | ended | ended | none | the same | the same |
| 3, RUN.md 5.8 | `crash-BA-10` | ended | ended | none | the same | the same |
| 3, RUN.md 5.8 | `crash-AB-11` | ended | ended | none | the same | the same |
| 3, RUN.md 5.8 | `crash-BA-12` | ended | ended | none | the same | the same |

### 2.6 `measured-keepassdx.md`, the KeePassDX measurement

| Section | Case | On the ground | On 1.16-r2 | Files | Questions | Screens |
| --- | --- | --- | --- | --- | --- | --- |
| 8.2 | `k2a-DXMFPD` | ended | ended | 2, the same | the same | the same |
| 8.2 | `k2a-DXSAVE` | ended | ended | 2, the same | the same | the same |
| 8.2 | `k2a-DXAES` | ended | ended | 2, the same | the same | the same |
| 8.2 | `k2a-DXEDIT` | ended | ended | 2, the same | the same | the same |
| 8.2 | `k2a-merge-DXEDIT-DESK` | ended | ended | 2, the same | the same | 3.1 |

### 2.7 `measured-bins.md`, the bins measurement

| Section | Case | On the ground | On 1.16-r2 | Files | Questions | Screens |
| --- | --- | --- | --- | --- | --- | --- |
| 3.1 | `bn-k2a-stamp-nobin` | ended | ended | 1 block, the same | the same | 3.1 |
| 3.1 | `bn-k2a-stamp-purged` | ended | ended | 1 block, the same | the same | 3.1 |
| 3.3, 4.4 | `bn-k2a-2kkx-0` | ended | ended | 1 block, the same | the same | 3.1 |
| 3.3, 4.4 | `bn-k2a-2kkx-1` | ended | ended | 1 block, the same | the same | 3.1 |
| 3.3, 4.4 | `bn-k2a-2kxx-0` | ended | ended | 1 block, the same | the same | 3.1 |
| 3.3, 4.4 | `bn-k2a-2kxx-1` | ended | ended | 1 block, the same | the same | 3.1 |
| 3.3, 4.4 | `bn-k2a-3x-0` | ended | ended | 1 block, the same | the same | 3.1 |
| 3.3, 4.4 | `bn-k2a-3x-1` | ended | ended | 1 block, the same | the same | 3.1 |
| 3.3, 4.4 | `bn-k2a-3w-0` | ended | ended | 1 block, the same | the same | 3.1 |
| 3.3, 4.4 | `bn-k2a-3w-1` | ended | ended | 1 block, the same | the same | 3.1 |
| 3.3, 4.4 | `bn-k2a-4ax-0` | ended | ended | 1 block, the same | the same | 3.1 |
| 3.3, 4.4 | `bn-k2a-4ax-1` | ended | ended | 1 block, the same | the same | 3.1 |
| 3.3, 4.4 | `bn-k2a-4aw-0` | ended | ended | 1 block, the same | the same | 3.1 |
| 3.3, 4.4 | `bn-k2a-4aw-1` | ended | ended | 1 block, the same | the same | 3.1 |
| 3.3, 4.4 | `bn-k2a-4bx-0` | ended | ended | 1 block, the same | the same | 3.1 |
| 3.3, 4.4 | `bn-k2a-4bx-1` | ended | ended | 1 block, the same | the same | 3.1 |
| 3.3, 4.4 | `bn-k2a-4bw-0` | ended | ended | 1 block, the same | the same | 3.1 |
| 3.3, 4.4 | `bn-k2a-4bw-1` | ended | ended | 1 block, the same | the same | 3.1 |
| 3.3, 4.4 | `bn-k2a-4dx-0` | ended | ended | 1 block, the same | the same | 3.1 |
| 3.3, 4.4 | `bn-k2a-4dx-1` | ended | ended | 1 block, the same | the same | 3.1 |
| 3.3, 4.4 | `bn-k2a-4dw-0` | ended | ended | 1 block, the same | the same | 3.1 |
| 3.3, 4.4 | `bn-k2a-4dw-1` | ended | ended | 1 block, the same | the same | 3.1 |
| 3.3, 4.4 | `bn-k2a-4ex-0` | ended | ended | 1 block, the same | the same | 3.1 |
| 3.3, 4.4 | `bn-k2a-4ex-1` | ended | ended | 1 block, the same | the same | 3.1 |
| 3.3, 4.4 | `bn-k2a-4ew-0` | ended | ended | 1 block, the same | the same | 3.1 |
| 3.3, 4.4 | `bn-k2a-4ew-1` | ended | ended | 1 block, the same | the same | 3.1 |

### 2.8 The source harness's cells

`calibrate.py --k2a 1.16-r2` with the program's code at `v1.16-r2`, held to the ground of 1.15-r6
as `spikes\storage\probes\source-harness\RUN.md` 7.1 holds 1.15-r6's, and with `--ground` to this
record:

| Set | Cells | Held to the ground of 1.15-r6 | Held to this record |
| --- | ---: | --- | --- |
| `k2a`, the first measurement's and the k2a-store measurement's | 60 | 57 agree, 3 more as the variant; every line `calibrate-k2a.txt`'s but the jobs' time, 2082 ms against 2070 | the same lines, 1653 ms |
| `k2a-bg`, the background measurement's | 15 | 14 agree, 1 more as the variant; every line `calibrate-k2a-bg.txt`'s but the jobs' time, 5197 ms against 1756 | the same lines, 1827 ms |
| the k2a-store measurement's jobs (`run-source.ps1 -Release 1.16-r2`), read by the product's reader | 18 blocks | 18 the same, both ways (`compare_read.py`) | 18 the same: this record's `k2a-store\source\read.txt` |

### 2.9 The papers' claims read off this record

Every check of `checks\` run over this record, each claim sorted by what decided it. A claim about
the ground's sessions or release names g1 to g16 or 1.15-r6, which no session here can match; a
claim about cases not run here reads a run of KeePassDroid, KeePassDX or KeePass, or a repeat or
watched run of section 6, which this record holds none of. The k2a-store measurement has no check of
its own: its reading is held block by block (2.5).

| Paper (check) | Claims | Hold | Differ, each traced | About the ground's sessions or release | About cases not run here |
| --- | ---: | ---: | ---: | ---: | ---: |
| `measured-android.md` (`tables.py`) | 394 | 155 | 1 (3.1) | 2 | 236 |
| `measured-overwrite.md` (`overwrite.py`) | 123 | 103 | 1 (3.2) | 5 | 14 |
| `measured-k2a-synchronize.md` (`k2a_synchronize.py`) | 209 | 203 | 3 (3.2) | 3 | 0 |
| `measured-k2a-background.md` (`k2a_background.py`) | 165 | 124 | 16 (3.2) | 6 | 19 |
| `measured-keepassdx.md` (`keepassdx.py`) | 276 | 23 | 0 | 4 | 249 |
| `measured-bins.md` (`bins.py`) | 151 | 74 | 0 | 0 | 77 |

Of the KeePassDX measurement's claims, its section 8.2 is Keepass2Android's: `8.2-saves` and
`8.2-merge` hold, `8.2-counts` names 1.15-r6, and `8.2-bases` reads the KeePassDX runs that made the
bases. Of the bins measurement's, every claim about Keepass2Android's 26 cases holds, 71 of them,
among them `4.4-k2a-all`, 21 closed and 3 open, and `4.4-records-k2a`, 24 files and 162 entries all
intact; the 77 that do not hold read KeePass's and KeePassDX's cases, or count them in a total.

## 3. The differences and their traces

### 3.1 From the program's source

Each **read** at both tags, `v1.15-r6` (`bbcf3787c75b`) and `v1.16-r2` (`0130bb8207e6`), in the
program's repository, paths below `src\keepass2android-app\`.

- **Seven of the program's views carry a description.** On the group screen, the three floating
  buttons: `fabAddNew` "Create", `fabSearch` "Search" and `fabTotpOverview` "TOTP"
  (`Resources\layout\group.xml`, at `v1.16-r2` lines 457, 488 and 497,
  `android:contentDescription="@string/menu_create"`, `"@string/menu_search"` and
  `"@string/TOTP"`; at `v1.15-r6` the same three views, from lines 388, 417 and 426, carry none).
  On the password screen, `toggle_password` "Show password" (`layout\password.xml`, `v1.16-r2` line
  154, `"@string/show_password"`; `v1.15-r6` from line 150, none). In the entry editor,
  `icon_button` "Select icon" (`layout\entry_edit.xml`, `v1.16-r2` line 32,
  `"@string/select_icon"`; `v1.15-r6` from line 25, none). On an entry's screen, its floating
  button `entry_edit` "Edit" (`layout\entry_view.xml`, `v1.16-r2` line 42, `"@string/menu_edit"`;
  `v1.15-r6` lines 36 to 42, none), and the hidden password `entry_password` "Hidden, 16
  characters", which `EntryActivity.SetPasswordStyle` sets from the field's length
  (`EntryActivity.cs` `v1.16-r2` lines 1472 to 1474, `Resources\values\strings.xml` line 263,
  `hidden_protected_field`; at `v1.15-r6`, lines 1464 to 1474, the method sets no description).
  The node's id, text, place and order are the ground's in every listing; only the description is
  new, and no step finds a node by these descriptions, so no routine changed. This is the "3.1" of
  every Screens cell of section 2.
- **The group menu lists "Donate a beer...".** At `v1.15-r6` the project file defines
  `NO_DONATION_MENU` by default (`keepass2android-app.csproj` lines 17 to 20, `NoDonationMenu`
  true unless given), and `Util.PrepareDonateOptionMenu` hides the item under it (`Utils\Util.cs`
  lines 723 to 737). At `v1.16-r2` the project file's `DonationMode` is `Web` by default and defines
  `DONATION_WEB` (lines 17 to 25), and the same method shows the item unless the preference
  `NoDonateOption` is set (`Util.cs` lines 740 to 766, `ShowDonateOption`); the item is
  `menu_donate` of `Resources\menu\group.xml`, line 41 at both tags, "Donate a beer..."
  (`Resources\values\strings.xml` line 211 at `v1.16-r2`). The routines choose a menu item by its
  text, so the item between Advanced Search and Settings changes no step. It is the claim
  `2.1-menu` of `measured-android.md`, whose listing reads Advanced Search, Donate a beer,
  Settings, Synchronize database, Work on internal cache only, Sort by, Open another database.
- **The preferences a prepared state stores**: `LastInfoVersion` is the version code the program
  ran, 257 where the ground's is 254 (the sessions' run logs); the rest of each state's preferences
  are the ground's.

### 3.2 What the ground already counts as varying

- **The File handling screen's place.** The list a setting's routine scrolls to "Check for
  modifications" lands two rows higher or lower from run to run (`pref_app_file_handling.xml` is
  the same at both tags): on the ground its first row is "Local backups" in two runs and "SSL
  certificates" in two, here "Periodic background synchronization time interval" in three and
  "Local backups" in the fourth; the rows themselves, and the check box the case reads, are the
  ground's.
- **Android's lock screen**: its date and weather, the day's.
- **A window the events step catches or not.** The step polls the window in front every 0.3 s and
  more (`steps.py`, `events`), and the program's progress window "Working…" is the same code at
  both tags (`app\App.cs`, `RealProgressDialog` and `CreateProgressDialog`, lines 860 to 931 at
  `v1.15-r6` and 888 to 959 at `v1.16-r2`, line for line). The ground catches it at three of its
  saves with the server out of reach and not at the others (case 4b of
  `measured-k2a-synchronize.md`: at 2 of its 5). Here case 3b's save showed none to the step and
  case 4b's at Q1 and Q2 where the ground's showed it at P2 and Q1 (the claims `1.3-events`,
  `2-3b-showed` and `2-4b-showed`), and the background measurement's turn 4 caught it at Q1's save
  (`4-turn-4-done`, `8-offline`).
- **The activity in front after the kill of state c** (`measured-k2a-background.md` 2): the
  program's password screen in `bg-c-amcoff-r1`, `bg-c-amcon-r1` and `r3`, where the ground has its
  file selection in the first two and the password screen in `r3`; in `bg-c-amcon-r2` of both,
  none. The program started again at once in all four, as on the ground (`2-state-c`,
  `2-c-off-started`, `2-c-on-started`).
- **State b with the merge setting off** (`measured-k2a-background.md` 2, item 7 "Not decided"):
  the ground's 43 runs ended in two ways, the question at the thaw and standing on return in 41,
  and in its `r1` and `r3` no request at the server and no question. Here `bg-b-amcoff-r1`, `r2` and
  `r3` all ended the first way. Held to the ground's `bg-b-amcoff-r2`, each has its files, 28 of 28
  both ways, and its questions, and its screens but for 3.1; held, as `reread.py` holds a repeat, to
  the ground's `r1`, 13 of 461 files differ and 6 have no counterpart, which is what the ground's
  own `r2` gives when the ground is read against itself. The claims of that way (`1-requests`,
  `2-sequence`, `2-b-off-started`, `2-b-off-asked`, `2-b-off-return`, `2-b-off-left` and
  `2-held-off`) read `r1` and find the other.
- **The server's answer or reset at the thaw.** With the setting off, the synchronization's request
  came on the open's connection in `bg-d-amcoff-r1` and `bg-b-amcoff-r3`, and on a new connection,
  after the server reset the open's, in `bg-a-amcoff-r1`, `bg-b-amcoff-r1` and `r2`; the ground's
  runs of state b went both ways (32 and 9 of its 41 that reached the server), here
  `bg-a-amcoff-r1` and `bg-d-amcoff-r1` the other way from the ground's. With the setting on, a new
  connection in all 11 runs, as in the ground's 16.
- **The race's rate.** The ground's `bg-b-amcon-r2` met the race's `DuplicateUuidsException`, 1 of
  84 runs; here none of the 52 device logs of the same cases holds an exception (`2-race`).
- **Times within their bounds.** `compare_times.py` holds each of the background measurement's 16
  times to the paper's within 4 s, two of the watch's polls: 16 of 16 in the counted runs and in
  every repeat but `bg-d-amcon-r6` and `r7`, where the second save's way to the server fell between
  two samples of the watch, about 2.3 s apart, as in the ground's own repeats `r8` and `r10`. The
  claims that name a time exactly: the server stopped 45 to 60 s and the save 18 to 30 s before the
  thaw, against the ground's 46 to 61 and 19 to 31 (`1-hold`); state a's dialog 48.7 s after the
  thaw against 50 (`2-a-off-asked`); state c with the setting on merged 4.8 s after the press on
  Unlock in each of its three runs, where the ground's took 4.7, 9.1 and 7.1 s (`2-c-repeats`).
- **The base `NEW-same`.** `run.ps1` makes it with RV's notes padded so that the file has exactly
  `OLD`'s length that day; with random keys and vectors the compressed size moves, and so does the
  padding: 1316 characters in the base these cases were given against the ground's 1313
  (`1.2-NEW-same`), 1332 in the gate's run of `run.ps1` after the sessions, which masks it. The
  cases' files are the ground's, 110 of 110.
- **Which runs the crash ends** (section 4).

### 3.3 Not traced

None: every difference of section 2 is in 3.1 or 3.2, or is the crash.

## 4. The crash at "Synchronize cache copy with source"

`spikes\storage\android\RUN.md` 5.8 reads the crash from the device log and the program's source at
both tags: the synchronization's thread refills the database's set of elements while the main thread
lays out the group list, and the lookup finds nothing. On 1.16-r2 it is the same crash, at the same
place: "Conflict. True True True", then `FindDatabaseForElement` throwing "Database element
KeePassLib.PwUuid not found in any of 1 databases!" out of the layout pass, which ends the process
(`ground-k2a-1.16-r2\crashes.txt`).

| Runs | Release | Reached the synchronization | Crashed there |
| --- | --- | ---: | --- |
| the ground's crash batch | 1.15-r6 | 12 | 2: `crash-BA-04`, `crash-BA-08` |
| the ground's k2a-store WebDAV cases, the case run again counted | 1.15-r6 | 5 | 1: `dav-AB-r2` |
| the crash batch, RUN.md 5.8's probe of 2026-12-06 | 1.16-r2 | 11 | 2: `crash-AB-03`, `crash-AB-07` |
| this record's crash batch | 1.16-r2 | 12 | 2: `crash-BA-06`, `crash-AB-07` |
| this record's k2a-store WebDAV cases, the case run again counted | 1.16-r2 | 5 | 1: `dav-BA-r1` |

In all, 3 of 17 on 1.15-r6 and 5 of 28 on 1.16-r2; no case of the synchronize and background
measurements crashed on either release. The crash is a race between two threads, so which run meets
it varies: no case crashed on both releases, and `crash-AB-07` crashed in both of 1.16-r2's runs of
the batch.

| Run | Release | The enumerator's exception, after "Conflict" | The exception that ends the process, after "Conflict" |
| --- | --- | --- | --- |
| `crash-BA-04` | 1.15-r6 | 32 ms | 124 ms |
| `crash-BA-08` | 1.15-r6 | none | 32 ms |
| `dav-AB-r2` | 1.15-r6 | 28 ms | 47 ms |
| `crash-AB-03`, the probe | 1.16-r2 | none | 19 ms |
| `crash-AB-07`, the probe | 1.16-r2 | none | 10 ms |
| `crash-AB-07` | 1.16-r2 | 9 ms | 54 ms |
| `crash-BA-06` | 1.16-r2 | 35 ms | 42 ms |
| `dav-BA-r1` | 1.16-r2 | none | 8 ms |

The enumerator's exception is the `InvalidOperationException` ("InvalidOperation_EnumFailedVersion")
the lookup logs and swallows from `Kp2aApp.TryFindDatabaseForElement`, the set changed under its
enumeration: in 2 of each release's crashes. The case run again, `dav-BA-r1` here and `dav-AB-r2` on
the ground, ended without it.

## 5. What each paper's statements become on 1.16-r2

- **`measured-android.md` 2.** Its rename, delete and six merges of the two copies kept every
  carrier as on 1.15-r6, file for file, and its cells of the source harness are the harness's at
  `v1.16-r2`, the same code (1.3). The group menu it lists in 2.1 has "Donate a beer..." between
  Advanced Search and Settings (3.1). Everything else it reports of Keepass2Android holds.
- **`measured-overwrite.md` 2 and 5.** Every case ended as on the ground, with the ground's files
  and the ground's questions: the same overwrites and merges, the same question at the same saves,
  the same refusal of the WebDAV server over cleartext, the four attempts at the setting failing as
  there. Its statements hold; 1.2's 1313 characters are the base's of the ground's day (3.2).
- **`measured-k2a-synchronize.md`.** Every case ended as on the ground, with its files and its
  questions, section 7 included. Which saves showed the "Working…" window to the step (1.3, cases 3b
  and 4b) varies as on the ground (3.2); the rest holds.
- **`measured-k2a-background.md`.** Sections 3, 4, 5 and 8 hold, with the "Working…" window caught
  at turn 4's first save (3.2). In section 2, states a, c and d with the setting off and on ran as
  on the ground, their times and the server's connection at the thaw as 3.2 has them, state c's
  first look showing the password screen where the ground's showed its file selection (3.2); state
  b with the setting on as on the ground; state b with the setting off
  went, in all three runs, the way 41 of the ground's 43 went, the question at the thaw and standing
  on return, and the way of item 7, not decided on the ground, did not come in these three. The
  race's exception came in none of the 52 runs (the ground's 1 of 84), and no run crashed.
- **`measured-k2a-store.md`.** Every save, merge and synchronization kept every entry of the store
  with the ground's reading, block for block, and the source harness's jobs read as the ground's.
  The crash of its section 3 came on 1.16-r2 too, in another run: 1 of the four WebDAV cases, run
  again and ended, as on the ground (section 4).
- **`measured-keepassdx.md` 8.2.** The four KeePassDX files opened, added to and saved, and the
  merge with the desktop's copy, left the ground's files, file for file: the given file with the
  new entry, every per-key time dropped and the generator emptied as there, and the merged file
  held to KeePass's own Synchronize of the same two copies as there (`8.2-saves`, `8.2-merge`). Its
  count names 1.16-r2 in the place of 1.15-r6.
- **`measured-bins.md` 3.1, 3.3 and 4.4.** Keepass2Android's delete made and stamped the bin as on
  the ground, asked "Delete permanently?" the same way, and its 24 merges named the same bin,
  closed in 21 and open in 3 after a write of the plugin's own, every record of the store intact.
- **`measured-source-harness.md`.** Its Keepass2Android harness at `v1.16-r2` compiles the same
  files as at `v1.15-r6` and its cells agree with the emulator's as 1.15-r6's do (2.8).

## 6. Not run, and why

- **The watched batches of state b**: `k2a-bg-off-cause.txt`, `k2a-bg-off-silent.txt`,
  `k2a-bg-off-silent-more.txt` and `k2a-bg-off-pass-again.txt`, which watched the server, the
  network and the device beside state b with the merge setting off to decide what ends its
  synchronization (`measured-k2a-background.md` 2), and `k2a-race-again.txt`, the race's runs a
  second time (RUN.md 5.8). Their question is the program's timing at the thaw, beside the files
  these cases read, which are the ground's.
- **The batches of page combining on**, `k2a-bg-off-combining.txt` and the three after it: page
  combining stays off on this machine (RUN.md 5.1).
- **KeePassDroid's and KeePassDX's own batches**, which drive no Keepass2Android; `kpdx-k2a.txt`
  ran over the ground's DX bases, which KeePassDX's own cases made in g2 and which are staged in
  WSL since.
