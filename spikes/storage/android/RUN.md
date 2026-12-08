# The Android measurements

On 2026-11-15 an emulator ran Keepass2Android 1.15-r6, KeePassDroid 2.7 and KeePassDX 4.5.8
against databases holding every candidate carrier for KPG data, and KeePassLib 2.62 read back
every file they saved and synchronized it into KeePass again. `papers\ground\measured-android.md`
reports it, naming its evidence `android-evidence\`. `papers\ground\ground-android.md` read the
same programs' source and measured one thing on the console, the MD5 pair of its section 5.1.
Everything behind both is here: the database builder and reader, the emulator's scripts and
flows, the MD5 probe, and what they recorded. In the tables below "measured 2.1" means section 2.1
of `measured-android.md` and "ground 5.1" section 5.1 of `ground-android.md`.

Two more measurements followed that night on the same emulator, from a working directory of their
own, and are carried here as well: `papers\ground\measured-overwrite.md`, when Keepass2Android and
KeePassDroid write an older copy over a newer file, and `papers\ground\measured-k2a-synchronize.md`,
Keepass2Android's own synchronization of a database on a WebDAV server. Sections 11 to 14 are
theirs; there "overwrite 2.1" means section 2.1 of the first and "synchronize 2" section 2 of the
second.

Two more followed on 2026-11-16, each from a working directory of its own:
`papers\ground\measured-keepassdx.md`, KeePassDX 4.5.8 measured again in full, and
`papers\ground\measured-k2a-background.md`, Keepass2Android's background synchronization with
nobody to answer. Sections 15 and 16 are theirs; there "keepassdx 2.1" and "background 2" name
sections of those two. Neither ran again for this branch, and no check holds their tables against
their records yet.

One more followed on 2026-12-05: `papers\ground\measured-k2a-store.md`, Keepass2Android 1.15-r6
over files the product at `master` `7a728d2d` wrote, for `STORE.md` §644 item 5. Section 17 is
its; there "k2a-store 2" names a section of that paper.

The same day the way of running was made faster, on the maintainer's decisions: what a save and a
merge do to the file from the program's source, the emulator for what only the screen shows, one
snapshot per run, and the screen driven over a live connection. Section 18 is that way, with the
time split before it and the timings after, and the proof that each case it replaced matches.

On 2026-12-08 that way took the old way's place (section 18.16). Every measurement's cases run on
it, each proven against its record (18.7 to 18.15), and it stands in `scripts\`, where the old
drivers stood. The old drivers are in git at `b2c202f4`; the flows they ran are kept beside the
records whose step lines name them, in `recorded\flows\` and its siblings. Where an earlier section
gives a place the move changed, a note there gives the new place.

**What ran again from the branch on 2026-11-16, and what came out:**

- **The probe builds against the pinned KeePass and makes the six bases again**, and every base's
  dump is the record line for line but the first, which names the file's SHA-256: the salts and
  IVs of every save change it. Even the sizes matched on the first run; on each later run one or
  two bases came out 16 bytes off, which is the same randomness.
- **Step 8, KeePassLib's Synchronize of each phone's file back into KeePass, ran again here** from
  the files the phones saved, which the branch does not carry: all 200 files are the record's, in
  KeePassDroid's labels with `M settingsChanged` masked, because KeePassDroid writes none and every
  read of its file answers the moment of reading.
- **The MD5 pair came out the same**: 72,707 tries, the same two bodies, 0.20 s against 0.16 s.
- **The emulator runs were recorded on 2026-11-15 and are not re-run**: the emulator was in use by
  another measurement. What they left is checked instead. `checks\tables.py` states 388 claims of
  `measured-android.md` over the recorded read-backs, diffs and step logs, every cell of every
  table among them, and 386 hold. The two that do not are one wording in table 5.3, section 8.1.
- **The later probe builds beside the first and makes the later bases again**: OLD, NEW-diff,
  NEW-ident, SOLD and SNEW-fixed are the record line for line but the first, and so is NEW-same but
  its padding, which a search against a size the random IVs move decides: 1309 characters in the
  first of three runs here, as recorded, then 1311 and 1312. NEW-diff came out 16 bytes short in
  the third run, the same randomness (section 11.5).
- **KeePass's own Synchronize of synchronize 2 ran again here**, through the measurement's
  `expect.sh`, from copies of the files the phone left, which the branch does not carry: 15 of 15
  dumps are the record's.
- **The later emulator runs are not re-run either.** `checks\overwrite.py` states 117 claims of
  `measured-overwrite.md`, every cell of every table among them, and 115 hold;
  `checks\k2a_synchronize.py` states 204 of `measured-k2a-synchronize.md`, and 203 hold. The three
  that do not are in sections 11.5 and 12.5.

Nothing here contradicts a finding of any of the three papers. Section 8 lists the five points
where a number or a word of `measured-android.md` differs from what the record shows, section 9
its claims no output here shows, and sections 11.5 and 12.5 the same for the later two.

## 1. Where the papers' paths are

| The papers write | Here |
| --- | --- |
| `android-evidence\base\` | `recorded\base\` |
| `android-evidence\runs\<program>\<run>\` | `recorded\runs\<program>\<run>\` |
| `android-evidence\sync\<label>\` | `recorded\sync\<label>\` |
| `android-evidence\logs\`, with `logs\runs\<program>\` and `not-counted\` | `recorded\logs\` |
| `android-evidence\keepasslib-memprot-reset.txt`, and `logs\keepasslib-memprot-reset.txt` in a comment of `Store.cs` | `recorded\keepasslib-memprot-reset.txt` |
| `android-evidence\flows\` | `recorded\flows\` (`scripts\flows\` until 18.16) |
| `android-evidence\scripts\`, and `scripts\` in measured 1.4 | `scripts\`, what the harness and its console steps run of them, in the places 18.16 lists; the rest in git at `b2c202f4` |
| `android-evidence\probe\` | `probe\` |
| `spikes\storage\android\work\runs\` and `work\base\` in the draft evaluation and in `papers\options\rules-linked\critique-survival.md` | `recorded\runs\` and `recorded\base\`; a fresh run writes `work\` |
| `spikes\storage\probes\ground-android\src\` in ground 0 | not carried: the clones, listed in section 10 |
| `logs\md5pair.log` and `out\md5pair\` in ground 5.1 | `md5pair\recorded\md5pair.log` and `md5pair\recorded\md5pair\` |
| `<work>` in the recorded step logs | this directory, which holds `work\` and `out\` |
| `<dl>` | the APK directory inside WSL, `$HOME/storage-measure/dl` |
| `spikes\storage\android\recorded\overwrite\` and `recorded\k2a-synchronize\` in the two later papers, which `tools\Copy-Papers.ps1` wrote for their `android-evidence\overwrite\` and `android-evidence\k2a-synchronize\`, with `base\`, `runs\`, `logs\` and `server\` below as the papers name them | `recorded\overwrite\` and `recorded\k2a-synchronize\` |
| `server\` in synchronize 1.3, "the rclone log, the fetch script and the published `SHA256SUMS`" | the log and the checksums in `recorded\k2a-synchronize\server\`; the fetch script `server\fetch-rclone.sh` (section 14) |
| `spikes\storage\android\scripts\`, `scripts\flows\` and `probe\overwrite\` in the two later papers | `scripts\` as the row above has it, the flows in `recorded\flows\`, the later state of the probe in `probe\overwrite\` (section 13) |
| `<wsl-home>` in `recorded\k2a-synchronize\server\rclone.log`, `<home>` in the emulator logs | the WSL user's home directory |
| `<invented>` | the WebDAV password, invented for the runs (section 14) |

The layout is the measurement's own, because the scripts depend on it: `collect.sh` and `sync.sh`
find the probe in `probe\` and the bases in `work\base\` beside them, and stand in `scripts\` for
that reason. `env.sh` found the flows in `scripts\flows\`; since 18.16 they are kept in
`recorded\flows\`, beside the records whose step lines name them. The earlier spike keeps its
scripts and `flows\` together in `spikes/revocation/android` in the same way.

## 2. The runs

| Run | Command, from the branch root | Writes | Recorded copy | Here | Recorded |
| --- | --- | --- | --- | --- | --- |
| R1, the console part | `powershell.exe -NoProfile -ExecutionPolicy Bypass -File spikes\storage\android\run.ps1` | `work\base\`, `sync\base\`, `md5pair\out\`, `out\tables.txt`, `out\tables-bases.txt`, `out\overwrite.txt`, `out\k2a-synchronize.txt` | `recorded\base\`, `recorded\overwrite\base\`, `recorded\k2a-synchronize\base\`, `md5pair\recorded\` | 34 s | none |
| R2, step 8 again, Git Bash | `sh spikes/storage/android/scripts/sync-all.sh [<runs> <bases>]` | `work\sync\` | `recorded\sync\` | 39 s | none |
| R3, the comparison | `uv run --no-project python -I -X utf8 spikes\storage\android\compare.py` | prints | | under 1 s | |
| R4, the record against the tables | `uv run --no-project python -I -X utf8 spikes\storage\android\checks\tables.py` | prints | | under 1 s | |
| R5, the emulator flows | under Linux, section 5 | `work\runs\`, `out\runs\`, `out\batch-*.txt` | `recorded\runs\`, `recorded\logs\` | not run | 17:01 to 19:48 UTC |
| R6, the overwrite flows | under Linux, section 11.2 | `work\runs\`, `work\not-counted\`, `out\runs\`, `out\batch-*.txt` | `recorded\overwrite\` | not run | 21:07 to 01:05 UTC |
| R7, the synchronize flows | under Linux, section 12.2 | `work\sync\`, `out\sync\`, `server\root\` | `recorded\k2a-synchronize\` | not run | 22:59 to 01:09 UTC |
| R8, KeePass's own Synchronize again, Git Bash | `sh spikes/storage/android/scripts/sverdict.sh <dir>` and `sh spikes/storage/android/scripts/expect.sh <dir>`, for each of the five runs of section 12.2 | `<dir>\keepass-sync\` | `recorded\k2a-synchronize\runs\<run>\keepass-sync\` | 50 s | none |
| R9, the later records against their tables | `uv run --no-project python -I -X utf8 spikes\storage\android\checks\overwrite.py`, and the same with `checks\k2a_synchronize.py` | prints | | under 1 s each | |

`run.ps1` builds the probe, makes and dumps the bases, runs the MD5 probe, runs `checks\tables.py`
twice (on the record, and its base claims on the fresh bases), builds the later state of the probe
and makes and dumps the later bases with it, runs `checks\overwrite.py` and
`checks\k2a_synchronize.py` on the record, and ends with `compare.py`, which exits 0 when nothing
differs. What a run needs: Windows PowerShell 5.1, the .NET SDK, `uv`, and KeePass 2.62, which
`tools\KeePass.ps1` provides. Step 8 and R8 need Git Bash and the files the phones saved, which
only a run of the emulator flows makes; here both were given copies of the files the measurements
pulled. Nothing shows a window. R5 to R7 ran the old drivers, which are in git at `b2c202f4`; every
case of theirs runs on the harness of section 18 (18.16 has its commands).

`out\` and `work\` are gitignored, and so are `sync\`, `server\rclone-dl\` and `server\root\`, by
this directory's `.gitignore`. Every database a run makes is in `work\` or `sync\`: the ten bases,
the two synchronize bases, and after step 8 and R8 the merged results beside their dumps.

## 3. Every claim, and whether it reproduced

"Reproduced" records whether running the probe again gave the claim again. For what only the
emulator can make, it is "not run", and "the record" answers whether the recorded output shows the
claim, as `checks\tables.py` (R4) states it.

| Claims | Quoted in | Probe | Command | Reproduced | The record | Note |
| --- | --- | --- | --- | --- | --- | --- |
| the three APKs: file hashes, signer digests, version codes; `apksigner` of build-tools 37.0.0 | measured 1.1 | `scripts\kpd\verify-apks.sh` | R5 | not run | holds | `recorded\logs\apksigner.txt`, three `SIGNER MATCH`; section 5 |
| the emulator and the device | measured 1.2 | `emu-start.sh` (in git at `b2c202f4`), `scripts\k2a\wait-boot.sh` | R5 | not run | in part | section 9 |
| the bases, the AES variants, the merge pair: 3 claims | measured 1.3 | `probe\`, `make` | R1 | yes | holds | every base dump the record but its first line; section 4 |
| the side fact: "protect user name" lost by KeePassLib's open and save, 42 lines | measured 1.3 | an earlier `Store.cs`, not kept | none | not run | holds | section 8.4 |
| "Merge changes?" answered "Yes, merge" | measured 1.4 | the flows | R5 | not run | holds | 1 claim |
| the runs counted, 15, 8 and 15; 34 and 32 of 35 characters | measured 1.5 | the step logs | R5 | not run | holds | 2 claims |
| Keepass2Android, carrier by operation, the AES paragraph, the delete dialog | measured 2.1 | the flows, `collect.sh` | R5 | not run | 112 of 112 hold | |
| Keepass2Android's merge, every cell, the runs alike, the two directions one line apart | measured 2.2 | the flows, `collect.sh`, `runs-alike.sh` | R5 | not run | 21 of 21 hold | |
| KeePassDroid: the menus, every cell, the AES paragraph, step 5, the unchanged edit | measured 3.1 to 3.3 | the flows, `collect.sh` | R5 | not run | 88 of 88 hold | |
| KeePassDX: the plain saves, every merge cell, the runs alike but the root's access time, every operation cell | measured 4.1 to 4.4 | the flows, `collect.sh`, `runs-alike.sh` | R5 | not run | 115 of 115 hold | |
| back into KeePass: the inputs, every cell of 5.1, 5.2 and 5.3 | measured 5 | `probe\`, `sync`, through `sync.sh` | R2 | yes | 39 of 41 hold | the two are section 8.1, in the record and in the run here alike |
| not made: 17 KeePassDX attempts, the two group dialogs, no entry at the history limit | measured 6 | the step logs, the dumps | R5 | not run | 4 of 4 hold | |
| what survives on a phone | measured 7 | | | | holds | restates the tables |
| 72,707 tries; two bodies of 48 bytes whose MD5 digests share four bytes | ground 5.1 | `md5pair\scripts\md5prefix_pair.py` | R1 | yes | holds | the running time differs, 0.20 s against 0.16 s; section 6 |
| "about 1% at 10,000 attachments" | ground 5.1 | arithmetic | | | | marked assumed: `10000**2 / 2**33` is 1.16% |
| the claims marked "measured (spike)" | ground 1.1, 1.2, 1.4, 2, 3.3, 4.1, 4.2, 5.5, 6 | `spikes/revocation-merge` | | not run | | section 9 |

Every other statement of `ground-android.md` is marked read or assumed: a source read at the
releases in section 10, which no probe here makes. The flows the table names are kept in
`recorded\flows\`, and `runs-alike.sh` is in git at `b2c202f4` (18.16).

`checks\tables.py` states each claim as the lines of the dumps that decide it: a carrier is "kept"
when its lines in the read-back are its lines in the base, the entry the run added set aside, and a
`parent` line is compared without the parent's name, which a rename of G changes. It was itself
checked by running it on a copy of the record with dumps swapped between programs, where every
swapped cell failed. Pointed at the fresh step 8 with `--root spikes\storage\android\work`, where
only `sync\` and `base\` exist and every other claim fails for want of its files, the 40 claims of
tables 5.1 to 5.3 come out as on the record: 38 hold, and the same two do not.

## 4. `probe\`: the database builder and reader

`StoreProbe.exe`, over KeePassLib 2.62. `make <dir>` writes the bases `S-argon`, `S-aes`,
`S-aes-nocd` and `S-aes-plain` and the merge pair `C` and `P` (measured 1.3); `dump` and `dumpdir`
read a file into the sorted line-per-item dump every comparison uses (measured 1.4); `sync <target>
<source> <out>` is KeePass's own Synchronize, `PwDatabase.MergeIn` with
`PwMergeMethod.Synchronize`, which `sync.sh` runs in both directions for step 8 (measured 5).

**Which source wrote which record.** `Store.cs` last changed at 16:55:46 UTC, the exe was built at
16:55:54, and the bases and their dumps were written at 16:55:55, before the first emulator run at
17:01:36; every dump of a pulled file and every step-8 file is later. So everything under
`recorded\base\`, `recorded\runs\` and `recorded\sync\` was written by the source here, which is
byte for byte the measurement's. The one exception is `recorded\base-memprot\`, written at
16:55:38 by the version before, which turned "protect user name" on; that version was replaced
eight seconds later and not kept. The comment in `Store.cs` where the protection is set names
this record as the reason the bases keep KeePassLib's defaults.

| Number | Quoted in | Recorded | Here | Reproduced |
| --- | --- | --- | --- | --- |
| `KPG.Record` of 2861 characters | measured 1.3 | `len=2861` | `len=2861` | yes |
| `authority.p12`, 3000 bytes, protected, and the same bytes as `copy.p12` | measured 1.3 | `len=3000 sha=86f51de7a0078da7` on both | the same | yes |
| `e1.txt`, 600 bytes; `added-c.bin`, 1500 bytes | measured 1.3 | 600, 1500 | 600, 1500 | yes |
| three history items at +1 h, +2 h, +3 h, current at +4 h, on R1 and on E1 | measured 1.3 | 11:00, 12:00, 13:00; 14:00 | the same | yes |
| Argon2d, 2 iterations, 1 MiB, 1 lane; KDBX 4.1 | measured 1.3 | `it=2 mem=1024KiB par=1`, 4.1 | the same | yes |
| AES-KDF, 60000 rounds; `S-aes-plain` KDBX 4.0 | measured 1.3 | `rounds=60000`, 4.0 | the same | yes |
| `HistoryMaxItems` 8, `HistoryMaxSize` 5 MiB, `MaintenanceHistoryDays` 200 | measured 1.3 | 8, 5242880, 200 | the same | yes |
| D1 at +6 min, D2 at +7 min | measured 1.3 | 10:06, 10:07 | the same | yes |
| every cell of the merge pair: +5 h, +6 h, +7 h, `NC`, `NP`, `X1`, `X2`, `Y1`, `Y2`, G's notes, `Y3` | measured 1.3 | as the table gives | the same | yes |
| every line of the six base dumps after the first | measured 1.4 | 422, 422, 419, 419, 474, 488 lines | the same | yes |
| a base with "protect user name" on came back from KeePassLib's open and save with every `UserName` unprotected, 42 lines | measured 1.3 | 42 lines | not run | not run, section 8.4 |
| step 8: all 20 labels, 200 files | measured 5 | `recorded\sync\` | the same, masked as above | yes |

`checks\tables.py` names these claims `1.3-bases`, `1.3-aes`, `1.3-pair` and `1.3-memprot`, and
`run.ps1` runs the first three against the fresh bases too.

**Changes to run it here.** `Probe.csproj`: the `HintPath` of `KeePass` from the product
worktree's `.keepass\2.62\KeePass.exe` to `$(KeePassExe)`, which the branch's
`Directory.Build.props` defines as the same pinned file, and its comment from "the KeePass.exe the
review4 worktree provides" to "the KeePass.exe the branch provides", since the comment named a
local worktree. `Store.cs`: none. The `KeePass.exe` beside the built probe has the SHA-256 the
reports quote, `AFB89B74...C3F3`, and so did the `KeePass.exe` the measurement's build used. And
one change made when the later measurements came: an `ItemGroup` that removes `overwrite\**` from
the project's sources, so that the later state of the probe in `probe\overwrite\` (section 13),
which is a project of its own, is not compiled into this project.

## 5. The emulator flows: recorded on 2026-11-15, not re-run

The Linux side drives the programs; the Windows side makes and reads the databases. Each run
starts from cleared data, puts one base alone in `/sdcard/Download`, runs a flow with `k.py`,
which reads the screen through `uiautomator` and presses what the flow names, and pulls back every
file left there. `scripts\` holds:

- `env.sh`, sourced by every Linux script: this directory as the work directory, the copy of the
  pins beside it, and the SDK; `root-setup.sh`, `emu-start.sh`, `wait-boot.sh`, `teardown.sh` for
  the emulator; `stage-apks.sh`, `verify-apks.sh` and `install.sh` for the programs; `run-op.sh`
  for one operation, `batch.sh` for a file of them under `batches\`, `run-A.sh` and `run-B.sh` as
  the spike had them, `prep.sh` and `k.sh` for working out a screen by hand;
- `flows\`, the 37 flow files, as the runs left them (each log records what its run pressed);
- `collect.sh`, `sync.sh`, `runs-alike.sh` and `evidence.sh` for the Windows side, in Git Bash,
  and `sync-all.sh`, added here (section 7);
- `sdk-setup.sh`, `avd-create.sh` and `fetch.sh`, the earlier spike's, which the measurement
  borrowed from that branch and which are carried here now (section 14).

The later measurements' scripts and flows are beside these, sections 11 to 13.

**Where they are since 18.16.** Every case of this section runs on the harness of section 18, from
the commands 18.16 gives, and these scripts went where it lists them: the flows to
`recorded\flows\`; `env.sh`, `android.sha256`, `verify-apks.sh`, `install.sh`, `fetch.sh`,
`sdk-setup.sh` and `avd-create.sh` to `scripts\kpd\`; `root-setup.sh` and `wait-boot.sh` are
`scripts\k2a\`'s, the same bytes; `collect.sh`, `sync.sh` and `sync-all.sh` stay in `scripts\`;
`emu-start.sh`, `teardown.sh`, `stage-apks.sh`, `run-op.sh`, `batch.sh`, `run-A.sh`, `run-B.sh`,
`prep.sh`, `k.sh`, `k.py`, `evidence.sh`, `runs-alike.sh` and the batch files are in git at
`b2c202f4`. `env.sh` in `scripts\kpd\` finds its work directory one level lower than below; it
runs as `stage.ps1` stages it, with the run's work directory written in.

**How it ran.** The bases came first, from `run.ps1` on the Windows side. Then, under Linux, from
this directory, since the batch files named the bases relative to it: once, the SDK, the device
`kpg30` and the three APKs; then the runs.

```sh
cd spikes/storage/android
sudo sh scripts/root-setup.sh "$USER" install
sh scripts/sdk-setup.sh
sh scripts/avd-create.sh
sh scripts/fetch.sh
sh scripts/verify-apks.sh
sh scripts/emu-start.sh kpg30 5554 wipe &
sh scripts/wait-boot.sh
sh scripts/install.sh k2a-1.15-r6
sh scripts/run-op.sh k2a k2a-A.flow keepass2android.keepass2android S-argon save-argon ENTRY=droid-added
sh scripts/batch.sh scripts/batches/k2a-save-aes.txt
sh scripts/batch.sh scripts/batches/k2a-edit.txt
sh scripts/batch.sh scripts/batches/k2a-ops.txt
sh scripts/install.sh kpd-2.7
sh scripts/batch.sh scripts/batches/kpd-all.txt
sh scripts/install.sh kpdx-4.5.8
sh scripts/batch.sh scripts/batches/kpdx-save-merge.txt
sh scripts/batch.sh scripts/batches/kpdx-ops.txt
sh scripts/teardown.sh
```

The `*-redo*.txt` batches are the runs that were repeated after a failure, as the summaries under
`recorded\logs\batch-*.txt` show. Then, in Git Bash, `sh scripts/collect.sh
work/runs/<program>/<run> <base>` for every run directory, with the base it was given (`S-argon`,
an AES variant, or `C` or `P` for a merge); `sh scripts/sync-all.sh`; and `sh scripts/evidence.sh`,
which writes a fresh evidence directory to `out\evidence\` for comparison with `recorded\`.

The measurement itself did not fetch: `stage-apks.sh` copied the APKs from the download directory
of the earlier measurement, `sh scripts/stage-apks.sh <that directory>`, and `fetch.sh` takes its
place for anybody without that directory. Both leave the same files in the same place.

**The pins.** `scripts\kpd\android.sha256` is the measurement's copy, holding the three programs it
ran and the SDK; its four lines are lines of the root `android.sha256`, character for character, and
`fetch.sh`, `verify-apks.sh` and `install.sh` read it, so `fetch.sh` fetches the three releases
this branch measures and no other. `recorded\logs\apksigner.txt` is what `verify-apks.sh`
printed: each file's hash, a verifying signature, exactly one signer, and that signer's digest,
all three `SIGNER MATCH`.

**How long it ran.** From the first step log to the last, 17:01:36 to 19:47:48 UTC, the emulator
having started at 16:48:16. One counted run took 72 to 392 s: Keepass2Android's 15 runs 30 min,
KeePassDroid's 8 runs 11 min, KeePassDX's 16 logs 56 min, the uncounted attempts on top.

**Changes to run it here.** The evidence copy wrote each of these paths as a placeholder, which no
shell can run:

- `env.sh`: `D=<work>` to `D=$(cd "$P/.." && pwd)`, this directory, whose `work\` and `out\` are
  gitignored. `collect.sh` and `sync.sh`: `M=<work>` to `M=$(cd "$(dirname "$0")/.." && pwd)`,
  the same directory.
- `evidence.sh`: `M` the same; its target from the review's evidence directory to `$M/out/evidence`,
  so that a re-run writes beside the record rather than over it; the three patterns that matched
  the session's scratch directory and the earlier measurement's replaced by two that match this
  directory as Git Bash and WSL name it, `$M` and `/mnt$M`, and the pattern for `<spike-work>`
  dropped, since `stage-apks.sh` names no path any more. Its line copying
  `logs\keepasslib-memprot-reset.txt` names a directory nothing here writes and fails harmlessly;
  the record is in `recorded\`.
- `stage-apks.sh`: `SRC=<spike-work>/dl` to the first argument, the earlier measurement's download
  directory, which lived in a session's scratch directory.
- `batches\kpdx-ops.txt` and `batches\kpdx-save-merge.txt`: `SRC=<work>/work/base/` to
  `SRC=work/base/`, relative to this directory. `batch.sh` hands a line to `run-op.sh` without
  expanding anything in it, so no absolute path written there holds on another machine.

And one file added: `.gitattributes`, which keeps `scripts\android.sha256` and
`scripts\batches\*.txt` at LF, since they are read under Linux and the root rules reach only
`*.sh`, `*.flow`, `*.py` and the root's `android.sha256`, and marks `*.bin` binary. `k.py`, the
flows, the batch files' other lines and every other script are unchanged. Since 18.16 the rule
keeps the pins in `scripts\kpd\`, and `scripts\batches\` holds the harness's batch files.

## 6. `md5pair\`: KeePassDX's 32-bit attachment identity

`scripts\md5prefix_pair.py` looks for two attachment bodies of equal length whose MD5 digests share
the first four bytes, which is what KeePassDX compares an attachment by (ground 5.1), and writes the
pair. `run.ps1` runs it; by hand:

```powershell
uv run --no-project python -I -X utf8 spikes\storage\android\md5pair\scripts\md5prefix_pair.py spikes\storage\android\md5pair\out\md5pair > spikes\storage\android\md5pair\out\md5pair.log
```

| Number | Quoted in | Recorded | Here | Reproduced |
| --- | --- | --- | --- | --- |
| tries to find the pair | ground 5.1 | 72,707 | 72,707 | yes |
| seconds | ground 5.1 | 0.16 | 0.20 | differs: a running time |
| length of each body | ground 5.1 | 48 | 48 | yes |
| the two digests | ground 5.1, by `out\md5pair\` | `d71a4c0feb19...`, `d71a4c0f6eb8...` | the same | yes |
| the bodies | ground 5.1, `out\md5pair\` | `a.bin`, `b.bin` | byte for byte | yes |

**`recorded\md5pair\b.bin` is the fresh run's.** The original was overwritten in the scratch
directory before it was copied, so the copy here is the file this run wrote, held to what the
recorded log prints for it: the MD5 `d71a4c0f6eb8866fa44bd26df5b08b4e` and the body for the nonce
72707. `a.bin` is the original, and the fresh `a.bin` is byte for byte the same.

Python 3.14.8, from `uv`. Nothing in the script depends on the version: `json.dumps` and `hashlib`
give the same bytes. No change to the script.

## 7. What was added on the branch

- `run.ps1`, the console part in one command, R1.
- `compare.py`: the fresh bases against the record, the first line masked; every recorded diff,
  49 under `runs\` and 120 under `sync\`, against the difference of the two dumps it names, and
  each run diff again against the fresh base; step 8 again where `work\sync\` exists, with
  KeePassDroid's `M settingsChanged` masked; and the MD5 pair. It exits 0 when nothing differs.
- `checks\tables.py`, the claims of `measured-android.md` over the record, section 3. It exits 0
  when exactly the claims it lists as known not to hold do not; `-v` prints the lines behind every
  claim, and `--root` points it at another record of the same layout.
- `scripts\sync-all.sh`, step 8 for every label the record holds: the 20 labels, each with the
  phone file it used (run 1 of a merge cell) and KeePass's copy, read off the first lines of the
  recorded dumps, since the measurement ran them one by one and kept no list.

And for the later two measurements:

- `checks\overwrite.py` and `checks\k2a_synchronize.py`, the claims of the two later papers over
  their records, sections 11.4 and 12.4, written and checked as `checks\tables.py` was: each exits
  0 when exactly the claims it lists as known not to hold do not, `-v` prints the lines behind
  every claim, and `--root` points it at another record of the same layout. Run on copies of the
  records with dumps, logs and verdict lines swapped between cases, every swapped cell failed: in
  `recorded\overwrite\` the dumps of a "No, overwrite" run and a "Yes, merge" run, the logs of a run
  on screen and a run in the background, the logs of the control and of a replacement of OLD's
  length, the verdicts of a reopened run and an overwritten run, the dumps of KeePassDroid's
  baseline and its lock, and the dumps of NEW-same and NEW-diff; in
  `recorded\k2a-synchronize\` the server's dumps of a save answered "Yes, merge" and of a save
  answered "No, overwrite", and of a merge and an overwrite at a synchronize, the logs of cases 6
  and 7, the caches of cases 2 and 8, and KeePass's two results of a run.
- In `run.ps1`, the later steps of R1; in `compare.py`, its items 5 to 7: the later bases, the
  later recorded diffs against their dumps (342 diffs), and R8's dumps against the record.
- `.gitignore`, for what the later scripts write outside `work\` and `out\`: `sync\`,
  `server\rclone-dl\` and `server\root\`.
- In `.gitattributes`, `scripts/batches-ow/*.txt` at LF, since `batch-ow.sh` and `batch-sy.sh`
  read them under Linux (gone with them in 18.16), and the record's `SHA256SUMS` kept from
  normalization, since it is a signed text whose bytes stay as rclone published them.

## 8. Where the record and the papers differ

1. **Table 5.3, two cells of "into the phone's file".** "merge PC with C: the same, but `M2`
   becomes C's version" and "merge PC with P: the phone's merge result exactly" both also take the
   root group's access time from KeePass's copy: `G Root t.accessed 2026-11-15T18:21:51Z` becomes
   `2026-11-01T10:00:00Z`, in the record and in the run here alike. The CP rows into the phone's
   file do the same; their cells name only what changed, so they still hold. Nothing a carrier
   holds is touched. `checks\tables.py` names the two `5.3-merge-fromPC-with-C-phone` and
   `5.3-merge-fromPC-with-P-phone`.
2. **KeePassDroid's step 8 counts move by two lines.** `sync.sh` prints 120 line counts. Five of
   them, all of a result against the phone's file, come out two lines different here: for
   `kpd-save-argon`, 4 against 2 recorded into KeePass and 7 against 5 into the phone's file; for
   `kpd-edit-e1` and `kpd-edit-carriers`, 9 against 7 into KeePass; for `kpd-delete`, 2 against 4
   into KeePass. In every case the two lines are `M settingsChanged`: KeePassDroid writes none,
   each read answers its own second, and whether the result and the phone's file were read in the
   same second decides the pair.
3. **"72,707 random tries"** in ground 5.1. The probe draws nothing at random: it tries the nonces
   1, 2, 3 and so on in order, which is why the count comes out the same every time.
4. **The record of the side fact in measured 1.3 cannot be made again from here.** The record is
   42 lines, one heading and 41 lines of diff, and those are exactly the `UserName` lines of the
   diff of the two dumps in `recorded\base-memprot\`: all 19 in that `S-argon` are protected and
   none of the 22 in `C`. The source that made them was replaced eight seconds later and not kept,
   and the probe here, run unchanged, cannot make a base with "protect user name" on. So the
   finding stands on the record alone. "42 lines" counts the file, heading included.
5. **The base sizes.** They are not quoted, and are reported by `compare.py` rather than compared:
   a save's random IVs change the compressed size by a 16-byte block now and then.

## 9. Claims with no probe or output here

What the papers state as measured that nothing under this directory shows:

| Claim | Quoted in | What there is |
| --- | --- | --- |
| system image revision 16, platform-tools 37.0.1, Linux 6.18.58.1 in WSL 2 | measured 1.2 | nothing recorded; the emulator logs name the image `android-30/google_apis/x86_64` and the emulator 37.2.13.0, and `apksigner.txt` build-tools 37.0.0 |
| `kpg30` is a pixel_5 with 4 cores, 3072 MB, 6 GB of data and a hardware keyboard | measured 1.2 | the device was made by `avd-create.sh` of `spikes/revocation-merge`, carried here as `scripts\avd-create.sh` (`scripts\kpd\avd-create.sh` since 18.16), which sets exactly these; its configuration was not recorded here. The emulator log shows `kpg30`, 1080 x 2340 at 440 dpi |
| started with its user data wiped, driven as root with animations off | measured 1.2 | what `emu-start.sh ... wipe` and `wait-boot.sh` do; their output was not recorded, and the emulator log shows a full startup |
| the second emulator exhausted WSL's memory (91 MB free) and raised "System UI isn't responding" | measured 1.2 | its emulator log, `recorded\logs\emu-kpg30b-*.log`, shows a boot of 194 s and nothing about memory |
| Keepass2Android's group menu lists Advanced Search, Settings, Synchronize database, Work on internal cache only, Sort by, Open another database, and offers no "empty the recycle bin" | measured 2.1, 6 | no log of this measurement lists it; KeePassDroid's menus are recorded, `recorded\logs\runs\kpd\menus.log`. The later records do list it, for the same release on the same device: `recorded\overwrite\logs\explore\k2a-menu.log` and the menu before "Work on internal cache only" in `recorded\k2a-synchronize\logs\sync\s3c-phone-cacheonly-r1.log` hold exactly these six items |
| Keepass2Android's first save attempt stopped in the file picker | measured 1.5, 6 | its log was overwritten by the repeat, as the paper states; `k.py` holds the snake walk that followed |
| the claims `ground-android.md` marks "measured (spike)" | ground 1.1, 1.2, 1.4, 2, 3.3, 4.1, 4.2, 5.5, 6 | they rest on the branch `spikes/revocation-merge`: its `RESULTS.md` holds at the lines cited what is quoted, and its `output\` holds the files named. Not carried here |

## 10. What was not carried, and why

From the measurement's working directory, which became this directory:

- **every `.kdbx`**: the six bases, the two of `base-memprot`, the 51 files pulled from the
  emulator, and the step-8 results. A database is never carried; its dump is, and a run makes the
  bases again;
- `probe\bin\` and `probe\obj\`, build output;
- `out\shots\kpd-entry-view.png`, a screenshot `k.py` took while a KeePassDroid screen was worked
  out by hand with `kpd-explore-entry.flow`, which no paper quotes.

The emulator logs `out\emu-*.log`, which name the machine's paths as a comment of `emu-start.sh`
notes, are carried to `recorded\logs\` with those paths replaced (last paragraph). From the report
directory's `android-evidence\`: everything, as listed in section 1; its directories `overwrite\`
and `k2a-synchronize\`, which the later measurements wrote, as sections 11 to 13 describe; and not
its directory `keepassdx\`, which a measurement still in progress writes. From the working
directory of `ground-android.md`:
the MD5 probe and its output, and not the four shallow clones of other projects' sources under
`src\`, which the paper cites by path and line at these releases:

| Program | Repository | Tag | Commit |
| --- | --- | --- | --- |
| Keepass2Android | `https://github.com/PhilippC/keepass2android` | `v1.15-r6` | `bbcf3787c75bd5b8a9769576191129b5dd9e8bc0` |
| KeePassDX | `https://github.com/Kunzisoft/KeePassDX` | `4.5.8` | `77ecfa8654a5bd0d79d512f8fa71c0af8a29b554` |
| KeePassDX | `https://github.com/Kunzisoft/KeePassDX` | `3.2.0` | `5baf91dc779dfafc7936e78d69c29ef09e968c3e` |
| KeePassDroid | `https://github.com/bpellin/keepassdroid` | `v2.7` | `f4212ee4cd08704b94c0004254e54ad5bffa45e0` |

KeePassDX 3.3.0 was not cloned, as ground 0 states.

**What was replaced in what was carried.** `recorded\` but for the emulator logs, `base-memprot\`
and the later records `overwrite\` and `k2a-synchronize\` (section 13.4) is `android-evidence\`
byte for byte, as the measurement's `evidence.sh` left it:
the working directory written `<work>`, the APK directory inside WSL `<dl>`, the earlier
measurement's directory `<spike-work>`. In the two emulator logs, the WSL user's home is written
`<home>` and the crash directory named after that user `/tmp/android-<user>`, in 8 and 9 lines.
The `base-memprot\` dumps hold no path. The scripts' paths are as section 5 describes.

## 11. The overwrite measurement

### 11.1 What it measures

A phone program holds a copy it opened earlier; the file on the device's storage is replaced by a
newer copy, as a synchronizer bringing KeePass's later save would replace it; the program then
saves. `papers\ground\measured-overwrite.md` reports when Keepass2Android 1.15-r6 and KeePassDroid
2.7 write the older copy over the newer file and when they notice, and
`papers\ground\measured-k2a-synchronize.md` cites its sections 1.1, 2.1, 2.2, 2.5, 2.6 and 3. The
four given files are OLD, the first measurement's `S-argon` with X1's notes padded, and three
arriving copies made by the later probe's `makeow`. A run clears the program's data, pushes OLD
alone, runs a flow that opens it, has `replace.sh` put an arriving copy over it at a time the case
names, and does what the case names on the device; every file left in `Download` is pulled and
read back by `verdict.sh` on the Windows side.

### 11.2 Its commands, as they ran

The emulator's commands below ran the old drivers, which are in git at `b2c202f4`; every case of
this section runs on the harness of section 18 from the commands of 18.16, `replace.sh`,
`devstat.sh` and `prefs.sh` among its tools in `scripts\k2a\`, the flows kept in
`recorded\flows\`. `verdict.sh` stays in `scripts\`, and it and the check run as written here.

The bases come from R1, which writes them into `work\base\` beside the first measurement's. The
emulator runs, recorded on 2026-11-15 and 16 and **not run again here**, the emulator being in use,
went under Linux from this directory, after the setup of section 5 (the device was started without
wiping, with the three APKs already installed):

```sh
cd spikes/storage/android
sh scripts/emu-start.sh kpg30 5554 &
sh scripts/wait-boot.sh
sh scripts/check.sh
sh scripts/batch-ow.sh scripts/batches-ow/k2a-first.txt
sh scripts/batch-ow.sh scripts/batches-ow/k2a-main.txt
sh scripts/batch-ow.sh scripts/batches-ow/kpd-main.txt
sh scripts/batch-ow.sh scripts/batches-ow/k2a-window.txt
sh scripts/batch-ow.sh scripts/batches-ow/k2a-nocheck3.txt
sh scripts/pin.sh set
sh scripts/batch-ow.sh scripts/batches-ow/k2a-qu.txt
sh scripts/pin.sh clear
sh scripts/teardown.sh
```

Those are the counted runs. As they ran, `recorded\overwrite\logs\batch-*.txt` shows the order:
`k2a-first.txt`; `k2a-cancel.txt`, whose run failed and was repeated within `k2a-main.txt`;
`after-main.txt`, which is `kpd-main.txt` and `k2a-window.txt` followed by the two lines of
`k2a-nocheck.txt`, both of which failed; `k2a-nocheck2.txt`, which failed again;
`k2a-nocheck3.txt`; `k2a-qu.txt`, whose first two runs failed and which ran again under
`run-pin.sh` with the PIN set. `run-rest.sh` is an earlier sequence of the last two steps. Then, in
Git Bash, the read-back and the evidence:

```sh
sh scripts/verdict.sh work/runs/k2a/* work/runs/kpd/* > out/verdicts.txt
sh scripts/verdict.sh work/not-counted/* > out/verdicts-not-counted.txt
sh scripts/evidence-ow.sh
```

`evidence-ow.sh` writes `out\evidence\overwrite\` for comparison with `recorded\overwrite\`. The
explorations that worked out the screens, `explore.sh` with the `x-*.flow` files, left
`recorded\overwrite\logs\explore\`; `kk.sh` runs `k.py` by hand, `ls-k2a.sh` lists the program's
files, `kill-batch.sh` stops a batch, `interop-test.sh` checks that WSL can run the probe, and
`wsl-tools.sh` and `wsl-tidy.sh` look at WSL before and after. The checks, as run here:

```powershell
uv run --no-project python -I -X utf8 spikes\storage\android\checks\overwrite.py
```

### 11.3 How long it ran

The emulator started at 21:01:55 UTC without wiping (its log, `recorded\overwrite\logs\emu-*.log`:
a full startup, boot completed in 48.7 s). The 36 counted runs ran from 21:07:53 to 01:05:23 UTC,
88 to 264 s each and 86 minutes in all, Keepass2Android's 32 runs 79 minutes and KeePassDroid's 4
runs 7, the uncounted attempts and the synchronize runs of section 12 between them. The checks take
under a second; the later bases of R1, 27 s.

### 11.4 Every number, and whether it reproduced

"The record" is what `checks\overwrite.py` finds the recorded output to show.

| Number | Quoted in | Recorded | Here | Reproduced | The record |
| --- | --- | --- | --- | --- | --- |
| the APKs' hashes `5c446a4f...`, `513b2555...`, `8aaac6a0...`, a verifying signature, one signer, the pinned signer | overwrite 1.1 | `logs\apksigner.txt`, `logs\verify.txt`: three `SIGNER MATCH` | not run | not run | holds |
| the APK each installed package runs from hashes to the pinned value | overwrite 1.1 | not recorded | not run | not run | no, 11.5 |
| file times at +0100; every run from cleared data | overwrite 1.1 | every replacement line; `pm clear` answering `Success` in every counted log | not run | not run | holds |
| OLD: S-argon's lines but X1's notes, 1500 characters; Argon2d, KDBX 4.1; 9301 bytes | overwrite 1.2 | `base\OLD.kdbx.dump.txt` | the same lines, 9301 bytes | yes | holds |
| NEW-diff: RV, M1 at `v1` with its old version in history, X1 deleted, all at 2026-11-01T18:00:00Z; RV's notes 4000 characters | overwrite 1.2 | `base\NEW-diff.kdbx.dump.txt` | the same lines | yes | holds |
| NEW-diff: 11621 bytes | overwrite 1.2 | 11621 | 11621, 11621 and 11605 in three runs | differs, 11.5 | holds |
| NEW-same: the same changes, RV's notes 1309 characters, 9301 bytes, one line from NEW-diff's | overwrite 1.2 | 1309, 9301 | 1309, 1311 and 1312 in three runs; 9301 each time | differs, 11.5 | holds |
| NEW-ident: OLD's bytes, 9301 bytes | overwrite 1.2 | OLD's SHA-256 | the same | yes | holds |
| the opened file given the clock less 600 s; "later" at least 600 s on, "equal" to the nanosecond, "earlier" 3600 s back; each logged before, after and at the pull | overwrite 1.3 | every `given`, `replace:` and `device` line | not run | not run | holds |
| counted: Keepass2Android 32 (21, 7, 2 and 2), KeePassDroid 4 | overwrite 1.4 | 36 logs and read-backs | not run | not run | holds |
| seven attempts not counted, each leaving NEW-diff byte for byte | overwrite 1.4 | `logs\not-counted\`, `logs\verdicts-not-counted.txt` | not run | not run | holds |
| table 2.1, every cell of its 11 rows: 3, 3, 1, 3, 1, 1, 1, 1, 3, 3 and 1 runs | overwrite 2.1 | | not run | not run | 55 of 55 hold |
| the dialog in 18 runs of the table, every run but 2f's three, its text exactly | overwrite 2.1 | | not run | not run | holds |
| "No, overwrite": OLD with the phone's entry and nothing else, in all 18 runs with that answer; "Yes, merge": NEW with it, 3 runs | overwrite 2.1 | | not run | not run | holds |
| OLD's counts KPG 4 entries and G 9; NEW's KPG 5 and G 8 | overwrite 2.1, 2.4, 2.6 | the group view's lines | not run | not run | holds |
| tables 2.2 to 2.4: 1, 3, 2 and 1 runs | overwrite 2.2 to 2.4 | | not run | not run | 17 of 18 hold |
| the lock screen's text in case 3b | overwrite 2.2 | not recorded | not run | not run | no, 11.5 |
| table 2.5: stored `false`, the dialog all the same; four runs stored it false; six runs showed the screen and stored five preferences with nothing pressed | overwrite 2.5 | | not run | not run | 14 of 14 hold |
| table 2.6: the QuickUnlock screen, OLD's counts, the dialog | overwrite 2.6 | | not run | not run | 5 of 5 hold |
| table 3: 3 runs lost, custom data deleted, SettingsChanged the moment of reading; 1 run kept | overwrite 3 | | not run | not run | 10 of 10 hold |
| 18 of 18; 3 of 3, 2 of 2, 4 of 4, 1 of 1; KeePassDroid 3 of 3 and 1 run | overwrite 5 | | not run | not run | holds |

Every other statement of the paper is marked read, a source at `v1.15-r6` or `v2.7`, which no
probe here makes.

### 11.5 Where the record and the paper differ

1. **The installed APKs, overwrite 1.1.** "The APK each installed package runs from hashed to the
   pinned value" rests on what `check.sh` printed to its console; its file `verify.txt` holds the
   downloaded files' verification and not the installed files' hashes, and no other carried file
   holds them. The downloaded files' hashes are in `logs\apksigner.txt`, which `verify-apks.sh`
   writes and which is carried from the working directory for that reason.
2. **The lock screen of case 3b, overwrite 2.2.** The paper quotes "Password-based QuickUnlock not
   available" and "QuickUnlock using a part of your password is blocked because screen lock is not
   activated on your device". The run's log records the screen's buttons only, "Enable screen
   lock", "Close database" and "QuickUnlock!", and no text; the run pressed Close database, as the
   paper reports. The quoted text is in no carried file.
3. **NEW-same's 1309 characters and NEW-diff's 11621 bytes, overwrite 1.2.** `makeow` searches
   for the padding that makes NEW-same exactly OLD's length, and the compressed size moves with the
   random IVs of a save, by a 16-byte block now and then, as section 8.5 found for the first
   bases: made three times here, the search found 1309, 1311 and 1312, and NEW-diff came out 11621,
   11621 and 11605 bytes. NEW-same's length, OLD's, and every other line hold each time.
4. **A reading, not a difference.** "At Save, before anything was written" in table 2.1 rests on
   the Cancel run, after which the file was NEW-diff byte for byte: the logs of the other runs show
   the dialog after the press on Save and nothing about the file at that moment.

## 12. The synchronization measurement

### 12.1 What it measures

Keepass2Android 1.15-r6 opens a database from a WebDAV server through its own "HTTP (WebDav)"
storage, which keeps a cached copy; a second copy, the desktop's later save, is put on the server
while the program holds the first, and the server's file and the cache are read back after the
program's "Synchronize database...", "Synchronize cache copy with source", a plain save or a
reopen. `papers\ground\measured-k2a-synchronize.md` reports it. The server is rclone 1.68.2,
section 14; the two given copies, SOLD and SNEW-fixed, are the later probe's `makesync` and
`newsync`, and a run that changes both sides builds its own SNEW with `mksnew.sh`, from the phone's
cached copy as it is then.

### 12.2 Its commands, as they ran

The emulator's commands below ran the old drivers and `server.sh`, which are in git at
`b2c202f4`; every case of this section runs on the harness of section 18 from the commands of
18.16, rclone through its `rclone.sh`, `srv-put.sh`, `srv-stat.sh`, `mksnew.sh`, `setprefs.sh`
and `pull-cache.sh` among its tools in `scripts\k2a\`, the flows kept in `recorded\flows\`.
`sverdict.sh` and `expect.sh` stay in `scripts\`, and they, R8 and the check run as written here.

The bases come from R1, which writes them into `sync\base\`. The server needs rclone, fetched once
with `sh server/fetch-rclone.sh` (section 14), and the WebDAV password of `server.sh` and
`k2a-sy-open.flow`. The emulator runs, recorded on 2026-11-15 and 16 and **not run again here**,
went under Linux from this directory:

```sh
cd spikes/storage/android
sh server/fetch-rclone.sh
sh scripts/server.sh start
sh scripts/batch-sy.sh scripts/batches-ow/sy-main.txt
sh scripts/batch-sy.sh scripts/batches-ow/sy-main3.txt
sh scripts/batch-sy.sh scripts/batches-ow/sy-main4.txt
sh scripts/batch-sy.sh scripts/batches-ow/sy-main5.txt
sh scripts/run-pin.sh
sh scripts/server.sh stop
```

As they ran, `recorded\k2a-synchronize\logs\batch-sy-*.txt` shows what each batch counted:
`sy-main.txt` cases 1, 2 and 3a, and stopped at the first 3c attempt; `sy-main2.txt` the second
3c attempt; `sy-main3.txt` cases 3c and 3b, and stopped at the first case 4; `sy-main4.txt` the
case 4 runs and cases 5 to 8, the first case 5 in B failing; `sy-main5.txt` case 5 in B; and
`run-pin.sh`, which sets the PIN, runs `k2a-qu.txt` of section 11 and `sy-pin.txt`, case 9, and
takes the PIN away. `run-last.sh` is the last two steps in one. `setprefs.sh` writes the
preferences each batch line names, `srv-put.sh` and `srv-stat.sh` put and log the server's file,
`events.sh` the accessibility events, and `pull-cache.sh` the cache. Then, in Git Bash, the
read-back, KeePass's own Synchronize of the five runs where both sides changed, and the evidence:

```sh
sh scripts/sverdict.sh work/sync/* > out/sverdicts.txt
sh scripts/sverdict.sh work/sync-not-counted/* > out/sverdicts-not-counted.txt
for r in s4-both-cacheonly-merge-r1 s4-both-cacheonly-merge-r2 s4-both-cacheonly-overwrite-r1 \
         s4b-both-serverstopped-merge-r1 s4B-both-cacheonly-bgsync-merge-r1; do
  sh scripts/expect.sh work/sync/$r
done
sh scripts/evidence-sy.sh
```

**R8, run here.** The five `expect.sh` runs need the phone's copy before the synchronize, the run's
SNEW and the server's file, which the branch does not carry. Copies of the three from the
measurement's working directory were put in `work\keepass-sync\<run>\`, and from the branch root,
in Git Bash:

```sh
for r in s4-both-cacheonly-merge-r1 s4-both-cacheonly-merge-r2 s4-both-cacheonly-overwrite-r1 \
         s4b-both-serverstopped-merge-r1 s4B-both-cacheonly-bgsync-merge-r1; do
  sh spikes/storage/android/scripts/sverdict.sh spikes/storage/android/work/keepass-sync/$r
  sh spikes/storage/android/scripts/expect.sh spikes/storage/android/work/keepass-sync/$r
done
```

`compare.py` then holds the 15 dumps of `keepass-sync\` to the record. The checks, as run here:

```powershell
uv run --no-project python -I -X utf8 spikes\storage\android\checks\k2a_synchronize.py
```

### 12.3 How long it ran

The 21 counted runs ran from 22:59:29 to 01:09:34 UTC, between the overwrite runs on the same
emulator, 168 to 558 s each and 103 minutes in all, the uncounted attempts on top. The server's
log, `recorded\k2a-synchronize\server\rclone.log`, shows it started four times. R8 took 50 s here;
the checks, under a second.

### 12.4 Every number, and whether it reproduced

"The record" is what `checks\k2a_synchronize.py` finds the recorded output to show.

| Number | Quoted in | Recorded | Here | Reproduced | The record |
| --- | --- | --- | --- | --- | --- |
| rclone v1.68.2 for linux-amd64, `0e6fa180...a13c`, matched against the published `SHA256SUMS`; the server on port 8080 | synchronize 1.1 | `server\SHA256SUMS`, `server\rclone.log` | the archive the measurement fetched, hashed here: `0e6fa180...a13c` | yes | holds |
| every run opened over "HTTP (WebDav)" at `10.0.2.2:8080/`; the cache, its version files and the local backup copy | synchronize 1.1 | the 21 step logs | not run | not run | holds |
| preferences A in 19 runs, B in 2, each as listed | synchronize 1.1 | each log's `prefs set` line | not run | not run | holds |
| table 1.2, every cell of its 10 rows | synchronize 1.2 | `base\`, the runs' SNEW and the phone's copies | SOLD and SNEW-fixed made again, line for line but the first | yes | 30 of 30 hold |
| SNEW-fixed: Q2 at 2027-01-01, Q3 at 18:00Z; a run's own SNEW: Q2 an hour after the phone's edit, Q3 at the same second | synchronize 1.2 | | SNEW-fixed made again | yes for SNEW-fixed, not run for the runs' | holds |
| counted 21: 12, 6 and 3; ten logs not counted, the exploration among them | synchronize 1.3 | | not run | not run | holds |
| the 20 s of accessibility events after a press, the window's own only | synchronize 2 | | not run | not run | holds |
| table 2, every cell of its 9 rows | synchronize 2 | | not run | not run | 45 of 45 hold |
| in every case 4 and 4b run, the cache the server's file | synchronize 2 | | not run | not run | holds |
| KeePass's own Synchronize of the same two, both directions: everything the program kept, and three differences only | synchronize 2 | `runs\<run>\keepass-sync\` | made again, R8: 15 of 15 dumps | yes | holds |
| table 3, every cell of its 5 rows | synchronize 3 | | not run | not run | 25 of 25 hold |
| table 4, every cell of its 2 rows | synchronize 4 | | not run | not run | 9 of 10 hold |
| table 5, every cell: 10 rows of 8 columns, and the column heads' run counts | synchronize 5 | | not run | not run | 81 of 81 hold |
| KG1 and KG2 in every file of every run | synchronize 5 | 128 read-backs | not run | not run | holds |
| 3 runs of 3 lost the desktop's items; the cache older in 2 of 2; every write KDBX 4.0 without per-key times | synchronize 7 | | not run | not run | holds |

Every other statement of the paper is marked read, a source at `v1.15-r6`, which no probe here
makes.

### 12.5 Where the record and the paper differ

1. **The QuickUnlock screen of case 9, synchronize 4.** The paper quotes the screen as "Enter last
   3 characters of your password:". The run's log shows the screen by its field and its button
   only, `waitfor QuickUnlock_password` and the press on "QuickUnlock!", and lists none of its
   text. The quoted label is in the overwrite record's QuickUnlock runs, on the same release and
   device, `recorded\overwrite\logs\runs\k2a\qu-later-diff-overwrite-r1.log`.
2. **"Every Keepass2Android write ... writes KDBX 4.0", synchronize 7.** It holds for the 32 files
   Keepass2Android wrote in this record. The overwrite record's Keepass2Android saves read back as
   KDBX 4.1 in every verdict line, with the per-key time dropped
   (`recorded\overwrite\logs\verdicts.txt`): the version follows the file, and only the dropped
   per-key time is common to both records.
3. **Two readings, not differences.** "SOLD with ..." and "the phone's copy whole" are compared
   with the access times and usage counts every open changes set aside, and "none" of the phone's
   own changes with the per-key time every Keepass2Android save drops set aside, as the checker's
   comment states.

## 13. The later scripts and probe, and which record came from which

The two later measurements ran in one working directory, which started at 20:57 UTC as a copy of
the first measurement's scripts and flows, so they share every script, flow and the probe. Both
reports name `flows\`, `scripts\` and `probe\` "as they stood at the end"; what is carried is the
working directory's last state, beside the first measurement's. Since 18.16 the flows are kept in
`recorded\flows\`, the scripts the harness and its console steps run are in the places 18.16
lists, and the rest, both `k.py` among them, is in git at `b2c202f4`.

**What is in two versions, and why.**

- `scripts\k.py` and `scripts\overwrite\k.py`. The later file is the first with five commands
  added, `scrollto`, `tapb`, `checkstate`, `host` and `dialog`, and nothing else changed, so the
  first measurement's flows run the same under either. The first measurement's record came from
  `scripts\k.py`. The later records came from successive states of the later file, whose last
  state is kept: it last changed at 23:15:45 UTC, so the overwrite runs before that time and the
  synchronize runs of cases 1, 2 and 3a ran an earlier state, not kept, which lacked some of what
  the last state has.
- `probe\Store.cs` and `probe\overwrite\Store.cs`, each with its `Probe.csproj`. The later source
  is the first with three commands added, `makeow`, `makesync` and `newsync`, and nothing else
  changed. The first measurement's record came from `probe\`. The later source last changed at
  21:38:45 UTC and was built at 21:39:02: the synchronize bases (21:39:03), every SNEW `mksnew.sh`
  made and every read-back of both later records, all dumped between 01:13 and 01:18, came from
  it; the overwrite bases (20:59:29 to
  20:59:52) came from an earlier state, which had `makeow` and not yet the other two and was not
  kept. Its `makeow` made the bases again here line for line but NEW-same's padding (section 11.5).

**What is in one version.** `env.sh` of the later directory is the family's but for its work
directory, which the first carry changed already; `android.sha256`, `batch.sh`, `emu-start.sh`,
`install.sh`, `k.sh`, `prep.sh`, `root-setup.sh`, `run-A.sh`, `run-B.sh`, `run-op.sh`,
`runs-alike.sh`, `teardown.sh`, `verify-apks.sh` and `wait-boot.sh` are the family's byte for
byte; `collect.sh`, `evidence.sh`, `stage-apks.sh` and `sync.sh`, which only the first measurement
ran, are the family's but for the paths the first carry changed. The 37 flows of the first
measurement are byte for byte the same in the later directory. Added: 31 scripts in `scripts\`, the
16 batch files in `scripts\batches-ow\`, 62 flows in `scripts\flows\`, and `server\fetch-rclone.sh`
(section 14). Some flows changed between attempts, as the not-counted logs show (an earlier
`k2a-ow-setting.flow` pressed the setting with `tap`, the last with `tapb`); each log records what
its run pressed.

### 13.1 Changes made to carry them

The working directory wrote each path in full; each is now this directory, as section 5's are:

- `evidence-ow.sh` and `evidence-sy.sh`: `M` from the working directory to
  `M=$(cd "$(dirname "$0")/.." && pwd)`; `E` from the review's evidence directory to
  `$M/out/evidence/overwrite` and `$M/out/evidence/k2a-synchronize`, so that a run writes beside
  the record rather than over it; the copies of `k.py` and of the probe's source from
  `scripts\overwrite\` and `probe\overwrite\`; and the three patterns that matched the session's
  scratch directory replaced by three that match this directory as Git Bash, WSL and Windows name
  it, `$M`, `/mnt$M` and `Mw`, its Windows form with each backslash doubled.
- `verdict.sh`, `sverdict.sh` and `expect.sh`: `M` the same; the probe from `probe\bin\...` to
  `probe\overwrite\bin\...`. `mksnew.sh`: the probe the same. `interop-test.sh`: its two full
  paths to `$M`, defined the same way, and the probe in `probe\overwrite\`.
- `run-ow.sh`, `run-sy.sh`, `explore.sh` and `kk.sh`: `$P/k.py` to `$P/overwrite/k.py`.
- `probe\overwrite\Probe.csproj`: the `HintPath` of `KeePass` to `$(KeePassExe)`, and its comment
  from "the review4 worktree provides" to "the branch provides", as section 4 did for the first.
- `server.sh` and `flows\k2a-sy-open.flow`: the WebDAV password to `<invented>` (section 14).
- `server\fetch-rclone.sh`: the pin check of section 14.

`Store.cs`, `k.py`, the batch files, every other flow and every other script are unchanged.

### 13.2 What the record holds, and what was replaced

| Directory | From | Files |
| --- | --- | --- |
| `recorded\overwrite\base\` | `android-evidence\overwrite\base\` | 4 |
| `recorded\overwrite\runs\` | `android-evidence\overwrite\runs\`, `not-counted\` among them | 129 |
| `recorded\overwrite\logs\` | `android-evidence\overwrite\logs\`, and two files of the working directory's `out\` | 59 |
| `recorded\k2a-synchronize\base\` | `android-evidence\k2a-synchronize\base\` | 2 |
| `recorded\k2a-synchronize\runs\` | `android-evidence\k2a-synchronize\runs\`, `sync-not-counted\` among them | 384 |
| `recorded\k2a-synchronize\logs\` | `android-evidence\k2a-synchronize\logs\` | 40 |
| `recorded\k2a-synchronize\server\` | `rclone.log` and `SHA256SUMS` of `android-evidence\k2a-synchronize\server\` | 2 |

The two from `out\` are `apksigner.txt`, which `verify-apks.sh` wrote under `check.sh` and which
holds the APK files' hashes that `verify.txt` leaves out, and `emu-kpg30-20261115T210155Z.log`,
the emulator's log for both later measurements.

### 13.3 What was not carried

- **every `.kdbx`**: the four overwrite bases, the two synchronize bases, the 36 files pulled for
  the overwrite runs and the seven of the attempts, every server file, cache, local backup copy,
  SNEW and KeePass result of the synchronize runs, and the file left in the server's directory. A
  database is never carried; its dump is;
- the rclone archive and binary in `server\rclone-dl\`, somebody else's program, which
  `server\fetch-rclone.sh` fetches and the pin holds; its `SHA256SUMS` is in the record;
- `probe\bin\` and `probe\obj\`, build output;
- `out\rclone.pid`, the server's process number;
- `draft-*.md`, the measurement's notes toward its two reports, which no paper quotes;
- from the evidence, its copies of `flows\`, `scripts\` and `probe\` and the fetch script, which
  the working directory's last state replaces: they differ from it in the paths the evidence wrote
  `<work>` and in `wsl-tidy.sh`, written after the copy;
- `android-evidence\keepassdx\` and `measured-keepassdx.md`, a measurement still in progress when
  these two were carried, which section 15 carries.

### 13.4 What was replaced in what was carried

`recorded\overwrite\` and `recorded\k2a-synchronize\` are the evidence byte for byte, as
`evidence-ow.sh` and `evidence-sy.sh` left it, the working directory written `<work>` and the APK
directory inside WSL `<dl>`, and the WSL user's home in `server\rclone.log` written `<wsl-home>` by
the measurement after the copy, with one replacement here: the WebDAV password, invented for these
runs, written `<invented>` in the 28 step logs that typed it, `logs\explore\k2a-webdav.log` of the
overwrite record and 21 counted and 6 uncounted logs of the synchronize record. In the emulator log
the WSL user's home is written `<home>` and the crash directory named after that user
`/tmp/android-<user>`, in 6 lines and 1; `apksigner.txt` holds no path. Searched afterwards, no
carried file holds a path of this machine, a user's directory, a session's identifier, the WebDAV
password or a device serial but the emulator's own, `EMULATOR37X2X13X0`.

## 14. Setup, the server, and the pins

**What the family borrowed and now carries.** The first measurement left the emulator's setup to
`spikes/revocation-merge`. Its `sdk-setup.sh` and `avd-create.sh` are carried byte for byte, and
its `fetch.sh` with the download directory moved from `$D/dl/<name>` to `$DL/<name>`, where
`install.sh` and `verify-apks.sh` read, with `mkdir -p` for it since `env.sh` does not make `DL`,
and with its comment naming the place. It reads `scripts\android.sha256` through `env.sh`, which
pins the three releases this branch measures and the SDK, so it fetches those three and no other.
`root-setup.sh`, `wait-boot.sh` and `teardown.sh` were here already, byte for byte the spike's, and
so were `emu-start.sh`, with its `wipe` argument added, and `install.sh` and `verify-apks.sh`,
reading from `$DL`. Nothing a run of this family calls is on that branch any more.
`sdk-setup.sh` installs the newest build-tools `sdkmanager` lists; the measurements ran 37.0.0, as
`apksigner.txt` records, and that version is not pinned. Since 18.16 `sdk-setup.sh`,
`avd-create.sh`, `fetch.sh`, `install.sh`, `verify-apks.sh`, `env.sh` and the pins are in
`scripts\kpd\`, `root-setup.sh` and `wait-boot.sh` in `scripts\k2a\`, and `emu-start.sh` and
`teardown.sh` in git at `b2c202f4`, `run.py` starting and stopping the emulator itself.

**The server.** `server\fetch-rclone.sh` fetches rclone v1.68.2 for linux-amd64 into
`server\rclone-dl\`, which `server.sh` serves `server\root\` with. Its archive is pinned in the
root `android.sha256`, in that file's format: the SHA-256
`0e6fa18051e67fc600d803a2dcb10ddedb092247fc6eee61be97f64ec080a13c`, the name and file
`rclone-1.68.2/rclone-v1.68.2-linux-amd64.zip`, `-` for a ZIP that has no signer, and the URL.
That is the hash the record's `SHA256SUMS` publishes for the file and the hash of the archive the
measurement fetched, hashed here. The one change to the script: it refuses an archive whose hash
is not that line's, as well as an archive whose hash is not the published hash, which is all it
checked before.
The binary inside is not pinned; the measurement's hashed here to
`3f08f96554f1902378c0a73b1bdd8cd963bae65db382ce0a41de290be0d45425`.

**The WebDAV password.** `server.sh` passes it to rclone and `curl`, and `k2a-sy-open.flow` types
it into the program's login dialog. It was an invented password, written `<invented>` here as in
the record and the paper, so `server.sh start` and that flow need a password of their own in those
three places before a run: as written, the shell reads `<invented>` as a redirection. The user,
`kpg`, is the project's abbreviation, as in the device's name `kpg30`, and is kept. The screen lock
PIN `pin.sh` sets for the QuickUnlock runs is the emulator's, invented, and kept. `server.sh` and
`pin.sh` are in git at `b2c202f4` since 18.16: the harness's `rclone.sh` runs rclone with
`server.sh`'s flags and a password `session.sh` invents for each run, and `run.py` sets and takes
away the same PIN.

## 15. KeePassDX measured again

### 15.1 What it measures

On 2026-11-16 the same emulator ran KeePassDX 4.5.8, still its newest release, against bases made
by the probe with `DX.cs` added: every operation the program offers (keepassdx 2), both of its
merge paths against KeePass's own Synchronize (keepassdx 3), its overwrite of a file that changed
(keepassdx 4), the hazards read from its source (keepassdx 6), its history limits (keepassdx 7),
the way back into KeePass and through Keepass2Android 1.15-r6 (keepassdx 8) and two gaps of the
first measurement (keepassdx 9). The write-protected opening was cut (keepassdx 5). The step logs
run from 07:25 to 16:22 UTC.

### 15.2 Where the paper's paths are

The paper names its evidence's parts relative to it:

| The paper writes | Here |
| --- | --- |
| `work\<dir>\` (`B`, `base`, `expect`, `item8`, `not-counted`, `runs`, `sync`), and `item8\` | `recorded\keepassdx\<dir>\` |
| `logs\`, with `logs\runs\`, `logs\B\` and `not-counted\runs\` | `recorded\keepassdx\logs\`, `not-counted\` below it |
| `release-notes.txt` | `recorded\keepassdx\release-notes.txt` |
| `scripts\`, and the pin file `android.sha256` | since 18.16: its console steps in `scripts\keepassdx\`, its pins and the scripts the harness runs of it in `scripts\kpdx\` (`scripts\kpdx\android.sha256`), the rest in git at `b2c202f4` |
| `flows\` | `recorded\keepassdx\flows\` (`scripts\keepassdx\flows\` until 18.16) |
| `probe\` | `probe\keepassdx\` |
| `md5pair\recorded\` | the same place in this family (section 6) |
| `<work>`, `<dl>`, `<home>` in the record and the scripts | the measurement's work directory, its APK directory inside WSL, the WSL user's home |

### 15.3 The scripts, the flows and the probe

The measurement's `env.sh` is a copy of the overwrite measurement's, and twelve of its scripts,
two flows and the probe differ from the family's, so its scripts, flows and probe are carried
whole, as its last state left them, in directories of their own: `scripts\keepassdx\`,
`scripts\keepassdx\flows\` and `probe\keepassdx\`. Of those, 12 scripts and 8 flows are the
family's byte for byte but for line endings; 18 scripts, the four batch files in `batches\`, 39
flows and `DX.cs` are new; `env.sh`, `k.py`, `check.sh`, `collect.sh`, `evidence.sh`, `kk.sh`,
`replace.sh`, `run-B.sh`, `run-ow.sh`, `runs-alike.sh`, `sync.sh`, `android.sha256`,
`kpdx-B-from.flow`, `kpdx-open.flow`, `Store.cs` and `Probe.csproj` differ from the family's.

They are carried as the measurement left them and not adapted to run from the branch: `env.sh`
keeps `D=<work>`, so a run sets its own work directory there first, and the emulator was not
started for this branch. Replaced here, each counted: in `evidence.sh` the evidence directory
`E` (to `$M/out/evidence/keepassdx`), the words of its comment naming where the evidence went,
and the five patterns that matched the temporary directory the measurement ran in, written
`<scratch-wsl>`, `<scratch-bash>` and `<scratch-win>`; in `Probe.csproj` the `HintPath` of
`KeePass` (to `$(KeePassExe)`) and its comment, as section 4 did for the first.

Since 18.16 its cases run on the harness, and these went where 18.16 lists them: the flows to
`recorded\keepassdx\flows\`; `android.sha256`, `env.sh`, `verify-apks.sh`, `install.sh`,
`devstat.sh`, `replace.sh`, `kpdx-prefs.sh` and `fetch-kpdx.sh` to `scripts\kpdx\`, which
`stage.ps1` stages with the run's work directory written into `env.sh`; `chain.sh`, `collect.sh`,
`item7.sh`, `item8.sh`, `mexpect.sh` and `sync.sh` stay in `scripts\keepassdx\`, from the branch
as phase 0 made them run (18.7); the rest are in git at `b2c202f4`.

### 15.4 The pins

`scripts\kpdx\android.sha256` is the measurement's copy of the pins: KeePassDX 4.5.8 libre,
Keepass2Android 1.15-r6 and the SDK's command-line tools, each with the hash, signer and URL of
the root `android.sha256`. `fetch-kpdx.sh` downloaded the KeePassDX APK again into a directory of
the measurement's own; `logs\apksigner.txt` holds its hash and `logs\verify.txt` what `apksigner`
reported of its signature. Nothing new is pinned; no APK is carried.

### 15.5 The record

`recorded\keepassdx\` is the evidence byte for byte: 1,804 files of `work\` (dumps, diffs and
verdicts of every pulled file and every synchronize), 139 of `logs\` and `release-notes.txt`, and
since 18.16 the measurement's flows in `flows\`, where its paper names them. No database was in it.
Not carried: `notes\`, the measurement's working notes, which no paper quotes, with a second copy
of `release-notes.txt`; and the evidence's top `android.sha256`, the same bytes as
`scripts\kpdx\android.sha256`. Searched afterwards, no carried file holds a path of this
machine, a user's directory or a session's identifier; the emulator's log names the device serial
`EMULATOR37X2X13X0`, as in section 13.4.

### 15.6 Where the record and the paper differ

- keepassdx 1.1 names `logs\check.txt` for the hash of the `base.apk` the installed package runs
  from. The evidence holds no such file: `logs\apksigner.txt` and `logs\verify.txt` hold the
  downloaded file's hash and signer, and nothing here shows the installed file's hash.

No check holds the paper's tables against this record; a check in the manner of
`checks\overwrite.py` is still to be written.

## 16. Keepass2Android's background synchronization

### 16.1 What it measures

On 2026-11-16, from 16:52 to 18:43 UTC by the step logs, the emulator of section 12 ran
Keepass2Android 1.15-r6 against the WebDAV server of section 14 with "Synchronize in background"
held at its first request (the server stopped with `SIGSTOP` and continued with `SIGCONT`): what
the background synchronization does when the program is not in front to ask (background 2), what
"Cancel" at the question during a synchronize leaves (background 3), the settings considered for a
phone over six alternating changes (background 4), and the same over an SFTP server from the same
rclone (background 5).

### 16.2 Where the paper's paths are

| The paper writes | Here |
| --- | --- |
| `android-evidence\k2a-background\` beside it, with `base\`, `runs\` and `logs\` | `recorded\k2a-background\`, with the same three |
| `server\`, "the servers' logs, the fetch script and the published `SHA256SUMS`" | the logs in `recorded\k2a-background\server\`; the fetch script as section 14 carries it, from the same file, and the checksums `recorded\k2a-synchronize\server\SHA256SUMS`, byte for byte the measurement's |
| `scripts\` | since 18.16: its console steps in `scripts\k2a-background\`, its observers and the desktop's writer in `scripts\k2a\`, the rest in git at `b2c202f4` |
| `flows\` | `recorded\k2a-background\flows\` (`scripts\k2a-background\flows\` until 18.16) |
| `probe\` | `probe\k2a-background\` |
| `<work>`, `<user>`, `<wsl-home>` | the measurement's work directory, the WSL user, its home |
| `<invented>` | the WebDAV and SFTP passwords, invented for the runs |

### 16.3 The scripts, the flows and the probe

Carried whole, as in section 15.3: 17 scripts and 31 flows are the family's byte for byte but for
line endings; 11 scripts, the four batch files in `batches-ow\` and 29
flows are new; `env.sh`, `expect.sh`, `k.py`, `mksnew.sh`, `run-sy.sh`, `server.sh`,
`sverdict.sh`, `k2a-setting.flow`, `k2a-sy-open.flow`, `Store.cs` and `Probe.csproj` differ from
the family's. `env.sh` reads the pins from an `android.sha256` beside it, which the evidence did
not copy; the family's `scripts\android.sha256` (`scripts\kpd\android.sha256` since 18.16) pins
the release of Keepass2Android it ran, with the hash `background 1` names. Not adapted to run from
the branch, as in section 15.3. Replaced here, each counted: in `evidence-bg.sh` the evidence
directory `E` (to `$M/out/evidence/k2a-background`), the words of its comment naming where the
evidence went, and the three patterns that matched the temporary directory, written as in section
15.3; in `Probe.csproj` the `HintPath` and its comment.

Since 18.16 its cases run on the harness, and these went where 18.16 lists them: the flows to
`recorded\k2a-background\flows\`; `notif.sh`, `watch.sh`, `devstate.sh`, `snap.sh`, `keep.sh`,
`kill9.sh`, `deskstep.sh` and `mksnew.sh` (as `mksnew-bg.sh`) to `scripts\k2a\`, beside
k2a-store's `env.sh`, as `stage.ps1` had staged them; `expect.sh` and `sverdict.sh` stay in
`scripts\k2a-background\`; the rest, `server.sh`, `server-sftp.sh`, `env.sh` and the byte for byte
copies of the family's scripts among them, are in git at `b2c202f4`.

### 16.4 What was replaced in the record

`recorded\k2a-background\` is the evidence byte for byte, since 18.16 with the measurement's flows
in `flows\`, where its paper names them, the machine's paths written `<work>`,
`<user>` and `<wsl-home>` by the measurement, with a replacement here: the WebDAV password and
the SFTP password, each invented for these runs, written `<invented>`, 14 and 4 times in 18 step
logs, and 3 and 2 times in `server.sh`, `server-sftp.sh`, `k2a-sy-open.flow` and
`k2a-sftp-open.flow`. `server.sh`,
`server-sftp.sh`, `k2a-sy-open.flow` and `k2a-sftp-open.flow` therefore need a password of their
own before a run, as section 14 states for the first. Not carried: the evidence's
`server\fetch-rclone.sh` and `server\SHA256SUMS`, byte for byte the files the branch already holds
(section 16.2). Searched afterwards, no carried file holds a path of this machine, a user's
directory, a session's identifier or either password.

No check holds the paper's tables against this record; a check in the manner of
`checks\k2a_synchronize.py` is still to be written.

## 17. Keepass2Android with the store as master writes it

<!-- cspell:ignore davserve drvfs -->

### 17.1 What it measures

On 2026-12-05, from 09:53 to 10:45 UTC by the session logs, the emulator `kpg30` ran
Keepass2Android 1.15-r6 against two files the product at `master` `7a728d2d` wrote with its own
acts: `big-A`, a store holding every kind of record the product writes but a keep record, a
compaction's ledger, and a summary entry naming 725 summary entries in `after` and restating 855
decisions; and `big-B`, the same store a second later with a revocation the product wrote. Each
of seven configurations ran twice: a save after an entry added, an edit of an ordinary entry, a
record's content edited by hand, a merge at the save in both directions, and the program's own
synchronization over WebDAV in both directions (k2a-store 1.3). Every file left was read by the
product's reader (k2a-store 1.4).

### 17.2 Where its parts are

| Path | What it is |
| --- | --- |
| `k2a-store\probe\K2aStoreFilesTests.cs` | the explicit host-tier fixture: `Write_the_bases` writes the two files and `made.txt`, `Read_the_runs` reads what the program left and writes `read.txt`. It is compiled in a product tree at `7a728d2d`, copied into `tests\KeePassGate.Host.Tests\`, and is not compiled here |
| `k2a-store\probe\run-test.ps1` | one test of it by name, run from that tree's root with the files directory named |
| `k2a-store\scripts\session.sh` | one emulator session, run as root inside WSL: KVM opened to the user, then as that user the emulator started headless without wiping, booted, the program's version and installed APK checked, each batch file run, everything stopped; in git at `b2c202f4` since 18.16 |
| `k2a-store\scripts\` | what the session calls: the family's `env.sh`, `root-setup.sh`, `emu-start.sh`, `wait-boot.sh`, `install.sh`, `teardown.sh`, `setprefs.sh`, `pull-cache.sh`, `events.sh` and `k.py` (the overwrite measurement's, with the commands the later runs added); `run-m.sh` and `batch-m.sh` for a run on the device's storage, `run-dav.sh`, `batch-dav.sh`, `dav.sh` and `davserve.py` for a run over WebDAV. Since 18.16 what the harness runs of them, `env.sh`, `root-setup.sh`, `wait-boot.sh`, `setprefs.sh`, `pull-cache.sh`, `events.sh`, `dav.sh`, `davserve.py` and `android.sha256`, is in `scripts\k2a\`, the rest in git at `b2c202f4` |
| `k2a-store\recorded\flows\` | the 14 flows the runs used, `k2a-removed.flow` new, the rest the earlier runs' (`k2a-store\scripts\flows\` until 18.16) |
| `k2a-store\batches\` | `main.txt`, the ten runs on the device's storage; `dav.txt`, the four over WebDAV; in git at `b2c202f4` since 18.16 |
| `k2a-store\recorded\` | `made.txt`, `read-main.txt`, `read-dav.txt`; `logs\` with every step log (`k2a\`, `k2a-dav\`), the batch summaries, the server's log, the emulator's logs and the three session logs; and the flows |

The scripts, `davserve.py` and the WebDAV scripts and flows among them, are those of a run made on
2026-11-18 over an earlier state of the product, from a working directory inside WSL that no paper
reports; this run copied them into `~/k2a-store` and changed their work directory there.

### 17.3 How it ran

The fixture's two steps below run as written. The sessions between them ran the old scripts, in
git at `b2c202f4`; section 17's cases run on the harness, from the commands of 18.16 (18.4 decided
which of them need the emulator).

The files first, on Windows, in a product tree at `7a728d2d` with the fixture copied in and
KeePass 2.62 under `.keepass\2.62`, unelevated:

```powershell
powershell.exe -NoProfile -File spikes\storage\android\k2a-store\probe\run-test.ps1 -Test Write_the_bases -Files <files>
```

Then, with `<files>\bases\` copied to `~/k2a-store/files/bases/` inside WSL and the scripts to
`~/k2a-store/scripts/`, the batches to `~/k2a-store/batches/` and `session.sh` beside them, each
session from Windows:

```powershell
wsl.exe -d Ubuntu-24.04 -u root -- bash <home>/k2a-store/session.sh <home>/k2a-store/batches/main.txt
wsl.exe -d Ubuntu-24.04 -u root -- bash <home>/k2a-store/session.sh <home>/k2a-store/batches/dav.txt
```

A run that ends without a failure copies the file it left to `~/k2a-store/files/pulled/<program>/`
with a line in `pulled/manifest.txt`; the WebDAV runs copy the server's file and the cache
(`<tag>-cache.kdbx`), which take a manifest line each by hand. With `pulled\` copied back:

```powershell
powershell.exe -NoProfile -File spikes\storage\android\k2a-store\probe\run-test.ps1 -Test Read_the_runs -Files <files>
```

**Two things about this machine that cost time.** WSL's drive mounts do not work for a process
under a basic user token here: `wsl.exe` answers "Failed to translate" for the working directory,
and a `mount -t drvfs` as root fails to reach the Plan 9 server. So nothing under `/mnt/c` is read
or written; the files, scripts and record crossed through `\\wsl.localhost\Ubuntu-24.04\`. And a
session is one `wsl.exe` invocation from start to teardown, so that the instance stays up while
the emulator runs.

### 17.4 Changes to carry them

`<home>` stands for the WSL user's home and `<invented>` for the WebDAV password, invented for the
runs, in `env.sh`, `session.sh`, `dav.sh` and `k2a-dav-open.flow`, as section 14 has it; a run
sets both first. `davserve.py` has one line added, a `cspell:ignore` of the WebDAV protocol's
names it quotes. In the record the same two, the scratch directory written `<scratch>`, the
crash directory named after the WSL user `/tmp/android-<user>`, and the user in `kvm`'s group line
`<user>`. Searched afterwards, no carried file holds a path of this machine, a session's
identifier or the password. No `.kdbx` is carried. The `pinned` field of the session's installed-APK
line is empty: `env.sh`'s `pin` resolves the pin file from the script's own directory, which under
`su -c` is not the scripts directory; the hash printed beside it is the root `android.sha256`'s.

### 17.5 Every number, and whether it reproduced

| Number | Quoted in | Recorded | Reproduced |
| --- | --- | --- | --- |
| the installed APK's SHA-256 `5c446a4f...891d` | k2a-store 1.1 | `logs\session-main.log`, `logs\session-dav.log` | in both sessions |
| the two files: sizes, entries, strings, the summary entry's items and `after`, the ledger's names and statements, the longest strings, the deletion records, read as whole | k2a-store 1.2 | `made.txt`, `read-main.txt` | the fixture wrote the files twice, the second time with more revocations; the counts quoted are the second's, which the runs were given |
| 14 runs, none repeated; 92 to 401 s; 53 and 54 swipes to the record | k2a-store 1.3, 1.5 | `logs\batch-main.txt`, `logs\batch-dav.txt`, the step logs | each configuration twice |
| table 2, every cell | k2a-store 2 | `read-main.txt` | r1 and r2 alike in every line but the file's size, which a save's random IVs move |
| the question's text and buttons | k2a-store 3 | `logs\k2a\merge-*.log`, `logs\k2a-dav\dav-*.log` | in all 8 merging runs |
| table 3, every cell | k2a-store 3 | `read-main.txt`, `read-dav.txt` | r1 and r2 alike |

## 18. The fast way of running, 2026-12-05

<!-- cspell:ignore Maestro maestro uiautomator UiAutomator Appium appium toybox sigsuspend vsock -->
<!-- cspell:ignore MultiDisplay multidisplay snapload ktime devsaved cachesaved serversaved -->
<!-- cspell:ignore davrequest pread pthread syscr rchar aemu googlesource nocompress userfaultfd -->
<!-- cspell:ignore Popen Quickboot SHASUMS strace logcat davquick tcpdump ppoll -->

Section 17's runs took 92 to 401 s each, and the overwrite runs of section 11 88 to 264 s. On the
maintainer's decisions of 2026-12-05, criteria 1 and 3 (what a save and a merge do to the file) go
through the source harness, the emulator keeps criterion 2 (whether the program asks before writing
over a changed file) and what only the screen shows, every case of a run starts from one emulator
snapshot, and the screen is driven over a live connection instead of a screen dump per step. This
section is that way, for section 17's cases. `fast\` held it, beside the old scripts (18.6), until
18.16 moved it into `scripts\`, in their place; the paths below give its places since then.

### 18.1 Where the time went

Measured before anything changed (`fast\timing\`, `scripts\timing\` since 18.16). `ktime.py` ran
`k.py` unchanged, with its adb calls, its sleeps and its flow lines timed; `run-m-timed.sh` and
`run-dav-timed.sh` were the family's `run-m.sh` and `run-dav.sh` command for command, with a mark
before each part; `session-timed.sh` ran add-r1, merge-AB-r1 and dav-AB-r1 in one session. The
four drove the old path and are in git at `b2c202f4` with it (18.16). `split.py` splits a run, and
`recorded_split.py` splits section 17's recorded step logs. Their output is
`scripts\timing\recorded\`.

| Part | add-r1 | merge-AB-r1 | dav-AB-r1 |
| --- | --- | --- | --- |
| the reset before the flow: stop, `pm clear`, push, hashes | 0.8 s | 1.3 s | 3.5 s |
| the flow | 129.2 s | 125.7 s | 276.8 s |
| of it, screen dumps | 37 dumps, 87.6 s | 26 dumps, 68.7 s | 70 dumps, 157.2 s |
| of it, input events (`input tap`, `input text`, key events) | 19.3 s | 43.0 s | 38.1 s |
| of it, sleeps the flow asks for | 0 | 8.0 s | 19.0 s |
| of it, sleeps inside `k.py`'s commands (polling, settling) | 21.6 s | 5.3 s | 15.3 s |
| of it, host commands (`events.sh`, `dav.sh`) | 0.1 s | 0 | 46.6 s |
| the 2 s after the flow, the pull | 2.5 s | 2.5 s | 2.6 s |
| all | 132.6 s, failed | 129.5 s | 283.0 s |

A screen dump took 2.25 to 2.64 s, the same with nothing on the screen changing: `uiautomator dump`
starts a process of its own each time. Every step of a flow is at least one dump. The opening alone
(the program started, its change log, the picker, the password, the unlock) took 55 to 142 s of each
recorded run (`recorded-split.txt`): the password typed and checked 14 to 21 s, the picker 9 to
19 s. An `input tap` on Unlock waits until the program has taken the event, and the program is busy
opening the file: 22 s in merge-AB-r1. add-r1 failed in this session: the system's "Keepass2Android
isn't responding" dialog came up during the unlock, which the recorded runs did not meet. The
WebDAV cases spend 46.6 s in `events.sh` (8, 15 and 15 s of accessibility events, which recorded
window titles only) and 27 s waiting for a question the last synchronization never asks. The
emulator booted in 59 s, and wait-boot's settings took 10 s more.

### 18.2 Which driver, measured

Both were fetched into WSL as the user, with no elevation and nothing installed system-wide
(`scripts\fetch-tools.sh`, pins in `scripts\tools.sha256`): Maestro 2.12.1, its archive held to
the hash in its release's `checksums_sha256.txt`; Node.js 24.22.3, held to its release's
`SHASUMS256.txt`, then Appium 4.0.0 and its UiAutomator2 driver 9.2.0 through npm, whose lock file's
integrity values for the two packages are the registry's, pinned. Measured on the same emulator
(`scripts\probe\probe_tools.py`, output `scripts\probe\recorded\`):

| What | Maestro 2.12.1 | Appium 4.0.0, UiAutomator2 9.2.0 |
| --- | --- | --- |
| a flow of one command that does nothing (`waitForAnimationToEnd`), the first | 21.3 to 44.0 s | |
| the same again, `--no-reinstall-driver` | 11.8 to 27.2 s | |
| the server up; the first session, which installs the driver's server | | 0.1 to 3.7 s; 6.6 to 13.3 s |
| a new session, the server installed | | 2.9 to 10.7 s |
| open and unlock big-A through the picker (6 steps), twice | 50.0 s and 48.7 s, one `maestro test` each | 18.2 s and 16.7 s |
| one find; one tap | | 0.03 to 0.1 s; 0.2 to 0.4 s |

**Appium, for three reasons measured here.** A Maestro flow is one `maestro test`, and each costs
12 to 44 s before its first command, its JVM and its driver brought up again; the cases
here need the host between two presses (the arriving copy pushed over the open file, the arriving
copy put on the server), so a case is two or three flows. Maestro's driver keeps the device's one
UiAutomation connection after its process ends, so nothing else reads the screen until it is
stopped. And over Appium's session a find takes 30 to 100 ms and a tap 0.2 to 0.4 s, from the same
Python that pushes files, reads the server and checks the device's file between two presses, so
the waits that were fixed sleeps become waits for the thing itself. Its cost: the session's server
is installed on the device at the start of a run, 6.6 to 13 s, and uninstalled at its end.

### 18.3 The snapshot, measured

`run.py` starts the emulator as section 17 did but able to take snapshots (without
`-no-snapshot`; `-no-snapshot-load -no-snapshot-save` keep the boot cold and the quick-boot state
unwritten) and with `ANDROID_SNAPSHOT_COMPRESS=0` in its environment, brings the program to the
state every case starts from, and saves it as `kpg-fast` (`kpg-a` since 18.16). **A load takes 1.2
to 3.5 s that way**
(runs 7 to 11; about one load in ten took 16 to 33 s, below), **and took 38 to 65 s without the
variable** (runs 1 to 6). A save took 3.5 to 24 s with compression and 6 to 12 s without.

**Where the 40 s went**, found on 2026-12-06 with the probes of `scripts\probe\` (output
`scripts\probe\recorded\`), each run as root inside WSL, where gdb, strace and gcc come from
Ubuntu's archive: `snapload-threads.sh` (the emulator's threads during a load, with gdb and strace),
`snapload-variant.sh` (a load timed, with the emulator's own counters) and `handoff.sh` (the
loader's loop outside the emulator, `handoff.c`).

1. **The emulator takes the disk for a hard disk and compresses the guest's memory.** With no
   word from the environment, `Saver.cpp` compresses when there is little free memory or the
   snapshot's disk is a hard disk, and `System.cpp` decides that on Linux from
   `/sys/block/<device>/queue/rotational`. Every virtual disk of WSL 2 reports 1 there. The
   emulator's log at `-debug snapshot`: "Enabling RAM compression: snapshot is on HDD".
2. **A compressed snapshot is loaded a page at a time through a thread pool.**
   `RamLoader::readAllPages` reads each page's compressed bytes with a `pread` of its own and hands
   them to a pool of as many threads as the machine has processors, 12 here, in turn, each thread
   with a queue and a condition variable of its own (`ThreadPool.h` over `WorkerThread`). A pool
   thread with nothing queued sleeps, and decompressing a page is quick, so nearly every page wakes
   a sleeping thread. gdb found the one busy thread in `readAllPages`, `readDataFromDisk`,
   `WorkerThread::enqueueImpl`, `pthread_cond_signal`, both times it looked
   (`snapload-threads.txt`).
3. **The counts** (`snapload-plain.txt`): one load made 572,000 read calls for 1,300 MB, and the
   reading thread spent 38.5 s in the kernel and 1.1 s outside it, 67 microseconds a page; no pool
   thread used more than 2 s.
4. **Waking a thread is what costs, on this machine** (`handoff.txt`). A `pread` of 2 KB from the
   page cache took 0.30 microseconds and a system call that does nothing 0.07; a thread waking a
   sleeping thread and sleeping until woken back took 46 microseconds with both on one processor
   and 186 on two. The loader's loop over 300,000 pages took 21.4 s with 12 workers (71
   microseconds a page), 18.3 s with 4, 0.5 s with 1, whose queue never runs empty, 0.09 s with
   none, and 2.7 s with 12 workers and the whole program held to one processor.
5. **Saved without compression, each page is read straight to its place by the one thread**, with
   no pool (`snapload-nocompress.txt`): the same 572,000 read calls, for 2,444 MB, in 2.0 and 1.2 s
   by the console where the compressed load took 40.0 and 39.0 s. The cost: `ram.bin` 2,240 MB
   in place of 1,094 MB, and the save 6.2 s in place of 3.9 s.

The source read is `platform/external/qemu` at `emu-master-dev` (`android/android-emu/android/
snapshot/RamLoader.cpp`, `Saver.cpp` and `MemoryWatch_linux.cpp`, `android/android-emu-base/
android/base/system/System.cpp`) and `platform/hardware/google/aemu` at `main` (`base/include/aemu/
base/threads/ThreadPool.h`), as android.googlesource.com served them on 2026-12-05. The revision
emulator 37.2.13 was built from was not established; the function names in its backtrace are the
source's.

**What is the emulator's and what is this machine's.** A wake-up a page, and trusting a virtual
disk's word that it rotates, are the emulator's, on any machine. That a wake-up costs 46 to 186
microseconds is this machine's: WSL 2 inside a virtual machine, so a sleeping processor is woken
through two hypervisors. That the layering is the reason was not measured, since no machine
without it was at hand; what was measured is the cost.

**This reverses what stood here on 2026-12-05**, that the time "is a wait rather than work", the
guest running on while the emulator waited on something it does not log. Three readings were
wrong:

- **The guest does not run on.** Asked for its uptime over adb, it answered before the load and
  not once during it (`snapload-threads.txt`). The processor time that grew, about 1.35
  processors, was the reading thread's and the pool's.
- **The emulator does read.** `read_bytes` in `/proc/<pid>/io`, which stood still, counts what
  reaches the disk, and `ram.bin`, just written, was in the page cache; `syscr` and `rchar` in the
  same file count every read call.
- **The main thread in `sigsuspend` tells nothing**: there the headless emulator's main thread
  sleeps at all times, and the work is another thread's.

What was tried then stays measured, each with the compressed snapshot: with `-feature
-MultiDisplay` 39.4 and 39.0 s; loaded at startup (`-snapshot kpg-probe -no-snapshot-save`, the
same loader) 42.9 s to adb answering at the launcher, where a cold boot took 36 to 89 s; emulator
37.3.10, fetched unelevated and held to the SHA-1 Google's SDK repository publishes and a pinned
SHA-256 (`scripts\tools.sha256`, `fetch-tools.sh emulator`), 39.6 and 38.8 s (`snapload.sh`, the
`snapload-*.txt` of 2026-12-05); and, not recorded, the same with guest rendering, with Wi-Fi
off, with the vsock pipe off and with the adb server stopped. The loader's other way, loading a
page when the guest touches it (`OnDemandSnapshotLoad`), was named among those;
`MemoryAccessWatch::isSupported` refuses it while `QuickbootFileBacked` is on, as it is by default
here, and it needs `userfaultfd`, which `vm.unprivileged_userfaultfd = 0` denies a user here.
Whether it was in effect then was not checked, and it was not tried again.

**Three more things a load does.** It ends the Appium driver's instrumentation (its host side sees
the process gone), so each case makes a new session, 7.7 to 10.7 s, the largest cost before a
case's first step since the load is fast. And it brings back the device's clock as it was when the
snapshot was saved, and nothing sets it again: in run 5 every case's device clock read 18:55:14, up
to 16 minutes behind the host. `run.py` sets the device's clock to the host's after every load
(from run 6 on). And it leaves the emulator's network side holding every connection the device
had open, of which the device, taken back, knows nothing: the cause of a WebDAV failure of 18.5,
in which the clock has a part as well. `run.py` stops the program before every load (from run 9
on), which closes its connections.

**A slow load, about one in ten, not explained.** Of the 50 loads of runs 7 to 11, six took 16 to
33 s by the runner's count, which takes in the wait for adb and the clock; in one of them (run 11,
dav-BA-r1) the console answered after 4.0 s and adb after 26.4 s more, and in the other five the
time was the console's. From run 10 on, `run.py` writes a line for each load into the step log:
the share of `ram.bin` in the page cache before it, what the emulator then read from the disk, and
the console's and adb's waits (`recorded\10-snapshot\loads.txt`, and the step logs of run 11). The
file was wholly in the page cache before every load, slow or not, and no load read more than 7 MB
from the disk: **the time is not the disk.**

`scripts\probe\snapload-repeat.sh` loads the snapshot over and over with nothing running and dumps
every thread of a load still going after 4 s and after 8 s: 1 slow load in 60, load 24 of the
first run, 32.9 s (`snapload-repeat-1.txt`, `snapload-repeat-2.txt`). In it, the stretch of the
emulator's own lines from the boot properties to the multi-display pipe, 0.2 s in a fast load, took
20.5 s, and two threads used a whole processor each throughout it (`snapload-repeat-slow.txt`):
one in `AddressSpaceSharedSlotsHostMemoryAllocatorContext::MemBlock::load`, restoring a block of
the memory the graphics share with the host, waiting in `ppoll` for the stream it reads the block
from, and one feeding that stream with `pread` 1 MB at a time, at about 21 MB/s. **Nor is it the
machine**: through the 19 s load of run 11's merge-BA-r1, a piece of arithmetic timed every second
took its usual 11 to 13 ms, 11 of the 12 processors were idle and the kernel counted no time
stolen (`recorded\11-snapshot\canary.txt`). So two of the emulator's threads spin while restoring
that block; why in one load and not the next was not found. The probe's second version keeps the
busy threads' kernel stacks and the kernel's memory counters for a slow load, and no load of its 36
was slow. It is left open: it costs 15 to 30 s in a run of 11 minutes.

### 18.4 The way of running

**Criteria 1 and 3, from source.** `scripts\source\k2a-store.jobs` is section 17's seven
configurations as jobs of the source harness's Keepass2Android driver (`spikes\storage\probes\
source-harness\k2a\Driver.cs`, its `RUN.md` 5): add, edit (P1 shown, its password appended), rec
(the removed name's record shown, `PHONE` appended to its `KPG.Data`), merge-AB and merge-BA (an
entry added, the arriving copy merged as "Yes, merge" does), dav-AB and dav-BA (the same after a
save to the cache, the result written as the server's file and the cache). `run-source.ps1` runs
each twice into a files directory named as the emulator's, with its `pulled\manifest.txt`, so that
the product's reader reads both alike. From the branch root, unelevated, the harness built as its
`RUN.md` 9.2 has it with `libargon2.dll` from its `fetch.ps1` (the bases use Argon2d), and `<files>`
holding section 17's `bases\`:

```powershell
powershell.exe -NoProfile -File spikes\storage\android\scripts\source\run-source.ps1 -Files <files>
powershell.exe -NoProfile -File spikes\storage\android\k2a-store\probe\run-test.ps1 -Test Read_the_runs -Files <files>
uv run --no-project python -I -X utf8 spikes\storage\android\scripts\compare_read.py <files>\read.txt spikes\storage\android\k2a-store\recorded\read-main.txt spikes\storage\android\k2a-store\recorded\read-dav.txt
```

The second command runs in the product tree at `7a728d2d`, as section 17.3 has it. The 14 jobs
took 2.0 s and the reading 35 s.

**Criterion 2 and the screen, on the emulator.** `scripts\batches\k2a-store.txt` names the cases:
merge-AB, merge-BA, dav-AB and dav-BA twice each, the configurations that meet a changed file, and
add twice, as the measure of what the plainest case costs. Edit and rec ask nothing and show nothing
the files do not, so they are not on the emulator any more. `run.py` is the run, its docstring step
by step: the emulator once, the Appium server and one session, the program brought to its starting
state (touch and hold at 1.5 s, 18.5; data cleared, preferences A, the first-start notices answered,
the system file picker opened once and left in Download with nothing picked, so that the program
knows no file and holds no cache), the snapshot saved, and for each case the snapshot loaded, a new
session, the opened base put in place, the case's steps (`k2a_cases.py`, in the vocabulary of
`steps.py`, each case the old flow's presses in the old flow's order), and the pull, into the same
`work\`, `files\pulled\` and manifest as `run-m.sh` and `run-dav.sh`. `wd.py` is the WebDriver
client, the standard library alone. Every step is logged with its time, as `k.py` logged them.

Waits replace the fixed sleeps, each for the thing it stood for: the device's file written and
steady (`devsaved`, after a save), the cache's files written and steady (`cachesaved`, after a save
to the cache or a synchronization), the server's file written and steady (`serversaved`), and, after
the last "Synchronize database...", the request reaching the server and 2 s of quiet (`davrequest`)
before a question is looked for 5 s more. Two pauses of the old WebDAV flow are kept as they were, 4
s after the save to the cache and 2 s after opening the menu, for the crash of 18.5. Before a WebDAV
case the runner waits until the device reaches the server; before a snapshot load it stops the
program, and after it sets the device's clock to the host's and writes what the load cost (18.3). On
a failed case it keeps the device's whole system log and its network state beside the step log
(`<tag>.logcat`, `<tag>.net`; they name the device's packages and paths and are not for committing),
and `KPG_EMULATOR_FLAGS` adds emulator flags to one run. The accessibility events `events.sh` logged
are not taken: `uiautomator events` would take the device's one UiAutomation connection from the
session, and in section 17's record they hold window titles only.

From Windows, once: the setup (the SDK, `kpg30`, the APKs, with the commands of 18.16), then

```powershell
powershell.exe -NoProfile -File spikes\storage\android\scripts\stage.ps1 -Bases <files>\bases
wsl.exe -d Ubuntu-24.04 -u <user> --cd <home> -- sh <home>/kpg-emulator/scripts/fetch-tools.sh appium
```

and for each run

```powershell
powershell.exe -NoProfile -File spikes\storage\android\scripts\stage.ps1 -Bases <files>\bases
wsl.exe -d Ubuntu-24.04 -u root --cd <home> -- sh <home>/kpg-emulator/scripts/session.sh <user> <home>/kpg-emulator/scripts/batches/k2a-store.txt
```

`stage.ps1` copies `scripts\` as it stands, the measurements' scripts the harness runs among it in
`k2a\`, `kpdx\` and `kpd\`, into `~/kpg-emulator/scripts/` through `\\wsl.localhost\`, as section
17.3 had to. `session.sh` opens KVM to the user and runs `run.py` as
that user with a WebDAV password it invents for the run, which `dav.sh` and the flow take from the
environment, so that none is written anywhere. Then, with `~/kpg-emulator/files/pulled/` copied into
`<files>\pulled\`, the reading and the two comparisons:

```powershell
powershell.exe -NoProfile -File spikes\storage\android\k2a-store\probe\run-test.ps1 -Test Read_the_runs -Files <files>
uv run --no-project python -I -X utf8 spikes\storage\android\scripts\compare_read.py <files>\read.txt spikes\storage\android\k2a-store\recorded\read-main.txt spikes\storage\android\k2a-store\recorded\read-dav.txt
uv run --no-project python -I -X utf8 spikes\storage\android\scripts\compare_dialogs.py <the run's out\runs> spikes\storage\android\k2a-store\recorded\logs
```

`compare_dialogs.py` holds each case's "Merge changes?" (title, message, buttons) and its waits for
a question (there, or not there, in order) to the recorded log of the same tag.

### 18.5 The proof

**Criteria 1 and 3.** The source harness's 18 files (7 configurations twice, the WebDAV ones as
the server's file and the cache) read, block by block, as section 17's 18 recorded files read:
every line the same but each file's size (`scripts\source\recorded\compare.txt`), which is about
9 KB smaller than the device's and changes nothing the product reads. That `compare_read.py`
discriminates: a reading with two blocks' headers exchanged finds no record for either.

**Criterion 2 and the files, on the emulator.** Eleven runs of the batch, each kept under
`scripts\recorded\<n>\` (`run.log`, every case's step log under `logs\`, the product's reading of
the files left, and both comparisons), the WSL home written `<home>`; no database is carried, and no
password: the steps log a typed password as `<the password>`.

| Run | Reset | Runner as | Cases ended without a failure | Files read as the record | Question as the record |
| --- | --- | --- | --- | --- | --- |
| 1 | snapshot | without the pauses of 18.4 or the clock | 8 of 10 | 10 of 10 | 8 of 10 |
| 2 | snapshot | the same | 8 of 10 | 10 of 10 | 8 of 10 |
| 3 | app | the same | 9 of 10 | 12 of 12 | 9 of 10 |
| 4 | app | the same, WebDAV only, with the system log on failure | 2 of 3 (a fourth case lost to a second adb client of the session's, not counted) | not read | 2 of 3 |
| 5 | snapshot | with the pauses, the clock not set | 7 of 10 | 8 of 8 | 7 of 10 |
| 6 | snapshot | with the pauses and the clock set | **10 of 10** | **14 of 14** | **10 of 10** |
| 7 | snapshot | the same, the snapshot saved without compression (18.3) | 9 of 10 | 12 of 12 | 9 of 10 |
| 8 | snapshot | the same, by the run's own Appium server, the host's side of port 8080 captured | 8 of 10 | not read | 8 of 10 |
| 9 | snapshot | the same, the program stopped before each load | 9 of 10 | not read | 9 of 10 |
| 10 | snapshot | the same, each load measured (18.3), touch and hold at 1.5 s | 10 of 10 | not read | not kept |
| 11 | snapshot | as committed: the same, a timed piece of arithmetic beside it every second | 9 of 10 | not read | 9 of 10 |

"Question as the record": the "Merge changes?" title, message and three buttons word for word in
every merging case, and the waits for a question in order (asked at "Synchronize cache copy with
source", not asked at "Synchronize database...") as each recorded log has them; for the saves, no
question. Every file a case left read as the recorded file of the same tag, in runs 1 to 7; runs 8
to 11 keep the run log, the step logs and the comparison of the questions, runs 8 and 9 the host's
packets on port 8080 as well, and their files were not read. Run 10 keeps its run log and each
load's line only: run 11 wrote over its step logs. **Every failure was the harness's, the emulator's
or a crash of the program, none a different answer of the program**, of three kinds:

- **The program's process dying at "Synchronize cache copy with source"**, after which the
  program stood at its unlock screen: **a race inside Keepass2Android, in 1.15-r6 and in 1.16-r2
  alike.** Read from the device's system log, which `run.py` keeps whole on a failure from run 8
  on, and from the program's source at both tags. `SynchronizeCachedDatabase.cs` runs on a thread
  of its own. Finding the file changed on both sides, it starts the save, which logs "Conflict.
  True True True", puts the "Merge changes?" question on the screen and returns; and then, still
  on its own thread, it calls `Database.UpdateGlobals`, which empties and refills the set of the
  database's elements (`Database.Elements`, a `HashSet` under no lock). Its other branch, for a
  file changed on the server only, posts the same call to the main thread. The main thread is
  laying out the group list at that moment, the menu having just closed, and looks each group up
  in that set (`Kp2aApp.TryFindDatabaseForElement`, from `PwGroupView.PopulateView` under
  `PwGroupListAdapter.GetView`). 10 to 20 ms after the "Conflict" line the lookup finds nothing,
  on 1.15-r6 after an `InvalidOperationException` of the set's enumerator that it logs and
  swallows, and `FindDatabaseForElement` throws "Database element KeePassLib.PwUuid not found in
  any of 1 databases!" out of the layout pass, which ends the process
  (`recorded\9-snapshot\dav-BA-r2-crash.txt`).

  On 1.15-r6 it came in 4 of the 13 WebDAV cases that reached the synchronization without the old
  flows' pauses (runs 1 to 4) and in 4 of 32 with them (runs 5 to 11, and a run of eight WebDAV
  cases that is not recorded; run 11's in `recorded\11-snapshot\dav-AB-r2-crash.txt`): the pauses, 4
  s after the save to the cache and 2 s after opening the menu, which `k2a_cases.py` keeps from run
  5 on, make it rarer and do not prevent it. Section 17's recorded runs never met it. **On
  1.16-r2**, the newest release on 2026-12-06, whose `SynchronizeCachedDatabase.cs` is 1.15-r6's
  line for line and whose lookup in `App.cs` is the same code: installed for this question alone by
  `scripts\probe\k2a-release.sh`, with 1.15-r6 put back after
  (`scripts\probe\recorded\k2a-release.txt`), twelve WebDAV cases without the pauses
  (`batches\k2a-crash.txt`, the case `davquick`) had 11 reach the synchronization and 2 crash there,
  with the same exception from the same place (`recorded\crash-1.16-r2\`). The program's issue 1936,
  "Synchronizing/reloading database causes a crash", opened 2022-02-21 with this stack and closed
  2026-11-18 as "should be fixed", is this crash. It is a finding about Keepass2Android, not about
  the store: what the program wrote in the cases that did not crash is what the record has.
- **"Cannot connect to file provider service"** when the WebDAV file was to be chosen (runs 1, 2, 5,
  7 and 8, 6 cases): **a connection the emulator kept across a snapshot load.** The words are the
  program's file chooser's, around "The server could not be reached", which the program shows for a
  connection that timed out, and its log has the timeout (run 8,
  `recorded\8-snapshot\dav-AB-r2-failure.txt`): "failed to connect to /10.0.2.2 (port 8080) from
  /10.0.2.16 (port 43868) after 25000ms", the device's connection tracking holding that connection
  as sent and never answered. What happens, each step measured:

  1. A WebDAV case ends with the program holding its connection to the server open. The load
     that starts the next case takes the device back to a state that knows nothing of that
     connection, and the emulator's network side keeps it: on the host's side of port 8080
     (`recorded\8-snapshot\host-8080.txt`, by `tcpdump` inside WSL, local time) the program's
     connection of the fifth case, opened at 01:03:28, is closed only at 01:08:22, by the
     tenth case's connection, the ninth's having gone unanswered from 01:07:26 to 01:07:51.
  2. After a load the device gives the program's connection the source port it gave it the
     time before, so the new connection's first packet reaches the emulator as a packet of the
     kept one.
  3. The device's kernel (5.4) starts a connection's sequence numbers from its clock, a full
     turn every 274.9 s (2^32 steps of 64 ns). Where the new connection's numbers start above
     the kept one's, the emulator drops the kept connection and the device's second try, a
     second later, is answered: every WebDAV case that worked after another has the old
     connection closed one second before the new one opens. Where they start below, the
     emulator discards the packet and every repeat of it, and the program gives up after its
     25 s.
  4. `scripts\probe\stale-syn.sh` does this on purpose (`scripts\probe\recorded\stale-syn.txt`): a
     connection held, the snapshot loaded, the device's clock set D seconds on, a connection
     from the same port. With D of 30, 100 and 130 s it was answered after 1.7 to 3.4 s and the
     kept connection was gone; with D of 145, 200 and 260 s there was no answer in 12 s and the
     kept connection stood; with D of 290 s it was answered after 3.2 s. The turn is at half of
     274.9 s. An earlier run of it gave the same seven answers.

  So a case fails when the program's connection comes, by the device's clock, in the second
  half of a turn after the connection of the WebDAV case before it: 137 to 275 s after, or that
  and whole turns. With the load fast, that is the ninth case of the batch, about 237 s after
  the fifth's, in run 7 and in run 8 alike; run 6's ninth came about 141 s after its fifth by
  the step logs, too near the half to call, and was answered. With the clock left as the load
  brings it back (runs 1, 2 and 5), every case's connections start at nearly the same reading
  of the clock while the kept connection's numbers have moved on by what it carried, which puts
  the new start below more often than not; that was not measured on its own. It never came in a
  run's first WebDAV case, which has no connection before it, nor with the program reset in
  place, where no load takes the device back. The emulator's network side answers as a TCP of
  the BSD kind answers an old duplicate; its source was not read for this. Neither the program
  nor the store is at fault.

  **`run.py` stops the program before every load**, which closes its connections while the
  device still knows them. Run 9, the batch at the same pace, had its ninth case answered, and
  the host's side has every connection of the program's closed at the end of its own case
  (`recorded\9-snapshot\host-8080.txt`). **This reverses "the cause is not found"**, which
  stood here after run 7, and before it, after run 6, that the stale clock was the cause: the
  clock decides which half a connection falls in, and setting it right does not help. The
  emulator's own `-tcpdump` was no help in finding it: its file held 123 s of packets and none
  from 10.0.2.16, the address the device reaches the host from.
- **A press on the file in the system picker taken as a long press** (run 8, merge-AB-r2, once
  in nine runs): the picker took 5 s to appear, the device vibrated at the press, the file was
  marked and not opened, and no password field came. Android's touch and hold was 0.4 s, its
  default; `run.py` sets it to its longest, 1.5 s, in the starting state the snapshot keeps (from
  run 10 on), and no case holds a touch. None of the 20 cases of runs 10 and 11 met it, which is
  too few to call it gone for a press that came once in nine runs.

**Which server drove the runs.** An Appium server started by hand while 18.2 was probed was still
listening on port 4723 through runs 1 to 7, and `appium_up` took whatever answered on the port for
its own: each run was driven by that older server, the same version with the same flags, and its
own could not bind. The runs' records do not show it. Found after run 7; `appium_up` refuses a
port that answers before it has started its server, and two single cases driven by the run's own
server, the second with that check in place, ended without a failure (47.6 and 49.5 s; not
recorded).

**Timings, per case and per run.** Section 17's recorded runs, its timed session of 18.1, and the
new way: run 7, run 6 with the snapshot still saved compressed, and run 3 for the
reset of the program in place of the snapshot:

| Case | Recorded (section 17) | New, snapshot (run 7) | New, snapshot saved compressed (run 6) | New, app reset (run 3) | Source harness |
| --- | --- | --- | --- | --- | --- |
| add | 92 and 122 s | 45 and 66 s: load 3.2 and 22.4 s, session 8 to 9 s, steps 33 to 35 s | 91 and 102 s: load 48 to 62 s, session 8 to 9 s, steps 32 to 34 s | 53 and 55 s: reset 21 to 23 s, steps 32 s | |
| edit | 105 and 109 s | not on the emulator | not on the emulator | not on the emulator | |
| rec | 398 and 401 s | not on the emulator | not on the emulator | not on the emulator | |
| merge-AB, merge-BA | 104 to 124 s | 43 to 44 s: load 1.6 to 1.9 s, steps 33 to 34 s | 88 to 90 s: steps 32 to 34 s | 54 to 58 s: steps 31 to 36 s | |
| dav-AB, dav-BA | 272 to 310 s | 82 to 85 s, the three that ended: steps 72 to 75 s | 129 to 144 s: steps 74 to 80 s | 88 to 95 s, without the pauses | |
| all 14 configurations' files | | | | | 2.0 s for 14 jobs, 35 s to read |
| the run | 50 minutes in two sessions, 14 cases | 11.5 minutes, 10 cases, boot and preparation 1.4 minutes | 19.7 minutes, 10 cases, boot and preparation 1.5 minutes | 14.3 minutes, 10 cases | under a minute |

So for section 17's measurement: criteria 1 and 3 in under a minute instead of 14 emulator runs,
and the 10 cases that need the screen in 11.5 minutes from one snapshot. A case from the snapshot
spends about 10 s before its first step, the load 2 s and the new session 8 s, where clearing and
preparing the program again took 21 to 26 s. **This reverses what stood here on 2026-12-05**, "The
snapshot costs more than it saves here": that was the snapshot saved compressed, whose load took
47 to 62 s (18.3). `--reset app` stays. Stopping the program before a load (run 9) adds half a
second a case, and about one load in ten takes 16 to 33 s for a reason not found (18.3). Not
measured: the WebDAV cases with the pauses under `--reset app` (run 3 predates them; they add
about 6 s).

### 18.6 What is still on the old path

- **Section 17's own scripts stay**, though every case they ran now has an equivalent that matched
  (18.5): they are how the record of `measured-k2a-store.md` was made, and section 17 names them as
  that record's provenance. Whether to retire them is the maintainer's.
- **Edit and rec on the screen.** Their files are the source harness's now, and what the screen
  showed in them (no question; 53 and 54 swipes to the record) is no finding of the paper. Not
  written for the new harness.
- **Every earlier measurement of sections 5 and 11 to 16**, not re-run on either path: their records
  are checked, not reproduced. What those runs found about the files is held by the source harness's
  calibration (`measured-source-harness.md` 2: Keepass2Android 57 of 60 cells and 3 as the variant,
  KeePassDX 33 of 34); what they found about the screen (the overwrite questions and their answers,
  the QuickUnlock screens, the settings, the background synchronization, KeePassDroid and KeePassDX
  altogether) has no case in `k2a_cases.py` yet, and KeePassDroid has no source harness at all. Each
  such case would be written the way 18.4 writes section 17's, and proved the way 18.5 proves them.

18.7 to 18.15 wrote and proved every such case, and 18.16 took the old path away.

### 18.7 Phase 0 of the port: what a fresh record is held by, without the emulator

<!-- cspell:ignore notif sverdict sverdicts textre makedx mexpect deskstep StoreProbeBg DXMFPD -->
<!-- cspell:ignore DXSAVE DXAES DXEDIT HNESTe HNESTg HNESTrev mfPDhang mfHL mfStale extsDP -->
<!-- cspell:ignore extrPD -->
<!-- cspell:ignore amcon amcoff HATTo HATTa extmPD -->

On 2026-12-06 the console half of porting the measurements of sections 5, 11, 12, 15 and 16 to
this way: where a fresh run of those families is laid out, what holds it to the record, the
checks of the two records no check held, the KeePassDX bases, the console steps run from the
branch, and the source harness's cells for sections 15 and 16. Nothing here ran on the emulator;
each piece was proven on the record before any fresh run, as section 7 proved the checks: on the
record against itself, and on copies with files swapped between cases, where every swapped cell
has to fail. The proofs' own scripts were run from a scratch directory and are not carried.

**The fresh record, `scripts\layout.py`.** A fast run leaves each case's files in
`work\runs\<program>\<tag>\` and its step log in `out\runs\<program>\<tag>.log`; `layout.py`
writes them below a fresh record where each family's record keeps them (`runs\<program>\<tag>\`
and `logs\runs\` for sections 5 and 11, `runs\<tag>\` and `logs\sync\` for 12 and 16,
`B\<program>\` for the KeePassDX merge paths), copies the dumps of the bases `run.ps1` makes into
each family's `base\`, and with `--dump` has the family's own scripts read every file back as
each measurement did (`collect.sh`, `verdict.sh`, `sverdict.sh`, and section 15's `chain.sh` and
`collect.sh`), against the opened base its step log names. Each family's check is then pointed at
its part of the fresh record with `--root`. Proven three ways: the counted runs of all five
records written as a fast run's work directory and laid out again, 1384 of 1384 files at the
record's place byte for byte; with `--dump`, fresh bases standing in for the six runs of four
families whose recorded file is a base unchanged, 27 of 27 dumps, diffs and verdict lines the
record's; and with `--dump`, the source harness's files of 61 calibration cells (30 of section 5,
31 of section 15), 162 of 162 the record's.

```powershell
uv run --no-project python -I -X utf8 spikes\storage\android\scripts\layout.py <fast work> <fresh record> --family <family>[:<tag regex>]... --dump
```

**The files, `scripts\compare_dumps.py`.** Every dump, diff and verdict file of a fresh record
against the recorded file at the same path, `--tag` holding a later run to the first run's record.
Set aside, and nothing else: a dump's first line; an identifier a program made at random; a time of
the moment of a run (any time from 2026-11-15T12:00Z outside a quoted value that the probe-made
bases of both records do not hold, a base a program wrote, such as DXMFPD, fixing none, and such a
time printed in base64 in a raw line of the KeePassDX probe); a line in which a fresh base differs
from the recorded base in one line alone, read as the recorded base's (NEW-same's searched
padding; `--bases` names the fresh bases when the part compared holds none); with `--reads` the
access times and usage counts of Keepass2Android's race (the synchronize record's s5B, s6 and s7);
a verdict's hash, its `=SOLD` or `=NEW-diff` marker kept; and in a diff, a line removed and added
again alike once masked. The bases themselves stay `compare.py`'s. Proven: each record
against itself, 2946 of 2946 files the same; the later runs of a case against the first run's
record, 264 files, all the same but the 18 of the five runs whose outcome the record holds as
different (`mfPD-r4` and `mfPDhang-r1` never ended, `extrPD-r3` added an entry, `bg-d-amcon-r1`
crashed before its second save); and with files swapped between cases, of 357 pairs of dumps,
580 of diffs and 145 of verdict lines, every swapped file differs but those of 92 pairs whose
lines differ only in run moments, new identifiers or a diff's line numbers.

**The questions, `scripts\compare_dialogs.py --all`.** Without `--all` it holds section 17's "Merge
changes?" and its waits as it did, and reads step logs at any depth, so a family's record layout
as well. With `--all`: every dialog a run met (title, message, buttons, in order; a dialog both
listed and logged counted once) and every wait for something to come or not, the old harness's
pattern and the new harness's selector read alike; a local date and time, a size, a host key's
fingerprint and the log's own tag set aside. Proven: its output over the eleven fast runs that
kept their logs is byte for byte the old script's, as recorded and with a tag mapped (run 4's
kept comparison was made with `--tag -r3=-r1`); each record against itself, 275 logs; the logs of
two cases swapped, 164 of 164 swapped logs differ; and each record's logs written in the new
harness's form, all the same.

**The screens, `scripts\compare_screens.py`.** The facts the checks read off the screen and the
device, in order, from either harness's log: every listing (each node's id, text and description;
menus, a dialog's fields, a group's count, what a group lists and the launcher are read off
these), every `checkstate`, and the `prefs`, `device` and `notif` lines of the host scripts, with
clock times, dates, sizes, host keys and the tag set aside. The new harness's listing is
`Runner.screen()` under a `list` step, which phase 1 adds. Proven: each record against itself, 287
logs, 516 listings and 20120 nodes read; the logs of two cases swapped, 228 of 228 differ; each
record's logs written in the new harness's form, all the same.

```powershell
uv run --no-project python -I -X utf8 spikes\storage\android\scripts\compare_dumps.py <fresh record part> <recorded part> [--tag -r2=-r1] [--reads] [--bases <dir>]
uv run --no-project python -I -X utf8 spikes\storage\android\scripts\compare_dialogs.py <fresh logs> <recorded logs> --all
uv run --no-project python -I -X utf8 spikes\storage\android\scripts\compare_screens.py <fresh logs> <recorded logs>
```

**The KeePassDX record, `checks\keepassdx.py`.** `measured-keepassdx.md` held to
`recorded\keepassdx\` as section 7 holds the earlier papers to theirs: every cell of every table
and every number of the prose the record can decide, 278 claims, each over the dumps, step logs,
verdict lines and synchronizations that decide it. A merge's items are read off the dumps by the
rules of the probe's `mverdict`, and the recorded verdict lines are held to that reading; `--reads`
names the record's files each claim read. 266 hold. The 12 that do not are in its `KNOWN`, each
with why: no `logs\check.txt` (15.6); no read-back and no verdict line of `ow-lock-diff-plus5-r1`,
on which "4 of 4 kept" also rests; no wait for the write in the three Merge from runs with the
phone's copy open that merged, so "written 1.1 to 1.2 s after the answer" has no measure; the
write-protected switch reading so in 3 of 6 attempts, not 1 of 5; no KeePass Synchronize of HATTo
with HATTa; of the three merges of the main pair that never ended, `extmPD-r3` leaving the
desktop's copy as pushed, not the phone's; 17 and 24 synchronize labels where keepassdx 8.1 counts
12 and 17 files; KeePass's result keeping the phone's own first version of HL1 among its history
items in 3 of the 6 history-limit labels; and 33 logs under `not-counted\`, the 32 attempts and a
byte copy of the counted refusal. Run on 16 copies of the record, each with two files of different
cases exchanged (two saves, a merge that ended and a merge that never did, overwrites with no dialog
and with two, two chain steps, two sets' verdict lines, KeePass's two results of the pair, a lost
and a kept overwrite, two final verdict lines, the two refusals, two nested merges, two hazard
bases, two Keepass2Android saves, two item 8 synchronizations, two results into KeePass, two logs
of the external-change path, two history merges), every claim of the swapped cases failed and no
claim that reads neither file changed; the three that read a swapped file and held read every log
alike (the versions, the time zone) or other lines of the swapped file. The counts are the paper's:
83 counted runs (6, 2, 8, 19, 27, 13, 3 and 5), 22 counted chain steps, 32 attempts not counted.

**The background record, `checks\k2a_background.py`.** `measured-k2a-background.md` held to
`recorded\k2a-background\` in the manner of `checks\k2a_synchronize.py`: 154 claims, every cell of
its tables and every number of its prose, over the step logs' watch, notification, device,
preference and dialog lines, the dumps and their diffs, the verdict lines (each made again from
its dump), KeePass's own Synchronize and the servers' logs. 149 hold. The 5 that do not are in its
`KNOWN`: the installed APK's hash and the emulator's wiping, which no carried file holds; the
crash's device log of `bg-d-amcon-r1`, which was not carried (the process gone, the launcher and
the merged file are held); and two times of the prose, the kill of `bg-c-amcoff-r1` 2 s after the
save (10.9 s in the log) and the merge of `bg-c-amcon-r1` within 4 s of the unlock (the first watch
line showing it 4.7 s after the press, the table's own 5 s holding). A time is read from the
event's own line to the first watch line showing the change, rounded to the whole second;
`watch.sh` polls every 2 s. Proven on copies of the record with one swap each (the step logs of an
off and an on run, the server dumps of two states, the verdict lines of two runs, the caches of the
two Cancel cases, the turn dumps of `adv-r1`, the two SFTP runs' logs, KeePass's two results, the
crashed and the repeated run): every claim about a swapped cell failed, and the claims that read a
swapped file and held read only what both cases share. The counts are the paper's: 16 counted
(11, 2, 1 and 2) and 2 not counted.

```powershell
uv run --no-project python -I -X utf8 spikes\storage\android\checks\keepassdx.py [-v] [--reads] [--root <dir>]
uv run --no-project python -I -X utf8 spikes\storage\android\checks\k2a_background.py [-v] [--root <dir>]
```

**The KeePassDX bases, from the branch.** `run.ps1` builds `probe\keepassdx\` and runs `makedx
work\keepassdx\base` from the recorded MD5 pair, and builds `probe\k2a-background\`. Before this,
`run.ps1` stopped at its first build: since the two later probes were carried into `probe\`, the
first probe's project compiled their `Store.cs` beside its own, 100 errors CS0111, so R1 and the
claims it runs had not run from the branch since `cf3556b1`; the project leaves them out as it
left out `overwrite\`, and `run.ps1` runs to the end with nothing differing, in about a
minute. `compare.py` items 8 to 10 hold the result: all 22 bases are the record line for line
but the first, NEW-same but its searched padding (1212 and 1207 characters in two runs, 1221
recorded), and `attach-added.txt` byte for byte; the four `DX*` bases are KeePassDX's own
output and are not made by the probe (the source harness makes them, below).

**The source harness's cells for sections 15 and 16.** `spikes\storage\probes\source-harness\`'s
`calibrate.py` runs three more sets, `kpdx-dx`, `k2a-dx` and `k2a-bg`, recorded in
`calibrate-kpdx-dx.txt`, `calibrate-k2a-dx.txt` and `calibrate-k2a-bg.txt`; its driver for
KeePassDX gained the four steps the chains take (`copy-entry`, `add-group`, `recycle-group`,
`group-tags`), and `dumper2` compiles `probe\keepassdx\` where the branch carries it, since the
frozen copy it compiled from was gone and the second record's calibration could not run. KeePassDX's
saves, chains, the overwrites that were read back, the refusal of `B41unk` at the open and the
merges the earlier calibration lacked: 52 of 53 cells agree in 283 s, the cell that differs being
`mfPDhang-r2`, a merge of the phone's copy with the desktop's arriving that ended on the device and
not in the harness, as `mfPD-r2` varies. The `DX*` bases are the harness's own KeePassDX files of
the same set, each held to its recorded dump, and Keepass2Android's five runs on them agree. The
background record: 14 of 15 cells agree, and the alternating turns as the variant whose turn-2 file
holds the touch of the entry shown again. The earlier sets run again give their records again.
Not held by a cell, being the storage layer's or having no read-back: the overwrites under the lock
and with autosave off, the refusal's device log, and every fact of when a program wrote.

```powershell
uv run --no-project python -I -X utf8 spikes\storage\probes\source-harness\calibrate.py kpdx-dx k2a-dx k2a-bg
```

**The console steps, from the branch and on fresh files.** The family's Windows-side scripts of
sections 15 and 16 kept the measurements' `<work>`: `mexpect.sh`, `sync.sh`, `item7.sh`,
`item8.sh`, `chain.sh` and `collect.sh` of section 15 and `expect.sh` and `sverdict.sh` of
section 16 find this directory and their own state of the probe from where they stand, call their
own `sync.sh` or `sverdict.sh`, and write below `work\keepassdx\` (`KPDX_WORK` overrides it);
`item8.sh` takes the first measurement's runs and bases as arguments, and `sync-all.sh` passes
over a label whose phone file is absent. Run headless, Git Bash's `sha256sum` needs a standard
input, so these run with `< NUL`. Over the fresh bases alone, `mexpect.sh` made 5 of the 6 sets
again (10 of 10 dumps, 5 of 5 verdicts) and `item7.sh` and `sync.sh` the 4 labels whose phone file
is a base or KeePassLib's merge of two (60 of 60 files), held by `compare.py` items 9 and 10. Fed
the source harness's files of the cells above, the same steps made 16 of step 8's 20 labels
(KeePassDroid's 4 have no harness), 99 of the 102 way-back labels, all 6 of KeePass's own merges
of the pairs with `verdicts-dx.txt`, and the background's two runs where both sides changed, in
about 11 minutes, `item7.sh` 466 s of it; `scripts\compare_dumps.py` holds 2898 of their 2914 files
to the record, and 2913 with `--reads`. The rest is not an answer of a program: Keepass2Android's
usage counts in `adv-r1` (15 files), which `--reads` sets aside, and the order in which
KeePassDX's merge writes its deletion records (1 line of `verdicts-dx.txt`), which differs between
the harness's own runs too. `back-mfPD-r2` and `back-mfPDhang-r2` are not made, the harness's
merge not ending where the device's did, and `back-ow-fg-diff-plus11-r1` was a run not counted.
Over the fresh step 8, `checks\tables.py --root` holds 5.1's 14 claims and 16 of 5.3's 18, the
two that do not being section 8.1's, as on the record.

**What phase 1 inherits.** `run.ps1` runs `checks\keepassdx.py` and `checks\k2a_background.py`
beside the three earlier checks. Two readings the inventory had to be corrected on: a never-ended
merge's outcome class on the external-change path is the arriving copy as pushed, not the given
base (`extmPD-r3`), and the checks' claims about the screen and the step logs read the old
harness's log, its flow lines and vocabulary, so on a fresh record they are held by
`compare_dialogs.py --all` and `compare_screens.py` and only the file claims by `--root`.

### 18.8 Phase 1 of the port: the groundwork, and Keepass2Android on device files

<!-- cspell:ignore tmode devsha devstat snackbar -->

On 2026-12-06 the first part of phase 1: what the harness needed for the cases of sections 5 and
11 that show Keepass2Android's screen on a device file, each part measured where it rests on
something no record shows, then those cases written, run and held to their records. Every case
is the old flow's presses in the old flow's order, as the record's step logs have them (18.4 wrote
section 17's the same way), and starts from Keepass2Android with nothing stored in its
preferences, as those runs did.

**What was built.**

- **A case's parameters on its batch line.** A line is `<case> <opened base> <arriving base or ->
  <tag>` and any number of `<VAR>=<value>`, put into the case's context as the old batch lines
  handed them to a flow (`ENTRY`, `TMODE`, `ANSWER`). The context also holds `OUT`, the case's
  work directory, for a file pulled in the middle of a case. A case's steps may be a function of
  its context, which is how `ANSWER` picks the answer to the question.
- **A starting state per case, and a snapshot per state** (`run.STATES`, `SNAPS`): `a`, section
  17's, with preferences A written before the first start, and `none`, with nothing written. A run
  prepares each state its cases name, in the order it first needs them, and saves each as a
  snapshot of its own; a case loads its state's.
- **The old run scripts' ways of putting the file in place and pulling it**, as the case's kind:
  `op` as `run-op.sh` (a `pushed sha256` line), `ow` as `run-ow.sh` (the file's time set to the
  device's clock less 600 s, and a `given` line with its size, time and hash), `explore` as
  `explore.sh` (nothing pulled). Every file pulled from Download has a `device` line with its hash,
  size and time to the nanosecond, as `run-ow.sh` wrote it.
- **The steps the old flows take** (`steps.py`): `list`, the window in front listed in `k.py`'s
  format, so that `checks\*.py` and `compare_screens.py` read either harness's listing alike;
  `longpress`, held 2.5 s at the element's center through adb, where `k.py` held 1.2 s; `key`;
  `gone`; `assert`, for "the editor still holds the entry" of the Cancel case; `fail`, for a
  question where none is expected; and `devsaved` keeping the hash it settled on as `${DEVSHA}`,
  for a second save in one case. A mid-case pull is the `adb` step into `${OUT}`.
- **The overwrite measurement's `replace.sh` and `devstat.sh`**, staged unchanged beside the
  k2a-store family's scripts, whose `env.sh` gives them adb, and run through `host`.
- **An exploration laid out where the record keeps it**: `layout.py` writes the step log of an
  overwrite case tagged `x-<name>` to `logs\explore\k2a-<name>.log`, with no run directory.
  `checks\overwrite.py` reads a record without `logs\verdicts-not-counted.txt`, as a fresh record
  is; it stopped at the missing file before.
- **The cases** (`k2a_cases.py`): `rename-g`, `delete` and `merge-first` (the first measurement's
  `k2a-rename-g.flow`, `k2a-delete.flow` and `k2a-merge.flow`), `x-storages` and `x-menu` (the
  overwrite measurement's two explorations), and `ow-fg`, `ow-bg`, `ow-close`, `ow-openclose`,
  `ow-look` and `ow-sync` (its `k2a-ow-*.flow` with `k2a-ans-<ANSWER>.flow`), and the batch
  `scripts\batches\k2a-device.txt`: every counted run of those rows and the two explorations, in the
  record's order, 38 cases. Where the old flow listed the screen right after its `dialog` step,
  the case pauses 2.5 s between them, as below.

**What was measured** (`scripts\probe\h1.py`; its output `scripts\probe\recorded\h1.txt`, the
listings under `h1-listings\` and their comparisons in `h1-screens.txt`), once, before the batch
rested on it:

1. **The two states.** With nothing written, the program stores one preference of its own when its
   change log is answered, `LastInfoVersion`; with preferences A, that and
   `permit_cleartext_traffic`.
2. **The listing.** Three screens each read three ways: the storage list 55 nodes through the
   session with every window searched, 22 with the window in front only, 24 by `uiautomator dump`;
   the group view 74, 40 and 42; its menu 46, 12 and 12. Every window takes in the system's status
   and navigation bars, so `list` reads the window in front, as `uiautomator dump` did; and of
   what the dump lists there, the session's page source leaves out exactly two views, the window
   decor's `statusBarBackground` and `navigationBarBackground`, Android's and not the program's.
   `compare_screens.py` sets those two aside in every listing. Over the three records' 284 logs,
   every log is the same as itself, and of the 2386 pairs of different logs with listings the same
   243 have the same listings with the two set aside and without: runs of one case, whose screens
   do not differ. With the two set aside, the probe's storage list and menu are the overwrite
   measurement's explorations node for node.
3. **The long press.** Touch and hold stays at 1.5 s in both states (18.5). Held 1.2 s, as `k.py`
   held it, G opened as by a tap; held 2.5 s, G was selected and its Edit shown.
4. **HOME and the launcher.** With the program in the background the session answered and found
   nothing of the program's; started again from the launcher, the group view was found after 0.9
   and 1.1 s.
5. **The file's times.** The put in place gave the file the device's clock less 600 s to the whole
   second, as `run-ow.sh` did; `replace.sh` through `host` set `later` 601 s on, `equal` to the
   replaced file's time to the nanosecond and `earlier` 3600 s back, in the device's zone, +0100.

**The gate after each change**: section 17's batch, read and compared as 18.4 has it. After the
groundwork, `scripts\recorded\12-snapshot\`: 10 of 10 cases ended, the files read as the record (14
of 14 blocks) and the questions as the record (10 of 10), in 13.0 minutes; its add-r1 took 82 s,
27 s of them in the wait for "Add templates?", a find the driver did not answer sooner, and one load
took 27 s, the slow load of 18.3. After the pause of the cases below,
`scripts\recorded\13-snapshot\`: 10 of 10 ended, 14 of 14 blocks and 10 of 10 questions as the
record, in 11.9 minutes.

**K1, the run** (`scripts\recorded\k2a-device-1\`, 2026-12-06 11:21 to 12:04 UTC, 42.4 minutes, boot
and preparation 1.7 minutes): 37 of 38 cases ended. The comparisons below held every file of
both measurements, every question and listing of the first measurement's cases, and of the
overwrite measurement's every question but one case's and every listing but three cases'; two
differences, both the harness's:

- **fg-equal-same-overwrite-r3**: the system's "Keepass2Android isn't responding" came up 3 s
  after "No, overwrite" and stood over the group view, and the case stopped at its wait for it.
  Two steps before it had taken 11 and 8 s where they take 1 to 4 s, the emulator slow, and 18.1
  met the same dialog in a run of the old harness; the file was written and reads as the record's,
  and the question was the record's until the system's own came.
- **The listing on the program's restart**, in close-later-diff-r2 and openclose-later-diff-r1:
  "Updated internal cache copy of database file.", a message the program shows for a few seconds
  at the restart, was on the screen, and the record's listing of the same moment has none in any of
  its four runs. `k.py`'s `dialog` was a screen dump of its own, 2.3 to 2.6 s (18.1), and the old
  flow's `list` straight after it was taken that much later: 7.2 to 8.0 s after the launcher in
  the record, against 4.7 to 5.5 s here, where the two that showed the message were the two
  earliest, 4.7 and 4.8 s. The cases pause 2.5 s between a `dialog` and a `list` that follows it,
  in the four places the old flows have them (the restart, the return from the background, the
  Cancel case's editor and the synchronization's screen), so that a listing is taken when the old
  listing was.

**Run again** (`scripts\recorded\k2a-device-2\`, 12:06 to 12:24 UTC, 17.0 minutes): the 10 cases the
pause changes and the case that stopped, 11 of 11 ended. The record of the 38 cases, run 1's with
run 2's in place of those it ran again, is `k2a-device-2\record\` (the first measurement's part at
its root, the overwrite measurement's below `overwrite\`), as `layout.py --dump` left it, every
database left out; the comparisons and checks beside it.

**The proof, per row** (the inventory's rows). Files: every dump, diff and verdict line held by
`compare_dumps.py` to the recorded file of the same tag, 18 of 18 files of the first measurement and
85 of 85 of the overwrite measurement's (28 runs, three files each, and the verdicts). Questions:
`compare_dialogs.py --all`, every dialog's title, message and buttons and every wait for a
question, in order, 8 of 8 and 30 of 30 logs. Screens: `compare_screens.py`, every listing node
for node, 8 of 8 and 30 of 30 logs. The checks, pointed at the fresh record with `--root`:

| Row | Case, runs | Files | Questions | Screens | The checks' claims | Legacy s | Fast s |
| --- | --- | --- | --- | --- | --- | --- | --- |
| A-K07 | `rename-g`, 1 | dump, diff | no dialog | 2 listings, the Edit Group dialog among them | `tables.py` 19 of 19 (`2.1-*-4`, `6-k2a-dialog`) | 101 | 46 |
| A-K08 | `delete`, 1 | 4, the mid-run file's among them | 2 dialogs, "Press No to recycle." in the first | 3 listings | 20 of 20 (`2.1-*-5`, `2.1-step5`) | 114 | 56 |
| A-K10 | `merge-first` C P, 3 | 6 | "Merge changes?" each | 2 listings each | with A-K11, 22 of 22 (`2.2-*`, `2.2-runs`, `1.4-merge-question`); their 8 `5.1-merge-*` not, step 8 not made over this record (18.13: 8 of 8) | 106, 104, 107 | 69, 47, 45 |
| A-K11 | `merge-first` P C, 3 | 6 | "Merge changes?" each | 2 listings each | as A-K10 | 104, 105, 108 | 47, 46, 46 |
| A-K12 | `x-menu`, 1 | none pulled | none | the menu, 12 nodes, held to `explore\k2a-menu.log` | no claim | 65 | 34 |
| B-1a | `ow-fg` overwrite, 3 | 9, 3 verdicts | the question, its wait | 1 listing each | `overwrite.py` 4 of 5 | 118, 118, 114 | 49, 79, 55 |
| B-1b | `ow-fg` merge, 3 | 9, 3 | the same | 1 each | 4 of 5 | 110, 108, 112 | 51, 54, 52 |
| B-1c | `ow-fg` cancel, 1 | 3, `=NEW-diff` | the same | 2, the editor with the entry | 4 of 5 | 134 | 71 |
| B-2a | `ow-fg` equal same, 3 | 9, 3 | the same | 1 each | 4 of 5 | 123, 116, 112 | 52, 52, 62 |
| B-2b | `ow-fg` earlier same, 1 | 3, 1 | the same | 1 | 4 of 5 | 119 | 58 |
| B-2c | `ow-fg` earlier diff, 1 | 3, 1 | the same | 1 | 4 of 5 | 118 | 54 |
| B-2d | `ow-fg` equal diff, 1 | 3, 1 | the same | 1 | 4 of 5 | 126 | 50 |
| B-2e | `ow-fg` later same, 1 | 3, 1 | the same | 1 | 4 of 5 | 113 | 49 |
| B-2f | `ow-fg` NEW-ident, 3 | 9, 3 | no dialog, the wait not there | 1 each | 5 of 5 | 133, 128, 149 | 96, 73, 74 |
| B-2g | `ow-bg`, 3 | 9, 3 | the question, its wait | 2 each, OLD's counts on return | 3 of 5 | 133, 129, 131 | 84, 64, 63 |
| B-2h | `ow-bg` equal same, 1 | 3, 1 | the same | 2 | 3 of 5 | 123 | 62 |
| B-3b | `ow-openclose`, 1 | 3, 1 | no dialog, two waits not there | 3, KPG listing KPG revocation | 3 of 5 | 225 | 106 |
| B-3c | `ow-close`, 3 | 9, 3 | the same | 3 each | 3 of 5 | 210, 220, 236 | 105, 107, 105 |
| B-5 | `ow-look`, 2 | 6, 2, `=NEW-diff` | none | 1 each | 2 of 3 | 121, 128 | 61, 61 |
| B-4 | `ow-sync`, 1 | 3, 1 | no dialog, the wait not there | 3, NEW's counts | 3 of 4 | 183 | 98 |
| B-X1 | `x-storages`, 1 | none pulled | none | the storage list, 22 nodes, held to `explore\k2a-storages.log` | 1 of 1 (`2.1-storages`) | 26 | 14 |

Every file claim of the rows holds on the fresh record but A-K10's and A-K11's eight `5.1-merge-*`,
which read step 8's labels of their files, a console step not made over this record (made over it
in 18.13, where the eight hold): in `tables.py` 61 claims of the first measurement's rows, the
screen claims among them, which read the listing in `k.py`'s format as written; in `overwrite.py`
each case's replacement, runs, file and NEW's changes, 55 claims. The 18
that do not hold on this record are the claims about what the screen showed and in what order the
steps came (`-showed`, `-sequence`, and the HOME and launcher half of 2g's and 2h's
`-replacement`), which find the old flow's steps by their `<flow>.flow:<line>` prefix and `k.py`'s
commands, which this record's step logs do not write: their facts are the dialogs, the waits and
the listings, held to the record above, and the order is the case's, which is the record's (18.7).
From 18.9 on every step of these cases writes its old flow's line, and on K1's batch run again 17
of the 18 hold, the 18th, `2.2-3b-sequence`, not holding on the record either (18.9). Of the 7
claims across the rows, `2.1-dialog-18` holds as written; `2.2-3a`
finds Save by its step line, as the 18 do, and holds with them in 18.9; and the other five read
every run of the measurement, KeePassDroid's and K2's (6a, 6b, 3d) among them, which the K1 record
does not hold. Read over K1's runs alone (the check's case lists cut to K1's rows, a scratch
reading not carried): `5-k2a` holds; `2.1-only-entry` holds for each of the 15 "No, overwrite" and
3 "Yes, merge" runs, where its count of 18 takes in K2's three; the HOME and launcher of 2g and 2h
hold with the session's `key HOME` and launcher read for `k.py`'s; `1.1-timezone` holds for the
times, each at +0100, and not for the `pm clear` answer it looks for on each log's second line,
which the snapshot load takes the place of; `1.3-given`, which measures from the log's first line,
written here before the snapshot load, holds against the first step after the put in place, 600 to
601 s in all 28 runs; and `1.4-counts` counts the record's 32 and 4 runs, of which K1 ran 28 of
Keepass2Android's.

**Time.** The legacy runs of these 38 cases took 80.5 minutes (the 36 counted runs 79.0, the two
explorations 1.5), the record's 38 fast cases 40.0 minutes; run 1, all 38 with the boot and the
preparation of the state, 42.4 minutes. A case spends about 11 s before its first step (the load
2.3 to 4.3 s, the session 7.8 to 8.7 s); the steps of an open, an edit and a save took 33 to 45 s
in the first measurement's cases and 38 to 51 s in the overwrite measurement's on the screen (one
69 s, a password typed in 35 s), where those legacy runs took 101 to 134 s whole. The cases that
keep the old flows' fixed windows keep their length: 25 s for a question that does not come (2f,
3b, 3c, 4), and the restart's 4 s, the 5 s after the launcher, the 8 s after "Synchronize
database...". In the two runs four loads took 22 to 38 s, the slow load of 18.3.

**What the inventory had otherwise.**

- **A-K12 is a case of its own**, `x-k2a-menu.flow`'s presses, not a listing inside A-K07's case:
  `compare_screens.py` holds a log's listings in order to the record's log of the same tag, and a
  menu listed in the rename case is a listing the record's `rename-g.log` does not have.
- **K1 is 38 cases**: the 36 counted runs, and the two explorations (A-K12's menu and B-X1's
  storage list) as cases of their own.
- **A-K10 and A-K11 are not section 17's `merge`**: the first measurement's flow lists the question
  and the group view after it and pauses 3 s after the push, where section 17's logs the question
  with `dialog` and lists nothing.
- **"Nothing stored"** (Q1) is the program's own `LastInfoVersion` stored, as in the legacy runs,
  which answered the same change log.
- **The listing** is not `Runner.screen()` as it stood: that reads every window, the system's bars
  among them, and the page source leaves out the window decor's two views.
- **`tables.py`'s screen claims** (A.5 item 4) hold on the fresh record as written, the listing
  printed in `k.py`'s format; `overwrite.py`'s do not on this record, reading the old flow's step
  lines, which the step logs write from 18.9 on.
- **A long press** needed more than a step: the starting state's touch and hold of 1.5 s makes
  `k.py`'s 1.2 s a tap.
- **The fast time**: estimated at 31 minutes, the run took 42.4: a case of the overwrite
  measurement 49 to 107 s where the estimate had 45 to 75, the open taking about 20 s of each and
  the fixed windows staying.
- **`checks\overwrite.py --root`** did not read a fresh record until it read one without
  `verdicts-not-counted.txt`.

### 18.9 Phase 1 of the port: settings, QuickUnlock and WebDAV, and the old flows' lines

<!-- cspell:ignore rclone typepwck appendpw tapb scrollto srv sverdicts UiScrollable keyguard -->
<!-- cspell:ignore noredact alwaysmerge nocheck quickunlock cacheonly serverstopped dumpsys -->
<!-- cspell:ignore cachemark -->

On 2026-12-06 the second part of phase 1: what the harness needed for the cases of sections 11 and
12 that change Keepass2Android's File handling settings, unlock it by QuickUnlock, or open a file
over WebDAV with no desktop writing beside it, each part measured where it rests on something no
record shows; those cases written, run and held to their records; and the step logs written so
that the checks find a step by its old flow's line, which 18.8 left them unable to.

**What was built.**

- **The old flow's line of every step.** A step of the overwrite and synchronize measurements'
  cases carries the line of the old flow it stands for, `<flow>.flow:<n>` and `k.py`'s command, as
  the record's step log has it; the step is logged under that line, and its own form closes it
  with its time (`steps.py`). The checks are unchanged and find a step as they find it in the
  record. The other way, a reader of the fast form in the checks, would have changed the checks,
  whose results on the record would then have needed showing unchanged; this way leaves them as
  they were. A password in an old line is written `<the password>`, as every typed password is
  here. Before any run, `scripts\probe\old_lines.py` held the lines to the record (`old-lines.txt`):
  every case of K1, K2 and K3 unrolled with the record's answers to its waits, 50 of 52 cases'
  lines are the record's step lines in order, a failed case's up to its failing step; the two
  others are B-6d's, short of the press that landed on no line.
- **The screen lock PIN as a starting state** (`a-pin`, `none-pin`), each with a snapshot of its
  own, set or taken away at each preparation and taken away at the run's end, since it lives in
  the device's storage and outlives the run. Each case logs, after its load, the line
  `setprefs.sh` printed when its state was prepared, as `run-sy.sh` logged that line in each run.
- **rclone, as recorded, for the synchronize measurement's cases** (the kind `sy`, as `run-sy.sh`
  ran them): `server\fetch-rclone.sh` staged where it finds the root `android.sha256`, so that it
  runs unchanged and holds the archive to the published `SHA256SUMS` and to the pin;
  `scripts\rclone.sh` runs it with `server.sh`'s flags and starts, stops, freezes and thaws it; the
  opened copy put with `srv-put.sh`, the server's file and the cache stated with `srv-stat.sh`
  and pulled after; the run's `rclone.log` and that `SHA256SUMS` laid out as the record's
  `server\`. Section 17's cases stay on `davserve.py`; a run starts the server a case needs and
  stops the other.
- **The steps the settings flows take**: `scrollto`, `k.py`'s swipes; the row pressed by its title,
  where `k.py`'s `tapb` pressed; `checkstate` in `k.py`'s words where it finds nothing to check; and
  `prefs.sh` staged.
- **The events step**, `events`, in place of `events.sh` (below), and `notif.sh` staged.
- **The cases** (`k2a_cases.py`): `ow-setting`, `ow-setting-reopen` and `ow-qu`; the two kinds of
  attempt section 2.5 counts, as deliberate cases under their attempts' tags and file names:
  `ow-setting` with no answer (the setting turned off, the question left) and `ow-setting-shown`
  (the screen shown, nothing pressed); `sy-s1` to `sy-s9` for the cases of section 12 with no
  desktop writer, each following its own log's flows; and `x-webdav`, the exploration that met
  the cleartext refusal, from nothing stored. The batches `scripts\batches\k2a-settings.txt` (K2)
  and `k2a-webdav.txt` (K3), in the record's order and with its repeats.
- **The fresh record**: `layout.py` lays an attempt out where the record keeps its attempts
  (`logs\not-counted\`, `runs\not-counted\`, its verdict line in `verdicts-not-counted.txt`), and
  the synchronize measurement's cases with the run's `rclone.log` and `SHA256SUMS`.
- **An emulator that ends in a load** (the runs, below): `run.py` waits for adb with the emulator's
  process in view, starts an emulator that has ended again, cold, which finds the snapshots where
  the run saved them, and makes the load again, once; a running emulator is waited for 240 s,
  where the wait was 60 s.

**What was measured** (`scripts\probe\h2.py`; its output `scripts\probe\recorded\h2-2.txt` to
`h2-4.txt`, the File handling screens it listed under `h2-listings\` and the events step's raw
polls under `h2-events\`), once, before a batch rested on it:

1. **The servers inside a case.** `davserve.py` through `dav.sh` and rclone through `rclone.sh`
   alike: a file put beside and renamed over, its state read; frozen, a request had no answer in
   3 s; thawed, the same request was answered at once; stopped, refused; started again, answered;
   the device reached either within 0.1 to 2.3 s. rclone v1.68.2, its archive `0e6fa180...a13c`
   held by `fetch-rclone.sh` to the published `SHA256SUMS` and to the pin, its binary
   `3f08f965...5425`, section 14's.
2. **The PIN across a load.** Set on state `a` and that saved as a snapshot of its own: with `none`
   loaded, the device had no credential; with the PIN's snapshot loaded, it had, no keyguard came
   up and the program's start screen was in front. A load takes the PIN back to the snapshot's, so
   each state with it has its own snapshot, and the run takes it away at its end.
3. **The scroll to a setting.** `k.py`'s way, its swipes and then the old flow's extra swipe, found
   "Check for modifications" after 2 swipes, as every run of the record did, in 6 s; a
   `UiScrollable` found it in 10.4 s and stopped with the row at the screen's foot. Neither
   listing is node for node the record's, and the record's own four listings of the screen are
   three different ones (30, 30, 29 and 26 nodes: 6a's and 6b's alike, each attempt's its own):
   where the swipes end varies with how far each flings. `k.py`'s way is taken. Pressing the row's
   title turned the box off and stored `CheckForFileChangesOnSave` false, as `tapb` did.
4. **The events step against `events.sh`.** `events.sh` cannot run beside the session: its
   `uiautomator events` printed nothing until killed at its timeout, and the session went on. So
   each window was watched twice, each time from the PIN's state loaded afresh and opened over
   WebDAV: first by the step, then by `events.sh` with the session's server stopped and the same
   press made by adb where the session had found it.

   | Window | The events step | `events.sh` |
   | --- | --- | --- |
   | nothing pressed, 8 s | the window in front, "Keepass2Android" | the same |
   | "Synchronize database...", 20 s | "Keepass2Android" | the same |
   | P2 opened, 8 s | the notification "P2: Entry is available through KP2A Keyboard"; "Keepass2Android" | "Keepass2Android" |
   | P2's password saved, 6 s | the notification; "Keepass2Android"; "Working…", the save's progress window | the notification |
   | a toast of Android's Settings, `events.sh` started 3 s before the press | "You are now 3 steps away from being a developer."; "About emulated device" | the same |

   With nothing pressed, `events.sh` logged the window in front: its own connection made the
   device report that window, which is why the record's events lines name "Keepass2Android"
   whatever was pressed. Started after a press, as the old flows started it, `events.sh` was
   connected some time after: a notification posted at the press, and a window open in the first
   seconds, came before it and are not in its lines. The step reads them all, the driver keeping
   the text of a notification event for 3.5 s and every poll reading the windows. So the step logs
   what `events.sh` logged, and what came in its first moments too: a "no toast" or "the window's
   own only" that holds by the step holds by `events.sh`. The step's first form (`h2-2.txt`)
   logged a notification twice, once under the driver's placeholder package, and no window where
   nothing changed; read off its raw polls, the window in front at the start and the package of a
   notification of the same text were added, and `h2-3.txt` and `h2-4.txt` are that form,
   `steps.py`'s.
5. **Notifications** (`notif.sh`, `dumpsys notification --noredact`): while the database is open,
   the program's "Unlocked" notification; on opening P2 a second, "P2", "Entry is available through
   KP2A Keyboard", with Copy User and Copy Password.

**The gate after each change**: section 17's batch at the start of the second run, after this
stage's harness, and of the third, after the restart: 10 of 10 cases ended each time, the files
read as the record (14 of 14 blocks) and the questions as the record (10 of 10), the cases in 10.7
and 10.5 minutes (`k2a-device-3\gate\` and `k2a-device-4\gate\`, the logs among the run's).

**The runs.** Three, the emulator ending in a snapshot load twice on the way:

1. `scripts\recorded\k2a-settings-1\`, 13:30 to 14:00 UTC: K2 and K3 as a single run, its four
   states prepared and saved in 3.5 minutes; 14 of its 24 cases, K2's 11 and K3's first three, and
   then it stopped: at the 15th case's load adb did not answer within the 60 s `run.py` waited.
2. `scripts\recorded\k2a-device-3\`, 14:05 to 14:29 UTC: the gate, then K1 and the rest of K3. K1's
   first 5 cases ended, and at the 6th case's load the run stopped as the first had. Its emulator
   log has the emulator's crash handler writing "no stack mapping" at that moment, and the
   process had ended, as the first run's had at its 15th load: an emulator that ended in the load,
   twice in 31 loads, where the runs of 18.5 and 18.8 had loaded over a hundred times without it.
   Why was not found.
3. `scripts\recorded\k2a-device-4\`, 14:31 to 15:40 UTC, with the restart in place: the gate again,
   K1's 33 cases left and K3's 10 left, 53 of 53 ended in 66.5 minutes, the boot and two states
   2.3 minutes. No emulator ended in its 53 loads, and the restart was not needed.

Of K2's and K3's 24 cases, the five whose records failed failed the same way at the same step:
the four attempts at the assert of a text no screen holds, after listing the question, and the
exploration at the press on a file the refusal left unlisted. The other 19 ended, and so did
K1's 38, fg-equal-same-overwrite-r3 among them, which 18.8's first run lost to the system's own
dialog.

**The proof, per row** (the inventory's rows). The three runs' cases were laid out as a single
fresh record, `scripts\recorded\k2a-device-4\record\` (the first measurement's part at its root, the
overwrite measurement's below `overwrite\` with K1's and K2's runs, the synchronize measurement's
below `k2a-synchronize\` with K2's and K3's), every database left out, and held to the record, the
comparisons and checks beside it. Files: every dump, diff and verdict line by `compare_dumps.py`,
18 of 18 files of the first measurement, 110 of 110 of the overwrite measurement's (K1's 85 among
them) and 160 of 160 of the synchronize measurement's, with `--reads` and without it alike.
Questions: `compare_dialogs.py --all`, every dialog and every wait in order, 8 of 8, 39 of 39 and
15 of 15 logs. Screens: `compare_screens.py`, 8 of 8, 34 of 39 and 13 of 15 logs, K1's 38 logs
all the same: the 7 that differ are K2's and K3's and differ in a listing only, each of two kinds
the record shows varying itself, and in nothing else once those are set aside (a scratch reading):

- **the File handling screen's scroll**: where `k.py`'s swipes end varies, and the record's own
  four listings of the screen are three different ones (measured above);
- **the moment's**: the launcher's date and weather after QuickUnlock ("Sunday, Dec 6", where the
  record's runs read "Monday, Nov 16", its two 3d runs differing in their weather), and the age the
  program's WebDAV browser gives a file ("Yesterday, " in the record's case 1, which ran across
  midnight, and in none of its others).

| Row | Case, runs | Files | Questions | Screens | The checks' claims | Legacy s | Fast s |
| --- | --- | --- | --- | --- | --- | --- | --- |
| B-6a | `ow-setting` overwrite, 1 | dump, 2 diffs, verdict | "Merge changes?" at Save | 2 listings, the settings screen and the group view | `overwrite.py` 2.5's 6a: 6 of 6 | 187 | 95 |
| B-6b | `ow-setting-reopen`, 1 | the same | the same | 3, the settings screen scrolled otherwise (the record varies) | 6b: 6 of 6 | 265 | 134 |
| B-6c | `ow-setting` no answer, 2 attempts | the same, `=NEW-diff`, as not counted | the question, then the fail | 2 each, the settings screen scrolled otherwise | with 6a, 6b and B-6d: `2.5-four-false`, `2.5-side-effect` | 172, 168 | 87, 82 |
| B-6d | `ow-setting-shown`, 2 attempts | the same | the same | 1 each | as B-6c | 164, 169 | 97, 85 |
| B-3d | `ow-qu`, 2 | dump, diffs, verdicts | the question at Save | 5 each, the launcher's date and weather the moment's | 2.6: 5 of 5 | 207, 189 | 87, 87 |
| C13 | `sy-s6` Always merge on conflict, 1 | server, cache, local backup, their diffs, verdicts | none, the 15 s wait not there | 2 listings, 2 checks, 3 prefs | `k2a_synchronize.py` 3-6: 5 of 5; 5's always-merge column 10 of 10 | 248 | 145 |
| C14 | `sy-s6` Check for modifications, 1 | the same | the question, "No, overwrite" | the same | 3-7: 5 of 5; 5's check-off column 10 of 10 | 237 | 123 |
| C16 | `sy-s9`, 1 | the same | the question, "Yes, merge" | 6 listings, the launcher's date the moment's | 4-9: 4 of 5, `4-9-sequence` known not to hold, as on the record; 5's quickunlock column 10 of 10 | 250 | 118 |
| C1 | `sy-s1`, 1 | the same | none; the WebDAV login dialog | 7 listings, the browser's file age the moment's | 2-1: 5 of 5 | 186 | 107 |
| C2 | `sy-s2`, 2 | the same | the same | 5 each | 2-2: 5 of 5 | 177, 198 | 96, 109 |
| C3 | `sy-s3a`, 1 | the same | none, the 15 s wait not there | 3 | 2-3a: 5 of 5 | 238 | 121 |
| C4 | `sy-s3b`, 1 | the same | none, the 3 s wait not there | 3 | 2-3b: 5 of 5, the notification at the save among them | 211 | 138 |
| C5 | `sy-s3c`, 2 | the same and the cache after "Synchronize cache copy with source" | none, the 15 s wait not there | 6 each, the menu in cache-only mode among them | 2-3c: 5 of 5 | 262, 285 | 162, 160 |
| C10 | `sy-s5` merge, 2 | the same | the question at Save, "Yes, merge" | 2 each | 3-5-merge: 5 of 5; 5's save-merge column, below | 173, 173 | 81, 82 |
| C11 | `sy-s5` overwrite, 1 | the same | the question, "No, overwrite" | 2 | 3-5-overwrite: 5 of 5; 5's save-overwrite column 10 of 10 | 168 | 80 |
| C15 | `sy-s8`, 2 | the same and the cache after the reopen | none, the 3 s wait for the file list and the 25 s wait not there | 8 each | 4-8: 5 of 5; 5's reopened column 10 of 10 | 277, 289 | 154, 155 |
| 1.1 | `x-webdav`, 1 | none pulled | "Error", the cleartext refusal word for word | 1 listing, 11 nodes | no claim | 96 | 51 |

**The checks**, pointed at the fresh record with `--root`, unchanged:

- **K1**: of the 18 claims of `overwrite.py` that 18.8 left not holding, 17 hold, every step found
  by its old flow's line in the record's order: the `-showed` of 1a to 2e, 2g and 2h, the HOME and
  launcher half of 2g's and 2h's `-replacement`, 3b's `-showed`, 3c's `-sequence` and `-showed`,
  5's `-sequence` and 4's `-showed`. The 18th, `2.2-3b-sequence`, does not hold on the record
  either and is the check's own known exception. So in `overwrite.py` every row of K1 holds whole,
  1a to 2h, 3a, 3c, 5, 4 and X1, and 3b but its known sequence; and `tables.py` holds the same 65
  claims as on 18.8's record, all 61 of K1's rows among them.
- **K2**: `overwrite.py` 6a 6 of 6, 6b 6 of 6, `2.5-four-false`, `2.5-side-effect` and 3d 5 of 5;
  `k2a_synchronize.py` 3-6 5 of 5, 3-7 5 of 5, 4-9 4 of 5 (`4-9-sequence`, the check's own known
  exception), and table 5's always-merge, check-off and quickunlock columns, 10 of 10 each.
- **K3**: `k2a_synchronize.py` 2-1, 2-2, 2-3a, 2-3b, 2-3c, 3-5-merge, 3-5-overwrite and 4-8, 5 of
  5 each; table 5's save-overwrite and reopened columns, 10 of 10 each; and `1.1-rclone`, the
  server being rclone as recorded and the run keeping its log and the `SHA256SUMS` its archive was
  held to.

Of the whole, `tables.py` holds 65 of 388 claims, as on 18.8's record, `overwrite.py` 96 of 117
and `k2a_synchronize.py` 129 of 204. Every claim that does not hold is of three kinds, none a
ported row's own:

- **claims about how the record was made**, which a fresh record cannot hold: the installed APKs'
  hashes and `verify.txt` (`1.1-apks`, `1.1-installed`), `pm clear`'s answer on each log's second
  line, where a case's log has its snapshot load (`1.1-timezone`), the given file's time measured
  from a log's first line, which a case writes before its load (`1.3-given`), the record's counts
  of runs and of attempts not counted (`1.4-counts`, `1.4-not-counted`, `1.3-counts`,
  `1.3-not-counted`), and the fresh record's bases, OLD 9317 bytes where the record's is 9301
  (`1.2-OLD`, `1.2-NEW-same`, `1.2-NEW-ident`);
- **claims of rows no batch here ported**: KeePassDroid's (`3-*`, `5-kpd`), and the synchronize
  measurement's cases 4, 4b, 4 B and 5 B, where the desktop writes between two presses or
  preferences B are stored (K5, K4): their rows' claims, table 5's two columns of case 4, and the
  claims across rows that read their runs;
- **claims across rows**, which read every run of the measurement. Read over the ported runs alone
  (a scratch reading, the checks' run lists cut to those runs), `overwrite.py` holds as over the
  whole, its `2.1-only-entry` and `5-k2a` as written, the record holding K2's runs beside K1's;
  and `k2a_synchronize.py` holds 194 of 204: `1.1-open`, `1.1-prefs`, the phone's column of 1.2,
  `1.2-SNEW-fixed`, `7-loss` (the two of its three losing runs that are ported, 5's overwrite and
  7's), `7-kdbx-4.0` and table 5's save-merge column over C10's two runs (it reads 5 B's as well,
  K4's) hold, and case 4's claims read no run there. The 10 that do not are the record's counts
  (`1.3-counts`, `1.3-not-counted`, `5-columns` and the runs of 4, 4b, 4 B and 5 B),
  `3-5-B-showed`, which reads an attempt at 5 B, and `4-9-sequence`.

**Repeats as recorded.** Of the usage-count race of C12 to C14, K2 ports C13 and C14 (C12 is 5 B,
K4's), a run each, and both came out as the record's own outcome, their files the record's
without `--reads` as with it: 2 of 2. Keepass2Android's crash at "Synchronize cache copy with
source" (18.5) came in none of the runs here: neither in C5's two runs, which press it, nor in the
eight WebDAV cases of section 17's batch in the two gates, where 18.5 met it; the synchronize
measurement's cases that press it on a conflict, case 4's, are K5's. No case crashed, and none
was repeated for it; the two cases at whose load the emulator ended, s2-server-r2 and
merge-PC-r2, ran in the third run and ended.

**Time.** The legacy runs of K2's 11 cases took 37.6 minutes, the fast cases 19.0; K3's 13 cases
45.5 and 24.9; K1's 38, run again with their old lines, 80.5 and 39.7, where 18.8's took 40.0.
In the third run a load took 2.4 to 25.8 s, five of its 53 over 15 s, the slow load of 18.3, and
a session 6.9 to 19.2 s. The synchronize measurement's cases took 80 to 162 s against the legacy
168 to 289 s, the most of it in the old flows' fixed windows, which the cases keep: the 15 to 25 s
waits for a question that does not come, and the 15 or 20 s of events after "Synchronize
database...".

**What the inventory had otherwise.**

- **The no-cleartext state** of H2 is H1's state `none`: the exploration that met the refusal
  stored nothing, and neither does `none`. No state of its own was needed.
- **Preferences B** are no row's of K2 or K3: of the synchronize measurement's runs only 4 B and
  5 B ran with them (C9, C12), which are K5's and K4's.
- **The PIN** (B.8 item 4, C.8 item 4) is a snapshot per state: a load takes the PIN back to the
  snapshot's, measured, so a case loads the PIN with its state.
- **The press on a setting's row**, "not measured", reaches the row: pressing its title turned the
  box off, as `tapb` did.
- **The "no toast" windows** (C.5 item 3, G7 c) are kept with an observer that shares the session
  and logs what `events.sh` logged and more: `events.sh`, started after a press, missed what came
  in its first moments, and the record's windows hold "Keepass2Android" because its own connection
  made the device report the window in front.
- **The server's state lines** come from the record's own `srv-put.sh` and `srv-stat.sh`, staged
  unchanged, where the inventory had `dav.sh stat` and `cachemark`; and the checks find every
  step of these cases by its old flow's line, where the inventory weighed a fast-shape reader in
  the checks.
- **The 18 claims** of 18.8 are 17 that hold with the old lines and `2.2-3b-sequence`, which the
  record does not bear out either; the inventory had all 18 holding once the lines were written.
- **`1.1-rclone`** holds on the fresh record; the inventory had it unable to.
- **B-6d** is ported as the screen shown with nothing pressed, not a press landing on no line.
- **The fast time**: K2 estimated at 17 minutes took 19.0, and K3 estimated at 15 to 19 took 24.9:
  the synchronize measurement's cases keep the old flows' fixed windows, and each opens its file
  over WebDAV through the login dialog and the program's browser, 38 s in 5's first run, the
  old flow's two sleeps 8 s of it.

### 18.10 Phase 1 of the port: KeePassDX, and Keepass2Android on its files

<!-- cspell:ignore tapuntil longpressuntil typepwdx typepwck mfDP extmDP extrDP extsPD extsDP -->
<!-- cspell:ignore mfHATT mfHHIST HHISTa mfHNESTe mfHNESTg mfHNESTrev HATTrev appops mfPDhang -->
<!-- cspell:ignore mfPD -->
<!-- cspell:ignore nochange mfStale kpPD DXMFPD DXSAVE DXAES DXEDIT HNESTe HNESTg HNESTa extmPD -->
<!-- cspell:ignore extrPD mfHL HATTo HATTa mverdict K2AM -->

On 2026-12-06 the third part of phase 1: what the harness needed for KeePassDX's cases of
sections 5 and 15 and for Keepass2Android's on KeePassDX's files, each part measured where it
rests on something no record shows; then the four batches of those rows written, run and held to
their records: the first measurement's KeePassDX rows with a screen or storage claim (X1), "Merge
from ..." that ends and the external-change path (X2), the merge that may never end (X5), and
Keepass2Android on KeePassDX's files (X6). Every case is the old flow's presses in the old flow's
order, each step under the line of the old flow it stands for, as the record's step log of its
tag has them.

**What was built.**

- **KeePassDX as a second program** (`run.PROGRAMS`, `PROGRAM`, `prep_dx`): its starting state
  `dx`, a snapshot of its own beside Keepass2Android's, with its data cleared, all-files access
  allowed as `run-op.sh` and `run-ow.sh` allowed it, started at "Open existing vault", and the
  system file picker opened once from that button and left in Download with nothing picked. A
  run that drives KeePassDX first has the KeePassDX measurement's own `verify-apks.sh` hold both
  pinned APKs (`scripts\kpdx\android.sha256`) to their hashes and their one pinned signer, and
  a program whose installed APK is not the pinned file is installed from it by the same
  measurement's `install.sh`; `stage.ps1` stages the two with their `env.sh` into
  `~/kpg-emulator/scripts/kpdx/`. Both programs are on the one device in every state, as in the
  record.
- **The run scripts' ways, as case kinds**: `B` as the KeePassDX measurement's `run-B.sh` (the
  target alone in Download, a `target sha256` line, the flow pushing the arriving copy beside it
  or over it), and `op` and `ow` for KeePassDX as for Keepass2Android. A case's log names its old
  flow and the program's version on its first line, as the old scripts' first line did (FLOW on
  the batch line), and its files go under `work\runs\kpdx\`.
- **The DX\* bases made in the run**: KEEP on a batch line makes the file a case left (or a file of
  its work directory) a base for the cases after it, as `batch-rest.sh` copied the measurement's own
  results in as DXMFPD, DXSAVE, DXAES and DXEDIT; only when the program wrote the file, and only
  once a run. A case whose base no case of the run made is not run, its log naming the base.
- **The steps the KeePassDX flows take** (`steps.py`), each as `k.py` did it: `tapuntil` and
  `longpressuntil` (pressed again every 5 s until the next screen shows, the hold at x=600 on the
  row), `drawer` (an edge swipe and the drawer's button in turn), `pick` (the file pressed in the
  picker), `mark` and `waitchange`, `append` (below), `pull`, and `raw`, an adb command whose
  output is logged as `k.py` printed a shell command's. A case carrying FLOW logs each press in
  `k.py`'s form as well, `tapped (x, y) 'label'`, by which the KeePassDX measurement's check finds
  an answer.
- **The bounded watch** of a merge that may never end (inventory G11): `waitchange` with a bound
  past the old flow's seconds logs `k.py`'s line at those seconds and watches on to the bound,
  150 s, polling the file every second; while nothing is written it lists the window in front and
  the program's process (`top`) at 15, 60 and 150 s, and at the bound logs the program's lines of
  the device log. Its samples are the watch's own lines, not `list` steps, so a comparison of a
  case's listings reads the old flow's listings alone. `watch` is the same for the old flow that
  waited a fixed 10 s.
- **The cases** (`kpdx_cases.py`): the first measurement's `kpdx-B-from.flow`,
  `kpdx-edit-e1.flow`, `kpdx-edit-carriers.flow` and `kpdx-rename-g.flow`; the KeePassDX
  measurement's `kpdx-B-from.flow` in both its states, `kpdx-B-from-hang.flow`, the three
  external-change flows, `kpdx-save.flow` and chain E's counted steps; and its `k2a-A.flow` and
  `k2a-merge.flow` for Keepass2Android, from the state `none` of 18.8. The batches, each in the
  record's order and with its repeats: `kpdx-first.txt` (X1, 9 cases), `kpdx-bases.txt` (the
  three cases whose files made DXSAVE, DXAES and DXEDIT: rows D01, D03 and D08, batch X4's),
  `kpdx-hang.txt` (X5, 7), `kpdx-merge.txt` (X2, 25) and `kpdx-k2a.txt` (X6, 5). Before any run
  `scripts\probe\old_lines.py` held the old lines to the record: 49 of 49 cases' lines are the
  record's step lines in order, chain E's up to s04, its last counted step.
- **The fresh record**: `layout.py` reads a DX\* base the run made back into the record's `base\`
  with the measurement's own probe, and writes `logs\batch-fast.txt`, each case's line as `run-B.sh`
  and `run-ow.sh` printed it from the step log, which the measurement's check reads for its counts;
  a second run laid out into the same record keeps the lines of the cases it did not run.
  `console.sh` makes the console steps that follow the cases, each through its family's scripts
  unchanged: the first measurement's step 8 (`sync-all.sh`), and the KeePassDX measurement's way
  back (`item7.sh` over every run but the stale merge, for which the record made none) and its
  `sync.sh` labels of Keepass2Android's five runs and of the stale copy, with the inputs the
  record's `inputs.txt` names.
- **Two comparisons**: `compare_classes.py`, which holds a merge that may never end by outcome
  class (below), and `intended.py`, which writes the first measurement's record as its step 2 meant
  it (below). `compare_screens.py --aside` sets aside the nodes of ids and descriptions it is given,
  for a reading of what is left once a fact the record itself varies is set aside.
- **A load the emulator hangs in, and an emulator that ended** (the runs, below): `run.py` starts
  the emulator again, cold, where a load leaves adb unanswered for 240 s with the emulator still
  running, as it did where the emulator had ended (18.9), and reads an ended emulator's disk reads
  as none.

**What was measured** (`scripts\probe\h3.py`; its output `scripts\probe\recorded\h3-1.txt` to
`h3-3.txt`, each part's step log under `h3-logs\`), once, before a batch rested on it:

1. **The pins.** `verify-apks.sh` read KeePassDX 4.5.8 libre `8aaac6a0...5f74` and
   Keepass2Android 1.15-r6 `5c446a4f...891d` as their pins, each verifying with a single signer,
   the pinned signer (`SIGNER MATCH`); the APKs installed on the device were those files, and
   nothing was installed.
2. **KeePassDX's starting state.** Its data cleared, it showed no first-start notice and stored no
   preference; its first press on "Open existing vault" was not taken, and the second opened the
   picker, in Download, both after Keepass2Android's state and on its own (the picker's own memory
   of a folder, which no state clears, being the device's). `appops set ... MANAGE_EXTERNAL_STORAGE
   allow` left the device with no operation recorded for KeePassDX ("No operations. Default mode:
   default"), as with nothing set: KeePassDX asks for no such access, so `run-B.sh`, which set
   nothing, and `run-op.sh` and `run-ow.sh`, which allowed it, started KeePassDX alike, and a single
   state serves all three. Each state's snapshot loaded brought its own program's start screen to
   the front, both programs installed.
3. **The presses KeePassDX takes no notice of.** The file pressed in the picker opened it (the
   password field 3 to 6 s later), where `k.py` walked the picker's list by keys. Unlock pressed
   once was still on the screen 90 s later; pressed every 5 s, the group view came after the third
   press, 17 to 18 s in, as the record's three presses over 24 s. G opened at the second press and
   E1 was selected at the fourth hold of 2 s, as in the record; "More options" and Check at the
   first.
4. **Typing into KeePassDX's editor.** The session's typing of a whole value into the password
   field lost the field it typed into and left it empty (`h3-1.txt`). Typed by keys, as `k.py`'s
   `append` did, the field pressed did not hold the focus for the first three presses, and the keys
   are typed only once it does: then the field held `pw-e1-not-real-phone` and the title stayed
   `E1`. This is the first measurement's accident caught before a key goes in: its keys went to the
   title, which kept the focus (`measured-android.md` 4.4). G's name in its dialog the same, at the
   second press.
5. **The watch**, on a file nothing wrote: `k.py`'s line at the old flow's seconds, the screen and
   the program's process at 15 s (KeePassDX at 10 % CPU), and the device log's lines at the bound.

**The gate after each change**: section 17's batch at the start of the first run and of the third,
after the fixes the second needed (the second's last cases are that batch too), and K1's batch in
the first. In the first run, 9 of section 17's
10 cases ended as the record; the tenth, dav-BA-r1, met Keepass2Android's crash at "Synchronize
cache copy with source" (18.5): no question in the old flow's 25 s, and the server's file not
written. The gate's reading counted 14 of 14 blocks the same, dav-BA-r1's among them, read from
the file an earlier run of that tag had left where the case pulls to: a defect of the scratch
reading, not an answer of the case, so of that run the reading holds for the 9 that ended. K1's
38 cases then all ended, in 38.7 minutes, and held as in 18.9: files 18 of 18 and 85 of 85,
questions 8 of 8 and 30 of 30, screens 8 of 8 and 30 of 30, `tables.py` the same 65 claims as on
18.9's record, and `overwrite.py` 75 of 117, the 21 fewer than 18.9's 96 being K2's own claims and
the two across rows that read K2's runs beside K1's (`2.1-only-entry`, `5-k2a`). In the third run
section 17's batch ended 10 of 10, its files as the record (14 of 14 blocks) and its questions as
the record (10 of 10), the crash not met (`kpdx-1\gate\` and `kpdx-3\gate\`, K1's fresh record and
its comparisons in `kpdx-1\k1\`).

**The runs.** Four, kept under `scripts\recorded\`:

1. `kpdx-1\`, 17:03 to 18:00 UTC: the gate and K1, 48 cases, as above. At the 49th case's load,
   the first KeePassDX case's, adb did not answer within 240 s while the emulator ran, and
   `run.py` stopped, its restart being for an emulator that had ended.
2. `kpdx-2\`, 18:04 to 19:48 UTC, with the restart for a hung load: X1, the three base cases, X5,
   X2 and X6, then section 17's batch, 59 cases, the boot and three states 2.6 minutes. 51 ran and
   50 ended; chain E failed at s03, which looked E1 up by its whole title after s02 had lengthened
   it, so DXEDIT was not made and its two cases were not run, their logs naming the base. The
   emulator ended in k2a-DXAES's load and was started again; before dav-BA-r1's load, section 17's
   fifth case, it had ended again, and reading its process's disk reads raised, which stopped the
   run. Section 17's first four cases ended.
3. `kpdx-3\`, 19:51 to 20:22 UTC, chain E finding E1 by the start of its title: chain E, its two
   cases and section 17's batch, 13 of 13 ended. The emulator ended in 4 of the 13 loads
   (k2a-merge-DXEDIT-DESK, add-r2, merge-BA-r2, dav-BA-r2), and each time it was started again and
   the case ran. In the four runs it ended in 6 of 116 loads and hung in 1, against 2 of 31 in
   18.9. Why was not found; 18.11 did not find it either, and made the start again hold (its
   fix 2).
4. `kpdx-4\`, 20:23 to 20:31 UTC: extrPD twice more (D22, below).

**The proof, per row** (the inventory's rows). The second and third runs' cases were laid out as a
single fresh record, `kpdx-3\record\` (the first measurement's part at its root, the KeePassDX
measurement's below `keepassdx\`), every database left out, read back with the families' scripts,
the console steps made over it, and held to the record, the comparisons and checks beside it. Its
230 files that are the record's byte for byte are named with their hashes in `same.sha256` in
place of a copy since 18.11, and `scripts\thin.py fill` puts them back.

- **Files**: every dump, diff, verdict line and synchronize label by `compare_dumps.py`, with `-v`
  and without it alike. The first measurement's part, 100 files with step 8's labels: 91 the same,
  and the 9 that differ are E1's edit (A-X07, below), so held to the intended record, 100 of 100.
  The KeePassDX part, 736 files: 691 the same; the differences are the outcome classes (below), and
  read at the tags of the recorded runs of their class, 719 the same, the rest being mfPD-r4's
  file, a merge that ended where the record's run of its tag did not (its 2 files the same as
  mfPD-r1's and its way back, 14 files, as mfPD-r1's and mfPD-r2's), and the order in which
  KeePassDX's merge wrote its deletion records in `verdicts-dx.txt`, which differs between the
  record's own runs too (18.7).
- **Questions**: `compare_dialogs.py --all`, every dialog and every wait in order: 9 of 9 and 39
  of 40 logs, the external-change dialog word for word in all 11 runs of that path, "Merge
  changes?" in D62. The 40th is chain E's, a wait fewer than the record's: the record's s05, a step
  not counted.
- **Screens**: `compare_screens.py`: with KeePassDX's "modified" image and its drawer's toggle set
  aside (`--aside`), which show or not at the same moment of the same case in the record itself,
  7 of 9 and 32 of 40 logs. Of the 10 that differ, A-X07's is the intended (E1 named `E1` after the
  save). 8 others are each the listing of another recorded run of the same operation: the root's
  item count in the group view, as the view was refreshed after the merge or not yet
  (merge-fromCP-r2, mfDP-r3, mfHHIST-r1 and -r2, mfHNESTe-r2), and the classes' screens (mfPD-r4,
  extmPD-r2 and -r3). The last is extrPD-r3, whose group view after the reload listed 40 items
  where the record's three runs list 41, its file reading as the record's; run twice more,
  extrPD-r5 and -r6 listed every screen as the record's extrPD-r3, and their files read as its
  file (`kpdx-4\`).

| Row | Case, runs | Files | Questions | Screens | The checks' claims | Legacy s | Fast s |
| --- | --- | --- | --- | --- | --- | --- | --- |
| A-X05 | `dx-merge-ten` merge-fromCP, 3 | dump, diff, `-src` dump and diff; step 8's two labels | no dialog | 1 listing each, r2 the view not yet refreshed (the record varies) | `tables.py` 4.3's CP column 10 of 10, `4.3-runs`; 5.3 4 of 4 | 214, 223, 234 | 97, 107, 91 |
| A-X06 | `dx-merge-ten` merge-fromPC, 3 | the same | no dialog | 1 each | 4.3's PC column 10 of 10; 5.3 2 of 4, the two `-phone` claims not holding on the record either | 216, 222, 222 | 91, 90, 89 |
| A-X07 | `dx-edit-e1`, 1 | dump, diff, step 8's label: the intended record's | the password check | 2, the intended | 4.4's column 2 18 of 19, `4.4-e1-2` and `4.4-steps` superseded; 5.3 2 of 2 | 248 | 132 |
| A-X08 | `dx-edit-carriers`, 1 | dump, diff, label | the check twice | 1 | column 3 19 of 19; 5.3 2 of 2 | 324 | 144 |
| A-X09 | `dx-rename-g`, 1 | the same | none | 2, the dialog with G's notes | column 4 18 of 18, `6-kpdx-notes`; 5.3 2 of 2 | 181 | 77 |
| D01, D03 | `dx-save` save-B41, save-B41aes, 1 each | dump, diff, way back; DXSAVE, DXAES | no dialog | 1 each | `keepassdx.py` 2.1's B41 and B41aes 8 of 8; `8.1-saves` for these 2 labels | 167, 173 | 55, 54 |
| D08 | `dx-ch-entry` s01 to s04, 1 | 4 dumps, 4 step diffs, the last dump, way back; DXEDIT | at each step the password check and no external-change dialog; the record's s05, not counted, a wait more | none | 2.2's s01 to s04 4 of 4; `8.1-chains` for these 4 labels | 653 | 228 |
| D16 | `dx-mf-ten`, `dx-mf` mfPD, 3 | by class: 3 ended | no dialog | 1 each | 3.1 by class; 3.2 all; `8.1-merges` | 212, 212, 309 | 98, 117, 88 |
| D17 | `dx-mf-hang` mfPDhang, 2 | by class | no dialog | the progress dialog at 15, 60, 150 s in r1 | by class (`6.3-3-of-7`) | 522, 526 | 232, 249 |
| D52 | `dx-mf-hang` mfHNESTg, 2 | by class: never ended | no dialog | the progress dialog, both | `6.3-HNESTg` but its CPU figures | 470, 457 | 233, 233 |
| D18 | `dx-mf` mfDP, 3 | dump, diff, `-src`, way back | no dialog | 1 each, r3 the view refreshed (the record varies) | `3.1-mfDP`; 3.2 | 208, 212, 212 | 93, 91, 88 |
| D19 | `dx-ext-merge` extmPD, 2 | by class, exchanged | the dialog, OK | 2 each, the classes' | `3.1-extmPD`; by class | 182, 313 | 229, 100 |
| D20 | `dx-ext-merge` extmDP, 2 | dump, diff, way back | the dialog | 2 each | `3.1-extmDP` | 161, 161 | 77, 86 |
| D21 | `dx-ext-reload` extrPD r1, r2 | the same | the dialog, the confirmation | 2 each | `3.1-extrPD` | 198, 194 | 133, 114 |
| D22 | `dx-ext-reload` extrPD-r3, 1 | dump and diff against DESK, as recorded | the same | 3, the group view not yet refreshed; as the record twice more | `3.1-extrPD` | 359 | 149 |
| D23 | `dx-ext-reload` extrDP-r1 | the same | the same | 3 | `3.1-extrDP` | 259 | 154 |
| D24 | `dx-ext-save` extsPD, 2 | the same | the dialog | 2 each | `3.1-extsPD` | 161, 164 | 84, 85 |
| D25 | `dx-ext-save` extsDP-r2 | the same | the dialog | 2 | `3.1-extsDP` | 196 | 85 |
| D49 | `dx-mf` mfHATT, 2 | dump, diff, `-src`, way back | no dialog | 1 each | `6.1-merge`, `6.1-bodies` | 280, 279 | 105, 82 |
| D50 | `dx-mf` mfHATTrev-r1 | the same | no dialog | 1 | `6.1-reverse` | 295 | 88 |
| D51 | `dx-mf` mfHHIST, 2 | the same | no dialog | 1 each, the view refreshed or not (the record varies) | `6.2-table`, `8.1-history-attachments` | 302, 315 | 87, 88 |
| D53 | `dx-mf-hang` mfHNESTe, 2 | by class: ended | no dialog | 3 each, r2 the view refreshed (the record varies) | `6.3-HNESTe`, `8.1-nested` | 452, 485 | 225, 233 |
| D54 | `dx-mf` mfHNESTrev-r1 | the same as D49 | no dialog | 1 | `6.3-reverse` | 381 | 115 |
| D55 | `dx-mf` mfStale-r1 on DXMFPD | dump, diff, `-src`; stale-mfPD, stale-kpPD | no dialog | 1 | `6.5-stale-mfPD`, `6.5-stale-kpPD`; `6.5-device` but its first line's words | 377 | 88 |
| D57 | `dx-mf` mfHL, 2 | dump, diff, `-src`, way back | no dialog | 1 each | `7-merge`; `8.1-limits` as on the record | 430, 418 | 88, 88 |
| D58 to D61 | `k2a-on-dx` on DXMFPD, DXSAVE, DXAES, DXEDIT | dump, diff, way back | no dialog | none | `8.2-bases`, `8.2-saves`, `8.2-counts` | 190, 209, 156, 118 | 50, 45, 259, 48 |
| D62 | `k2a-merge-on-dx` DXEDIT with DESK | the same; K2AM, KeePass's merge of the two | "Merge changes?", Yes | 2 | `8.2-merge` | 125 | 260 |

**The merge that may never end, by outcome class.** Each run of D16, D17, D19, D52 and D53 was
watched up to the bound of 150 s and is held by `compare_classes.py` to a recorded run of its own
class: a run that ended to a recorded run that ended, a run that never ended to a recorded run that
never did, its files the same (the phone's copy as given on the Merge from path, the desktop's
arriving copy as pushed on the external-change path, as phase 0 found). 11 of 11 held so by their
files. The class was read off the file alone: the progress dialog in front at 15, 60 and 150 s,
KeePassDX busy (100 to 162 % CPU) and the file unchanged at the bound were printed beside each run
and agree with its class here, but no run was held to them until 18.13, where the same 11 hold by
their signs as well.

| Row | Runs | The record | Fresh |
| --- | --- | --- | --- |
| D16 | mfPD-r1, -r2, -r4 | r1, r2 ended; r4 never ended | all 3 ended |
| D17 | mfPDhang-r1, -r2 | r1 never ended; r2 ended | the same |
| D19 | extmPD-r2, -r3 | r2 ended; r3 never ended | r2 never ended; r3 ended |
| D52 | mfHNESTg-r1, -r2 | both never ended | the same |
| D53 | mfHNESTe-r1, -r2 | both ended | the same |

Of the 7 runs of the main pair with the phone's copy open (D16, D17, D19), 2 never ended here
against 3 in the record; the HNESTg pair never ended in either. The claims that count the classes
read the fresh count (`3.1-mfPD`, `6.3-3-of-7`), and the claims about each class's outcome hold.

**The DX\* bases.** DXMFPD was made by mfPD-r1, D16's first run, which ended, as `batch-rest.sh`
copied it; DXSAVE and DXAES by save-B41 and save-B41aes (D01, D03), in the second run; DXEDIT by
chain E's s04 (D08) in the third, chain E having failed in the second. Each is the file of a run
whose dump reads as the record's, and K2AM, KeePass's own merge of DXEDIT with DESK, reads as the
record's (3 of 3). D55 and D58 rest on D16's merge ending: every run of the main pair's Merge from
carries KEEP=DXMFPD, so where mfPD-r1 does not end the first of mfPD-r2, -r4, mfPDhang-r1 and -r2
that ends makes the base, a merge of the same two copies whose file reads as mfPD-r1's (as mfPD-r4's
did here), and where none ends, D55 and D58 are not run and their logs and the run log name the
missing base, as k2a-DXEDIT's and k2a-merge-DXEDIT-DESK's did in the second run.

**A-X07, as its flow meant it: the record's cells superseded.** `kpdx-edit-e1.flow` appended
`-phone` to E1's password; the old driver's keys went to E1's title, which held the focus, so the
record's run `edit-e1` holds a title edit, and so do the cells that rest on it:
`measured-android.md` 4.4's column 2 for E1 and the paragraph before its table ("step 2 changed
E1's title and not its password"), and the claims `4.4-e1-2` and `4.4-steps`. As the maintainer
ruled, the case makes the edit the flow meant, and those cells are **superseded** by it; the record
stays as what the old driver did. `scripts\intended.py` writes the record as the flow meant it, the
lines of the accident put right and nothing else (E1's title and password in the run's dump and
diff and in step 8's label `kpdx-edit-e1`, E1's title in the listing after the save, and the
append's message, 20 lines), and the case is held to that intended record by the three
comparisons: files 100 of 100, its question and its listings the intended's. The checks read the
record's cells, so `4.4-e1-2` and `4.4-steps` do not hold on the fresh record, and every other
claim of the row does, 5.3's `edit-e1` among them.

**The checks**, pointed at the fresh record with `--root`, unchanged:

- **`tables.py`**, X1: 4.3's CP and PC columns 20 of 20 and `4.3-runs`; 4.4's columns 2 to 4 55 of
  56, the 56th `4.4-e1-2`, superseded, and `4.4-steps`, superseded; `6-kpdx-notes`; and over step
  8's fresh labels 5.3's claims of the five rows, 12 of 14, the two that do not hold
  (`5.3-merge-fromPC-with-C-phone`, `-with-P-phone`, the root's access time) being the two that do
  not hold on the record either. Of the whole, 94 of 388 hold: the rest are the first measurement's
  rows no batch here ported (Keepass2Android's, KeePassDroid's, KeePassDX's saves, delete and
  move) and the claims about how the record was made.
- **`keepassdx.py`**, X2, X5, X6 and the three base rows: 46 of 278 held as the check stood, a
  claim of a time "moved to the day of the run" reading the record's day, 2026-11-16 (`RUN_DAY`).
  With the check reading the days from the record it is given (18.11), 52 hold
  (`keepassdx-fix1.txt`), the six claims of such a time among them (2.1's items of B41 and B41aes,
  2.2's s01 to s04), and 53 with each Merge from run's first line in `run-B.sh`'s words, as
  `run.py` writes it from 18.11 (read on a scratch copy of this record's logs,
  `keepassdx-fix1-words.txt`). With the two external-change runs whose classes came out exchanged
  read at each other's tags as well (a scratch reading, `keepassdx-reading.txt`, 79 before the
  first line's words), 80 hold (`keepassdx-reading-fix1.txt`): 2.1's B41 and B41aes,
  2.2's s01 to s04, 3.1's runs but those of `mfPD`, the whole of 3.2 (28 claims, the merge table
  of the main pair item by item), 6.1's merge, reverse and bodies, 6.2, `6.3-HNESTe`,
  `6.3-reverse`, 6.5's two stale labels, 7's merge, 8.1's roundtrip, merges, history attachments
  and nested deletion, all four of 8.2, and the counts of 3.1, 4 and 6. The claims of the ported
  rows that do not hold are of six kinds, none an answer of a program the record does not show:
  - **the outcome classes**: `3.1-mfPD` (mfPD-r4 ended) and `6.3-3-of-7` (2 of 7);
  - **not holding on the record either** (its `KNOWN`): `3.1-mfPD-written`, `6.3-pair-file`
    (the never-ended runs left the phone's copy and the arriving copy, as the record's did),
    `6.1-keepass`, `8.1-limits`;
  - **what the record varies**: `6.3-order`, the deletion records' order, and `6.3-HNESTg`, whose
    CPU at 15 s read 114 % in both runs where the record's read 92 and 191 %, a sample of the
    moment, its dialog for the whole 150 s, its work at 60 and 150 s and its unchanged file
    holding;
  - **the record's attempts**, which are not ported: `6.3-pair` (mfPD-r3's log under
    `not-counted\`), `2.2-runs`, `10-attempts`, `10-not-counted-dir`;
  - **counts across the record**: `8.1-saves` (2 of its 6 labels, each holding), `8.1-chains` (4
    of 17, each holding), the six `8.1-count-*` that do not hold (five counting rows of X3 and X4,
    and `8.1-count-merges`, not holding on the record either), `11-total` and `2-step-diffs`;
  - **the words of a first line**: `6.5-device` reads `target=DXMFPD source=B41`, `run-B.sh`'s
    words, where `run.py` wrote `opened=DXMFPD arriving=B41` until 18.11, which writes `run-B.sh`'s;
    with those words it holds.

  The rest are the rows of X3 and X4 (4.1, 12, 2.1's other bases, 2.3 to 2.7, `6.1-save`,
  `7-edits`, 5, `8.1-overwrites`, `8.1-collision`), item 8 (9), which `console.sh` did not make
  (18.13 makes it), and the claims about how the record was made (`1.1-apks`, `1.1-installed`,
  `1.2-emulator`, `1.3-overwrite-set`).

**Repeats as recorded.** Every counted run of these rows ran here, in the record's order, the
merges that may never end among them; chain E ran again after its failure, and D22 twice more to
see its listing. Keepass2Android's crash at "Synchronize cache copy with source" came once, in the
first run's dav-BA-r1, and not in the 8 other WebDAV cases of the three runs that pressed it.

**Time.** The legacy runs of these rows took 226.2 minutes, the fast cases 100.3: X1 34.7 and 15.3,
X2 116.6 and 47.6, X5 45.1 and 20.8, X6 13.3 and 11.0 (4.0 without the two loads the emulator ended
in, 218 and 210 s), and the three base rows 16.6 and 5.6. A run's boot and three states took 2.6
minutes. In the second run a load took 2.5 to 33.6 s but the restarted load, 9 of its 51 over
15 s, and a session 6.7 to 23.1 s. The merges keep the old flows' windows: the hang flow watches
150 s whether the merge ended or not (D17, D52, D53), and the external-change flows wait 11 s
before the change; and KeePassDX takes its presses at its own pace, Unlock at the third press 17 to
18 s in, in every case.

**What the inventory had otherwise.**

- **A single KeePassDX state, not a state per run script**: `run-B.sh` left all-files access as
  clearing KeePassDX's data left it and `run-op.sh` and `run-ow.sh` allowed it, and the device
  records no allowance for KeePassDX either way (measured above), so G2's two states are a single
  state.
- **The DX\* bases need three rows of X4**: DXSAVE, DXAES and DXEDIT are the files of D01, D03 and
  D08 (chain E's s04), which the inventory's X6 row leaves to G12 without naming; the run makes
  them with those three cases (`kpdx-bases.txt`), held to their record beside the rest.
- **The checks of the ported rows need the console steps**: the way back, the stale labels and
  step 8 are file claims of D16 to D62's rows and of X1's (8.1, 8.2, 6.5, 5.3), so `console.sh`
  made them over the fresh files here, where the inventory left them to after every batch (G16).
  `item7.sh` run over every run makes a way back for mfStale-r1, which the record does not hold:
  `console.sh` passes over it.
- **The checks' screen claims hold by `--root`**: with every step under its old flow's line and
  each press logged in `k.py`'s form, 3.1's external-change dialog, its confirmation and "no
  dialog" are read off the fresh step logs, where phase 0 (18.7) expected the screen claims to be
  held by the comparisons alone.
- **The classes are not the record's counts**: D16's three runs all ended and D19's two came out
  exchanged, 2 of the main pair's 7 runs never ending against 3; the inventory's X5 named the
  record's runs of each class as fixed.
- **The flows changed inside the KeePassDX measurement as well**: mfPD-r1, mfPD-r2 and mfDP-r1
  ran `kpdx-B-from.flow` as the first measurement left it, OK then a fixed 10 s and the screen
  listed, with no wait for the write, where the inventory had D16 waiting 90 s in every run; the
  open flow's password line is `typepw`, `typepwck` or `typepwdx` by the run; and extrPD-r1 and -r2
  ran `kpdx-ext-reload.flow` before the entry was added to it. Each case follows its own log
  (TYPED, ADD, the flow's two states as two cases).
- **The press in the picker opens the file**, where the inventory weighed `k.py`'s walk by keys;
  and how often KeePassDX takes no notice of a press, "not measured" (D.5 item 6), is measured:
  Unlock never at the first press, G at the second, E1's hold at the second to the fourth, the
  drawer at the first to the fifth attempt, in the record and here alike.
- **The session's typing of a whole value cannot stand in for `append` on KeePassDX's editor**
  (A.5 item 3, 7.4): it lost the password field it typed into. The keys are typed as `k.py` typed
  them, once the field holds the focus, which is the accident of A-X07 caught rather than made.
- **The listing**: the session's page source gives a progress bar its value as its text, where
  `uiautomator dump` gave none, and KeePassDX's editor holds a progress bar; KeePassDX's "modified"
  image and its drawer's toggle, and the root's item count in the group view, show differently at
  the same moment of the same case in the record itself.
- **The fast time**: X1 estimated at 15 minutes took 15.3 and X5 estimated at 23 took 20.8, but X2
  estimated at 37 took 47.6 and X6 estimated at 7 took 11.0, 4.0 without its two restarted loads:
  the merges keep the old flows' windows, and KeePassDX's own pace is in every case.

### 18.11 Phase 1 of the port: KeePassDX's overwrite, saves and chains, and KeePassDroid

<!-- cspell:ignore noauto inplace typepwdx appendpw tapor tapxy LOGCAT logcat colorbuffers puid -->
<!-- cspell:ignore SIGSEGV HATT owverdict devstat DXSAVE DXAES DXEDIT DXMFPD extmPD mfPD HNESTg -->
<!-- cspell:ignore textre kpdx3 nocd confpassword -->

On 2026-12-06 and 7 the fourth part of phase 1: three fixes the earlier parts left, then the last
three batches of KeePassDX's and KeePassDroid's rows, each part measured where it rests on
something no record shows, written, run and held to its record: the KeePassDX measurement's
overwrite (X3), its saves, the refusal, its chains and its history limits (X4), and KeePassDroid's
cases of sections 5 and 11 (R1). Every case is the old flow's presses in the old flow's order,
each step under the line of the old flow it stands for, as the record's step log of its tag has
them.

**Three fixes first.**

1. **The KeePassDX check on a fresh record.** `checks\keepassdx.py` read every time "moved to the
   day of the run" against the record's day, 2026-11-16. It reads the days the record it is given
   ran on, each step log's first line: 2026-11-16 on the record, where it holds as before (266 of
   278, its 12 known), and a fresh record's own days on a fresh record, which may run past
   midnight. And `run.py` wrote `opened=` and `arriving=` on a Merge from case's first line where
   `run-B.sh` wrote `target=` and `source=`, which `6.5-device` reads: a case of the kind `B` writes
   `run-B.sh`'s words, the other kinds keeping this harness's own, which no check reads. Read
   again, 18.10's fresh record (`kpdx-3\record\`) holds 52 claims where it held 46, the six claims
   of such a time among them (2.1's items of B41 and B41aes, 2.2's s01 to s04), and 53 with its
   Merge from logs' first lines in `run-B.sh`'s words (a scratch copy); 18.10's scratch reading,
   the external-change classes read at each other's tags, holds 80 where it held 79. The three
   readings are kept beside it (`keepassdx-fix1.txt`, `keepassdx-fix1-words.txt`,
   `keepassdx-reading-fix1.txt`), and 18.10's lines on this are corrected.
2. **The emulator ending in a load**, looked at for an hour (`scripts\probe\h3b.py`, `h3b-1.txt`),
   then its start again made to hold (`scripts\probe\kill-in-load.sh`, its two runs in
   `scripts\probe\recorded\h3b-restart\`). What was found:
   - **At the end** the emulator's log holds a load's ordinary lines ("warning: on load, stale
     colorbuffers", which most loads log, and fourteen "Failed to create process resource for
     puid", which every load logs) and then its crash handler's "no stack mapping"; the process
     ends by a SIGSEGV (exit -11), in each of 18.10's six ends and this stage's. The handler
     writes a report to its crash database, and the next start deletes it for want of consent, so
     no stack is kept.
   - **Not the slow load of 18.3**: the load before an end was slow in 1 of 18.10's 6 (29.1 s),
     the others 1.4 to 4.2 s.
   - **Not memory**: before each of the probe's loads, the ending load among them, WSL had 6.2 to
     6.8 GB of its 11.9 GB available, most of it page cache, less than 200 MB free and 0 to 0.8 GB
     of swap used, and Windows 15 GB free; a kill for memory ends a process by SIGKILL, not
     SIGSEGV.
   - **Not the number of snapshots or a switch between them as such**: the probe's 30 loads of
     three states in turn and 30 of a single state, each followed by its program started and its
     picker opened, ended in none, where 1 of its 5 loads after a case's work (a file opened,
     edited and saved with the keyboard up) ended. The ends follow a case's work, and why was not
     found.
   - **A start again made it come again**: after an end the emulator was started again, cold, and
     the same snapshot, saved by the run's first emulator, loaded again; that load held and the
     next ended, after 4 of the 5 starts again of this stage's second run (`kpdx-6`, five ends in
     a row, every case then taking a start again of about 3 minutes), as the second or third load
     after each of the three starts again of 18.10's third run had ended. With every state of the
     run prepared again and saved again by the emulator started again (`save_again`, 32 s for a
     state), the probe ended the emulator by a SIGSEGV in the second of five loads: the load made
     again and the three after it held. The runs after the change met no end of their own, in the
     39 loads of `kpdx-7`.
   - **The start again had a defect of its own**: the emulator the probe ended ran on without
     answering for a while before its process ended, and the first `adb shell echo ok` left
     unanswered for its 10 s raised through the case and stopped the run. `wait_adb` waits past a
     call left unanswered, to its bound or to the end of the process, and a load whose console
     command is left unanswered for 180 s is a load that failed.

   **What the run does about it.** Before a load, an emulator that has ended, or runs with adb
   unanswered for 30 s, is started again; a load in which it ends or hangs is made again after a
   start again, up to three loads; a start again that does not boot, or whose adb does not answer,
   is made again, up to three starts, its boot wait bounded (`wait-boot.sh`'s `adb
   wait-for-device` waits for ever for an emulator that ended before adb saw it); after a start
   again every state of the run is prepared and saved again; and a case that failed with the
   emulator ended or hung under it is run again, once, its first log kept as `<tag>.log.ended`. A
   run stops only where three starts in a row do not boot or three loads in a row end.
3. **The size of a fresh record.** `scripts\thin.py` takes away every file of a fresh record that is
   the record's byte for byte, line ends read as the repository holds them, and names it with its
   SHA-256 in `same.sha256` at the record's root; `thin.py fill` copies each back from the record,
   held to its hash, so that every comparison runs again from the branch, and was so run on
   18.10's record: all 960 files back byte for byte. Little of a fresh record is the record's byte
   for byte: a dump's first line names its file's own hash and size, and a run's moments, the
   identifiers it made and a fresh base's random parts are in the rest, which `compare_dumps.py`
   sets aside and a byte comparison does not. Of 18.10's record, 230 files and 29,489 of its
   550,599 lines are the record's (5.4 %), 1.2 MB of its 23 MB: the way back's lists of inputs and
   158 of its diffs, KeePass's verdicts of the pairs, and 25 diffs of the arriving copies and of
   the merges that never ended against their bases; `kpdx-3\record\` keeps the 730 others whole
   and names those 230. This stage's records are kept the same way: none of R1's 96 files is the
   record's byte for byte, and 200 of X3 and X4's 1,118 are, 0.2 MB of 24 MB. The step logs, the
   run logs and the comparisons are kept whole.

**What was built.**

- **KeePassDroid as a third program** (`run.PROGRAMS`, `prep_kpd`): its starting state `kpd`, a
  snapshot of its own, with its data cleared, all-files access allowed as `run-op.sh` and
  `run-ow.sh` allowed it, started, its first-start notices answered as `kpd-open.flow`'s `clear`
  answered them, the system file picker opened from OPEN, and a file picked in Download once so
  that the picker keeps that folder for KeePassDroid (below); then its data cleared and the program
  started again, the picker opened from OPEN in Download and closed with nothing picked. A run that
  drives KeePassDroid holds the three programs' APKs by the first measurement's own
  `verify-apks.sh` and `android.sha256`, which pin KeePassDroid 2.7 (`513b2555...a762`, its single
  signer `692ed2f0...`) beside the two others, and installs a program whose installed APK is not
  the pinned file from it by the same measurement's `install.sh`; `stage.ps1` stages the four into
  `~/kpg-emulator/scripts/kpd/`. KeePassDroid was not on the device, and was installed so.
- **The steps KeePassDroid's flows take** (`steps.py`): `clear`, `tapor` and `tapxy`, a press on
  the element where the session finds bounds and at the old flow's place where it does not, and
  `appendpw`, `k.py`'s append to a password field, held to the field's length. A target may be
  several, any of which shows (`tapuntil fab_add_entry (entry_edit_validate|modified.outside)`,
  the overwrite flows' later form), `append` may put the keys at the end of the whole text, and a
  field that turns what is typed into tags is taken as it then is.
- **A target found as `k.py` found it**: `k.py`'s `^Delete$` and `^Empty.the.recycle.bin$`
  matched a node's text, its description or its id. A selected group's Delete and the recycle
  bin's Empty are icons described so, with no text, which chain D's s03 and s05 pressed in the
  record; looked for by the text alone they were never found, and chain D stopped at s03 and then
  at s05 (the runs, below). Each is looked for by either. And a `tapuntil` or `longpressuntil`
  that never reaches its target fails in `k.py`'s words, the target as the old line wrote it
  (`tapuntil: never reached add_button`), which the check of the refusal reads.
- **The cases** (`kpdx_cases.py`, `kpd_cases.py`): the KeePassDX measurement's `kpdx-ow-fg`,
  `-bg`, `-inplace`, `-kill`, `-lock` and `-noauto` flows with `kpdx-ow-add.flow` in both its
  states, its seven chains' counted steps, the refusal as `kpdx-save.flow`; and the first
  measurement's five KeePassDroid flows and the overwrite measurement's two. The batches
  `kpdx-overwrite.txt` (X3, 27 cases), `kpdx-chains.txt` (X4, 16) and `kpd.txt` (R1, 13), each in
  the record's order and with its repeats; X4 leaves out D01, D03 and D08, which 18.10 ran for the
  DX bases. Before any run `scripts\probe\old_lines.py` held the old lines to the record: 56 of 56
  cases' lines are the record's step lines in order, a chain's up to its last counted step
  (`scripts\probe\recorded\old-lines-h3b.txt`).
- **Autosave off before the start** (D46, D47): KeePassDX's preference written by the
  measurement's own `kpdx-prefs.sh`, staged with its `replace.sh`, with KeePassDX stopped first,
  which the snapshot's state left running at its start screen, as `run-ow.sh`'s `pm clear` had it
  stopped.
- **The device log of the refusal**: LOGCAT on a batch line keeps the program's process's lines
  of the device log after its steps, whatever their outcome, and `layout.py` lays it out where the
  record keeps `logcat-B41unk.txt`.
- **The fresh record**: `layout.py` lays the first measurement's attempt that a case makes as meant
  under `not-counted\`, where the record keeps it; `console.sh` writes `final-verdicts.sh`'s part
  about the two overwrite runs it read back, and copies only the parts of a fresh KeePassDX record
  that are there.
- **A toast set aside**: the session's page source keeps a toast for 3.5 s after it shows, and
  `uiautomator dump` never listed a toast. KeePassDroid's "Select to copy username to clipboard",
  shown as an entry opens, was in the listing of its editor in both edits of E1 and in no listing
  of the record; `compare_screens.py` sets every toast aside, which changes no earlier comparison,
  no record or earlier fresh run listing a toast.
- **The accidents, as their flows meant them**: `intended.py` writes A-D09 and D10 beside A-X07
  (below).

**What was measured** (`scripts\probe\h3b.py`; its output `scripts\probe\recorded\h3b-1.txt` and
`h3b-2.txt`, each part's step log under `h3b-logs\`), once, before a batch rested on it:

1. **The pins and KeePassDroid's state.** The first measurement's `verify-apks.sh` held the three
   APKs to their hashes and their single pinned signer each (`SIGNER MATCH` three times);
   KeePassDroid was not installed on the device and was installed from its pinned file. Cleared
   and started, it showed no notice to answer. Its OPEN opened the system file picker at Recent,
   empty, not in Download: the picker keeps a folder for a program once a file is picked there,
   and KeePassDroid had never been given a file (for Keepass2Android and KeePassDX the picker
   opened in Download, where the earlier runs had picked their files). With a file pressed in
   Download once, and KeePassDroid cleared and started again, the picker opened in Download.
2. **KeePassDroid's bottom buttons and fields.** The session's page source gives ADD ENTRY its
   bounds, `[280,2076][553,2208]`, and SAVE and EDIT theirs, `[0,2076][242,2208]` and
   `[0,2076][275,2208]`, where the record's dumps gave them `[0,0][0,0]`; a press on each through
   the session opened the editor or saved, so `tapor` presses the element, and no case taps at a
   place. A title typed whole by the session held, the password and its confirmation appended to
   by keys held their 14 characters and 6 more, and each save wrote the file at once.
3. **Autosave off before KeePassDX's start.** The snapshot's state leaves KeePassDX running at its
   start screen; stopped, its preference written by `kpdx-prefs.sh`, then started, it read
   `enable_auto_save_database_key` false after the open, and an entry added was not written in the
   15 s after Validate.
4. **G's notes and tags.** With the cursor put at the end of the notes by ctrl and MOVE_END, `-n`
   went to the end of G's notes, the file was written 1.2 s after OK, and the dialog read back
   showed the notes so; with MOVE_END alone, as `k.py` pressed it, `-n` went before the notes' last
   two characters, `"CRU..L.."-n}}`, the record's own result of D10: the old driver's MOVE_END went
   to the end of the visible line of the wrapping field, as `measured-keepassdx.md` put it.
5. **The loads** (fix 2, above).

**The gate after the fixes**: section 17's batch and K1's, as the first run
(`scripts\recorded\kpdx-5\`, 2026-12-06 22:04 to 22:57 UTC, 52.3 minutes, the boot and two states
2.3): all 48 cases ended, the emulator ending in none of their 48 loads. Section 17's ten in 10.4
minutes, their files read as the record (14 of 14 blocks) and their questions as the record (10 of
10); K1's 38 in 39.4 minutes, held as in 18.10: files 18 of 18 and 85 of 85, questions 8 of 8 and
30 of 30, screens 8 of 8 and 30 of 30, `tables.py` the same 65 claims and `overwrite.py` 75 of 117
(`kpdx-5\gate\`, `kpdx-5\k1\`). The changes after it are each on a path those cases did not take:
the picker's way to Download pressed until each next screen shows, where every state of the gate
opened in Download (their preparations' lines in `kpdx-5\run.log`); the start again, the wait for
adb and a failing `tapuntil`'s words, which act only where the emulator ends, a call goes
unanswered or a target is never reached, none of which the gate's run met; and KeePassDX's and
KeePassDroid's cases, of which the gate holds none.

**The runs.** Kept under `scripts\recorded\`:

1. `kpdx-5\`, 22:04 to 22:57 UTC: the gate, as above.
2. `kpdx-6\`, 23:01 to 23:36 UTC: R1's 13 cases, then X4's, the states `kpd` and `dx`, the boot
   and two states 2.3 minutes. All 13 of R1 ended, in 9.3 minutes. The emulator ended in the load
   of X4's third case, and after each start again the load made again held and the next load
   ended, five ends in a row (fix 2); the run was stopped by hand in its eighth X4 case, the seven
   before it having ended: that case, cut short, is kept aside as `ch-history-r1.log.stopped`.
3. `kpdx-7\`, four runs with the state `dx` alone and every state prepared and saved again after a
   start again. Run C (`run.log`, 23:37 to 00:44 UTC, 66.4 minutes, the boot and the state 1.8):
   X4's nine cases left, then X3's 27; the emulator ended in none of the 36 loads; the refusal
   refused as in the record, and chain D stopped at s03, its group's Delete looked for by its text.
   Run D (00:44 to 00:48): chain D, stopped at s01, E2's fourth hold of 2 s taken as a press, which
   opened E2. Run E (00:49 to 00:54): chain D, stopped at s05, the bin's Empty looked for by its
   text. Run F (00:57 to 01:01): chain D, its five steps. The three stopped runs' logs are kept as
   `ch-delete.log.C.failed`, `.D.failed` and `.E.failed`.

The restart probe's two runs (01:02 to 01:21 UTC, five X3 cases each, not counted) are kept as a
probe, `scripts\probe\recorded\h3b-restart\`: in the first, the defect of fix 2 stopped the run; in
the second, the start again, the state prepared and saved again, and four loads that held.

**R1, KeePassDroid** (`kpdx-6\record\`: the first measurement's part at its root, the overwrite
measurement's below `overwrite\`). Files: every dump, diff and verdict line by `compare_dumps.py`,
the first measurement's 56 of 58 files with a record the same, the other two A-D09's dump and diff,
its accident, and 58 of 58 against the intended record; the overwrite measurement's 13 of 13.
`menus` pulled its file, the base as pushed (its hash the pushed base's), of which the record keeps
no dump: 2 files with no record. Step 8 made KeePassDroid's 4 labels in 15 s. Questions:
`compare_dialogs.py --all`, 9 of 9 and 4 of 4 logs. Screens: `compare_screens.py`, 8 of 9 and 4 of
4 logs, the ninth A-D09's, its listing after the save the intended's (9 of 9 against the intended
record).

| Row | Case, runs | Files | Questions | Screens | The checks' claims | Legacy s | Fast s |
| --- | --- | --- | --- | --- | --- | --- | --- |
| A-D01 | `kpd-add` save-argon, 1 | dump, diff, step 8's label | none | 2 listings | `tables.py` 3.2's column 1 21 of 21; 5.2 2 of 2 | 74 | 38 |
| A-D02 | `kpd-add` save-aes, 1 | dump, diff | none | 2 | with A-D03, A-D04: `3.2-aes` | 77 | 33 |
| A-D03 | `kpd-add` save-aes-nocd, 1 | the same | none | 2 | `3.2-aes` | 73 | 46 |
| A-D04 | `kpd-add` save-aes-plain, 1 | the same | none | 2 | `3.2-aes` | 74 | 36 |
| A-D05 | `kpd-edit-e1` edit-e1, 1 | dump, diff, label | none | 2, the toast set aside | column 2 21 of 21; 5.2 2 of 2 | 90 | 45 |
| A-D06 | `kpd-edit-carriers`, 1 | the same | none | 3 | column 3 21 of 21; 5.2 2 of 2 | 127 | 58 |
| A-D07 | `kpd-delete`, 1 | 4, the mid-run file's among them; label | none, Delete asked nothing | 3 | column 5 21 of 21, `3.2-step5`; 5.2 2 of 2 | 98 | 42 |
| A-D08 | `kpd-menus`, 1 | nothing saved, the file the base's hash | none | 3, the menus | `3.1-menus` | 72 | 43 |
| A-D09 | `kpd-edit-e1` the attempt, as meant | dump, diff: the intended record's | none | 2, the intended | `3.3` superseded | 90 | 43 |
| B-D1 | `kpd-ow-fg`, 3 | dump, 2 diffs, verdict each | none at the replacement or at SAVE | 2 each | `overwrite.py` 3's case 1 5 of 5 | 91, 102, 88 | 43, 39, 38 |
| B-D3b | `kpd-ow-lock`, 1 | the same | none, two waits there as recorded | 4, KPG listing KPG revocation | case 3b 5 of 5; `5-kpd` | 144 | 56 |

**X3 and X4, KeePassDX** (`kpdx-7\record\keepassdx\`: the X4 cases of `kpdx-6`'s run and the
cases of runs C and F laid out as a single fresh record). Files, by `compare_dumps.py` against the
intended record: 989 files, 778 the same, 1 different and 210 with no record. The different file
is chain M's last file: the record's chain stopped at s02 after its paste had moved AD2 into
Passwords, so the record's last file holds that move, which a port of the counted steps does not
make; its s01 dump and diff are the record's. The 210 are files the record did not keep: the run
directories of the 19 overwrite runs and the two refusals that the record kept no directory of
(each overwrite run but four held by its synchronize label's phone dump, the same), and the way
back of chain C2, G2 and M and of the four lock and autosave-off runs, which the record made none
of (12 labels). Of the 23 overwrite runs with a label in the record, every label is the record's,
14 files each. Against the record itself, 755 the same and 24 different: chain M's last file and
D10's 23 files, its accident. Questions: `compare_dialogs.py --all`, 43 of 43 logs, the
external-change dialog word for word in every run that met it and the two confirmations of chain
D. Screens: `compare_screens.py` with 18.10's set-aside, 39 of 43: chain C's and G2's record hold
a second listing, of the step that stopped them, which the port does not make, and the two
autosave-off runs' preferences after the open hold `timeout_backup_key`, a moment of the run, the
record's and the fresh run's; with those, every listing and every preference is the record's.

| Row | Case, runs | Files | Questions | Screens | The checks' claims | Legacy s | Fast s |
| --- | --- | --- | --- | --- | --- | --- | --- |
| D26 | `dx-ow-fg` ow-fg-diff-equal-r1 | dump, diff, way back | none | 1 | `keepassdx.py` `4.1-fg-equal-*` 5 of 5 | 230 | 81 |
| D27 | `dx-ow-fg` plus1-r1 | way back | none | 1 | `4.1-fg-plus1-*` 5 of 5 | 224 | 90 |
| D28 | `dx-ow-fg` plus5, 2 | way back | none | 1 each | `4.1-fg-plus5-*` 5 of 5 | 234, 234 | 115, 82 |
| D29 | `dx-ow-fg` plus9-r1 | way back | none | 1 | `4.1-fg-plus9-*` 5 of 5 | 230 | 81 |
| D30 | `dx-ow-fg` plus10, 2 | r1's dump and diff; way back | none | 1 each | `4.1-fg-plus10-*` 5 of 5, `4.1-boundary` | 232, 225 | 80, 82 |
| D31 | `dx-ow-fg` plus11 r2, r3 | way back | the dialog twice each, its words | 1 each | `4.1-fg-plus11-*` 5 of 5, `4.1-boundary` | 317, 210 | 77, 79 |
| D32 | `dx-ow-fg` plus15-r2 | way back | the dialog twice | 1 | `4.1-fg-plus15-*` 5 of 5 | 217 | 110 |
| D33 | `dx-ow-fg` plus60, 2 | way back | the dialog twice each | 1 each | `4.1-fg-plus60-*` 5 of 5 | 312, 285 | 78, 74 |
| D34 | `dx-ow-fg` earlier-r1 | dump, diff, way back | none | 1 | `4.1-fg-earlier-*` 5 of 5 | 238 | 86 |
| D35 | `dx-ow-fg` same-equal-r1 | dump, diff, way back | none | 1 | `4.1-fg-same-equal-*` 5 of 5 | 229 | 82 |
| D36 | `dx-ow-fg` same-plus5-r1 | way back | none | 1 | `4.1-fg-same-plus5-*` 5 of 5 | 235 | 87 |
| D37 | `dx-ow-fg` same-plus60-r1 | way back | the dialog twice | 1 | `4.1-fg-same-plus60-*` 5 of 5 | 287 | 75 |
| D38 | `dx-ow-fg` ident-plus60-r1 | dump, diff, way back | the dialog twice | 1 | `4.1-fg-ident-plus60-*` 5 of 5 | 359 | 77 |
| D39 | `dx-ow-bg` plus5-r1 | way back | nothing at the return | 1 | `4.1-bg-plus5-*` 5 of 5 | 245 | 138 |
| D40 | `dx-ow-bg` plus60, 2 | r1's dump and diff; way back | the dialog at the return | 1 each | `4.1-bg-plus60-*` 5 of 5 | 247, 253 | 94, 91 |
| D41 | `dx-ow-inplace` plus5-r1 | way back | none | 1 | `4.1-inplace-plus5-*` 5 of 5 | 246 | 98 |
| D42 | `dx-ow-inplace` plus60-r1 | dump, diff, way back | none | 1 | `4.1-inplace-plus60-*` 5 of 5 | 245 | 101 |
| D43 | `dx-ow-kill` plus5-r1 | dump, diff, way back | none | 3 | `4.1-kill-plus5-*` 5 of 5 | 327 | 124 |
| D44 | `dx-ow-lock` plus5-r1 | no record: its hash and `devstat` | none | 2 | `4.1-lock-plus5-*` 5 of 5 | 276 | 132 |
| D45 | `dx-ow-lock` plus60-r1 | `final-verdicts.txt`'s lines | none | 2 | `4.1-lock-plus60-*` 5 of 5 | 259 | 131 |
| D46 | `dx-ow-noauto` merge-plus60-r1 | no record: NEW-diff byte for byte | the dialog twice | 3, autosave off | `4.1-noauto-merge-*` 5 of 5, `4.1-kept-4-of-4` | 294 | 154 |
| D47 | `dx-ow-noauto` save-plus60-r2 | `final-verdicts.txt`'s lines | the dialog twice | 3, autosave off | `4.1-noauto-save-*` 5 of 5, `4.1-lost-9-of-9` | 274 | 152 |
| D02 | `dx-save` save-B41id | dump, diff, way back | none | 1 | 2.1's B41id 4 of 4; `8.1-saves` | 160 | 59 |
| D04 | `dx-save` save-B40 | the same | none | 1 | 2.1's B40 4 of 4 | 152 | 59 |
| D05 | `dx-save` save-B40id | the same | none | 1 | 2.1's B40id 4 of 4 | 116 | 248, a start again |
| D06 | `dx-save` save-B40aes | the same | none | 1 | 2.1's B40aes 4 of 4 | 147 | 225, a start again |
| D07 | `dx-save` save-B41unk, 2 | no record: the file as given; r2's device log | none, no message | none, the unlock screen in the log | `2.1-B41unk` in `k.py`'s words | 176, 173 | 233 (a start again), 86 |
| D48 | `dx-save` save-HATT, 2 | dump, diff, way back | none | 1 each | `6.1-save`, `8.1-collision` | 173, 162 | 193, 233, each a start again |
| D09 | `dx-ch-records` s01 to s04 | 4 dumps, 4 step diffs, the last dump, way back | the password check at each step | 2 | 2.3 5 of 5 | 570 | 225 |
| D10 | `dx-ch-group` s01, s02 | 2 dumps, 2 diffs, the last, way back: the intended record's | none | 1 | `2.4-s01`; `2.4-s02` superseded | 342 | 129 |
| D11 | `dx-ch-group2` s04 | dump, diff, the last | none | 1; the record's second, of s05 | `2.4-s04`, `team` lost | 268 | 74 |
| D12 | `dx-ch-delete` s01 to s05, run F | 5 dumps, 5 diffs, the last, way back | the two confirmations word for word | 1 | 2.5 6 of 6 | 331 | 162 |
| D13 | `dx-ch-move` s01 | s01's dump and diff; the last dump the record's but s02's move | none | none | `2.6-s01` | 293 | 92 |
| D14 | `dx-ch-copy` s01, s02 | 2 dumps, 2 diffs, the last, way back | none | 1; the record's second, of s03 | `2.7-s01`, `2.7-s02` | 275 | 130 |
| D15 | `dx-ch-copy2` s03 to s05 | 3 dumps, 3 diffs, the last | none | 2 | `2.7-s03` to `2.7-s05` | 310 | 134 |
| D56 | `dx-ch-history` s01 to s03 | 3 dumps, 3 diffs, the last, way back | the password check | 1 | `7-edits`; `8.1-limits` as on the record | 802 | 191 |

**The accidents, as their flows meant them: the record's cells superseded.** As the maintainer
ruled for A-X07 in 18.10, the results the old driver made by accident are made as their flows meant
them, their cells superseded by the cases, the record kept as what the old driver did;
`scripts\intended.py` writes each into the intended record beside A-X07's, the lines of the accident
put right and nothing else, and the cases are held to it:

- **A-D09**, KeePassDroid's step 2 in the attempt the first measurement did not count
  (`measured-android.md` 3.3): the keys meant for E1's password and its confirmation went to a
  label, and the editor was saved with nothing typed. The case types both, as `edit-e1` does, so
  E1's password is `pw-e1-not-real-phone` in the intended record (its dump, its diff with the
  counted run's hunk of the password, the listing after the save and the appends' messages; 8
  lines). The record's cell 3.3, "an editor save with nothing typed", and the claim `3.3` are
  superseded.
- **D10**, chain G's s02 (`measured-keepassdx.md` 2.4): `-n` appended to G's notes went before the
  notes' last two characters. The probe made the same with MOVE_END alone, and `-n` at the end with
  ctrl and MOVE_END, which the case presses; in the intended record G's notes end in `}}-n` (the
  step's dump and diff, the chain's last file, its two synchronize labels and the log; 25 lines).
  The cell 2.4's s02 and the claim `2.4-s02` are superseded.
- **D11 is not an accident.** Chain G2's s04 (2.4): `added,` appended to G's tags left `team` out,
  which the paper put down to the old driver's keys, and the inventory and the ruling for this
  stage with it. Typed at the end of the whole text, as the flow meant it, the keys left the field
  holding `kpg.reader, added,` again, and the file holds `[added;kpg.reader]`: the result is
  KeePassDX's own, its field turning what is typed into tags. The record's cell stands, and the
  case is held to it (`2.4-s04` holds).

**The checks**, pointed at the fresh records with `--root`:

- **`tables.py`**, R1 (`kpdx-6\tables-first.txt`): KeePassDroid's claims, 3.1, 3.2's columns and
  AES, 3.3 and 5.2, 95 of 96, the 96th `3.3`, superseded. Of the whole, 100 of 388 hold: the rest
  are the first measurement's rows no batch here ported and the claims about how the record was
  made.
- **`overwrite.py`**, R1 (`kpdx-6\overwrite-ow.txt`): KeePassDroid's 11 of 11, 3's case 1 and case
  3b and `5-kpd`, and the base claim `1.2-NEW-diff`: 12 of 117.
- **`keepassdx.py`**, X3 and X4 (`kpdx-7\keepassdx-kpdx.txt`): 165 of 278 hold, 166 with the
  refusal's failure lines in `k.py`'s words (`keepassdx-kpdx-words.txt`), as `steps.py` writes them
  from this stage on. Read as a single record with 18.10's (`keepassdx-union.txt`, its
  `same.sha256` filled and this record's files over it), 213 hold, 214 with those words and 215
  with 18.10's Merge from first lines in `run-B.sh`'s words as well
  (`keepassdx-union-both-words.txt`). The claims of X3's and X4's rows hold, the whole of 4.1, 4
  and 12 (116 claims), 2.1's bases, 2.3, 2.5, 2.7's steps, 2.4's s01 and s04, `2.6-s01`,
  `6.1-save`, `7-edits`, 8.1's saves, chains and collision and their counts, but these:
  - **where the record's chains stopped**: `2.4-runs`, `2.6-runs`, `2.7-runs`, as 18.10's
    `2.2-runs`, the port running each chain to its last counted step;
  - **D10's accident**: `2.4-s02`, superseded;
  - **the labels of the overwrite**: `8.1-overwrites` holds label by label in both directions, 26
    labels, where it counts 23: the fresh record holds a way back for the four lock and
    autosave-off runs, of which the record kept no file, and none for `plus11-r1`, an attempt the
    record made a label of; `8.1-count-overwrites` counts 17, the record 24 (its `KNOWN`), the
    fresh record 27;
  - **not holding on the record either**: `8.1-limits`.

  The rest of the union's 63 are those of 18.10's rows (the outcome classes and the merge table:
  3.1, 3.2, 6.3, `8.1-merges` and its count, `2.2-runs`), `6.1-keepass` (its `KNOWN`), the
  write-protected exploration (5), which no case ports, item 8 (9), which `console.sh` did not make
  (18.13 makes it), the record's attempts (10) and the claims about how the record was made (1).

**Repeats as recorded.** Every counted run of these rows ran here, in the record's order. Chain D
ran four times, three runs stopping on the way to the fourth: twice for a target looked for by its
text alone, and once at s01, where E2's fourth hold of 2 s was taken as a press and opened E2 (the
record's s01 took the fourth hold as well, and in run C the fourth hold was taken). The refusal
refused in both runs, as recorded. `ch-history-r1` ran twice, the first cut short by the stop of
`kpdx-6`'s run. No case was run again for an end of the emulator: every end came in a load, made
again after a start again.

**Time.** The legacy runs of these rows took 210.3 minutes, the fast cases 94.7: R1 20.0 and 9.3,
X3 116.1 and 44.2, X4 74.2 and 41.2 (27.8 with the five loads the emulator ended in counted at an
ordinary load's 4 s, and not counting chain D's three stopped runs, 7.9 minutes more). The gate's
batches took 10.4 and 39.4 minutes, against 10.7 and 38.7 in 18.10. A run's boot and its states
took 2.3 minutes for two states (`kpdx-5`, `kpdx-6`) and 1.6 to 1.8 for a single state.
KeePassDroid's cases took 33 to 58 s where the legacy runs took 72 to 144: no screen dump per step,
and the press in the picker in place of `k.py`'s walk. KeePassDX's keep the old flows' fixed
windows (the waits around the replacement, the 45 s wait for a write that autosave off does not
make) and KeePassDX's own pace, Unlock taking its third press about 18 s in, in every case. A start
again cost 134 to 193 s of a case's load in `kpdx-6`, and 170 s with every state prepared and saved
again in the probe.

**What the inventory had otherwise.**

- **KeePassDroid was not on the device**: the inventory had the three programs installed in turn
  in section 5 and side by side since; the device held Keepass2Android and KeePassDX, and
  KeePassDroid was installed from its pinned file.
- **KeePassDroid's starting state needs a file picked once**: the picker keeps a folder for a
  program once a file is picked there, and opened at Recent, empty, for KeePassDroid, where the
  inventory had it "opened from its OPEN button and left in Download".
- **KeePassDroid's bottom buttons have bounds through the session**, so `tapor` presses the
  element and no case taps at a place; the inventory's coordinate tap is not needed.
- **`k.py` found a node by its text, its description or its id**: a selected group's Delete and
  the recycle bin's Empty are icons described so with no text, which cases looking for the text
  alone did not find (chain D's s03 and s05).
- **The overwrite's `kpdx-ow-add.flow` ran in two states**: the first runs waited for the editor
  only and typed `phone-<tag>`, the later ones waited for the editor or the dialog and typed
  `phone-ow` (two of them their tag); the inventory had a single flow.
- **Autosave off before the start needs KeePassDX stopped first**, the snapshot's state leaving it
  running at its start screen.
- **The KeePassDX measurement's OLD and NEW-\* share their names with the overwrite measurement's**:
  X3 ran in runs whose bases were staged without the overwrite measurement's, after R1 and the
  gate, which use those.
- **X4's D01, D03 and D08 ran in 18.10** for the DX bases; X4 here is its other 14 rows' 16 runs.
- **D11 is no accident of the driver**: typed at the end of the whole text, as its flow meant,
  `added,` left `team` out of G's tags again, so the record's cell stands, where the inventory (D.5
  item 2, and the ruling for this stage) had it as the keystrokes' and to be superseded. D10 is the
  driver's MOVE_END, as the inventory had it: measured.
- **A-D09 is KeePassDroid's step 2 again**, made as meant: its intended record is A-D05's result,
  run moments and identifiers aside.
- **The record's last file of a chain that stopped holds what its stopped step wrote**: chain M's
  s02 moved AD2 into Passwords before it failed, so the record's last file holds that move, where
  the inventory had D13 as s01 alone; and the record's chain C and G2 hold a listing of the step
  that stopped them.
- **The record kept no file of X3's lock and autosave-off runs, and made no way back for chains
  C2, G2 and M**: the port pulls every case's file, so the fresh record holds those files and
  labels with no record to hold them to, and the check holds those runs by their logs.
- **The check needs `final-verdicts.txt`** for 4.1's read-backs on a fresh record as well, where
  the inventory named it for D45 and D47 only.
- **The fast time**: R1 estimated at 11 minutes took 9.3, but X3 estimated at 34 took 44.2 and X4
  estimated at 26 for its 19 cases took 27.8 for 16 without the loads the emulator ended in (41.2
  with them): KeePassDX's own pace and the old flows' windows are in every case, as in 18.10.

### 18.12 Phase 1 of the port: the background synchronization, the desktop's writer and SFTP

<!-- cspell:ignore amcoff amcon cancelsync deskstep devstate notif sverdict sverdicts mksnew -->
<!-- cspell:ignore newsync wslpath RUNSY RETURND keyguard Wakefulness interop Uuids -->
<!-- cspell:ignore WAKEUP advmore -->

On 2026-12-07 the fifth part of phase 1: what the harness needed for Keepass2Android's background
synchronization of section 16, for the synchronize measurement's cases of section 12 where the
desktop writes between two presses or preferences B are stored, and for the two runs over SFTP,
each part measured where it rests on something no record shows; then the three batches of those
rows written, run and held to their records: the background synchronization and 5 B (K4), the
desktop's writer (K5) and SFTP (K6). Every case is the old flow's presses in the old flow's order,
each step under the line of the old flow it stands for, as the record's step log of its tag has
them, over rclone v1.68.2 as recorded, from the preferences each run had.

**What was built.**

- **Preferences B as a starting state** (`run.STATES`, `b`), a snapshot of its own: `setprefs.sh`'s
  B written before the first start, as the runs with PREFS=B had it, the change log then answered.
  The background measurement's runs with the merge setting off, Cancel B, and the synchronize
  measurement's 4 B and 5 B start from it; the rest from `a`.
- **rclone's SFTP server**: `rclone.sh sftp-start` and `sftp-stop` run the same rclone v1.68.2's
  `serve sftp` on port 2022 beside its WebDAV server, over the same directory, with
  `server-sftp.sh`'s flags, its host keys generated by rclone into the work directory's
  `server\sftp-cache\`. A case of the kind `sftp` is a `sy` case with that server started, the
  device's reach of it logged.
- **The background measurement's observers and the desktop's writer, staged unchanged**:
  `watch.sh`, `devstate.sh`, `snap.sh`, `keep.sh`, `kill9.sh` and `deskstep.sh`, the synchronize
  measurement's `mksnew.sh` and the background measurement's as `mksnew-bg.sh`, each run through
  the `host` step; the two probes they run and the synchronize pair they read, staged where they
  look for them (`~/kpg-emulator/probe/`, `~/kpg-emulator/sync/base/`), the probes made executable
  at the run's start. Each reaches the desktop's probe as the old scripts reached it, through WSL's
  interop with its files named by `wslpath -w` (below).
- **The device log kept for every case** of the kinds `sy` and `sftp`, as `run-sy2.sh` kept it:
  cleared before the steps, its fatal exceptions in `<tag>.logcat.txt` beside the step log, and
  `run-sy2.sh`'s line counting them written where the record's run went through that script
  (RUNSY=2), as the record's step logs have it.
- **`run-sy.sh`'s first line** for a `sy` or `sftp` case carrying FLOW, `sync <tag> flow=<flow>`,
  the batch line's variables and the program's version, which the background measurement's check
  reads; and its **waits and checks in k.py's words**: an `ifthen` or `ifnot` carrying its old line
  is logged as `'Merge.changes' is there: running k2a-bg-pending.flow` or `... skipped` alone, the
  old pattern and sub-flow named, and a `checkstate` by the old pattern,
  `'^Synchronize.in.background' checked=true`, by which the check reads an answer. Its presses are
  logged in k.py's form, as 18.10's cases log them.
- **The steps**: `ifnot`, k.py's run of a sub-flow unless something shows; a wait for any of several
  things; a `checkstate` that finds its row by a pattern, as k.py's did.
- **The cases** (`k2a_bg_cases.py`): the background measurement's `k2a-bg-<a to d>-run.flow` with
  the merge setting off and on, its two Cancel flows, `k2a-adv-run.flow` and its two SFTP flows,
  and the synchronize measurement's `k2a-sy-s4.flow` (cases 4 and 4 B) and `k2a-sy-s4b.flow`, each
  from the record's step log of its tag; 5 B is section 12's `sy-s5` from state `b`. State d's
  `k2a-bg-return-d.flow` ran in two forms, its `ifnot` added after the main batch, and the two runs
  of the main batch take the first (RETURND=old). The background measurement's `k2a-setting.flow`
  checks "Synchronize in background" before the scroll, a line section 12's runs did not have.
  k.py's `appendpw` is the password typed whole where the value before is SOLD's, as in 18.9's
  cases, and k.py's own append in the second save, whose value is the merge's. The batches
  `scripts\batches\k2a-background.txt` (K4, 14 cases), `k2a-desk.txt` (K5, 6) and `k2a-sftp.txt`
  (K6, 2), in the record's order and with its repeats, and `k2a-bg-crash.txt`, E8's state five times
  more. Before any run `scripts\probe\old_lines.py` held the old lines to the record: 22 of 22
  cases' lines are the record's step lines in order (`old-lines-h4.txt`), and the 157 cases of the
  earlier batches as before, 155.
- **The fresh record**: `layout.py` lays the background measurement's cases out with the run's
  `rclone.log` and `rclone-sftp.log` as its record's `server\`; `console.sh` runs each family's
  `expect.sh` over every fresh run that holds the phone's copy before the synchronize and the run's
  own SNEW, the background measurement's lines into `logs\expect-<run>.txt`, where its record has
  them.
- **The checks and comparisons on a fresh record**: `checks\k2a_background.py` reads a record
  without `sverdicts-not-counted.txt`, as a fresh record is, where it stopped at the missing file,
  and reads the day Cancel B's entry was modified on as the day its run's log began, where it read
  the record's day; on the record it holds as before, 149 of 154. `compare_screens.py` reads a
  device line whose activity in front is none, the screen off, as no activity, where it compared the
  whole line, the program's process number in it; each record held to itself is still the same,
  281 logs.
- **The timing comparison**, `scripts\compare_times.py`: each of the paper's times read off a fresh
  run's step log as the check reads it off the record's, from the event's own line to the first
  `watch` line showing the change, held to the paper's number with the maintainer's tolerance of
  4 s, two of `watch.sh`'s polls ("within N s" to N + 4 s, "N s" to N plus or minus 4 s), and to
  its order (after the event, inside the window watched), the recorded run's time beside it. On the
  record against itself, 14 of 14 hold.

**What was measured** (`scripts\probe\h4.py`; its output `scripts\probe\recorded\h4-1.txt` and
`h4-2.txt`, the step logs under `h4-logs\`), before a batch rested on it:

1. **The desktop's writer.** The old `mksnew.sh` and `deskstep.sh` ran the Windows probe from
   inside WSL through its interop, its files named by `wslpath -w`, which 17.3 found unusable on
   this machine: `wsl.exe` under a basic user token answered "Failed to translate" for a Windows
   working directory. From a `wsl.exe` started under a basic user token with a working directory
   inside WSL, as every run here starts, and from Python under `su`, the session's own context, the
   interop ran the probe's `newsync` and `deskstep` a, b and c in 0.6 to 0.7 s each; Ubuntu's mono
   6.8 ran the same probe in 0.4 to 0.6 s, and every file either way wrote read back the same line
   for line, the dump's first line, the file's own hash, set aside. **The interop is taken**: it is
   the record's own way, the measurements' scripts and the probe unchanged, the Windows build that
   wrote the record's SNEW and turns running on Windows; the probe is staged into WSL and run from
   there, so nothing crosses `/mnt/c`, and the run makes it executable, which a copy through
   `\\wsl.localhost\` is not. As a case's host step beside the session, `deskstep.sh` a took 0.7 and
   0.8 s and `mksnew-bg.sh`, its pull of the cache, `newsync` and its put, 1.3 and 1.8 s. The first
   run wrote step a over a SNEW, which then held KG3 twice, and the program refused to open it
   ("Database is corrupt: Duplicate IDs found"): a defect of the probe's order, no case's, whose
   turns never add the same entry twice; the second run takes them the other way.
2. **Preferences B.** Written before the first start, B stood after the change log was answered,
   with the program's own `LastInfoVersion` beside it; the snapshot loaded, the start screen was in
   front and `prefs.sh` read the five keys as written.
3. **The session across the device's states**, on state `a` with SOLD open over WebDAV, twice:
   after HOME (the launcher in front), the screen off (`mWakefulness=Asleep`), the program's process
   killed (SIGKILL; Android started it again at once, a new process at the password screen) and
   `force-stop` (no process), the session answered in 0.03 to 0.12 s, no new session needed. Back by
   the launcher, by WAKEUP and `wm dismiss-keyguard`, and at the restarted password screen, the next
   screen was found 0.6 to 6.6 s after the first press back, and the database was open again 10.2 s
   after it once killed and 16.4 s once stopped.
4. **k.py's `appendpw` on Keepass2Android's password field**, which the second save needs: the
   field took the focus and held its 6 characters and the 6 typed, twice.
5. **The observers beside the session**: `watch.sh` for 6 s, `notif.sh` and `devstate.sh` through
   the `host` step took 7.2 s, the session answering after them.
6. **SFTP**: rclone's `serve sftp` started beside its WebDAV server generated its three key pairs
   into the work directory's `server\sftp-cache\` and listened on 2022, and the device reached it
   (`SSH-2.0-rclone/v1.68.2`). The program's opening over SFTP from state `a`, as the cases press
   it, took 58.6 s: "Enter SFTP login data:", then the record's two questions word for word but
   the new server's fingerprint, "The authenticity of host '[10.0.2.2]:2022' can't be
   established..." and ".../known_hosts does not exist. Are you sure you want to create it?", each
   answered Yes, and the database open.

**The gate after this stage's harness**: section 17's batch and K1's, as in 18.11
(`scripts\recorded\h4-gate\`, 2026-12-07 02:27 to 03:19 UTC, the boot and two states 2.2 minutes):
all 48 cases ended, the emulator ending in none of their loads. Section 17's ten in 10.6 minutes,
their files read as the record (14 of 14 blocks) and their questions as the record (10 of 10); K1's
38 in 38.9 minutes, held as in 18.11: files 18 of 18 and 85 of 85, questions 8 of 8 and 30 of 30,
screens 8 of 8 and 30 of 30, `tables.py` the same 65 claims and `overwrite.py` 75 of 117. The
changes after it touch no step either batch takes but the waits and checks, which log in k.py's
words only where a case carries FLOW, as no case of the two does.

**The runs.** Kept under `scripts\recorded\k2a-bg\`, five sessions in a row, the emulator
ending in none of their loads:

1. K4 (`run.log`, 03:20 to 04:17 UTC, the boot and the states `b` and `a` 2.3 minutes): 14 of 14
   ended, in 54.8 minutes.
2. K5 and K6 (`run-k56.log`, 04:17 to 04:59): 6 of 8 ended, in 38.2 minutes. The first case 4 run
   stopped in the opening at a stale element, the session's typing of the WebDAV user meeting the
   dialog laid out again, the harness's; adv-r1 crashed at "Synchronize database..." (below) and
   stopped at its look, the program gone (`adv-r1.log.crashed`).
3. E8's state five times more (`run-crash.log`, 04:59 to 05:24): 5 of 5 ended, the program
   crashing in bg-d-amcon-r4.
4. The two cases again (`run-again.log`, 05:25 to 05:49): case 4 ended; adv-r1 crashed again at
   the same press. State c with the setting on twice more, for what the restart shows at the kill:
   both ended.
5. The alternating turns three times more (`run-advmore.log`, 05:51 to 06:04): adv-r2 stopped at
   the same stale element in the opening, adv-r3 crashed at turn 2, adv-r4 ended.

**The proof, per row** (the inventory's rows). The cases were laid out as a single fresh record,
`k2a-bg\record\` (the background measurement's part below `k2a-background\`, the synchronize
measurement's below `k2a-synchronize\`), each tag's latest run, every database left out, read back
with the families' scripts, `expect.sh` made over it, and held to the record, the comparisons and
checks beside it; the record's byte-for-byte files named in `same.sha256`. The runs of a tag the
record does not have, or whose outcome is another recorded run's, were each laid out alone and held
to the recorded run of their outcome with `--tag` (`k2a-bg\tags\`).

- **Files**: every dump, diff and verdict line by `compare_dumps.py`, with `--reads` and without it
  alike: the synchronize measurement's part 169 of 169, KeePass's own Synchronize of the four
  both-changed runs among them; the background measurement's 441 of 454, KeePass's Synchronize of
  adv-r1 and the SFTP case 4 among them. The 13 are bg-d-amcon-r1's, whose recorded run crashed as
  its upload ended and made no second save, where the run here did not crash and made it: held to
  the record's r2, which did not crash, 28 of 28.
- **Questions**: `compare_dialogs.py --all`, 6 of 6 and 15 of 16 logs, every dialog's words and
  every wait in order, the SFTP questions with the fingerprint set aside. The 16th is
  bg-d-amcon-r1's again, its last wait for the group list there where the crashed record's was not.
- **Screens**: `compare_screens.py`, 6 of 6 and 11 of 16 logs. Of the five: bg-d-amcon-r1's, the
  crash's (the launcher and no process in the record's); the two SFTP opening's login dialogs, which
  list the password field's dots, as many as the run's invented password has characters, 24 here and
  19 in the record (with `--aside sftp_password`, the same); adv-r1's last listing, taken after its
  crash, where the record's showed the group list (adv-r4's, the run that ended, every listing the
  record's); and bg-c-amcon-r1's first device line after the kill (below).
- **The times**: `compare_times.py`, 13 of 14 within their bounds (below).

| Row | Case, runs | Files | Questions | Screens | The checks' claims | Legacy s | Fast s |
| --- | --- | --- | --- | --- | --- | --- | --- |
| E1 | `bg-off` a, 1 | 9 dumps, 18 diffs, 9 verdicts | 2 dialogs, 5 waits | 7 listings, 2 prefs, 4 device, 8 notif | `k2a_background.py` 2's a-off 6 of 7, the 7th the dialog 45.7 s after the thaw where the claim has 49 | 374 | 240 |
| E2 | `bg-on` a, 1 | the same | 1 dialog, 3 waits | 6 listings, 3 checks, 4 prefs | a-on 7 of 7 | 428 | 275 |
| E3 | `bg-off` b, 1 | the same | 2 dialogs, 4 waits | 6 listings, 9 notif | b-off 7 of 7 | 446 | 254 |
| E4 | `bg-on` b, 2 | the same each | 1 dialog, 2 waits each | 4 listings, 3 checks each | b-on 7 of 7 | 420, 390 | 246, 265 |
| E5 | `bg-off` c, 1 | the same | 2 dialogs, 6 waits | 7 listings | c-off 6 of 7, `2-c-off-kill` known | 439 | 279 |
| E6 | `bg-on` c, 1 (+2) | the same; r2, r3 the record's r1's | 1 dialog, 4 waits | 5 listings; the first device line after the kill (below) | c-on 6 of 8, `2-c-on-within-4` known, `2-c-on-started` that line | 426 | 285 (295, 276) |
| E7 | `bg-off` d, 1 | the same | 2 dialogs, 4 waits | 6 listings | d-off 7 of 7 | 384 | 254 |
| E8 | `bg-on` d, 3 (+5) | r2, r3 as recorded; r1 and r4 to r8 the record's r2's | r2, r3 the same; r1 the old return flow's | r1 the run that did not crash | d-on 8 of 13: the crash came in r4, not in r1 (below) | 407, 383, 400 | 267, 259, 269 (313, 278, 263, 250, 275) |
| E9 | `cancel-a`, 1 | 7 dumps | 2 dialogs, 3 waits | 6 listings | 3's case A 5 of 5 | 270 | 157 |
| E10 | `cancel-b`, 1 | 5 dumps | 2 dialogs, 2 waits | 6 listings | case B 5 of 5 | 243 | 145 |
| C12 | `sy-s5-b`, 1 | 3 dumps | the question 4 s after Save, "Yes, merge" | 2 listings | `k2a_synchronize.py` 3-5-B 4 of 5, `3-5-B-showed` reading the attempt not counted | 193 | 94 |
| C6 | `sy-s4` merge, 2 | 8 dumps, `keepass-sync\` each | at "Synchronize cache copy with source", none at "Synchronize database..." | 9 listings each | 2-4-merge 5 of 5 | 538, 544 | 349, 356 |
| C7 | `sy-s4` overwrite, 1 | the same | the same, "No, overwrite" | 9 | 2-4-overwrite 5 of 5 | 542 | 335 |
| C8 | `sy-s4b`, 1 | 6 dumps, `keepass-sync\` | at "Synchronize database..." only | 6 | 2-4b 5 of 5 | 454 | 261 |
| C9 | `sy-s4-b`, 1 | 8 dumps, `keepass-sync\` | as C6 | 9 | 2-4-B 5 of 5 | 558 | 353 |
| E11 | `adv`, 2 (+3) | 23 dumps, `keepass-sync\`, `expect-adv-r1.txt`; adv-r4 70 of 70 | no dialog, 5 waits | 4 listings; adv-r4's every listing | 4's turns 20 of 22, items 11 of 11, its runs over adv-r4 | 625 | 426, 419 crashed; 443 |
| E12 | `sftp-s2`, 1 | 3 dumps | the login, the two host key questions | 8 listings, the password's dots | 5's case 2 4 of 4 | 240 | 161 |
| E13 | `sftp-s4`, 1 | 8 dumps, `keepass-sync\`, `expect-sftp-s4-merge-r1.txt` | as E12, then as C6 | 12 listings, the same | case 4 4 of 4; `5-keepass`, `5-open` | 586 | 349 |

**The times against their bounds**, `compare_times.py` over the record's tags, the recorded run's
time beside each: every merge with the setting on within 3 s of the thaw in states a and b (2.3 to
2.4 s, recorded 2.3 to 2.5), within 5 s in state d (2.3 and 2.4 s, recorded 2.3 to 4.5, and E8's
five more 2.3 to 2.5), within 5 s of the press on Unlock in state c (4.7 s as recorded, the extra
two 4.8); "User interaction required" within 3 s of the thaw in state b and 2 s in state d (0.2 s
each, recorded 0.2 and 2.4); the second save on the server within 3 s of reaching the cache (2.3
and 2.4 s, recorded 2.2 to 2.3); "Merge changes?" at the first look after the thaw, 45.7 s where
the paper has 49 and the record 48.6, inside the bound; each change after its event and inside its
window. **The miss**: turn 2 of the alternating turns, merged by the first look, which came 23.7 s
after the press on Save in adv-r1 and adv-r4 alike, where the paper has 29 s and the record 29.2,
held to 25 to 33 s: the merge came before the first look in both, which this harness takes 5.5 s
sooner, its steps from Save to the watch taking no screen dump each. As ruled, the paper is not
changed.

**The crashes**, each held by the outcome every run shares, the crashed case repeated, the device
log's fatal exceptions kept for every case:

- **E8's, state d with the setting on.** The record's first run of the state crashed as the upload
  ended, its device log not carried. The state ran eight times here: the record's three tags in K4
  and five more. It crashed in bg-d-amcon-r4 alone: the device log holds
  `keepass2android.DuplicateUuidsException: Same UUID for entries 'KPG grant 1' and 'KPG grant 1'.`
  from `Database.PopulateGlobals` through `Database.UpdateGlobals` and `SaveDb.<MergeAndFinish>`,
  then `FATAL EXCEPTION: main` and the process dead, between the two `watch` lines around the
  merge; the paper's own words for the record's crash. Its step log shows what the record's
  crashed run showed, no process at `unattended` and the launcher on return, and then its return
  flow's `ifnot` started the program again, a line the record's crashed run did not have. So
  **1 crash in 8 runs** of the state here, 1 in 3 in the record, and 1 in the 12 runs with the
  setting on here (14 with state c's two more) against 1 in 7. In every run, crashed or not, the
  server's file and the cache were the same merge within 3 s of the thaw: r4 held to the record's
  r2 is 24 of 28 files, the 4 its local backup, which the program started again rewrote as the
  merge where r2's kept SOLD; r1 and r5 to r8, 28 of 28 each, and their questions and screens the
  record's r2's, r1's waits apart, its return flow the old form.
- **The alternating turns' (E11)**, which the record did not meet, the same race: in adv-r1 twice,
  0.05 s after the press on "Synchronize database...", `DuplicateUuidsException: Same UUID for
  entries 'phone-new' and 'phone-new'.` by the same `SaveDb.<MergeAndFinish>` and `UpdateGlobals`;
  in adv-r3, 4.5 s after the press on Save at turn 2, as the background merge ended, the same
  exception for 'KPG grant 1'; adv-r4 ended with no crash, but met the same exception for
  'phone-new' at the press on "Synchronize database...", in `SynchronizeCachedDatabase.Run()`,
  caught and logged by the program and not fatal (`k2a-bg\logs\k2a-sy\adv-r4.logcat.txt`, line 1).
  **3 crashes in the 4 runs that passed the opening, and the exception in all 4.** In the two
  crashed at the last press, the server's file and the cache were the same merge, written before
  the crash, and every file before it the record's; adv-r4, held to the record's adv-r1, is 70 of
  70 files, its questions and its listings the record's. Whether the pace of these runs, about half
  the record's (18.13), is what brings the exception was not measured.
- **Keepass2Android's crash at "Synchronize cache copy with source"** (18.5): met in none of the
  six runs that pressed it (case 4's four, 4 B's, the SFTP case 4's), nor in the gate's eight.
- **State c's restart**: after the kill, the first device line named the program's start screen,
  `FileSelectActivity`, in two of the three runs with the setting on here, `PasswordActivity` in the
  third and in the run with the setting off, as in both of the record's; the next line, 45 s
  later, `PasswordActivity` in every run, a new process at once in every run. The record's single
  run of each cannot show whether the first screen varies; here it does, and nothing after it
  differs: r2 and r3 held to the record's r1 are 28 of 28 files and their questions the record's.

**The checks**, pointed at the fresh record with `--root`:

- **`k2a_background.py`**: 129 of 154, and 130 with adv-r4, the run of the alternating turns that
  ended, read as adv-r1 (a scratch reading, `k2a-bg\adv-reading\`, its file, verdicts and
  `expect.sh` made again). Every claim of the ported rows holds but these:
  - **known on the record too**: `1-installed`, `1-no-wipe`, `2-d-on-crash-log`, `2-c-off-kill`
    (the kill 6.6 s after the editor closed, where the claim has 2 s and the record 10.9) and
    `2-c-on-within-4` (4.7 s, as on the record);
  - **E8's crash in another run**: `2-d-on-return`, `2-d-on-left`, `2-d-on-crash`,
    `2-d-on-return-flows` and `7-crash-once` read the crash in bg-d-amcon-r1, which here ran to its
    second save, the crash coming in r4;
  - **state c's first screen after the kill**: `2-state-c` and `2-c-on-started`, FileSelectActivity
    in bg-c-amcon-r1;
  - **the times the claims hold to the second**: `2-a-off-asked` (45.7 s where the claim has 49,
    inside the maintainer's bound) and `4-turn-2-server` (23.7 s where it has 29, the miss above);
  - **the observer**: `4-turn-4-done` and `8-offline` read the turns' events for the entry's
    notification and the program's window alone; the events step, which sees what came before
    `events.sh` was connected (18.9), adds the save's progress window "Working…", and once a
    window with no package focused for a poll;
  - **how the record was made**: `1-version` and `1-device-log` read the attempts not counted too,
    `1-booted` the record's emulator log, `1-webdav` its three starts of rclone, `1-sftp` the key
    pairs its server generated (here the probe's server made them and the runs' reused them),
    `1-counted`, `1-batches` and `1-not-counted` its batch summaries and attempts;
  - with the crashed adv-r1, `4-runs`, its flow having ended in the crash.
- **`k2a_synchronize.py`**: over this record alone 81 of 204, the rows here; read as a single record
  with 18.9's (`k2a-device-4\record\`, K2's and K3's runs, a union not carried, its check
  `k2a_synchronize-union.txt`), **201 of 204**: every row of section 12 ported and held, case 4's,
  4b's and 4 B's 5 of 5 each, the four columns of table 5 for cases 4 and 5 (10 of 10 each),
  `2-real-merge`, `2-cache-is-server`, `7-loss` and `7-kdbx-4.0`, the counts of `1.3-counts` among
  them. The three that do not hold are `4-9-sequence`, the check's own known exception,
  `1.3-not-counted`, the record's attempts, and `3-5-B-showed`, which reads 5 B's attempt not
  counted; 5 B's own run showed the question 4 s after Save, as the paper has it.

**Repeats as recorded.** Every counted run of these rows ran here, in the record's order and with
its repeats; the first case 4 run, stopped by the harness, ran again and ended, and adv-r1 ran
twice, crashing both times, and three times more under tags of its own. E8's state five times more
and state c's twice more, as above. The attempts not counted (the two SFTP runs that met the second
host key question) are the flow's defect and were not ported.

**Time.** The legacy runs of these rows took 154.8 minutes, the fast cases 98.3: K4 86.7 and 54.8,
K5 54.4 and 35.0 (with adv-r4, the run of the alternating turns that ended; its crashed runs took
426 and 419 s), K6 13.8 and 8.5. A session's boot and states took 1.8 to 3.5 minutes. The cases
keep the measurement's own windows, which are most of each run (45 s unattended, 30 s with the
question left, 20 s after the return and after the unlock, 30 s after the second save, 60 s with
the server back, the 8 and 15 s of events), and each opens its file over WebDAV through the login
dialog and the program's browser, about 35 s. A case of the background measurement took 240 to
285 s where the legacy runs took 374 to 446, case 4 335 to 356 where they took 538 to 558.

**What the inventory had otherwise.**

- **WSL's interop is usable here** (C.5 item 1, E.5 item 4, G9): 17.3's failure was a Windows
  working directory under a basic user token, which no run here has, so the record's own
  `mksnew.sh` and `deskstep.sh` run unchanged, where the inventory weighed a hand-off directory or a
  build for WSL.
- **State d's return flow ran in two forms**: its `ifnot` was added after the main batch, so E7's
  run and E8's first ran without it, where the inventory gave E7 the `ifnot` too.
- **The checks read k.py's words, not only its step lines**: the background check reads every
  wait's answer as `'Merge.changes' is there: ...`, a check as `'^Synchronize.in.background'
  checked=...`, a press as `tapped (x, y) 'Unlock'` and the first line as `run-sy.sh`'s, so the
  cases write those, where the inventory (G14 c) weighed a reader of the fast form in the check.
- **The background measurement's `k2a-setting.flow` is not section 12's**: it checks "Synchronize
  in background" before the scroll.
- **The session needed nothing across the device's states** (G10): it answered after HOME, the
  screen off, the kill and the stop, measured.
- **E8's crash is not E8's alone**: the same race ended the program in the alternating turns three
  times in four, at the last synchronization and at turn 2, which the record did not meet; and the
  crash came in E8's state 1 time in 8, as the record's 1 in 3 could not tell.
- **The whole synchronize measurement is ported**: with K2 and K3 of 18.9, its check holds 201 of
  204 over the union, where the inventory left 1.3-counts as a claim of the record alone.
- **The fast time**: K4 estimated at 47 minutes took 54.8, K5 estimated at 20 took 35.0 and K6
  estimated at 6 took 8.5: the measurement's own windows are most of each case, and the WebDAV and
  SFTP openings about 35 and 50 s.

### 18.13 The proof tooling, after an adversarial read

<!-- cspell:ignore reread refill fnmatch unrecorded mexpect kpPD Uuids nocheck tapb tapxy tapor -->
<!-- cspell:ignore appendpw devsaved fabAddNewEntry amcon amcoff typepw logcat klass -->

On 2026-12-07 an adversarial read of the port (4 findings high, 10 medium, 11 low, H1 to H4, M1 to
M10 and L1 to L11 below) attacked the claim "every legacy case is ported to the fast harness and
proven against its record". This part takes on the findings that are the tooling's: each re-checked
against the files it cites, the tools changed, the changes proved on the record and on copies of
kept fresh records with one thing changed, and every kept fresh record read again. Nothing ran on
the emulator. The findings that change what a case does on the emulator are the next stage's, which
runs every batch again on what is built here.

**The findings, re-checked.** None was refuted.

| Finding | Re-checked against | Taken on here |
| --- | --- | --- |
| H1, the comparisons cannot see an absence | `compare_dumps.py`, `compare_dialogs.py` and `compare_screens.py` walked the fresh side only; `steps.py`'s `adb` and `pull` steps never failed | yes: every comparison both ways, under a scope |
| H2, step 8 and item 8 never made over a fresh record | the kept records' `sync\`; `console.sh` called no `item8.sh` | yes: both made, over the source harness's files and over K1's own |
| H3, E11's proof run met the exception | `k2a-bg\logs\k2a-sy\adv-r4.logcat.txt` line 1, `DuplicateUuidsException` caught in `SynchronizeCachedDatabase.Run()` | no, the next stage's (the pace); 18.12 corrected |
| H4, the classes by the file alone | `compare_classes.py`'s `klass` and `ok` | yes: a run must show its class |
| M1, KeePassDX's "modified" set aside in X3 and X4 | the record's listings: plus10 r1 and r2 without the image, plus5, plus60, plus11, the background plus60 pair with it, each pair alike | no, the next stage's |
| M2, waits for the write and the open in place of the old sleeps | the substitution table below: 48 steps of 46 case runs, and 78 case runs with the open waited 120 s | named in that table; the next stage's |
| M3, `old_lines.py` holds the labels | `old_lines.py` | yes |
| M4, the harness changed after the runs | `git log`: `e31b7025` at 23:05 UTC after X1, X2, X5 and X6 (to 20:31 UTC), `390dd312`, `33f45cba`, `81b902d9` and `e1a7c051` 01:21 to 02:23 UTC after X3, X4 and R1 (to 01:01 UTC) | no, the next stage runs every batch again |
| M5, the write-protected opening | no case names `kpdx-ro` | no, the next stage's |
| M6, touch and hold at 1.5 s for every program | `run.py`'s `prep_dx` and `prep_kpd` | no, the next stage's |
| M7, the time mask | `compare_dumps.py`'s `Mask.times` | yes |
| M8, two claims half ported | `3-5-B-showed` on the union record; E8's five claims on `k2a-bg` | no, the next stage's |
| M9, an earlier run's pulled file | `run.py` at `fa572c0d` | yes |
| M10, the starting state of sections 12 and 16 | `scripts\run-sy.sh` and its background copy (in git at `b2c202f4`): `pm clear` alone; `run.py`'s `prep` | no, the next stage's |
| L1, the stale kept comparison | `kpdx-3\compare-dumps-first-intended.txt`, 30 of 100 | rebuilt: 100 of 100 |
| L2, readings not kept | as listed | in part: the re-read and the proofs carried, their outputs kept |
| L3, two checks weakened | `cancel_showed`, `RUN_DAY` | the first held to the save's own day; the second's reach stated |
| L4, `compare_times.py` cannot tell runs apart | a swap, below | its reach stated and proved |
| L5, the claim sets read by eye | the gate's paragraphs | yes: `claims.py`, the gate's lists |
| L6, steps that cannot fail | `append` with `*`; the events step | yes |
| L7, state c's kill sooner | the step logs: 12.9 to 13.6 s after Save here, 19.8 to 21.7 s in the record | stated; the next stage's (the pace) |
| L8, the 13 source rows' claims | `tables.py` over no fresh record | yes: over the source harness's files |
| L9, attempts no case reproduces | `6.3-pair`, `1-not-counted` | the next stage's |
| L10, latent harness defects | `steps.py`, `layout.py`, `run.py` | yes, each |
| L11, the tags probe stopped at Unlock | `scripts\probe\recorded\h3b-logs\dx-tags.log` line 215 | stated: 18.11's "G's notes and tags" measured the notes; D11's conclusion rests on the case |

**What is missing (H1).** Every comparison holds a fresh record to the record in both directions:
a recorded dump, diff, verdict file, verdict key, step 8 label, step log or reading block with no
fresh counterpart is a failure, printed `MISSING`, and so is a fresh file or log with no record,
printed `NO RECORD`, unless named as something the record never kept. What a
fresh record is meant to hold is its **scope**, `scripts\scope.py`: a file of `expect <glob>` and
`key <file>:<glob>` lines for the recorded paths and verdict keys, made from the batch files (each
case's run directory, step log, verdict keys and way back, where `layout.py` lays them), with by
hand the console steps' labels and the named exceptions, `not <glob> <why>` and
`unrecorded <glob> <why>`, each printed with its reason when met. The scopes of every batch and
console step are kept in `scripts\scopes\`; `compare_dumps.py`, `compare_dialogs.py --all` and
`compare_screens.py` read any number of them (`--scope`), and with none every recorded file of the
part compared is expected. `compare_read.py` expects the blocks of the batch it is given
(`--batch`), and `compare_times.py` the runs the record holds. The harness's `adb`, `raw` and
`pull` steps fail where they leave nothing a case expects: a pull with no file, a push adb did not
answer as pushed, a `sha256sum` with no hash; and a case's own pull at its end fails the case when
the device's files, the opened file among them (or the server's file and the cache), are not all
in its work directory (`run.py`). The named exceptions are those of the record: the 210 files of
X3's and X4's runs and way back that the record never kept (19 overwrite run directories, the two
refusals', the way back of chains C2, G2 and M and of the four lock and autosave-off runs), the
menus case's file, and the chain verdicts of `final-verdicts.sh`, which `console.sh` does not write.

Proved by `scripts\probe\proofs.py` (output `scripts\probe\recorded\proofs.txt`, 45 of 45 as they
must): each comparison on a kept record as it holds, then on a copy with one thing taken away or
added, each of which fails: a dump, a diff, a step 8 label (10 files), a fresh dump with no record,
a step log (by the dialogs and by the screens), a dialog of a log (the dialogs fail, the screens
hold), a listing of a log (the other way), a verdict key, a block of a reading, a run of the
background measurement's times.

**Step 8 and item 8 over fresh records (H2).** `console.sh` makes item 8 as it makes step 8: over
the first measurement's files the fresh record's `runs\` holds, `item8.sh` passing over a file
it lacks as `sync-all.sh` passes over a label, its labels' text and its inputs' dumps into the
fresh record's `keepassdx\`. The ruling put step 8's inputs on the source harness's files for
Keepass2Android and KeePassDX and the emulator's for KeePassDroid (inventory Q14), and item 8 reads
the same files: `scripts\source_work.py` lays the source harness's files of the first measurement's
30 cells (`calibrate.py k2a kpdx`, run again: k2a and kpdx 33 of 34 agreeing as before) out as a
fast run's work directory, each base they opened held by its dump to `run.ps1`'s, beside
KeePassDroid's 9 runs of section 5 from the kept KeePassDroid run (`kpdx-6`), and `layout.py --dump`
and `console.sh` read them as an emulator run: 20 step 8 labels in 49 s, 10 item 8 labels in 41 s.
Kept as `scripts\recorded\source-1\` (no database; 37 files the record's byte for byte, named in its
`same.sha256`). Over it:

- **the files**: 296 of 298 against the record with the moments held by their order alone (the
  harness makes a case's every change in one moment, below), the two others A-D09's attempt, made as
  meant and held to the intended record in `kpdx-6`'s reading (58 of 58); item 8's 154 files 154 of
  154;
- **`tables.py`**: 377 of 388, every claim of section 5's file tables among them: the 18 of H2
  (5.1's 14, and 5.3's `save-argon` and `delete`) and L8's 111 of the 13 rows the source harness
  alone covers. The 11 that do not: the claims about how the record was made (`1.3-memprot`,
  `1.5-counted`, `1.5-k2a-password`, `6-attempts`), the four read off a screen, which the source
  harness does not have (`2.1-step5`, `6-kpdx-notes`, `6-k2a-dialog`, `1.4-merge-question`), `3.3`,
  superseded, and `5.3-merge-fromPC-with-C-phone` and `-with-P-phone`, not holding on the record
  either. The KeePassDX cell `first-edit-e1` makes the record's accident, the title edited (L8), so
  its step 8 label holds against the record; the intended edit's label is `kpdx-3`'s;
- **`keepassdx.py`**: item 8's 11 claims (`9-*`), 11 of 11.

A-K10's and A-K11's `5.1-merge-*` read step 8's labels of their own merges as well: made over
`k2a-device-4`'s first part, its 9 databases put back from the work copy its run left in the
scratchpad, each held to the hash its kept dump's first line names. The 4 labels and item 8's 2
over K1's rename and delete are kept in `k2a-device-4\record\` (`console.txt`, `refill.txt`):
58 of 58 files of the first measurement's part, 34 of 34 of item 8's, and `tables.py` holds 74
claims where it held 65: the eight `5.1-merge-*` and `5-inputs`; `keepassdx.py` holds
`9-k2a-rename-g` and `9-k2a-delete`. Two check changes, each neutral on the record: `keepassdx.py`
reads `9-inputs`' first measurement beside the part it is given, and a part holding only console
steps reads the days of the part beside it.

**The classes by their signs (H4).** `compare_classes.py` holds each run's class by its step log
as well as by its file, from the first wait for the write on. A run that never ended must show the
file unchanged at the last look, KeePassDX's progress dialog in every listing, and its CPU above
50 % in every sample (the record's busy samples read 92 to 191 %, KeePassDX with nothing to do
10 %, 18.10); a fresh run, which the bounded watch or the hang flow samples, at 15, 60 and 150 s
each. A run that ended must show the write and no progress dialog. Proved: the record held to
itself, 11 of 11 by the signs its flows took; `kpdx-3` as kept, 11 of 11; and on copies, each
failing: a never-ended and an ended run's step logs exchanged, their run directories exchanged, a
never-ended run's sample at 60 s taken away, its CPU samples set to 10 %.

**The moments (M7).** `compare_dumps.py` holds what its mask sets aside: the lines paired by their
masked text, each fresh moment set beside the recorded moment at its place, any two moments must
come in the same order in both files, and two equal in one file may be at most 1 s apart in the
other (`--near`). So a time in the wrong zone, moved against the others, or two history versions
exchanged differ, and the run's own moment does not: proved on a copy of `kpdx-3`'s first part (a
moment moved by an hour, by a day: each fails; every moment moved by the same hour: holds) and of
chain E's last file (two of E1's history versions exchanged: fails), each holding with the moments
set aside as before (`--moments any`). The moments numbered by their order and equality within the
file, the first form asked for, were built first and measured on the kept records, and they fail
where nothing changed but the pace. Numbered by equality to the second, 91 files of `kpdx-7` and 4
of `kpdx-6` that held before failed, each a pair of moments a second apart in a run and in the
same second in the other; numbered with moments within 1 s of each other counted as a single
moment, 4 files of `kpdx-7` (chain C2, KeePassDX's access of KG 2 s after the copy's save in the
record and 1 s here) and 102 of `k2a-bg` (access times a second apart in a run and two in the
other) failed instead. Held pairwise, as built, every kept record reads as before (the table
below); with equality to the second (`--near 0`, each reading's `-near0`), 90 more files of
`kpdx-7` fail, for that reason alone, and none of another record. The source harness makes every
change of a case in a single moment, where the emulator took seconds between them, so its files are
read with the order alone (`--near` past any distance): with equality, 100 of its 298 files fail,
for that reason alone.

**What each step does (M3).** `scripts\probe\old_lines.py` holds every step that carries an old line
to the line's `k.py` command: its kind (a `k.py` command may become the kinds `KINDS` names), its
target (a name among those the command's pattern names, an id, a text or a description, read as
letters and digits) and its numbers. A step unlike its line in any of the three, and a step with no
old line between steps that carry theirs, must be a named substitution; any other fails. Over every
batch but section 17's and the crash batches (`scripts\probe\recorded\old-lines-steps.txt`): 177 of
179 cases, the two others B-6d's attempts, short of the press that landed on no line, as before
(18.9). The substitutions, as it prints them:

| Substitution | Named in | Steps | Case runs |
| --- | --- | --- | --- |
| a fixed sleep after a save waits for the file written | RUN.md 18.4 | 48 | 46 |
| the wait for the open bounded at 120 s | RUN.md 18.13 (M2) | 78 | 78 |
| the wait for the write bounded at 150 s, or its own seconds, watched | RUN.md 18.10 | 16 | 16 |
| KeePassDroid's bottom button pressed as the element, the old place kept | RUN.md 18.11 | 4 | 3 |
| a text appended by keys typed whole, its value known | RUN.md 18.8, 18.9 | 52 | 31 |
| KeePassDX's title typed by keys at its end, the field holding the focus | RUN.md 18.10 | 29 | 29 |
| a row of the settings pressed by its title, where k.py's tapb pressed it | RUN.md 18.9 | 14 | 14 |
| events.sh read by the events step | RUN.md 18.9 | 53 | 26 |
| the file pressed in the picker, where k.py walked its list by keys | RUN.md 18.10 | 79 | 79 |
| Keepass2Android's Add entry pressed by its text, where k.py pressed its id fabAddNewEntry | RUN.md 18.4 | 46 | 46 |
| an assert of a text no screen holds, the attempt's failure, a fail | RUN.md 18.9 | 4 | 4 |
| a pause of 2.5 s between a dialog and the listing after it (a step with no old line) | RUN.md 18.8 | 161 | 55 |
| the file marked before the merge, for the bounded watch (a step with no old line) | RUN.md 18.10 | 9 | 9 |
| the bounded watch after a merge the old flow waited a fixed time for (a step with no old line) | RUN.md 18.10 | 2 | 2 |
| KeePassDX stopped before autosave is turned off (a step with no old line) | RUN.md 18.11 | 2 | 2 |

The wait for the open at 120 s, where the old flows waited 60 or 90 s, was unnamed until this table
(M2). Proved on single steps: a press on another answer, a long press made a tap, a wait with other
seconds, the open's wait at a bound no substitution names and a pause no substitution names each
fail, a step as its line and a named substitution each hold. The first measurement's cases of K1
and section 17's carry no old lines and are not held by the probe: they were held to their flows by
hand (18.4, 18.8).

**The harness (M9, L6, L10).** A case takes away an earlier run's pulled file of its tag and its
manifest lines as it starts (M9), so a case that leaves no file leaves none for the gate's reading,
which then misses its block. `append` with `*` fails where the field holds what it held before;
the events step writes how many of its polls read no page source and fails where none did (L6).
`waitchange`, `mark` and `devsaved` read an answer with no hash as no hash, never as a change;
`layout.py` replaces a tag's directory laid out again and does not append a run's server log a
second time; a stale element is made again once for the steps that find and then press, type or
read; `tapor` fails where its element never shows, pressing at the old place only for an element
with no bounds; a run that drives Keepass2Android alone holds its APK to the pin; the run's log
names the emulator's version (L10). None of these acts on a kept run; the next stage's runs are
their first.

**The claims expected not to hold (L5).** `scripts\claims.py` holds a check's output to a list of
the claims expected not to hold on that record, each glob with why, and fails on a claim not listed
and on a listed claim that holds. The gate's K1 lists are `scripts\expect\k1-tables.txt` and
`k1-overwrite.txt`: on the three kept gate readings of K1 (`kpdx-1`, `kpdx-5`, `h4-gate`), 0
unexpected each. 18.8's record of K1 predates the old flows' lines, and 18 claims more do not hold
there (18.8), so the lists are not read over it.

**The checks (L3) and `compare_times.py`'s reach (L4).** `k2a_background.py`'s Cancel B reads "the
entry modified that day" as the device's own date at the save, its clock at +0100, where it took
the log's day or the day after; on the record it holds as before. `keepassdx.py`'s "moved to the
day of the run" reads the days the record's runs ran on, every run's alike: on `kpdx-7`, whose run
C ran past midnight, a time of either day holds for any of its runs. That is left as it stands,
stated here. `compare_times.py` holds each time to the paper's number with a tolerance of 4 s, not
to the recorded run's: two runs of the same kind exchanged whole, logs and files
(`bg-a-amcon-r1` and `bg-b-amcon-r1`), read as before, 13 of 14 and the turn-2 miss, where a
setting-off run's log in a setting-on run's place makes 3 misses; within its tolerance "within 2 s"
holds at 6 s. Its docstring states so.

**The re-read.** `scripts\reread.py` reads every kept fresh record again from the branch: each
copied into a scratch directory and filled, its parts held by every comparison under the scopes of
the batches it ran, its checks pointed at it, and each dumps reading again with equality to the
second (`-near0`). Its outputs are kept in `scripts\recorded\reread\` (`summary.txt`, a directory
per record). The record held to itself: every part's files, logs, classes and times the same (2980,
131, 386, 1674 and 455 files; 62, 48, 31, 121 and 19 logs; 11 of 11 runs; 14 of 14 times), and the
checks as before, as changed here (`tables.py` 386 of 388, `overwrite.py` 115 of 117,
`k2a_synchronize.py` 203 of 204, `keepassdx.py` 266 of 278, `k2a_background.py` 149 of 154). Against
18.8 to 18.12:

| Record | Reading | 18.8 to 18.12 | 18.13 |
| --- | --- | --- | --- |
| `k2a-device-2`, `kpdx-1`, `kpdx-5`, `h4-gate` (K1) | files, first and overwrite | 18 of 18, 85 of 85 | the same, 0 missing each; step 8 not expected over the gate's runs |
| | questions, screens | 8 of 8, 30 of 30 | the same, 0 missing |
| | `tables.py`, `overwrite.py` | 65; 57 (`k2a-device-2`) and 75 | the same; 0 unexpected against the K1 lists |
| `k2a-device-4` (K1 to K3) | files, first | 18 of 18 | 58 of 58, step 8's 4 labels made |
| | files, overwrite and synchronize | 110 of 110, 160 of 160 | the same, 0 missing |
| | item 8's files | none | 34 of 34 |
| | questions; screens | 8, 39, 15 all; 8, 34 of 39, 13 of 15 | the same |
| | `tables.py`, `overwrite.py`, `k2a_synchronize.py` | 65, 96, 129 | 74, 96, 129 |
| `kpdx-3` (X1, X2, X5, X6) | files, first; intended | 91 of 100; 100 of 100 | the same |
| | files, KeePassDX | 691 of 736 | the same, 0 missing |
| | questions; screens | 9 of 9, 39 of 40; 7 of 9, 32 of 40 | the same |
| | classes | 11 of 11 by the file | 11 of 11 by the file and the signs |
| | `tables.py`, `keepassdx.py` | 94, 52 | the same |
| `kpdx-6` (R1) | files, first; intended; overwrite | 56 of 58 and 2 with no record; 58; 13 of 13 | 56 of 58, the 2 named; 58 of 58; 13 of 13 |
| | `tables.py`, `overwrite.py` | 100, 12 | the same |
| `kpdx-7` (X3, X4) | files; intended | 755 and 778 of 989, 210 with no record | 755 and 778 of 779, the 210 named |
| | questions; screens | 43 of 43; 39 of 43 | the same |
| | `keepassdx.py` | 165 | the same |
| `k2a-bg` (K4 to K6) | files, background; synchronize | 441 of 454; 169 of 169 | the same, with `--reads` and without |
| | questions; screens | 15 of 16, 6 of 6; 11 of 16, 6 of 6 | the same; 13 of 16 with `--aside sftp_password` |
| | times | 13 of 14 | the same, 0 missing |
| | `k2a_background.py`, `k2a_synchronize.py` | 129, 80 | the same |
| `k2a-bg`, the tags' logs | questions, screens | as 18.12 | the same; their files were laid out in a scratch directory and not kept |
| section 17's readings | blocks | 14 of 14 in the six gates | the same with `--batch`; runs 1, 2, 3, 5 and 7 miss 4, 4, 2, 6 and 2 blocks of their failed cases |
| `source-1` | as above | none | as above |

**The stale kept file (L1).** `kpdx-3\compare-dumps-first-intended.txt` and its `-v` form are made
again with the comparison as it stands: 100 of 100, none missing.

**Left to the next stage**, each confirmed here: H3 (E11's pace and the exception in every run that
passed the opening), M1, M2 (the waits named in the table above), M4 (the harness not run on most
families), M5, M6,
M8, M10, L7 and L9.

**The gate's commands from here on.** Section 17's batch, as 18.4 has it, with the batch named to
the reading and the scope to the questions:

```powershell
uv run --no-project python -I -X utf8 spikes\storage\android\scripts\compare_read.py <files>\read.txt spikes\storage\android\k2a-store\recorded\read-main.txt spikes\storage\android\k2a-store\recorded\read-dav.txt --batch k2a-store.txt
uv run --no-project python -I -X utf8 spikes\storage\android\scripts\compare_dialogs.py <the run's out\runs> spikes\storage\android\k2a-store\recorded\logs --scope spikes\storage\android\scripts\scopes\k2a-store-store.txt
```

and a family's reading as `scripts\reread.py`'s recipes have it, each comparison with the scope
files of the batches the record ran and the checks held to their lists where a list is kept:

```powershell
uv run --no-project python -I -X utf8 spikes\storage\android\scripts\scope.py <family> <batch file>[:<tag regex>]... > <scope file>
uv run --no-project python -I -X utf8 spikes\storage\android\scripts\compare_dumps.py <fresh part> <recorded part> --scope <scope file>...
uv run --no-project python -I -X utf8 spikes\storage\android\scripts\claims.py <check output> spikes\storage\android\scripts\expect\<list>.txt
uv run --no-project python -I -X utf8 spikes\storage\android\scripts\reread.py <out> [<record>...]
uv run --no-project python -I -X utf8 spikes\storage\android\scripts\probe\proofs.py
```

(Since 18.16 `reread.py`'s `<out>` holds its outputs alone and both make their copies below a short
directory of their own; `proofs.py` takes no directory.)

**What these rest on.** The re-read, the proofs and the old lines' probe are carried with their
outputs (`scripts\recorded\reread\`, `scripts\probe\recorded\proofs.txt`, `old-lines-steps.txt`), so
each reading here can be made again from the branch. Still not carried (L2): 18.7's proofs, the
script behind `kpdx-3\screens-any-*.txt`, 18.8's K1-only readings and the union records of 18.11 and
18.12, whose outputs are kept.

### 18.14 The legacy conditions, and the final runs, part 1

<!-- cspell:ignore amcon amcoff hostkey typepwdx mfPD Uuids logcat devsaved sverdicts paced -->

On 2026-12-07 the harness was brought to the conditions each legacy record was made under, wherever
a condition can change what a case measures (the maintainer's ruling: faithful conditions), taking
on the findings 18.13 left: H3, M1, M2, M4, M5, M6, M8, M10, L7 and L9. Then the final runs of part
1 on the corrected harness, each batch held with 18.13's tools: K1, K2, K3 and R1, with the
write-protected opening beside them, and E11 and E8 at the record's pace, which measured whether
their crashes come at the record's rate. X1 to X6, K4 to K6 and the rest of section 16 are part 2's.

**The corrections.**

| Finding | What changed | Where |
| --- | --- | --- |
| H3, L7, the pace | a case whose outcome is a race inside the program waits before each step until as long has passed since its last paced step as passed in the record between the same two steps | `scripts\pace.py`, `steps.py`'s `pace`, PACE on the batch lines |
| M2, the fixed sleeps | the overwrite measurement's fixed sleeps after a save are fixed sleeps again; the first measurement's stay waits for the write, named in `old_lines.py`'s table for those flows alone; the waits for the open are the old flows' 60 and 90 s; the run scripts' 2 s before a device file's pull | `k2a_cases.py`, `kpd_cases.py`, `k2a_bg_cases.py`, `old_lines.py`, `run.py` |
| M6, touch and hold | Android's default, 0.4 s, in every legacy state; a long press held 1.2 s, as `k.py` held it; section 17's state keeps 1.5 s | `run.py`, `steps.py` |
| M10, the starting states | every legacy state leaves the program cleared and never started, the case's flow starting it as the run scripts' flows did; the states of sections 12 and 16 are `pm clear` and the preferences alone, no access allowed and no picker opened | `run.py`'s `HOW` and `not_started`, every open flow's first lines in the cases |
| M1, the listing's moment | a 2.5 s pause before KeePassDX's listing after the write, as 18.8 paused K1's; nothing set aside where the record does not vary (R1's; X3's and X4's runs vary there all the same, 18.15) | `kpdx_cases.py`'s `saved_list`, `reread.py`'s recipes |
| M5, the write-protected opening | ported as its first attempt ran it, `ro-r1-a1`, the password typed and the mode pressed as `k.py` did (below) | `kpdx_cases.py`'s `write_protected`, `steps.py`'s `typepwdx` and `tapuntil`'s `adb`, `batches\kpdx-ro.txt` |
| M8, 5 B's attempt, E8's crash claims | 5 B's attempt ported as B-6c and B-6d were; E8's crash claims read over the runs that crashed | `batches\k2a-background.txt`; `reread.py`'s `paced` |
| L9, two attempts no case made | `mfPD-r3`, pulled after the old flow's 10 s, and the two SFTP runs whose second host key question stood | `batches\kpdx-hang.txt`, `k2a_bg_cases.py`'s `sftp_hostkey`, `batches\k2a-sftp.txt` |
| M4, the harness not run on most families | the final runs on this harness: part 1 below, part 2 next | below |

**The record's pace (H3, L7).** `scripts\pace.py` reads a recorded step log into the moment of each
step: a press or a typing at its last timed line, where the press or the text landed (`k.py` dumped
the screen first, about 2.5 s after the step's own line); a look at the screen (`dialog`, `list`,
`checkstate`) at the line of the step after it, when `k.py`'s dump had ended; any other step (a
wait, a sleep, a key, a host script, the desktop's writer) at its own line. A case with
`PACE=<name>` on its batch line is held to `scripts\pace\<name>.txt`: before each step that carries
an old flow's line, it waits until as long has passed since its last paced step as passed in the
record between the same two steps, the record's steps matched in order by their flow's line and
command, the wait logged as `paced: <s> s waited, the record's interval <s> s`. A step the case runs
faster is held back to the record's interval, and a step it runs slower is not made up for, so every
interval is at least the record's; a step the record's log does not have is not paced. The case's
own moment of a step is when the step begins, its press following within the fraction of a second
the session takes to find the element. `pace.py --check` makes every pace file again from the log
its first line names: 28 of 28 the same. Paced: every case of the background measurement (K4, E11
of K5, K6), case 4's runs where the desktop writes between two presses (C6 to C9), the usage-count
race of C12 to C14 (5 B in K4, cases 6 and 7 in K2), and the attempts whose timing is their
observation (`mfPD-r3`, the two SFTP host key runs, 5 B's). State c's kill (L7) is a step of its
case like any other, paced with it, in part 2's K4.

**The fixed sleeps (M2).** Each place where a fixed sleep after a save had become a wait for the
write was decided by whether the moment is what the case measures. The overwrite measurement's,
`k2a-ow-edit.flow:14 sleep 4` in every overwrite case of K1 and K2 and `kpd-ow-edit.flow:12 sleep 5`
in B-D1 and B-D3b, measure when the program writes against the replacement, and are fixed sleeps
again, as the legacy flows had them. The first measurement's (Keepass2Android's rename, delete and
merges, KeePassDroid's saves, edits and delete) and the KeePassDX measurement's Keepass2Android
flows (D58 to D62) measure the file written, not the moment: they stay waits for the write, named in
`old_lines.py`'s table for those flows alone, so that the probe fails such a wait in any other flow.
Section 17's waits stay as decided on 2026-12-05 (18.4). The waits for the open, which had become
120 s, are the old flows' again, `waitfor fabAddNew 60` and `90`, and their line leaves the table.
And the run scripts' own 2 s: `run-op.sh`, `run-ow.sh` and `run-B.sh` slept 2 s after the flow
before they pulled the device's files, as `run-sy.sh` did before its server's file, where `run.py`
waited for the server's alone; a case of those kinds waits the same 2 s (`544c3bd6`). Found while
part 1 ran, whose cases pulled without it: in part 1 every device file was last written 2.9 s or
more before its case ended, the overwrite measurement's 6.9 s or more, and every file reads as the
record's, so no write came in the seconds part 1 did not wait.

**Touch and hold (M6).** Every legacy state sets touch and hold to Android's default, 0.4 s, as the
legacy runs had it, and every case logs it after its load; a `longpress` holds 1.2 s, `k.py`'s,
where it held 2.5 s past the 1.5 s of 18.5; KeePassDX's flows hold 2 s, as they did. Section 17's
state `a` keeps 1.5 s; none of its cases holds an element.

**The starting states (M10), against each run script.** `run-sy.sh` (sections 12 and 16) cleared
the program and wrote the preferences, with no access allowed and no picker opened, and the flow
started the program (`k2a-sy-open.flow:4` and `:5`, `k2a-sftp-open.flow:3` and `:4`). `run-op.sh`,
`run-ow.sh` and `explore.sh` cleared the program and allowed all-files access, and the flow started
it (`k2a-open.flow:4` and `:5`, `x-k2a-storages.flow:2` and `:3`, `kpd-open.flow:4` and `:5`,
`kpdx-open.flow:4`); `run-B.sh` the same with no access, which leaves KeePassDX the same (18.10).
In every legacy run the system file picker opened in Download at the first press (`k.py`'s pick
found the file where the picker opened), which the device's memory of the picker made so, not the
program. So every legacy state is prepared as before and then has the program cleared again and
never started, its access allowed again where the run script allowed it (`run.py`'s
`not_started`): the picker's memory of Download stays, as on the legacy device, and the program
knows nothing. The states of sections 12 and 16, `sa` (with the PIN, `sa-pin`) and `b`, are only
cleared and given preferences A or B; section 17's `a` is as it was. Every legacy case starts the
program as its flow did, so the flows' first lines are the cases' again, and `old_lines.py` holds
them where it set them aside. A picker that does not show the file within 10 s is taken to Download
by the device's root, as `k.py`'s pick went; none of part 1's 59 picks needed it. KeePassDX's
autosave-off case writes its preference before KeePassDX's first start without stopping it first,
the state leaving it stopped.

**The listing's moment (M1).** KeePassDX's overwrite and save cases list the screen after the
file's state, once the write is seen; `k.py`'s dump of it began 0.2 to 0.4 s after and took about
2.5 s, where the session lists at once. They pause 2.5 s before that listing, as 18.8 paused K1's
after a dump (`kpdx_cases.py`'s `saved_list`: the overwrite runs, the saves, the external reload
with an entry added), and `old_lines.py` names the pause with 18.8's. The set-aside of KeePassDX's
"modified" image goes from R1's reading, whose listings part 1 reads with nothing set aside as 18.13
read them with the image set aside; `rr-part1`'s recipe in `reread.py` sets nothing aside but a
password field (below). X3's and X4's, whose record does not vary there, were to go without it as
well; their runs of part 2 show the image or not in both directions at the paused moment, and are
read with it set aside (18.15).

**The ports (M5, M8, L9).** Each is the attempt's own log ported as 18.9 ported B-6c and B-6d, its
lines the attempt's and its file named as the attempt named it, laid out where the record keeps it
(`layout.py`'s `KEEPASSDX_NOT_COUNTED` and `SYNC_NOT_COUNTED`, the synchronize and background
measurements' attempts' verdicts in `sverdicts-not-counted.txt`, `scope.py` expecting them there),
and held by `old_lines.py` to the attempt's log:

- **The write-protected opening** (KeePassDX's paper section 5, `5-ro-r1-a1`): `dx-ro`,
  `kpdx-ro.flow` as `ro-r1-a1` ran it, B41 given by `run-ow.sh`'s way: the password typed by
  `k.py`'s `typepwdx` and the unlock screen's mode pressed by adb until it reads Write-protected,
  the group screen and its overflow menu listed, Save data looked for, the file watched 15 s, and
  the press on the add button the screen does not offer, which fails the case as it failed the
  attempt (`batches\kpdx-ro.txt`, run with part 1 and twice after it, below).
- **5 B's attempt** (`3-5-B-showed`): `s5B-save-bgsync-r1-attempt1`, `sy-s5-b` with ANSWER=none,
  the question looked at and left as the attempt left it, before the counted 5 B in K4's batch.
- **`mfPD-r3`** (`6.3-pair`): `dx-mf-ten` with no watch, pulled after the old flow's 10 s and its
  listing, at the attempt's pace, in X5's batch.
- **The SFTP host key runs** (`1-not-counted`): `sftp-hostkey`, `k2a-sftp-open.flow` as the first
  run of each SFTP case ran it, its single `maybe` answering the first host key question and the
  second, "...known_hosts does not exist...", left standing, the press on the file failing, before
  the counted runs in K6's batch.

The step log of an attempt names the run it was, `sync <run>` from its file's name, as `run-sy.sh`
named it; a press on nothing fails in `k.py`'s words, `tap: no node matches <pattern>`; and a case
that failed before its file was there names what it did not pull and fails once.

**What each step does, every case.** The first measurement's Keepass2Android cases of K1
(`rename-g`, `delete`, `merge-first`) and the two explorations carry their old flows' lines, as
every other legacy case does, so `scripts\probe\old_lines.py` holds every case of every batch but
section 17's, which carry no old lines and keep the waits 18.4 decided. Over every batch but
section 17's, the crash batches and the pace batch, whose runs are other batches' cases
(`scripts\probe\recorded\old-lines-steps.txt`): 194 cases, 192 the same, the two others B-6d's
attempts, short of the press that landed on no line, as in 18.9 and 18.13. The write-protected
opening's `typepwdx` and its press by adb are its old lines' own commands. The substitutions, as it
prints them:

| Substitution | Named in | Steps | Case runs |
| --- | --- | --- | --- |
| the first measurement's fixed sleep after a save waits for the file written, the file and not the moment being what it measures (the KeePassDX measurement's Keepass2Android flows alike) | RUN.md 18.4, 18.14 | 24 | 21 |
| the wait for the write bounded at 150 s, or its own seconds, watched | RUN.md 18.10 | 16 | 16 |
| KeePassDroid's bottom button pressed as the element, the old place kept | RUN.md 18.11 | 4 | 3 |
| a text appended by keys typed whole, its value known | RUN.md 18.8, 18.9 | 54 | 33 |
| KeePassDX's title typed by keys at its end, the field holding the focus | RUN.md 18.10 | 29 | 29 |
| a row of the settings pressed by its title, where k.py's tapb pressed it | RUN.md 18.9 | 14 | 14 |
| events.sh read by the events step | RUN.md 18.9 | 53 | 26 |
| the file pressed in the picker, where k.py walked its list by keys | RUN.md 18.10 | 41 | 41 |
| Keepass2Android's Add entry pressed by its text, where k.py pressed its id fabAddNewEntry | RUN.md 18.4 | 52 | 52 |
| an assert of a text no screen holds, the attempt's failure, a fail | RUN.md 18.9 | 5 | 5 |
| a pause of 2.5 s before a listing the old flow took that much later, after a dump of its own or after the write (a step with no old line) | RUN.md 18.8, 18.14 | 203 | 93 |
| the file marked before the merge, for the bounded watch (a step with no old line) | RUN.md 18.10 | 10 | 10 |
| the bounded watch after a merge the old flow waited a fixed time for (a step with no old line) | RUN.md 18.10 | 2 | 2 |

18.13's proofs of the tools, made again (`scripts\probe\recorded\proofs.txt`): 47 of 47 as they
must, the old lines' proofs following the table: a sleep of the overwrite measurement made a wait,
which 18.13's proof held as named, fails; the first measurement's holds; and a wait for the open at
120 s fails as at 90 s.

Against 18.13's table: the fixed sleep's wait stays for 24 steps of the first measurement's flows,
where 48 steps of 46 case runs had it, the overwrite measurement's sleeps being steps as their lines
again; the wait for the open at 120 s is gone; the file pressed in the picker counts 41, where it
counted 79, the cases' `pick` being the line's own kind; the pause before a listing counts 203,
where it counted 161, KeePassDX's listings after the write and the attempts' among them; the stop
before KeePassDX's autosave-off case is gone.

**The gate**, section 17's batch on the corrected harness, read and compared with 18.13's commands
(`scripts\recorded\rr-gate\`, 2026-12-07 09:46 to 10:00 UTC, 13.5 minutes, the boot and the state
1.7): 10 of 10 cases ended, their files read as the record (14 of 14 blocks, none recorded with no
fresh block) and their questions as the record (10 of 10 logs, none missing). Section 17's state
and cases are as they were; what the corrections change under them is the run's own: the line a
load logs (touch and hold and the program's process), the failure words of a press on nothing, and
a pull that left nothing after a case had failed.

**The kept records under the scopes as they stand.** The batches' scopes expect the ported
attempts where the record keeps them, which 18.12's and 18.10's fresh records (`k2a-bg`, `kpdx-3`)
were made without: read again, `k2a-bg` lacked the three attempts' 15 dumps and diffs, their
verdict file in both parts and their 3 step logs, and `kpdx-3` `mfPD-r3`'s 4 files and its log, and
nothing else. A scope file of `not` lines names them for those two records' readings alone
(`scripts\scopes\made-before-1814.txt`, in `reread.py`'s recipes of the two), and both read as in
18.13: `k2a-bg` 441 of 454 and 169 of 169 files, 15 of 16 and 6 of 6 questions, 11 of 16 and 6 of 6
screens, nothing missing; `kpdx-3` 691 of 736 files, 39 of 40 questions, nothing missing. Part 2's
records of those batches make the attempts and name none.

**Part 1** (`scripts\recorded\rr-part1\`: the run's log, every step log, the laid-out record's text
files thinned to what is not the record's byte for byte; 2026-12-07 10:02 to 12:07 UTC, 125
minutes, of which the boot and the six states took 4.1). K1 (`k2a-device`), K2 (`k2a-settings`),
K3 (`k2a-webdav`), R1 (`kpd`) and the write-protected opening (`kpdx-ro`), 76 cases on the
corrected harness, laid out as a single record with item 8's console steps over it and read by
`reread.py`'s recipe `rr-part1` (`scripts\recorded\reread\rr-part1\`): each comparison with the
scopes of the batches it ran and nothing set aside but the write-protected opening's password field,
each check held to its list (`scripts\expect\rr-part1-*.txt`, every group with why). The emulator
hung once, in the load of `delete`, and the harness started it again. 70 cases ended; the 6 that
failed failed where their record failed or as they failed before: the four attempts of B-6c and B-6d
at the assert their attempts failed at, `x-webdav` at the file its WebDAV browser does not list, as
in 18.9, and `ro-r1-a1`, below.

- **Files**: the first measurement's 114 of 116, the 2 others A-D09's dump and diff, which the
  intended record holds (116 of 116 against it, Keepass2Android's 18 named as not its part:
  `scripts\scopes\rr-part1-intended.txt`); the overwrite measurement's 122 of 122; the synchronize
  measurement's 160 of 160, with `--reads` and without; KeePassDX's, item 8's 34 of 34, the
  write-protected opening writing no file; none recorded with no fresh counterpart, and the menus
  case's 2 named as the record keeps none.
- **Questions**: 17 of 17, 43 of 43, 15 of 15 and 1 of 1 logs, every dialog and wait in order.
- **Screens**: 16 of 17, 38 of 43, 13 of 15 and 1 of 1 logs, the last with the unlock screen's
  password field set aside: the kept log writes the password typed as `<the password>`, where the
  record keeps the throwaway file's own, and the run's log before it was kept read 1 of 1 with
  nothing set aside (`reread.py`'s recipe names it). The 8 that differ differ in a
  listing only, each of a kind 18.9 measured the record varying in itself or a cell the intended
  record supersedes: A-D09's listing after its save (the intended record's); the File handling
  screen's scroll in B-6a's and B-6b's runs and an attempt of B-6c's (3); and the moment's, the
  launcher's date after QuickUnlock in B-3d's two runs and C16, and the age the WebDAV browser gives
  a file in C1.
- **The checks**: `tables.py` 169 of 388, the same 169 as 18.13's readings of `k2a-device-4` (K1 to
  K3) and `kpdx-6` (R1) together; `overwrite.py` 108 of 117, their 107 and `1.4-counts`, the
  record's counts of runs, which K1's, K2's and R1's runs give only together;
  `k2a_synchronize.py` 129 of 204, as 18.13's `k2a-device-4`; `keepassdx.py` 13 of 278, the 12 of
  `k2a-device-4` and `5-ro-r1-a1`, every other claim reading part 2's runs or the record's other
  attempts. Every claim that does not hold is listed with why, none unexpected and none listed that
  holds.
- **Time**: the legacy runs of these cases took 187.1 minutes, the fast cases 121.1: K1 80.5 and
  56.9, K2 37.6 and 25.2, K3 45.5 and 27.9, R1 20.0 and 10.0, the write-protected opening 3.5 and
  1.1. C13 and C14, paced, took 276 and 263 s where their legacy runs took 248 and 237 and 18.9's
  145 and 123: every paced interval at least the record's, and the load and the session besides.

Against 18.13's readings of the records these batches made before (the union of `k2a-device-4` and
`kpdx-6`):

| Reading | 18.13 | Part 1 |
| --- | --- | --- |
| files, first; intended | 58 of 58, 56 of 58 and 2 named; R1's 58 of 58 | 114 of 116, the 2 named; 116 of 116 |
| files, overwrite | 110 of 110, 13 of 13 (the verdict file in both) | 122 of 122 |
| files, synchronize; item 8 | 160 of 160; 34 of 34 | the same |
| questions | 8, 39 and 15 all; 9 and 4 all | 17, 43 and 15 all |
| screens | 8, 34 of 39, 13 of 15; R1's 8 of 9 and 4 of 4 with the image set aside | 16 of 17, 38 of 43, 13 of 15 with nothing set aside |
| `tables.py`, `overwrite.py`, `k2a_synchronize.py` | 74 and 100 (169 together), 96 and 12 (107), 129 | 169, 108, 129 |

**The write-protected opening** (`ro-r1-a1`) ran three times, the last kept as the case's step log
and the two before it beside it (`logs\kpdx\ro-r1-a1.log.part1-1`, `.log.kpdx-ro-2`). In part 1's
run, the password typed by the session and the mode pressed by the session, the mode took none of
five presses in its 30 s and the case failed there. The record's six attempts point at the typing:
the mode took the press in three of the four that typed the password with `k.py`'s `typepwdx`, at
the third press each, the fourth pressing twice in its 30 s, and in neither of the two that typed
nothing before it. So the case types and presses as `k.py` did: `steps.py`'s `typepwdx`, `k.py`'s
own (the field pressed, emptied with fifty deletes from its end, the password typed by adb, the
first "Show password" icon pressed, the field read back, five attempts), and the mode pressed by
adb's input tap (`tapuntil`'s `adb`). Run so (`kpdx-ro-2`), the field read 8 characters at the first
attempt, as in the record's attempts, and the mode took the third press, as in the record's; the
case then failed at the overflow menu, whose port looked for "Reload data" as a text, where `k.py`'s
pattern found the description the write-protected toolbar gives it and the old step ended on it
unpressed. With that corrected (`kpdx-ro-3`): the field read whole at the fourth attempt, the mode
took the first press, the group screen offered Search, Sort and Reload data and no add button or
overflow, Save data absent, the file byte for byte as given for the 15 s watched, and the case
failed at the add button, as the attempt did. `5-ro-r1-a1` holds over it, which no fresh record
held before (M5); `5-switch`, which counts the record's six attempts, is not read over the first
alone and is listed so.

**The pace measurement** (`scripts\recorded\rr-pace\`, 2026-12-07 12:10 to 13:56 UTC, 106
minutes): E11's case four times and E8's state eight times, each at its record's pace
(`batches\k2a-pace.txt`: E11 held to the record's adv-r1, E8's first run to the record's first with
its old return flow and the other seven to the record's second), the cases 18.12 ran at the fast
pace, and read as 18.12 read them, each run in its recorded run's place (`reread.py paced`). The
intervals the races turn on, in seconds:

| Interval | The record | 18.12, the fast pace | The record's pace |
| --- | --- | --- | --- |
| E11, the desktop's step a to P2's Save | 26.6 | 10.8 to 15.5 | 28.9 to 29.6 |
| E11, step b to Q1's Save | 26.8 | 11.6 to 15.2 | 29.5 to 29.8 |
| E11, Q1's Save to Q2's and Q2's to Q3's | 56.5, 56.3 | 32.3 to 36.1 | 62.3 to 64.8 |
| E11, P2's Save to turn 2's watch | 29.0 | 23.5 to 23.6 | 29.7 to 30.3 |
| E8, the frozen save's Save to the screen off | 15.7 to 18.0 | 10.8 to 12.0 | 16.0 to 17.5 |
| E8, the screen off to the thaw | 4.0 to 6.7 | 4.1 to 4.5 | 4.1 to 7.0 |

Every interval is the record's or a little longer, as the pace makes it (a step the case runs slower
is not made up for, and a step the record's log does not have is not paced), where the fast pace
ran E11's at about half the record's. And the outcomes, from each run's device log:

| Outcome | The record | 18.12, the fast pace | The record's pace |
| --- | --- | --- | --- |
| E11, a crash | none in its run (no device log kept) | 3 in the 4 runs that passed the opening | 1 in 4 |
| E11, `DuplicateUuidsException` | not known | 4 in 4 | 1 in 4, the crash |
| E8, a crash | 1 in 3 | 1 in 8 | none in 8 |
| E8, `DuplicateUuidsException` | the crash, in the paper's words | 1 in 8, the crash | 2 in 8, caught |

E11's crash at the record's pace came in adv-r4 at the last "Synchronize database...", the
exception for 'KPG grant 1' from `SaveDb.<MergeAndFinish>` through `UpdateGlobals`, as 18.12's
adv-r1 at the same press; its other three runs ended with no exception at all, turn 2's crash of
18.12's adv-r3 not met. E8's eight runs all ended; the background synchronization met the
exception in r3 ('KPG grant 1') and r4 ('KPG revocation'), in `SynchronizeCachedDatabase.Run()`,
caught by the program and not fatal, as 18.12's adv-r4. So, with as few runs as these: the race is
the program's at either pace, and the fast pace brought it in E11 more often, the exception in 4
runs of 4 and a crash in 3 where the record's pace met both in 1 of 4; in E8 the record's pace
crashed in none of 8, the fast pace in 1 of 8 and the record in 1 of 3.

Each paced run is read in its recorded run's place, and 18.12's runs of the same tags were read the
same way beside them (`scripts\recorded\reread\rr-pace\`, with the counts and the intervals). E11's
four runs: files 455 of 455 each, the crashed adv-r4's merge written before its crash; questions 19
of 19 each; screens 19 of 19 but adv-r4's 18, its crash; times 14 of 14 each, where 18.12's
crashed adv-r1 met 13. **Turn 2's miss is the pace's**: the merge came by the first look 29.8 to
30.4 s after the press on Save, inside the maintainer's 25 to 33 s (the record 29.2, the paper 29),
where the fast pace's 23.7 s fell outside it (18.12). E8's r2 to r8: 455 of 455 files, 19 of 19
questions and screens, 14 of 14 times each; r1, held to the record's r1, which crashed as the
upload ended, 448 of 461 files and 18 of 19 questions and screens, as 18.12's r1 read the same way.
The background check leaves not holding in each run what 18.12's run of the same tag, read the
same way, leaves (its adv-r1 besides `1-counted` and `4-runs`, its crash): the record's known
(`1-installed`, `1-no-wipe`, `2-d-on-crash-log`, `2-c-off-kill`, `2-c-on-within-4`); the in-place
reading's own, `1-evidence`, `1-verdicts` and, by row, `4-turn-1-done` and `4-turn-1-cache` or
`2-after-save` and `2-d-on-started`, which find the record's bases where the run has the fresh
ones; `4-turn-2-server`, held to the second; the observer's `4-turn-4-done` and `8-offline` in
three of E11's runs; and in E8's r1 the crash's claims, read over the record's crashed run (M8).

### 18.15 The final runs, part 2, and every row

<!-- cspell:ignore amcon amcoff hostkey mfPD mfPDhang extmPD extrPD HNESTg HNESTe mfDP mfHHIST -->
<!-- cspell:ignore Uuids logcat DXMFPD DXSAVE DXAES DXEDIT sverdicts paced tapuntil -->
<!-- cspell:ignore longpressuntil typepw typepwdx FileSelectActivity PasswordActivity reread -->

On 2026-12-07 one correction part 1 left, then the final runs of part 2 on the corrected harness,
every batch part 1 did not run, each held with 18.13's tools: X1 to X6, K4 to K6, and state c's two
more runs of 18.12, the rest of section 16 that part 1's pace measurement did not run again; then,
the correction touching their presses, R1 and the write-protected opening again. With part 1's runs
(18.14), every row of the inventory has its run and its proof, in the table at the end.

**The correction: tapuntil's order.** `k.py`'s `tapuntil` and `longpressuntil` waited up to 10 s
for the element they press (`wait(args[0], 10)`, a dump at a time), then looked for the target in
the dump that showed the element, and pressed only where the target was not there. The fast harness
looked for the target first, then waited for the element and pressed it without looking again. The
two orders differ in two ways, and each can change what a case does:

- **a target on the screen when the step begins, the element not**: the fast harness ended the step
  at once, where `k.py` waited for the element up to 10 s and pressed it if the target had gone by
  then. The write-protected opening's line 18 (`tapuntil More.options ^Reload.data$`), whose screen
  offers Reload data and no overflow menu, is such a step: 10.3 s in the record, 0.1 s in part 1's
  run;
- **a target that comes while the element is waited for**: the fast harness pressed the element once
  it showed, on a screen that had reached its target, where `k.py` found the target in the same dump
  and pressed nothing. The external-change dialog, which KeePassDX raises at a moment of its own, is
  a target of `kpdx-ow-add.flow`'s two steps, and a press made under it is a press the record never
  made.

So the steps wait as `k.py` waited (`steps.py`, `d08f01a6`): the element waited for, the target then
looked for, the element pressed only where the target is not there. A press whose element is laid
out again between the find and the press, which the look for the target between them makes likelier,
is made on the next turn. The order is the old line's own command, so `old_lines.py`'s table names
no substitution for it: it had none, a step's kind, target and numbers being the line's in either
order (194 cases, 192 the same, the two others B-6d's attempts, as in 18.14). The kept fresh runs
show where the order acted before: four steps ended with the target there and no press, chain C's
line 11 and chain D's lines 38 and 61 in 18.11, where the element was on the screen as well and
either order presses nothing (the record's steps took a single dump, 1.9 to 2.2 s), and the
write-protected opening's line 18 in 18.14. Keepass2Android's cases take no such step. Run so, the
write-protected opening's line 18 took 10.2 s, the record's 10.3 s.

**The gate**, section 17's batch after the correction, read and compared with 18.13's commands
(`scripts\recorded\rr-gate2\`, 14:53 to 15:06 UTC, 12.2 minutes): 10 of 10 cases ended, their files
read as the record (14 of 14 blocks, none recorded with no fresh block) and their questions as the
record (10 of 10 logs, none missing). Section 17's cases take a `tapuntil` only on the picker's way
to Download, which their state, the picker left in Download, never needs.

**The sessions**, each from the batches' scripts as they stood after the correction
(`scripts\recorded\rr-part2\`, its run logs):

| Session | UTC | Batches | Cases | Not ended |
| --- | --- | --- | --- | --- |
| dxa-1 | 15:07 to 17:02, 114.3 min | X1, the three base cases (D01, D03, D08), X5 with `mfPD-r3`'s attempt, X2, X6 | 50 | merge-fromPC-r2: the press on the file in the picker taken as a long press, "1 selected", the harness's |
| dxb-1 | 17:02 to 18:25, 83.4 min | X3, X4 | 43 | the two refusals, as recorded; ow-kill-diff-plus5-r1: Unlock took none of ten presses after the password the session typed |
| ka-1 | 18:25 to 20:23, 118.3 min | K4 with 5 B's attempt, state c twice more (`batches\k2a-bg-restart.txt`) | 17 | 5 B's attempt at its assert, as recorded |
| kb-1 | 20:23 to 21:45, 81.5 min | K5, K6 with the two host key attempts | 10 | the two attempts, as recorded; sftp-s4-merge-r1: the system's "Keepass2Android isn't responding" over Q2's save, the emulator's |
| r1-1 | 21:45 to 22:04, 19.0 min | R1, the write-protected opening | 14 | the write-protected opening at the add button, as the attempt |
| rr2-again-1 | 22:06 to 22:23, 17.4 min | the three cases stopped by the harness or the emulator | 3 | none |

No emulator ended or hung in a load, in 147 loads; 27 of them took over 15 s, the slow load of 18.3.
Each case stopped by the harness or the emulator ran again, its first log kept beside it
(`<tag>.log.dxa-1` and the like). Two of the three are worth naming. **The long press in the
picker** is 18.5's, which touch and hold at Android's 0.4 s (18.14, M6) lets come again: `k.py`
walked the picker's list by keys and could not long-press, and the session's press on the file is
18.10's named substitution; it came once in part 2's 125 picks. **Unlock taking no press**, the
password typed by the session where the old line types it by `typepwdx`, is what part 1's
write-protected opening met of its mode switch (18.14); the other 89 KeePassDX opens of part 2 took
Unlock at the third press in 79, the second in 8 and the first in 2, where 18.10 found the third in
every case. `old_lines.py` takes `typepwdx` and `typepwck` for the kind of `typepw` and names no
substitution for the session's typing in their place, which this stage left as it found it.

The run script's moving of a device log aside at the next session's start (`logcat-*.txt`) took
the refusal's device log out of `dxb-1`'s copy; it was put back from WSL before the layout, as the
run had written it.

**The proof**, part 2's runs laid out as a single fresh record (`rr-part2\record\`: the first
measurement's part with X1, the KeePassDX measurement's below `keepassdx\`, the background and
synchronize measurements' below `k2a-background\` and `k2a-synchronize\`, each later run's tag over
the earlier's), read back with the families' scripts, every console step made over it (step 8,
item 8, the way back, the stale labels, `final-verdicts.sh`'s part, `expect.sh`, and KeePass's own
merges of the KeePassDX pairs as 18.10 made them), and read by `reread.py`'s recipe `rr-part2`
(`scripts\recorded\reread\rr-part2\`): every comparison under the scopes of the batches it ran, both
ways, nothing missing in any; KeePassDX's screens with nothing set aside and with 18.10's set-aside;
the classes by file and signs; the times; each check held to its list
(`scripts\expect\rr-part2-*.txt`, every group with why, 0 unexpected in each). D22's diff is made
against DESK, as the record made it (18.10). State c's two more runs are laid out alone
(`rr-part2\restart\`) and read in the place of the record's run of the state (`reread.py restart`);
E8's three in the place of a recorded run of their class (`reread.py crashes`, below).

- **X1** (the first measurement's KeePassDX cases): files 91 of 100, the 9 A-X07's, and 100 of 100
  against the intended record; questions 9 of 9; screens with 18.10's set-aside 6 of 9, A-X07's the
  intended's and merge-fromCP-r2's and -r3's the root's item count, which the record varies (18.10),
  and 2 of 9 with nothing set aside. `tables.py` 94 of 388: every claim of X1's rows but A-X07's two
  superseded, the rest other rows' (part 1's and the source harness's) and the record's making.
- **X2 to X6** (KeePassDX's part): files 1480 of 1523 against the record and 1503 against the
  intended record, D10's 23 the intended's, the 210 files the record never kept named as in 18.13;
  the 20 left: mfPDhang-r1's file and its way back (14), a merge that ended where the record's
  never did, held by its class; `mfPD-r3`'s attempt (2), below; `verdicts-dx.txt`, the order of
  KeePassDX's deletion records (18.7); chain M's last file, the record's holding its stopped s02's
  move (18.11). Questions 83 of 84, chain E's a wait fewer, the record's s05 (18.10). Screens with
  18.10's set-aside 76 of 84: the root's item count (mfDP-r3, mfHHIST-r2), the classes
  (mfPDhang-r1, `mfPD-r3`), the record's listing of a stopped step (chains C and G2, 18.11) and the
  autosave-off runs' `timeout_backup_key`, a moment of the run (18.11). Classes 11 of 11 by the
  file and the signs: D16 r1 and r2 ended and r4 never, D19 r2 ended and r3 never, D52 never and
  D53 ended, as the record each; D17's two both ended, where the record's r1 never did, so 2 of the
  main pair's 7 runs never ended against the record's 3. `keepassdx.py` 241 of 278, its list 26
  lines.
- **K4 to K6** (the background and synchronize parts): the synchronize part's files 179 of 179, with
  `--reads` and without, questions 7 of 7, screens 7 of 7, 5 B's attempt among them, so
  `3-5-B-showed` holds. The background part's files 445 of 461, the 16 E8's (below); questions 16 of
  18 and screens 15 of 18 with the SFTP login's password field set aside (11 of 18 without), the
  others E8's two and E5's first screen after the kill (below). Times 13 of 14 (below).
  `k2a_background.py` 129 of 154 and `k2a_synchronize.py` 82 of 204, the rows of K2 and K3 part 1's,
  their lists 25 and 23 lines.

**Against 18.13's readings of the records these batches made before** (`kpdx-3`, `kpdx-7`,
`k2a-bg`):

| Reading | 18.13 | Part 2 |
| --- | --- | --- |
| files, X1; intended | 91 of 100; 100 of 100 | the same |
| files, KeePassDX | 691 of 736 (`kpdx-3`); 755 and 778 of 779 against the record and the intended, 210 named (`kpdx-7`) | 1480 and 1503 of 1523, 210 named, as a single record |
| questions, X1; KeePassDX | 9 of 9; 39 of 40 and 43 of 43 | 9 of 9; 83 of 84 |
| screens, set-aside | 7 of 9; 32 of 40 and 39 of 43 | 6 of 9; 76 of 84 |
| classes | 11 of 11 | 11 of 11, D19's as the record where 18.10's came out exchanged |
| `tables.py`, `keepassdx.py` | 94; 52, 165 (215 over both records) | 94; 241 |
| files, background; synchronize | 441 of 454; 169 of 169 | 445 of 461; 179 of 179, the attempts' made |
| questions; screens | 15 of 16, 6 of 6; 13 of 16 set aside, 6 of 6 | 16 of 18, 7 of 7; 15 of 18 set aside, 7 of 7 |
| times | 13 of 14, turn 2 the miss | 13 of 14, E1's question the miss |
| `k2a_background.py`, `k2a_synchronize.py` | 129, 80 | 129, 82 |

**KeePassDX's "modified" image, read again (18.14, M1).** 18.14 took the set-aside of the image away
from X3's and X4's readings, the record's pairs alike there and the listing paused to the record's
moment. Read with nothing set aside, 18 of X3's and X4's logs differ in the image alone, in both
directions: the image shown where the record's listing has none (plus10 r1 and r2, plus9,
ident-plus60, same-plus60, save-B40aes) and the other way (plus1, earlier, plus11-r3, same-plus5,
the background plus5 and plus60-r1, the kill, save-B41id, save-B41aes, save-HATT-r2, chain D and
the history chain), and 7 of X2's and X5's as well. The listing comes 2.5 s after the write is seen,
as the record's dump came, and still the image shows or not, so it is a moment's fact here as in X1
and X2, and X3's and X4's screens are held with 18.10's set-aside, as 18.11 held them. 18.14's
sentences on it are corrected.

**The times** (`compare_times.py`, the maintainer's 4 s): 13 of 14 within their bounds, the
record's time beside each. Turn 2 of the alternating turns, 18.12's miss, merged by the first look
29.8 s after Save, inside 25 to 33 s, as part 1's pace measurement found it at the record's pace.
**The miss**: E1's "Merge changes?" at the first look 55.0 s after the thaw, where the paper has
49 s and the record 48.6, held to 45 to 53 s: `notif.sh` at the end of the watch took 6.4 s where
the record's took 0.15 s, and at the record's pace a step slower than the record's is not made up
(18.14). As ruled, the paper is not changed. Three of the background check's claims to the second
do not hold where the times hold within the tolerance: `2-b-on-server` (bg-b-amcon-r2 merged 4.6 s
after the thaw, the claim within 3 s), `2-c-on-server` (7.0 s after the press on Unlock, the claim
within 5 s) and `4-turn-2-server` (29.8 s, the claim 29). And `1-hold`: bg-a-amcon-r1 held the
server frozen 61.0 s, the record 56.7 s, against the program's read timeout of 60 s; the wait for
the password field took 12.9 s where the record's took 2.8 s. The run's files read as the record's.

**State c, the kill at the record's moment (L7).** From the press on Save to the kill: the record's
16.4 and 14.8 s, part 2's 16.6 and 15.5 s and the two more 15.7 and 15.3 s, where 18.12's were 10.4
to 11.2 s. The first screen after the kill still varies: FileSelectActivity in bg-c-amcoff-r1 and
bg-c-amcon-r2, PasswordActivity in bg-c-amcon-r1 and r3 and in both of the record's, the next line
45 s later PasswordActivity in every run. So the varying first screen of 18.12 is not the earlier
kill's. The two more runs read in the record's run's place: files 455 of 455 each, questions 19 of
19, times 14 of 14; screens 19 of 19 and, for r2, 18 of 19, its first screen
(`scripts\recorded\reread\rr-part2\restart\`).

**E8's crash and the race at the record's pace.** bg-d-amcon-r2 crashed: its device log holds the
`DuplicateUuidsException` for 'KPG grant 1' and `FATAL EXCEPTION: main`, the process gone at
`unattended` and its return flow starting the program again, as 18.12's r4. r1, which crashed in the
record, made its second save. Read in their class's place (`reread.py crashes`): r1 in r2's place,
455 of 455 files and every screen, a question log differing in its old return flow alone; r3 in its
own, 455 of 455 and every log; r2 in r1's place 445 of 461 and in r2's 451 of 455, its local backup
rewritten as the merge where the record's kept SOLD, as 18.12's r4. bg-b-amcon-r1 met the same
exception for 'KPG revocation' in `SynchronizeCachedDatabase.Run()`, caught and not fatal; adv-r1,
at the record's pace, met none. With part 1's pace measurement: E8's state crashed in 1 of 11 runs
at the record's pace, against the record's 1 of 3; E11 in 1 of 5, against the record's none in 1.
Keepass2Android's crash at "Synchronize cache copy with source" (18.5) came in none of the runs that
press it (case 4's four, 4 B's, the SFTP case 4's two).

**The attempts** (18.14's ports): 5 B's failed at its assert as recorded, its question and screens
the record's, and `3-5-B-showed` holds; the two SFTP host key runs failed at the file as recorded,
their questions the record's; `mfPD-r3`'s, pulled after the old flow's 10 s, found the merge written
where the record's found the copy as given: its file reads as the recorded mfPD-r1's, 2 of 2 by a
scratch reading kept beside the rest (`attempt-mfPD-r3-as-mfPD-r1.txt`), so `6.3-pair` reads it as a
merge that ended. The write-protected opening, below.

**R1 and the write-protected opening again** (`scripts\recorded\rr-part1-r1\`: session r1-1's run
log and step logs, and part 1's record laid out again with those cases in place of part 1's, read by
`reread.py`'s recipe `rr-part1-r1`, which is `rr-part1`'s, into `reread\rr-part1-r1\`): every
reading as 18.14's of part 1, line for line in its counts, each check held to part 1's lists with 0
unexpected. The write-protected opening failed at the add button, as the attempt, its line 18 taking
10.2 s.

**What the readings rest on.** A reading's scratch directory must be short: a copy of a record
below a long directory meets paths over 260 characters, which Python's file calls fail on this
machine, so the readings ran below the scratchpad's root.

**Time against the legacy runs**, each batch's cases from its session's run log, the legacy runs'
from their step logs, in minutes:

| Batch | Legacy | Corrected harness | 18.10 to 18.12, the fast pace |
| --- | --- | --- | --- |
| X1 | 34.7 | 16.9, and 2.1 for merge-fromPC-r2 again | 15.3 |
| D01, D03, D08 (the bases) | 16.6 | 6.2 | 5.6 |
| X5, with `mfPD-r3`'s attempt | 48.9 | 29.7 | 20.8 |
| X2 | 116.5 | 53.6 | 47.6 |
| X6 | 13.3 | 4.9 | 4.0, 11.0 with its two loads started again |
| X3 | 116.1 | 50.1, and 2.5 for the kill again | 44.2 |
| X4 | 74.2 | 31.2 | 27.8, 41.2 with its five loads started again |
| K4, with 5 B's attempt | 89.4 | 100.3 | 54.8 |
| state c twice more | none | 15.9 | 9.5 |
| K5 | 54.4 | 61.2 | 35.0 |
| K6, with the two host key attempts | 17.5 | 17.7, and 10.7 for sftp-s4 again | 8.5 |
| R1 again; the write-protected opening again | 20.0; 3.5 | 12.5; 2.5 | 9.3; part 1's 1.1 |

Part 2's batches took 581.6 minutes in the legacy runs and 371.8 on the corrected harness, their
sessions 446.1 with the gate, R1 again, the runs again, the boots and the states (1.8 to 3.8 minutes
a session). K4 and K5, paced, took longer than their legacy runs: every interval at least the
record's, a step slower than the record's not made up, and each case's load and session besides.
With part 1 (18.14: 187.1 and 121.1), the legacy runs of every ported batch took 768.7 minutes
(12.8 h) and the cases on the corrected harness 492.9 (8.2 h), where the inventory estimated 4.8 h
at the fast pace; part 1's pace measurement (106 minutes) and the gates are beside that.

**Every row.** Of the inventory's 154 rows, 138 have a run on the corrected harness and its proof:
part 1's K1 to K3 (18.14), R1 again (r1-1), part 2's X1 to X6 and K4 to K6, and section 17's batch,
the gate. The other 16 are no gap of this stage but rows with no emulator case: the source harness
alone holds the 13 rows of the first measurement whose claims are file claims (A-K01 to A-K06,
A-K09, A-X01 to A-X04, A-X10, A-X11; `source-1`, 18.13) and section 17's edit and rec (F2, F3;
18.5); and A-X12 has no counted run and no claim in the record, five attempts that wrote nothing.
F counts a row's files (dumps, diffs, verdict files, way back, synchronize labels), Q its logs'
questions and S its listings, against the record of the same tags; S of KeePassDX's rows is with
18.10's set-aside, and every claim of a row holds but those its check's list names
(`scripts\expect\rr-part1-*.txt`, `rr-part2-*.txt`).

| Row | Case | Batch | Run | Proof |
| --- | --- | --- | --- | --- |
| A-K01 | source cell first-save-argon | source | `source-1` | no emulator case: the source harness's cell, `source-1` (18.13), its file claims held there |
| A-K02 | source cell first-save-aes | source | `source-1` | no emulator case: the source harness's cell, `source-1` (18.13), its file claims held there |
| A-K03 | source cell first-save-aes-nocd | source | `source-1` | no emulator case: the source harness's cell, `source-1` (18.13), its file claims held there |
| A-K04 | source cell first-save-aes-plain | source | `source-1` | no emulator case: the source harness's cell, `source-1` (18.13), its file claims held there |
| A-K05 | source cell first-edit-e1 | source | `source-1` | no emulator case: the source harness's cell, `source-1` (18.13), its file claims held there |
| A-K06 | source cell first-edit-carriers | source | `source-1` | no emulator case: the source harness's cell, `source-1` (18.13), its file claims held there |
| A-K07 | rename-g | K1 | `rr-part1` | F 2/2, Q 1/1, S 1/1 |
| A-K08 | delete | K1 | `rr-part1` | F 4/4, Q 1/1, S 1/1 |
| A-K09 | source cell first-move | source | `source-1` | no emulator case: the source harness's cell, `source-1` (18.13), its file claims held there |
| A-K10 | merge-first C P: merge-CP-r1, merge-CP-r2, merge-CP-r3 | K1 | `rr-part1` | F 6/6, Q 3/3, S 3/3 |
| A-K11 | merge-first P C: merge-PC-r1, merge-PC-r2, merge-PC-r3 | K1 | `rr-part1` | F 6/6, Q 3/3, S 3/3 |
| A-K12 | x-menu | K1 | `rr-part1` | Q 1/1, S 1/1, the menu held to `explore\k2a-menu.log` |
| A-D01 | kpd-add: save-argon | R1 | `rr-part1-r1` | F 2/2, Q 1/1, S 1/1 |
| A-D02 | kpd-add: save-aes | R1 | `rr-part1-r1` | F 2/2, Q 1/1, S 1/1 |
| A-D03 | kpd-add: save-aes-nocd | R1 | `rr-part1-r1` | F 2/2, Q 1/1, S 1/1 |
| A-D04 | kpd-add: save-aes-plain | R1 | `rr-part1-r1` | F 2/2, Q 1/1, S 1/1 |
| A-D05 | kpd-edit-e1: edit-e1 | R1 | `rr-part1-r1` | F 2/2, Q 1/1, S 1/1 |
| A-D06 | kpd-edit-carriers: edit-carriers | R1 | `rr-part1-r1` | F 2/2, Q 1/1, S 1/1 |
| A-D07 | kpd-delete: delete | R1 | `rr-part1-r1` | F 4/4, Q 1/1, S 1/1 |
| A-D08 | kpd-menus: menus | R1 | `rr-part1-r1` | F 2/2, Q 1/1, S 1/1 |
| A-D09 | kpd-edit-e1, as meant: edit-e1-password-not-typed | R1 | `rr-part1-r1` | F 2/2, Q 1/1, S 1/1; held to the intended record, the record's cell 3.3 superseded (18.11) |
| A-X01 | source cell first-save-argon | source | `source-1` | no emulator case: the source harness's cell, `source-1` (18.13), its file claims held there |
| A-X02 | source cell first-save-aes | source | `source-1` | no emulator case: the source harness's cell, `source-1` (18.13), its file claims held there |
| A-X03 | source cell first-save-aes-nocd | source | `source-1` | no emulator case: the source harness's cell, `source-1` (18.13), its file claims held there |
| A-X04 | source cell first-save-aes-plain | source | `source-1` | no emulator case: the source harness's cell, `source-1` (18.13), its file claims held there |
| A-X05 | dx-merge-ten C P: merge-fromCP-r1, merge-fromCP-r2, merge-fromCP-r3 | X1 | `rr-part2` | F 12/12, Q 3/3, S 1/3; S: r2 and r3 the root's item count, which the record varies (18.10) |
| A-X06 | dx-merge-ten P C: merge-fromPC-r1, merge-fromPC-r2, merge-fromPC-r3 | X1 | `rr-part2` | F 12/12, Q 3/3, S 3/3; r2 run again, its first run's press in the picker taken as a long press |
| A-X07 | dx-edit-e1, as meant: edit-e1 | X1 | `rr-part2` | F 2/2, Q 1/1, S 1/1; held to the intended record, `4.4-e1-2` and `4.4-steps` superseded (18.10) |
| A-X08 | dx-edit-carriers: edit-carriers | X1 | `rr-part2` | F 2/2, Q 1/1, S 1/1 |
| A-X09 | dx-rename-g: rename-g | X1 | `rr-part2` | F 2/2, Q 1/1, S 1/1 |
| A-X10 | source cell first-delete | source | `source-1` | no emulator case: the source harness's cell, `source-1` (18.13), its file claims held there |
| A-X11 | source cell first-move | source | `source-1` | no emulator case: the source harness's cell, `source-1` (18.13), its file claims held there |
| A-X12 | no counted run | none | none | a gap by the record: no counted run (five failed attempts, nothing written) and no claim |
| B-1a | ow-fg overwrite: fg-later-diff-overwrite-r1, fg-later-diff-overwrite-r2, fg-later-diff-overwrite-r3 | K1 | `rr-part1` | F 9/9, Q 3/3, S 3/3 |
| B-1b | ow-fg merge: fg-later-diff-merge-r1, fg-later-diff-merge-r2, fg-later-diff-merge-r3 | K1 | `rr-part1` | F 9/9, Q 3/3, S 3/3 |
| B-1c | ow-fg cancel: fg-later-diff-cancel-r1 | K1 | `rr-part1` | F 3/3, Q 1/1, S 1/1 |
| B-2a | ow-fg equal same: fg-equal-same-overwrite-r1, fg-equal-same-overwrite-r2, fg-equal-same-overwrite-r3 | K1 | `rr-part1` | F 9/9, Q 3/3, S 3/3 |
| B-2b | ow-fg earlier same: fg-earlier-same-overwrite-r1 | K1 | `rr-part1` | F 3/3, Q 1/1, S 1/1 |
| B-2c | ow-fg earlier diff: fg-earlier-diff-overwrite-r1 | K1 | `rr-part1` | F 3/3, Q 1/1, S 1/1 |
| B-2d | ow-fg equal diff: fg-equal-diff-overwrite-r1 | K1 | `rr-part1` | F 3/3, Q 1/1, S 1/1 |
| B-2e | ow-fg later same: fg-later-same-overwrite-r1 | K1 | `rr-part1` | F 3/3, Q 1/1, S 1/1 |
| B-2f | ow-fg NEW-ident: fg-later-ident-r1, fg-later-ident-r2, fg-later-ident-r3 | K1 | `rr-part1` | F 9/9, Q 3/3, S 3/3 |
| B-2g | ow-bg: bg-later-diff-overwrite-r1, bg-later-diff-overwrite-r2, bg-later-diff-overwrite-r3 | K1 | `rr-part1` | F 9/9, Q 3/3, S 3/3 |
| B-2h | ow-bg equal same: bg-equal-same-overwrite-r1 | K1 | `rr-part1` | F 3/3, Q 1/1, S 1/1 |
| B-3b | ow-openclose: openclose-later-diff-r1 | K1 | `rr-part1` | F 3/3, Q 1/1, S 1/1 |
| B-3c | ow-close: close-later-diff-r1, close-later-diff-r2, close-later-diff-r3 | K1 | `rr-part1` | F 9/9, Q 3/3, S 3/3 |
| B-5 | ow-look: look-later-diff-r1, look-later-diff-r2 | K1 | `rr-part1` | F 6/6, Q 2/2, S 2/2 |
| B-4 | ow-sync: sync-later-diff-r1 | K1 | `rr-part1` | F 3/3, Q 1/1, S 1/1 |
| B-6a | ow-setting overwrite: nocheck-later-diff-overwrite-r1 | K2 | `rr-part1` | F 3/3, Q 1/1, S 0/1; S: the File handling screen's scroll, which the record varies (18.9) |
| B-6b | ow-setting-reopen: nocheck-reopen-later-diff-r1 | K2 | `rr-part1` | F 3/3, Q 1/1, S 0/1; S: the File handling screen's scroll, which the record varies |
| B-3d | ow-qu: qu-later-diff-overwrite-r1, qu-later-diff-overwrite-r2 | K2 | `rr-part1` | F 6/6, Q 2/2, S 0/2; S: the launcher's date after QuickUnlock, the moment's |
| B-D1 | kpd-ow-fg: fg-later-diff-r1, fg-later-diff-r2, fg-later-diff-r3 | R1 | `rr-part1-r1` | F 9/9, Q 3/3, S 3/3 |
| B-D3b | kpd-ow-lock: lock-later-diff-r1 | R1 | `rr-part1-r1` | F 3/3, Q 1/1, S 1/1 |
| B-X1 | x-storages | K1 | `rr-part1` | Q 1/1, S 1/1; the storage list held to `explore\k2a-storages.log` |
| B-6c | ow-setting, no answer (attempts): nocheck-later-diff-r1-attempt2, nocheck-later-diff-r2-attempt2 | K2 | `rr-part1` | Q 2/2, S 1/2; S: an attempt's scroll of the File handling screen, which the record varies |
| B-6d | ow-setting-shown (attempts): nocheck-later-diff-r1-attempt1, nocheck-later-diff-r2-attempt1 | K2 | `rr-part1` | Q 2/2, S 2/2 |
| C1 | sy-s1: s1-nothing-r1 | K3 | `rr-part1` | F 9/9, Q 1/1, S 0/1; S: the age the WebDAV browser gives a file, the moment's |
| C2 | sy-s2: s2-server-r1, s2-server-r2 | K3 | `rr-part1` | F 18/18, Q 2/2, S 2/2 |
| C3 | sy-s3a: s3a-phone-reachable-r1 | K3 | `rr-part1` | F 9/9, Q 1/1, S 1/1 |
| C4 | sy-s3b: s3b-phone-serverstopped-r1 | K3 | `rr-part1` | F 9/9, Q 1/1, S 1/1 |
| C5 | sy-s3c: s3c-phone-cacheonly-r1, s3c-phone-cacheonly-r2 | K3 | `rr-part1` | F 30/30, Q 2/2, S 2/2 |
| C6 | sy-s4 merge: s4-both-cacheonly-merge-r1, s4-both-cacheonly-merge-r2 | K5 | `rr-part2` | F 66/66, Q 2/2, S 2/2 |
| C7 | sy-s4 overwrite: s4-both-cacheonly-overwrite-r1 | K5 | `rr-part2` | F 33/33, Q 1/1, S 1/1 |
| C8 | sy-s4b: s4b-both-serverstopped-merge-r1 | K5 | `rr-part2` | F 27/27, Q 1/1, S 1/1 |
| C9 | sy-s4-b: s4B-both-cacheonly-bgsync-merge-r1 | K5 | `rr-part2` | F 33/33, Q 1/1, S 1/1 |
| C10 | sy-s5 merge: s5-save-merge-r1, s5-save-merge-r2 | K3 | `rr-part1` | F 18/18, Q 2/2, S 2/2 |
| C11 | sy-s5 overwrite: s5-save-overwrite-r1 | K3 | `rr-part1` | F 9/9, Q 1/1, S 1/1 |
| C12 | sy-s5-b (and its attempt): s5B-save-bgsync-merge-r1, s5B-save-bgsync-r1-attempt1 | K4 | `rr-part2` | F 18/18, Q 2/2, S 2/2; with its attempt not counted, `3-5-B-showed` holding |
| C13 | sy-s6 always merge: s6-alwaysmerge-r1 | K2 | `rr-part1` | F 9/9, Q 1/1, S 1/1 |
| C14 | sy-s6 check off: s7-nocheck-r1 | K2 | `rr-part1` | F 9/9, Q 1/1, S 1/1 |
| C15 | sy-s8: s8-reopen-r1, s8-reopen-r2 | K3 | `rr-part1` | F 30/30, Q 2/2, S 2/2 |
| C16 | sy-s9: s9-quickunlock-merge-r1 | K2 | `rr-part1` | F 9/9, Q 1/1, S 0/1; S: the launcher's date after QuickUnlock, the moment's |
| D01 | dx-save B41: save-B41 | X4 | `rr-part2` | F 16/16, Q 1/1, S 1/1 |
| D02 | dx-save B41id: save-B41id | X4 | `rr-part2` | F 16/16, Q 1/1, S 1/1 |
| D03 | dx-save B41aes: save-B41aes | X4 | `rr-part2` | F 16/16, Q 1/1, S 1/1 |
| D04 | dx-save B40: save-B40 | X4 | `rr-part2` | F 16/16, Q 1/1, S 1/1 |
| D05 | dx-save B40id: save-B40id | X4 | `rr-part2` | F 16/16, Q 1/1, S 1/1 |
| D06 | dx-save B40aes: save-B40aes | X4 | `rr-part2` | F 16/16, Q 1/1, S 1/1 |
| D07 | dx-save B41unk: save-B41unk-r1, save-B41unk-r2 | X4 | `rr-part2` | F 4/4, Q 2/2, S 2/2; refused in both runs as recorded, r2's device log the record's |
| D08 | dx-ch-entry: ch-entry | X4 | `rr-part2` | F 79/79, Q 0/1, S 1/1; Q: the record's s05 wait, a step not counted (18.10) |
| D09 | dx-ch-records: ch-records | X4 | `rr-part2` | F 79/79, Q 1/1, S 1/1 |
| D10 | dx-ch-group, as meant: ch-group | X4 | `rr-part2` | F 47/47, Q 1/1, S 1/1; held to the intended record, `2.4-s02` superseded (18.11) |
| D11 | dx-ch-group2: ch-group2 | X4 | `rr-part2` | F 31/31, Q 1/1, S 0/1; S: the record's listing of the step that stopped chain G2 (18.11) |
| D12 | dx-ch-delete: ch-delete | X4 | `rr-part2` | F 95/95, Q 1/1, S 1/1 |
| D13 | dx-ch-move: ch-move | X4 | `rr-part2` | F 30/31, Q 1/1, S 1/1; F: the chain's last file, the record's holding its stopped s02's move (18.11) |
| D14 | dx-ch-copy: ch-copy | X4 | `rr-part2` | F 47/47, Q 1/1, S 0/1; S: the record's listing of the step that stopped chain C (18.11) |
| D15 | dx-ch-copy2: ch-copy2 | X4 | `rr-part2` | F 63/63, Q 1/1, S 1/1 |
| D16 | dx-mf-ten, dx-mf mfPD (and its attempt): mfPD-r1, mfPD-r2, mfPD-r4, mfPD-r3 | X5 | `rr-part2` | F 42/44, Q 4/4, S 3/4; classes as the record: r1 and r2 ended, r4 never; mfPD-r3's attempt found the merge written, its file the recorded mfPD-r1's (2/2) |
| D17 | dx-mf-hang mfPDhang: mfPDhang-r1, mfPDhang-r2 | X5 | `rr-part2` | F 20/36, Q 2/2, S 1/2; classes: both ended, the record's r1 never did; held to mfPDhang-r2 |
| D18 | dx-mf mfDP: mfDP-r1, mfDP-r2, mfDP-r3 | X2 | `rr-part2` | F 54/54, Q 3/3, S 2/3; S: r3 the root's item count, which the record varies |
| D19 | dx-ext-merge extmPD: extmPD-r2, extmPD-r3 | X2 | `rr-part2` | F 32/32, Q 2/2, S 2/2; classes as the record: r2 ended, r3 never |
| D20 | dx-ext-merge extmDP: extmDP-r1, extmDP-r2 | X2 | `rr-part2` | F 32/32, Q 2/2, S 2/2 |
| D21 | dx-ext-reload extrPD: extrPD-r1, extrPD-r2 | X2 | `rr-part2` | F 32/32, Q 2/2, S 2/2 |
| D22 | dx-ext-reload extrPD, an entry added: extrPD-r3 | X2 | `rr-part2` | F 16/16, Q 1/1, S 1/1; its diff against DESK, as the record made it |
| D23 | dx-ext-reload extrDP: extrDP-r1 | X2 | `rr-part2` | F 16/16, Q 1/1, S 1/1 |
| D24 | dx-ext-save extsPD: extsPD-r1, extsPD-r2 | X2 | `rr-part2` | F 32/32, Q 2/2, S 2/2 |
| D25 | dx-ext-save extsDP: extsDP-r2 | X2 | `rr-part2` | F 16/16, Q 1/1, S 1/1 |
| D26 | dx-ow-fg diff equal: ow-fg-diff-equal-r1 | X3 | `rr-part2` | F 16/16, Q 1/1, S 1/1 |
| D27 | dx-ow-fg plus1: ow-fg-diff-plus1-r1 | X3 | `rr-part2` | F 16/16, Q 1/1, S 1/1 |
| D28 | dx-ow-fg plus5: ow-fg-diff-plus5-r1, ow-fg-diff-plus5-r2 | X3 | `rr-part2` | F 32/32, Q 2/2, S 2/2 |
| D29 | dx-ow-fg plus9: ow-fg-diff-plus9-r1 | X3 | `rr-part2` | F 16/16, Q 1/1, S 1/1 |
| D30 | dx-ow-fg plus10: ow-fg-diff-plus10-r1, ow-fg-diff-plus10-r2 | X3 | `rr-part2` | F 32/32, Q 2/2, S 2/2 |
| D31 | dx-ow-fg plus11: ow-fg-diff-plus11-r2, ow-fg-diff-plus11-r3 | X3 | `rr-part2` | F 32/32, Q 2/2, S 2/2 |
| D32 | dx-ow-fg plus15: ow-fg-diff-plus15-r2 | X3 | `rr-part2` | F 16/16, Q 1/1, S 1/1 |
| D33 | dx-ow-fg plus60: ow-fg-diff-plus60-r1, ow-fg-diff-plus60-r2 | X3 | `rr-part2` | F 32/32, Q 2/2, S 2/2 |
| D34 | dx-ow-fg earlier: ow-fg-diff-earlier-r1 | X3 | `rr-part2` | F 16/16, Q 1/1, S 1/1 |
| D35 | dx-ow-fg same equal: ow-fg-same-equal-r1 | X3 | `rr-part2` | F 16/16, Q 1/1, S 1/1 |
| D36 | dx-ow-fg same plus5: ow-fg-same-plus5-r1 | X3 | `rr-part2` | F 16/16, Q 1/1, S 1/1 |
| D37 | dx-ow-fg same plus60: ow-fg-same-plus60-r1 | X3 | `rr-part2` | F 16/16, Q 1/1, S 1/1 |
| D38 | dx-ow-fg ident plus60: ow-fg-ident-plus60-r1 | X3 | `rr-part2` | F 16/16, Q 1/1, S 1/1 |
| D39 | dx-ow-bg plus5: ow-bg-diff-plus5-r1 | X3 | `rr-part2` | F 16/16, Q 1/1, S 1/1 |
| D40 | dx-ow-bg plus60: ow-bg-diff-plus60-r1, ow-bg-diff-plus60-r2 | X3 | `rr-part2` | F 32/32, Q 2/2, S 2/2 |
| D41 | dx-ow-inplace plus5: ow-inplace-diff-plus5-r1 | X3 | `rr-part2` | F 16/16, Q 1/1, S 1/1 |
| D42 | dx-ow-inplace plus60: ow-inplace-diff-plus60-r1 | X3 | `rr-part2` | F 16/16, Q 1/1, S 1/1 |
| D43 | dx-ow-kill plus5: ow-kill-diff-plus5-r1 | X3 | `rr-part2` | F 16/16, Q 1/1, S 1/1; run again, Unlock having taken none of ten presses |
| D44 | dx-ow-lock plus5: ow-lock-diff-plus5-r1 | X3 | `rr-part2` | F 16/16, Q 1/1, S 1/1 |
| D45 | dx-ow-lock plus60: ow-lock-diff-plus60-r1 | X3 | `rr-part2` | F 16/16, Q 1/1, S 1/1 |
| D46 | dx-ow-noauto merge: ow-noauto-merge-plus60-r1 | X3 | `rr-part2` | F 16/16, Q 1/1, S 0/1; S: the preferences' `timeout_backup_key`, a moment of the run |
| D47 | dx-ow-noauto save: ow-noauto-save-plus60-r2 | X3 | `rr-part2` | F 16/16, Q 1/1, S 0/1; S: the preferences' `timeout_backup_key`, a moment of the run |
| D48 | dx-save HATT: save-HATT-r1, save-HATT-r2 | X4 | `rr-part2` | F 32/32, Q 2/2, S 2/2 |
| D49 | dx-mf mfHATT: mfHATT-r1, mfHATT-r2 | X2 | `rr-part2` | F 36/36, Q 2/2, S 2/2 |
| D50 | dx-mf mfHATTrev: mfHATTrev-r1 | X2 | `rr-part2` | F 18/18, Q 1/1, S 1/1 |
| D51 | dx-mf mfHHIST: mfHHIST-r1, mfHHIST-r2 | X2 | `rr-part2` | F 36/36, Q 2/2, S 1/2; S: r2 the root's item count, which the record varies |
| D52 | dx-mf-hang mfHNESTg: mfHNESTg-r1, mfHNESTg-r2 | X5 | `rr-part2` | F 8/8, Q 2/2, S 2/2; classes as the record: both never ended |
| D53 | dx-mf-hang mfHNESTe: mfHNESTe-r1, mfHNESTe-r2 | X2 | `rr-part2` | F 36/36, Q 2/2, S 2/2; classes as the record: both ended |
| D54 | dx-mf mfHNESTrev: mfHNESTrev-r1 | X2 | `rr-part2` | F 18/18, Q 1/1, S 1/1 |
| D55 | dx-mf mfStale on DXMFPD: mfStale-r1 | X2 | `rr-part2` | F 4/4, Q 1/1, S 1/1; on DXMFPD, which mfPD-r1 made |
| D56 | dx-ch-history: ch-history-r1 | X4 | `rr-part2` | F 63/63, Q 1/1, S 1/1 |
| D57 | dx-mf mfHL: mfHL-r1, mfHL-r2 | X2 | `rr-part2` | F 36/36, Q 2/2, S 2/2 |
| D58 | k2a-on-dx DXMFPD: k2a-DXMFPD | X6 | `rr-part2` | F 16/16, Q 1/1, S 1/1; on DXMFPD, made by mfPD-r1 |
| D59 | k2a-on-dx DXSAVE: k2a-DXSAVE | X6 | `rr-part2` | F 16/16, Q 1/1, S 1/1; on DXSAVE, made by D01 |
| D60 | k2a-on-dx DXAES: k2a-DXAES | X6 | `rr-part2` | F 16/16, Q 1/1, S 1/1; on DXAES, made by D03 |
| D61 | k2a-on-dx DXEDIT: k2a-DXEDIT | X6 | `rr-part2` | F 16/16, Q 1/1, S 1/1; on DXEDIT, made by D08 |
| D62 | k2a-merge-on-dx: k2a-merge-DXEDIT-DESK | X6 | `rr-part2` | F 16/16, Q 1/1, S 1/1; on DXEDIT; K2AM made again, as the record's |
| E1 | bg-off a: bg-a-amcoff-r1 | K4 | `rr-part2` | F 27/27, Q 1/1, S 1/1; times: "Merge changes?" 55.0 s after the thaw, outside 45 to 53 s, the miss |
| E2 | bg-on a: bg-a-amcon-r1 | K4 | `rr-part2` | F 27/27, Q 1/1, S 1/1 |
| E3 | bg-off b: bg-b-amcoff-r1 | K4 | `rr-part2` | F 27/27, Q 1/1, S 1/1 |
| E4 | bg-on b: bg-b-amcon-r1, bg-b-amcon-r2 | K4 | `rr-part2` | F 54/54, Q 2/2, S 2/2 |
| E5 | bg-off c: bg-c-amcoff-r1 | K4 | `rr-part2` | F 27/27, Q 1/1, S 0/1; S: the first screen after the kill FileSelectActivity, PasswordActivity in the record |
| E6 | bg-on c (and two more): bg-c-amcon-r1, bg-c-amcon-r2, bg-c-amcon-r3 | K4 | `rr-part2` | F 27/27, Q 1/1, S 1/1; and r2, r3 in r1's place: F 455/455, Q 19/19, times 14/14 each; r2's first screen after the kill FileSelectActivity |
| E7 | bg-off d: bg-d-amcoff-r1 | K4 | `rr-part2` | F 27/27, Q 1/1, S 1/1 |
| E8 | bg-on d: bg-d-amcon-r1, bg-d-amcon-r2, bg-d-amcon-r3 | K4 | `rr-part2` | F 66/81, Q 1/3, S 1/3; the crash in r2, not r1: read by class, r1 in r2's place 455/455 files, r3 455/455, r2 in r1's 445 of 461, its local backup rewritten |
| E9 | cancel-a: cancel-A-r1 | K4 | `rr-part2` | F 21/21, Q 1/1, S 1/1 |
| E10 | cancel-b: cancel-B-r1 | K4 | `rr-part2` | F 15/15, Q 1/1, S 1/1 |
| E11 | adv: adv-r1 | K5 | `rr-part2` | F 78/78, Q 1/1, S 1/1; turn 2 merged 29.8 s after Save, inside 25 to 33 s |
| E12 | sftp-s2 (and its host key attempt): sftp-s2-r1, sftp-s2-r1-hostkey | K6 | `rr-part2` | F 12/12, Q 2/2, S 2/2; with its host key attempt; S with the SFTP login's password field set aside, its dots as many as the invented password's characters |
| E13 | sftp-s4 (and its host key attempt): sftp-s4-merge-r1, sftp-s4-merge-r1-hostkey | K6 | `rr-part2` | F 36/36, Q 2/2, S 2/2; with its host key attempt; run again, the system's "isn't responding" having stopped its first run; S with the password field set aside |
| F1 | save: add-r1, add-r2 | gate | `rr-gate2` | F 2/2 blocks, Q 2/2 |
| F2 | source job edit | source | source jobs | no emulator case: the source harness's job, held to the record in 18.5 (`scripts\source\recorded\`) |
| F3 | source job rec | source | source jobs | no emulator case: the source harness's job, held to the record in 18.5 (`scripts\source\recorded\`) |
| F4 | merge: merge-AB-r1, merge-AB-r2 | gate | `rr-gate2` | F 2/2 blocks, Q 2/2 |
| F5 | merge: merge-BA-r1, merge-BA-r2 | gate | `rr-gate2` | F 2/2 blocks, Q 2/2 |
| F6 | dav: dav-AB-r1, dav-AB-r2 | gate | `rr-gate2` | F 4/4 blocks, Q 2/2 |
| F7 | dav: dav-BA-r1, dav-BA-r2 | gate | `rr-gate2` | F 4/4 blocks, Q 2/2 |

### 18.16 The move into place

<!-- cspell:ignore typepwck typepwdx kpdx kpd devstate notif davserve mksnew sverdict mexpect -->
<!-- cspell:ignore subfolder reread xrun -->

On 2026-12-08 the harness took the old way's place, on the maintainer's request that it be the
drop-in replacement for the legacy measurements as well: "instead of just dropping or retiring the
legacy parts, make sure that we take over any legacy part that we did not yet cover in the fast
part, and when that is done, move the fast part in place of the legacy. I don't need just a
subfolder fast, because that is somewhat confusing." The take-over was done in 18.14 and 18.15:
every batch on the corrected harness, 138 of the inventory's 154 rows run and proven, 15 held by
the source harness by design, and A-X12 with no counted run or claim in its record. This section
is the move: the harness into the old drivers' place, the old drivers taken away, the records and
the references the proofs read kept as records; two leftovers of 18.15; and the final gate, from
the new layout.

**The layout.**

| Place | What it holds |
| --- | --- |
| `scripts\` | the harness (`run.py`, `steps.py`, `wd.py`, `k2a_cases.py`, `k2a_bg_cases.py`, `kpdx_cases.py`, `kpd_cases.py`, `pace.py`, `session.sh`, `stage.ps1`, `env.sh`, `rclone.sh`, `fetch-tools.sh`, `tools.sha256`), its proof tools (`layout.py`, `console.sh`, `compare_*.py`, `scope.py`, `claims.py`, `thin.py`, `reread.py`, `intended.py`, `source_work.py`), and the first measurement's console steps `collect.sh`, `sync.sh`, `sync-all.sh`, `verdict.sh`, `sverdict.sh` and `expect.sh`, where they stood |
| `scripts\batches\`, `pace\`, `scopes\`, `expect\`, `probe\`, `source\`, `timing\` | as under `fast\` |
| `scripts\recorded\` | the kept runs and readings, as under `fast\recorded\` |
| `scripts\k2a\` | the scripts the harness runs on the device's side for Keepass2Android: the k2a-store family's `env.sh`, `root-setup.sh`, `wait-boot.sh`, `setprefs.sh`, `pull-cache.sh`, `events.sh`, `dav.sh`, `davserve.py` and `android.sha256`, the overwrite and synchronize measurements' `replace.sh`, `devstat.sh`, `prefs.sh`, `srv-put.sh`, `srv-stat.sh` and `mksnew.sh`, the background measurement's `notif.sh`, `watch.sh`, `devstate.sh`, `snap.sh`, `keep.sh`, `kill9.sh`, `deskstep.sh` and its `mksnew.sh` as `mksnew-bg.sh` |
| `scripts\kpdx\` | the KeePassDX measurement's pins, `env.sh`, `verify-apks.sh`, `install.sh`, `devstat.sh`, `replace.sh`, `kpdx-prefs.sh` and `fetch-kpdx.sh` |
| `scripts\kpd\` | the first measurement's pins of the three programs, `env.sh`, `verify-apks.sh`, `install.sh` and the setup's `fetch.sh`, `sdk-setup.sh` and `avd-create.sh` |
| `scripts\keepassdx\`, `scripts\k2a-background\` | those measurements' console steps: `chain.sh`, `collect.sh`, `item7.sh`, `item8.sh`, `mexpect.sh`, `sync.sh`; `expect.sh`, `sverdict.sh` |
| `recorded\flows\`, `recorded\keepassdx\flows\`, `recorded\k2a-background\flows\`, `k2a-store\recorded\flows\` | the flows of the first, overwrite and synchronize measurements, of the KeePassDX measurement, of the background measurement and of section 17 |
| the rest, unchanged | `recorded\`, `checks\`, `probe\`, `md5pair\`, `server\fetch-rclone.sh`, `k2a-store\probe\`, `k2a-store\recorded\`, `compare.py`, `run.ps1` |

`fast\` stood at `scripts\`'s depth, so every path inside it that climbs to this directory holds
unchanged. `k2a\`, `kpdx\` and `kpd\` are the layout `stage.ps1` staged them in inside WSL, so the
repository's layout and the staged layout are the same and each of the three is whole: its scripts
call only one another and source the `env.sh` beside them. The first measurement's `env.sh` went to
`kpd\` with the scripts that source it, so the harness's `env.sh` keeps its name. The console steps
find this directory from where they stand (`$M`), so none moved.

**What went where**, of the 13,708 files under this directory (the list, a line a file with its
place, was made from `git ls-files` before anything moved):

| Of them | Files | Where |
| --- | ---: | --- |
| the harness's code, batch files, pace files, scopes and claim lists | 146 | `fast\` to `scripts\` |
| the kept runs and the probes' kept outputs | 9,667 | `fast\` to `scripts\`, each `recorded\` as it was |
| the scripts of the device's side, and the setup | 38 | to `scripts\k2a\` (23), `scripts\kpdx\` (8) and `scripts\kpd\` (7) |
| the flows | 224 | to `recorded\flows\` (99), `recorded\keepassdx\flows\` (49), `recorded\k2a-background\flows\` (62), `k2a-store\recorded\flows\` (14) |
| the console steps | 14 | stay |
| the legacy records, the console part and the proof tools, RUN.md and the two rules | 3,480 | stay |
| removed | 139 | in git at `b2c202f4` |

Every move is a rename alone (`git mv`, commits `c4e945bd` and `c611aca3`, each file the same
bytes), so `git log --follow` finds each file's history; the paths followed in commits of their own.

**What was removed, and the last commit holding it: `b2c202f4`** (removed in `acf5162a`).

- the drivers and flow runners: the five `k.py` (the first measurement's, the overwrite
  measurement's later state, the KeePassDX, background and k2a-store measurements'), `k.sh`,
  `kk.sh`, `prep.sh`, `xrun.sh`, `explore.sh`;
- the run scripts and batch runners of the four families, every `run-*.sh` and `batch*.sh`,
  k2a-store's `session.sh`, `kill-batch.sh`, and their batch files (`scripts\batches\`,
  `scripts\batches-ow\`, `scripts\keepassdx\batches\`, `scripts\k2a-background\batches-ow\`,
  `k2a-store\batches\`);
- what `run.py` does itself: `emu-start.sh`, `teardown.sh`, `check.sh`, `pin.sh`, `server.sh` and
  `server-sftp.sh` (`rclone.sh` runs rclone with their flags), `interop-test.sh`, `ls-k2a.sh`,
  `wsl-tools.sh`, `wsl-tidy.sh`, `stage-apks.sh`;
- the old way's evidence writers (`evidence.sh`, `evidence-ow.sh`, `evidence-sy.sh`,
  `evidence-bg.sh`), `final-verdicts.sh`, whose part `console.sh` writes itself (18.11), and
  `runs-alike.sh`, which nothing runs;
- the copies of a kept script, each the same bytes (held by hash before): the other
  `root-setup.sh`, `wait-boot.sh`, `setprefs.sh`, `pull-cache.sh`, `events.sh` and `install.sh`,
  the background measurement's `prefs.sh`, `srv-put.sh` and `srv-stat.sh`, and its `env.sh`, which
  no script left in its directory sources;
- 18.1's timing runners, `ktime.py`, `run-m-timed.sh`, `run-dav-timed.sh` and `session-timed.sh`,
  which ran the old drivers.

The retirement of `edeb042c` (reverted in `9fdc3463`) was the list this removal was checked against:
it removed the same drivers, and the flows and the KeePassDX measurement's console steps besides,
which 18.7 to 18.15 made the proofs' references and steps; those stay.

**What stayed as a record, and why.**

- **The flows.** Every step of a ported case carries the line of its old flow,
  `<flow>.flow:<n>` and `k.py`'s command, as the record's step log has it (18.9);
  `scripts\probe\old_lines.py` holds each case's lines to those step logs, and a reader holds a
  step to its flow by that line. Nothing runs them; they are kept beside the records whose logs
  name them, as each paper's evidence held `flows\` beside its runs and logs. No tool walks those
  places for a `*.flow` (the checks' and comparisons' walks read dumps, diffs, verdicts and logs by
  name; the record held to itself reads as before, below).
- **The legacy records** (`recorded\`, `k2a-store\recorded\`, `md5pair\recorded\`), the papers'
  evidence: what every proof reads.
- **The kept runs and readings, the probes' outputs, the pace files, the scopes and the claim
  lists**: what the proofs of 18.7 to 18.15 read, each where it was under `fast\`.
- **`scripts\timing\split.py` and `recorded_split.py`**, with 18.1's output: `recorded_split.py`
  reads section 17's record and runs; `split.py` reads the logs of the timing runners, which went,
  and stays as the provenance of `old-*.txt` beside them.
- **`k2a-store\probe\`**, the fixture that writes section 17's bases and reads every run of its
  batch.

**What changed in the code** (`72256f9f`, and the fix the gate needed). Every path that named
`fast\` names `scripts\`; `checks\overwrite.py` reads the first measurement's pins in
`scripts\kpd\`; `.gitattributes` keeps the pins, the batch files and the pace at LF in their
places; the pace files were made again by `pace.py`, their first line naming `scripts\pace.py`,
the rest the same (`--check` 28 of 28). `stage.ps1` copies `scripts\` as it stands and leaves out
what the Windows side alone reads (every `recorded\`, the scopes, the claim lists, the source
jobs, the timing tools, the console steps of `keepassdx\` and `k2a-background\`), where it copied
`fast\` whole, about 10,000 files of kept runs at every stage; and it replaces the staged
`scripts\` whole, so that nothing staged before and since taken away stays there. Nothing is named
for the speed: the WSL work directory is `~/kpg-emulator` (it was `~/kpg-fast`), moved whole with
its tools, server, files and outputs; its variable `KPG_EMULATOR_WORK`, beside `KPG_EMULATOR_FLAGS`
(`KPG_ANDROID_WORK` is the old `env.sh` files' own); each state's snapshot `kpg-<state>` (it was
`kpg-fast` for `a` and `kpg-fast-<state>` for the others); `layout.py` writes `logs\batch-run.txt`
(the kept records keep their `batch-fast.txt`) and calls its input a run's work directory; the
modules name their directory `HERE` or `SCRIPTS`. "The fast pace" stays where it stands: it names
the harness's own pace against the record's (18.14), a real distinction. The emulator's image
keeps `kpg-fast-a-pin`, a snapshot of a state `a-pin` that an earlier run saved and did not take
away, made before this stage: left as it is.

**The leftovers of 18.15.**

1. **k.py's typing with a check.** `old_lines.py` took `typepwck` and `typepwdx` for the kind of
   `typepw`, so the session's typing in their place passed as the line's own command. `k.py`'s
   two typed the password by adb's keys and read the field back, `typepwdx` emptying it first and
   showing its text; the session sets the field whole and holds its length. Each is a kind of its
   own, and the session's typing in their place a named substitution: "a password typed whole by
   the session and held to its length, where k.py's typepwck and typepwdx typed it by adb's keys
   and read the field back", 184 steps of 167 case runs. Every case of every batch holds as
   before, 194 cases and 192 the same (`scripts\probe\recorded\old-lines-steps.txt`, made again),
   and `proofs.py` holds both ways: that substitution holds, and a `typepwck` line made `typepwdx`
   fails.
2. **Paths over 260 characters.** `reread.py` and `proofs.py` make their copies of the records,
   and `reread.py` the intended record, below a directory of their own in the system's temporary
   directory, taken away at the end; `reread.py`'s output directory holds its outputs alone, and
   `proofs.py` takes no directory. A reading with its outputs below a directory of 198 characters,
   where 18.15's copies would have passed 260, gave the kept summaries line for line (below).
3. **The stale snapshot** `kpg-fast-a-pin`: named above, left alone.

**Found on the way: a checkout's line ends.** The root `.gitattributes` checks a text file out
with CRLF on Windows. The kept runs in this worktree had been written LF by the scripts that kept
them; a reset that redid this stage's moves as renames alone checked them out again with CRLF,
and `proofs.py`'s edits of a copy, which
read with the line ends kept, then found no `\n` to match and stopped. Its edits read a copy's line
ends as LF and write LF; every comparison reads either alike. A fresh clone on Windows has the same
CRLF files, so before the move `proofs.py` held only in a worktree whose kept runs were LF.

**Found at the gate: Appium's manifest.** Appium keeps its driver's install path in a manifest of
its own (`node_modules\.cache\appium\extensions.yaml` below the tools' `appium\`), which the moved
work directory left naming `~/kpg-fast`: the gate's first run stopped at its first session, "Could
not find a driver for automationName 'UiAutomator2'" (kept as `run-attempt-1.log`).
`fetch-tools.sh` takes the manifest away before Appium lists its drivers, which writes it again
from what npm installed; run again in the moved directory, it held Node.js and both npm packages to
their pins as at its first run, and the gate's second run drove the emulator.

**How it is run, from here on.** Once, the setup, from the branch root and inside WSL (the
setup's scripts moved unchanged and were not run again here: this machine's SDK, device and APKs
are the measurements'):

```powershell
powershell.exe -NoProfile -File spikes\storage\android\run.ps1
powershell.exe -NoProfile -File spikes\storage\android\scripts\stage.ps1 -Bases <files>\bases
wsl.exe -d Ubuntu-24.04 -u root --cd <home> -- sh <home>/kpg-emulator/scripts/k2a/root-setup.sh <user> install
wsl.exe -d Ubuntu-24.04 -u <user> --cd <home> -- sh <home>/kpg-emulator/scripts/kpd/sdk-setup.sh
wsl.exe -d Ubuntu-24.04 -u <user> --cd <home> -- sh <home>/kpg-emulator/scripts/kpd/avd-create.sh
wsl.exe -d Ubuntu-24.04 -u <user> --cd <home> -- sh <home>/kpg-emulator/scripts/kpd/fetch.sh
wsl.exe -d Ubuntu-24.04 -u <user> --cd <home> -- sh <home>/kpg-emulator/scripts/kpdx/fetch-kpdx.sh 4.5.8
wsl.exe -d Ubuntu-24.04 -u <user> --cd <home> -- sh <home>/kpg-emulator/scripts/fetch-tools.sh appium
```

`kpd\fetch.sh` fetches the three pinned APKs into `~/storage-measure/dl`, which `kpd\verify-apks.sh`
and `install.sh` read; the KeePassDX measurement's `kpdx\verify-apks.sh` reads its own
`~/kpdx-measure/dl`, where `fetch-kpdx.sh` fetches KeePassDX and Keepass2Android's file is a copy of
the first directory's, as on this machine. `run.py` holds each program a run drives to its pin and
installs it from that file where the device's is another.

Each run: `run.ps1`, whose probe builds and synchronize pair `stage.ps1` stages, then the stage and
a session over the batch files of the run (`scripts\batches\`, a file or several):

```powershell
powershell.exe -NoProfile -File spikes\storage\android\scripts\stage.ps1 -Bases <files>\bases
wsl.exe -d Ubuntu-24.04 -u root --cd <home> -- sh <home>/kpg-emulator/scripts/session.sh <user> <home>/kpg-emulator/scripts/batches/<batch>.txt...
```

The run leaves its step logs in `~/kpg-emulator/out/runs/`, its files in
`~/kpg-emulator/work/runs/` and section 17's in `~/kpg-emulator/files/pulled/`. Section 17's batch
is read and compared with the gate's commands of 18.13; a family's batches are laid out with
`layout.py --dump` and `console.sh` (18.7, 18.10) and read with the comparisons, scopes and claim
lists of 18.13, as `reread.py`'s recipes read the kept runs.

**The final gate, from the new layout.**

- **ruff** over the 33 Python files of `scripts\`: clean, as `c67b0e0e` left `fast\`.
- **`run.ps1`** and its five checks: exit 0 in 68 s; `tables.py` 386 of 388, and its base claims
  3 of 3 on the fresh bases, `overwrite.py` 115 of 117, `k2a_synchronize.py` 203 of 204,
  `keepassdx.py` 266 of 278, `k2a_background.py` 149 of 154, each short by its known claims alone;
  `compare.py`, nothing differs.
- **The proof tools.** `proofs.py`, 18.13's takings away, exchanges and moved moments with 18.14's
  steps and this section's two: 49 of 49 as they must (`scripts\probe\recorded\proofs.txt`, made
  again). `pace.py --check`: 28 of 28. The record held to itself by every comparison and check
  (`reread.py self`): its 27 lines as kept, every part's files, logs, classes and times the same
  and each check's count as before.
- **`old_lines.py`** over every case of every batch but section 17's, the crash batches and the
  pace batch: 194 cases, 192 the same, the other two B-6d's attempts, short of the press that
  landed on no line, as in 18.14 and 18.15; its table with the new line above.
- **A kept run read again**: `reread.py rr-part2 restart crashes`, its outputs below a directory
  of 198 characters: all 77 lines as 18.15 kept them (KeePassDX's files 1480 and 1503 of 1523, the
  background part's 445 of 461 and the synchronize part's 179 of 179, the classes 11 of 11, the
  times 13 of 14, the checks 94, 241, 129 and 82, each list 0 unexpected); the four readings with
  `self` in 113 s.
- **Section 17's batch on the emulator** (`scripts\recorded\move-gate\`, 2026-12-07 23:54 to
  2026-12-08 00:08 UTC): the first attempt stopped at its first session (Appium's manifest,
  above). The second: 10 of 10 cases ended, the files read as the record (14 of 14 blocks, none
  recorded with no fresh block) and the questions as the record (10 of 10 logs, none missing), in
  13.8 minutes, 11.8 of them the cases (18.15's gate took 12.2). No emulator ended or hung in a
  load; a load took 19.3 s, the slow load of 18.3. Nothing ran after it: no emulator, Appium
  server, WebDAV server or adb server; WSL's caches dropped; and the image holds
  `kpg-fast-a-pin` alone, the run's `kpg-a` taken away at its end.

**The commits**, after `b2c202f4`: `acf5162a` (the old path removed), `c4e945bd` (the tools laid
out as staged, the flows beside the records), `c611aca3` (the harness into `scripts\`), `72256f9f`
(the paths and names), `35db75bd` (the leftovers), `e1ecdd41` (Appium's manifest, and the gate's
run kept) and this section's.
