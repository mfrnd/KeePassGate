# The Android measurements

<!-- cspell:ignore drvfs SHASUMS devsaved cachesaved serversaved davrequest DXSAVE DXAES DXEDIT DXMFPD -->

Keepass2Android 1.15-r6, KeePassDroid 2.7 and KeePassDX 4.5.8 against databases holding every
candidate carrier for KPG data and the store as `master` writes it, on an emulated Android 11
device, every file they leave read back with KeePassLib 2.62 and synchronized into KeePass again;
and Keepass2Android 1.16-r2 through the same cases (5.10). These papers report it, each named after
its question:

| Paper | What it asks | Short name here |
| --- | --- | --- |
| `papers\ground\measured-android.md` | what each program's save, edit and merge does to every carrier of KPG data | measured |
| `papers\ground\measured-overwrite.md` | when Keepass2Android and KeePassDroid write an older copy over a newer file | overwrite |
| `papers\ground\measured-k2a-synchronize.md` | Keepass2Android's own synchronization of a database on a WebDAV server | synchronize |
| `papers\ground\measured-keepassdx.md` | KeePassDX 4.5.8 in full: every operation, both merge paths, its overwrite | keepassdx |
| `papers\ground\measured-k2a-background.md` | Keepass2Android's background synchronization with nobody to answer | background |
| `papers\ground\measured-k2a-store.md` | Keepass2Android over two files the product at `master` `7a728d2d` wrote | k2a-store |
| `papers\ground\measured-bins.md`, its phone sections 3.1, 3.3 and 4.4 | which recycle bin each phone program makes and keeps, and the record of the bin over their merges | bins |
| `papers\ground\measured-k2a-1.16-r2.md` | whether what the others report of Keepass2Android 1.15-r6 holds on its release 1.16-r2 | 1.16-r2 |

"measured 2.1" means section 2.1 of the first, and so on. `papers\ground\ground-android.md` read
the same programs' source and measured the MD5 pair of its section 5.1 on the console; "ground
5.1" is that section.

Everything behind them is here: the database builders and readers (`probe\`), the MD5 probe
(`md5pair\`), the emulator's harness (`scripts\`, section 5), and **the ground** (`ground\`): one
full run of every batch of the harness, laid out as the papers name their evidence, which every
paper cites and every check of `checks\` reads. A later run is held to the ground (5.6).

The ground ran on 2026-12-08: 226 cases in six sessions on the emulator, and in a seventh, g6, four
cases more and one case again (5.5); on 2026-12-11 an eighth, g7, ran a case eight times more, and
on 2026-12-12 a ninth, g9, the same case sixteen times more and the race's eight cases again, and
a tenth, g10, two of those sixteen again; and the same day, for the recycle bin, an eleventh, g11,
Keepass2Android's and KeePassDroid's bins cases, a twelfth, g12, KeePassDX's, and a thirteenth,
g13, KeePassDX's external change; all laid out into `ground\`, where every claim of the six checks
holds (section 3).

## 1. Where the papers' evidence is

Every paper names its evidence by its place in this directory: the ground's parts for what the
emulator left, the probes' and the MD5 probe's outputs for what the console made.

| Evidence | Here |
| --- | --- |
| the files each program was given, read back | `ground\base\`, and `base\` of each part below |
| the first measurement's runs, step 8, step logs | `ground\runs\<program>\<run>\`, `ground\sync\<label>\`, `ground\logs\runs\<program>\` (an attempt below `not-counted\`) |
| the overwrite measurement's | `ground\overwrite\`: `base\`, `runs\`, `not-counted\`, `logs\` (`verdicts.txt`, `explore\`) |
| the synchronize measurement's | `ground\k2a-synchronize\`: `base\`, `runs\<run>\` (with `keepass-sync\`), `logs\sync\`, `logs\sverdicts.txt`, `server\` (rclone's log and `SHA256SUMS`) |
| the KeePassDX measurement's | `ground\keepassdx\`: `base\` (the four `DX*` made by its cases), `runs\` and `B\` (its merge paths), `expect\` (KeePass's own merges), `sync\` (the way back), `item8\`, `not-counted\`, `logs\` |
| the background measurement's | `ground\k2a-background\`: as the synchronize measurement's, with `logs\expect-<run>.txt` and the SFTP server's log |
| the runs beyond the measurements' batches | `ground\repeats\k2a-background\` |
| the k2a-store measurement's | `ground\k2a-store\`: `read.txt` (the emulator's files), `source\read.txt` (the source harness's), `logs\k2a\`, `logs\k2a-dav\`, `made.txt` (the two files as the product read them) |
| the crash batch's, and every crash | `ground\k2a-crash\logs\k2a-dav\`, `ground\crashes.txt` |
| the bins measurement's, `measured-bins.md` 3.1, 3.3 and 4.4 | `ground\bins\`: `read.txt` (the reading of every file its cases pulled), `logs\runs\<program>\` |
| Keepass2Android 1.16-r2's, `measured-k2a-1.16-r2.md` | `ground-k2a-1.16-r2\`: the parts above of the batches it ran, laid out as the ground's, with its own `sessions\` and `crashes.txt` (5.10) |
| the sessions | `ground\sessions\<session>.log` (each session's run log: the emulator, the pins, every load and case), `layout.txt`, `console.txt` |
| the bases' making, the side fact of measured 1.3 | `probe\` (section 4), `probe\recorded\base-memprot\`, `probe\recorded\keepasslib-memprot-reset.txt` |
| `logs\md5pair.log` and `out\md5pair\` in ground 5.1 | `md5pair\recorded\md5pair.log` and `md5pair\recorded\md5pair\` |
| `spikes\storage\probes\ground-android\src\` in ground 0 | not here: the sources' clones, section 10 |
| `<home>`, `<the password>`, `<invented>` | the WSL user's home; the throwaway files' password; the WebDAV and SFTP password a run invents |
| `<scratch>`, `<scratchpad>`, `<worktree>` | the directory the ground was laid out in, the session's scratch directory above it, and the branch's worktree, in the layout's and the console steps' outputs |

## 2. The runs

| Run | Command, from the branch root | Writes | Takes |
| --- | --- | --- | --- |
| R1, the console part | `powershell.exe -NoProfile -ExecutionPolicy Bypass -File spikes\storage\android\run.ps1` | `work\base\`, `work\keepassdx\`, `sync\base\`, `md5pair\out\`, `out\*.txt` | 70 s |
| R2, the emulator | section 5.2 | inside WSL, `~/kpg-emulator/` | the ground's sixteen sessions, 19.7 hours (5.5) |
| R3, a run laid out | section 5.4 | a record of the ground's layout | the ground's, 33 minutes |
| R4, a record held to the ground | section 5.6 | `<out>\`, and prints | the ground against itself, 90 s |

`run.ps1` builds the probe, makes and dumps the bases, runs the MD5 probe, runs `checks\tables.py`
twice (on the ground, and its base claims on the fresh bases), builds the overwrite and synchronize
measurements' state of the probe and makes and dumps their bases with it, builds the KeePassDX and
background measurements' states and makes and dumps the KeePassDX bases, runs the other four checks
on the ground, and ends with `compare.py`, which exits 0 when nothing differs. What a run needs:
Windows PowerShell 5.1, the .NET SDK, `uv`, and KeePass 2.62, which `tools\KeePass.ps1` provides.
Nothing shows a window. `out\`, `work\`, `sync\`, `server\rclone-dl\` and `server\root\` are
gitignored; every database a run makes is in one of them.

## 3. Every claim, and whether the ground holds it

Each check states its paper's claims over the ground, every cell of every table among them, and
exits 0 when exactly the claims its list in `scripts\expect\` names do not hold, each with why.

| Paper | Check | Claims | Hold on the ground | Its list |
| --- | --- | ---: | ---: | --- |
| measured | `checks\tables.py` | 394 | 394 | `expect\tables.txt`: none |
| overwrite | `checks\overwrite.py` | 123 | 123 | `expect\overwrite.txt`: none |
| synchronize | `checks\k2a_synchronize.py` | 209 | 209 | `expect\k2a-synchronize.txt`: none |
| keepassdx | `checks\keepassdx.py` | 276 | 276 | `expect\keepassdx.txt`: none |
| background | `checks\k2a_background.py` | 164 | 164 | `expect\k2a-background.txt`: none |
| bins | `checks\bins.py` | 151 | 151 | `expect\bins.txt`: none |

`checks\tables.py --bases` holds measured 1.3's three base claims on the bases `run.ps1` makes
again, and `scripts\compare_times.py` the background paper's 16 times on the ground. k2a-store's
tables are the product's reading of the files, `ground\k2a-store\read.txt` and
`ground\k2a-store\source\read.txt`, which a later run is held to block by block (5.6).

Every other statement of the papers is marked read, a source at the releases of section 10, which
no probe here makes, or restates a table.

## 4. `probe\`: the database builder and reader

`StoreProbe.exe`, over KeePassLib 2.62. `make <dir>` writes the bases `S-argon`, `S-aes`,
`S-aes-nocd` and `S-aes-plain` and the merge pair `C` and `P` (measured 1.3); `dump` and `dumpdir`
read a file into the sorted line-per-item dump every comparison uses (measured 1.4); `sync <target>
<source> <out>` is KeePass's own Synchronize, `PwDatabase.MergeIn` with
`PwMergeMethod.Synchronize`, which `sync.sh` runs in both directions for step 8 (measured 5).

**Which source wrote which file.** `run.ps1` made the bases the ground's sessions were given on
2026-12-08, before the first session, and their dumps are the ground's `base\`; every dump of a
pulled file and every step-8 file is later. The one exception is
`probe\recorded\base-memprot\`, written on 2026-11-15 by the version of `Store.cs` before this one,
which turned "protect user name" on; that version was replaced eight seconds later and not kept.
The comment in `Store.cs` where the protection is set names this record as the reason the bases keep
KeePassLib's defaults.

| Number | Quoted in | The ground | Reproduced |
| --- | --- | --- | --- |
| `KPG.Record` of 2861 characters | measured 1.3 | `len=2861` | yes |
| `authority.p12`, 3000 bytes, protected, and the same bytes as `copy.p12` | measured 1.3 | `len=3000 sha=86f51de7a0078da7` on both | yes |
| `e1.txt`, 600 bytes; `added-c.bin`, 1500 bytes | measured 1.3 | 600, 1500 | yes |
| three history items at +1 h, +2 h, +3 h, current at +4 h, on R1 and on E1 | measured 1.3 | 11:00, 12:00, 13:00; 14:00 | yes |
| Argon2d, 2 iterations, 1 MiB, 1 lane; KDBX 4.1 | measured 1.3 | `it=2 mem=1024KiB par=1`, 4.1 | yes |
| AES-KDF, 60000 rounds; `S-aes-plain` KDBX 4.0 | measured 1.3 | `rounds=60000`, 4.0 | yes |
| `HistoryMaxItems` 8, `HistoryMaxSize` 5 MiB, `MaintenanceHistoryDays` 200 | measured 1.3 | 8, 5242880, 200 | yes |
| D1 at +6 min, D2 at +7 min | measured 1.3 | 10:06, 10:07 | yes |
| every cell of the merge pair: +5 h, +6 h, +7 h, `NC`, `NP`, `X1`, `X2`, `Y1`, `Y2`, G's notes, `Y3` | measured 1.3 | as the table gives | yes |
| every line of the six base dumps after the first | measured 1.4 | 422, 422, 419, 419, 474, 488 lines | yes |
| a base with "protect user name" on came back from KeePassLib's open and save with every `UserName` unprotected, 42 lines | measured 1.3 | `probe\recorded\keepasslib-memprot-reset.txt`, 42 lines | not run, section 8 |

"Reproduced" is whether `run.ps1`, run again, makes the same: every base's dump is the ground's line
for line but the first, which names the file's SHA-256, since the salts and IVs of every save change
it. `checks\tables.py` names these claims `1.3-bases`, `1.3-aes`, `1.3-pair` and `1.3-memprot`, and
`run.ps1` runs the first three against the fresh bases too.

**Changes to run it here.** `Probe.csproj`: the `HintPath` of `KeePass` from the product
worktree's `.keepass\2.62\KeePass.exe` to `$(KeePassExe)`, which the branch's
`Directory.Build.props` defines as the same pinned file, and its comment from "the KeePass.exe the
review4 worktree provides" to "the KeePass.exe the branch provides", since the comment named a
local worktree. `Store.cs`: none. The `KeePass.exe` beside the built probe has the SHA-256 the
reports quote, `AFB89B74...C3F3`. And an `ItemGroup` that removes `overwrite\**` from the project's
sources, so that the overwrite and synchronize measurements' state of the probe in
`probe\overwrite\`, which is a project of its own, is not compiled into this project.

## 5. The emulator

<!-- cspell:ignore Appium appium uiautomator UiAutomator Maestro maestro davserve rclone sverdict -->
<!-- cspell:ignore mexpect notif devstate devstat davquick amcon amcoff logcat Uuids paced RUNSY -->

Keepass2Android 1.15-r6, KeePassDX 4.5.8 and KeePassDroid 2.7 run on an emulated Android 11
device inside WSL 2, driven by `scripts\run.py` over a live Appium session. Every case of every
measurement is a case of that harness, written in the vocabulary of `scripts\steps.py`; a run of
batch files leaves step logs and the files each case left, which `scripts\layout.py` lays out as
the papers' evidence is laid out, and the families' own scripts read back. **The ground**,
`ground\`, is one full run of every batch, laid out so: the checks of `checks\` read it, and a later
run is held to it (5.6).

### 5.1 Setup

What runs where. Windows makes and reads the databases (the probes, `run.ps1`), stages the harness
into WSL (`scripts\stage.ps1`) and lays a run out and reads it (`layout.py`, `console.sh` in Git
Bash, the comparisons and checks through `uv`). WSL runs the emulator, the Appium server, the
WebDAV and SFTP servers and `run.py`. WSL's drive mounts do not work for a process under a basic
user token on this machine (`wsl.exe` answers "Failed to translate" for the working directory, and
a `mount -t drvfs` as root fails to reach the Plan 9 server), so nothing under `/mnt/c` is read or
written: everything crosses through `\\wsl.localhost\Ubuntu-24.04\`. And a session is one
`wsl.exe` invocation from start to end, so that the instance stays up while the emulator runs.

Once, from the branch root, nothing elevated (`<home>` the WSL user's home, `<user>` that user):

```powershell
powershell.exe -NoProfile -File spikes\storage\android\run.ps1
powershell.exe -NoProfile -File spikes\storage\android\scripts\stage.ps1 -Bases <files>\bases
wsl.exe -d Ubuntu-24.04 -u root --cd <home> -- sh <home>/kpg-emulator/scripts/k2a/root-setup.sh <user> install
wsl.exe -d Ubuntu-24.04 -u <user> --cd <home> -- sh <home>/kpg-emulator/scripts/kpd/sdk-setup.sh
wsl.exe -d Ubuntu-24.04 -u <user> --cd <home> -- sh <home>/kpg-emulator/scripts/kpd/avd-create.sh
wsl.exe -d Ubuntu-24.04 -u <user> --cd <home> -- sh <home>/kpg-emulator/scripts/kpd/fetch.sh
wsl.exe -d Ubuntu-24.04 -u <user> --cd <home> -- sh <home>/kpg-emulator/scripts/kpdx/fetch-kpdx.sh 4.5.8
wsl.exe -d Ubuntu-24.04 -u <user> --cd <home> -- sh <home>/kpg-emulator/scripts/fetch-tools.sh appium
wsl.exe -d Ubuntu-24.04 -u <user> --cd <home> -- sh <home>/kpg-emulator/rclone/spikes/storage/android/server/fetch-rclone.sh
```

- **The device** `kpg30`, made by `kpd\avd-create.sh`: the `google_apis` x86_64 system image of API
  30, a pixel_5 with 4 cores, 3072 MB, 6 GB of data and a hardware keyboard, so that no on-screen
  keyboard covers the screen; emulator 37.2.13.0 from the SDK `kpd\sdk-setup.sh` installs from
  Google's command-line tools, held to their pinned SHA-256. `k2a\root-setup.sh` opens KVM to the
  user and installs the packages a run needs, as root.
- **The programs.** `kpd\fetch.sh` fetches the APKs into `~/storage-measure/dl`, and
  `kpdx\fetch-kpdx.sh` KeePassDX's into `~/kpdx-measure/dl`, Keepass2Android's there copies of the
  first's. Each is pinned three times over: its file's SHA-256, the SHA-256 of the one certificate
  that signed it, and where it is downloaded from, in `kpd\android.sha256` (the three programs and
  the SDK) and `kpdx\android.sha256` (KeePassDX, Keepass2Android and the SDK), each line a line of
  the root `android.sha256`. `run.py` holds the APK of every program the run drives to its hash
  and its signer through `verify-apks.sh` at the start of a run, and installs a program from its
  pinned file where the device's installed APK is another, the package uninstalled first
  (`programs_in_place`).
- **The release of Keepass2Android, a session's choice.** 1.15-r6 is the measurement's release
  and every run's unless the session names another: `session.sh <user> --k2a 1.16-r2 <batch>...`
  hands `--k2a` to `run.py`, which then holds `k2a-1.16-r2` to its pin and its signer by the same
  `verify-apks.sh` and installs it from its pinned file, and changes nothing else a run does. The
  run log's first line names the release (`..., Keepass2Android 1.16-r2`), and its programs' lines
  the installed APK's version and hash. 1.16-r2 (2026-11-30), the newest release on 2026-12-06, is
  pinned as 1.15-r6 is, by the digest GitHub reports for its asset and by the one certificate that
  signed 1.15-r6: its line is in the root `android.sha256` and beside 1.15-r6's in the copies of the
  families that drive Keepass2Android without KeePassDroid, `k2a\` and `kpdx\`. `kpd\`'s, whose
  three programs the first measurement's sessions held together (overwrite 1.1), pins 1.15-r6
  alone, so a run that drives KeePassDroid is refused at another release. `probe\k2a-release.sh
  <user> k2a-1.16-r2` fetches it into `~/storage-measure/dl` by the family's pins and puts it on the
  device outside a run, and the KeePassDX measurement's `dl` keeps a copy of it, as of 1.15-r6.
- **The driver.** `fetch-tools.sh appium` fetches Node.js 24.22.3 and, through npm, Appium 4.0.0
  and its UiAutomator2 driver 9.2.0 into `~/kpg-emulator/tools/`, each held to `tools.sha256`:
  Node.js to its release's `SHASUMS256.txt`, the two packages to the registry's integrity values.
  Appium drives the screen over one live session: a find takes 30 to 100 ms and a press 0.2 to
  0.4 s, from the same Python that pushes files and reads the server between two presses
  (`scripts\probe\probe_tools.py`, `scripts\probe\recorded\probe-tools.txt`). Maestro 2.12.1, the
  other driver measured there, costs 12 to 44 s before each flow's first command and keeps the
  device's one UiAutomation connection after its process ends; it is pinned in `tools.sha256` for
  that probe alone. Appium keeps its driver's install path in a manifest of its own, which
  `fetch-tools.sh` takes away before Appium lists its drivers, so that a moved work directory does
  not keep naming the old place.
- **The servers.** `server\fetch-rclone.sh` fetches rclone v1.68.2 for linux-amd64, pinned in the
  root `android.sha256` and held to rclone's published `SHA256SUMS`; `scripts\rclone.sh` serves
  `~/kpg-emulator/server/root/` over WebDAV on port 8080 and over SFTP on port 2022, with the user
  `kpg` and a password `session.sh` invents for each run, its SFTP host keys kept in
  `server/sftp-cache/`. The k2a-store measurement's cases reach `k2a\davserve.py` through
  `k2a\dav.sh` on the same port. The emulator reaches both as `10.0.2.2`.
- **The bases.** `run.ps1` makes every base the probes make (section 4): the first measurement's
  six and the overwrite measurement's four in `work\base\`, the synchronize pair in `sync\base\`,
  the KeePassDX measurement's 22 in `work\keepassdx\base\`. The k2a-store measurement's `big-A` and
  `big-B` are the product's, written by `k2a-store\probe\K2aStoreFilesTests.cs` in a product tree at
  `master` `7a728d2d` (`run-test.ps1 -Test Write_the_bases`). `stage.ps1 -Bases <dir>` stages a
  directory's bases into `~/kpg-emulator/files/bases/`; the KeePassDX measurement's OLD and NEW-*
  share their names with the overwrite measurement's, so a session of the KeePassDX batches has them
  staged over the others (`-Only` stages bases by name).
- **Windows' page combining off.** The Windows machine the emulator runs on has page combining
  turned off, since 2026-12-11 at 17:39 UTC: in an elevated PowerShell, `Disable-MMAgent
  -PageCombining`, which `Get-MMAgent` then shows as `PageCombining : False`, and which
  `Enable-MMAgent -PageCombining` undoes. With it on, Windows takes the pages of every process that
  hold one byte value over and over out of memory about every 15 minutes, and the first snapshot
  load after each such pass takes 18 to 25 s (5.7). The setting is the machine's, outside the
  harness, and made by its owner. It was on again for the sessions g14 to g16 alone (5.5) and the
  proofs of 5.7 between them, from 07:49:40 UTC on 2026-12-13, turned on by its owner with
  `Enable-MMAgent -PageCombining` and no restart, to 11:51:43 UTC on 2026-12-14, turned off with
  `Disable-MMAgent -PageCombining`.

`stage.ps1` copies `scripts\` into `~/kpg-emulator/scripts/` as it stands, the scripts of `k2a\`,
`kpdx\` and `kpd\` with the work directory written into their `env.sh`, and leaves out what the
Windows side alone reads (the scopes, the claim lists, the source jobs, the console steps of
`keepassdx\` and `k2a-background\`); it replaces the staged `scripts\` whole, so that nothing staged
before and since taken away stays there. Beside it: the two probes the background measurement's
scripts run through WSL's interop, the synchronize pair, `fetch-rclone.sh` with the root
`android.sha256`, and the bases named.

### 5.2 A run

Each run is the stage and one session over the batch files of the run (`scripts\batches\`), from the
branch root:

```powershell
powershell.exe -NoProfile -File spikes\storage\android\scripts\stage.ps1 -Bases <files>\bases
wsl.exe -d Ubuntu-24.04 -u root --cd <home> -- sh <home>/kpg-emulator/scripts/session.sh <user> <home>/kpg-emulator/scripts/batches/<batch>.txt...
```

`session.sh` opens KVM to the user (`k2a\root-setup.sh`), invents the run's WebDAV and SFTP
password, which reaches the servers and the cases through the environment and is written nowhere,
and runs `run.py` as the user. A batch line is `<case> <opened base> <arriving base or -> <tag>`
and the case's variables (`run.py`'s docstring names each). The run, in order:

1. **The emulator**, `kpg30`, headless and without wiping, able to take snapshots
   (`-no-snapshot-load -no-snapshot-save` keep the boot cold and the quick-boot state unwritten),
   with `ANDROID_SNAPSHOT_COMPRESS=0` in its environment (5.7), every lock of `kpg30` left by an
   emulator of it that has gone taken away first, a line for each in the run's log (`stale_locks`,
   5.7); `k2a\wait-boot.sh` waits for the boot and sets root, animations off and the screen kept
   on, every wait of it bounded, and a first start that does not boot ends the run. Each program
   the batches drive is held to its pin, as 5.1 has it.
2. **The Appium server and a session**, which installs its driver's server on the device.
3. **The starting states** the batches' cases start from, each prepared once and saved as a
   snapshot of its own, `kpg-<state>`:

   | State | Program | How it is left | Cases |
   | --- | --- | --- | --- |
   | `a` | Keepass2Android | data cleared, preferences A (only "Allow cleartext HTTP" stored), all-files access allowed, started, its first-start notices answered, the system file picker opened once and left in Download with nothing picked; touch and hold 1.5 s | the k2a-store measurement's |
   | `none`, `none-pin` | Keepass2Android | nothing stored; access allowed, the picker opened once and left in Download, then the program cleared again and never started, its access allowed again; touch and hold at Android's 0.4 s; `none-pin` with the screen lock PIN 4826 of the QuickUnlock cases | the first and overwrite measurements', K2A on KeePassDX's files |
   | `dx` | KeePassDX | the same, its own first start | the KeePassDX measurement's and the first measurement's KeePassDX cases |
   | `kpd` | KeePassDroid | the same, its first-start notices answered | KeePassDroid's |
   | `sa`, `sa-pin`, `b` | Keepass2Android | data cleared and preferences A or B alone, no access allowed and no picker opened; `sa-pin` with the PIN | the synchronize and background measurements' |

   The case's own steps start the program, as each measurement's runs did. The picker, left in
   Download, opens there at the case's first press; a picker that does not show the file within
   10 s is taken to Download by the device's root. Where a preparation waits for the program's
   start screen, Android's dialog for a program not responding is answered with Wait, a line
   naming the program it was about (`not_responding`, 5.7).
4. **Each case**: the program stopped, so that it closes its connections while the device still
   knows them (5.7); where the watch has marked a pass since the load before, the emulator's
   memory read first by eight threads (5.7), unless the case's batch line has
   `WARM=off`, which leaves the load plain and the watch marking the passes all the same; its
   state's snapshot loaded, 1.2 to 3.5 s; the device's clock set to the host's, since a load
   brings back the clock as it was saved; a new session, since a load ends the driver's
   instrumentation; the opened base put in place as the case's kind has it; the case's steps;
   and, 2 s after its last step in the measurements' kinds (all but the k2a-store measurement's),
   as their runs waited, everything it left pulled: every file in Download, or the server's file
   and the cache, into `work/runs/<program>/<tag>/`, each with a line of its hash, size and time.
   A case that ended without a failure copies its file to
   `files/pulled/<program>/<tag>.kdbx` with a line in `files/pulled/manifest.txt`. A failed case
   keeps the device's whole system log and its network state beside its step log (`<tag>.logcat`,
   `<tag>.net`; they name the device's packages and paths and are not committed). An emulator that
   ended or hung before a load or in it is started again, cold, up to three times, every state
   prepared and saved again, a start whose preparation meets the device not answering or not
   showing what it waits for counting among the three starts, the run ending after the third,
   and the case it stopped runs again, once. A case under which the device, adb or the Appium
   session stops answering fails, whatever form that takes (`guarded`):
   an adb call or a request to the session left unanswered past its bound, the session's connection
   refused or broken off, or an error answer of the driver or of adb with the emulator found ended
   or hung. Anything else a case raises is a defect of the harness and ends the run. With the
   emulator found ended or hung after a failed case, the case runs again the same way, its first
   step log kept beside as `<tag>.log.ended`. A case during which the watch marked a pass, its
   zeros read slow against its random bytes, is named so in its step log, on its `CASE` line and
   in the run's last lines, to be run again where its timing is what it observes (5.7).
5. **The end**: the PIN taken away if a state set it, the snapshots deleted, the driver's server
   uninstalled, the emulator, the servers and adb stopped.

**The kinds of case**, by how the opened file is put in place and what is pulled after: `main` and
`op` push it to Download; `ow` pushes it with its time set to the device's clock less 600 s, as the
overwrite measurement gave it; `B` is the KeePassDX measurement's merge paths, the case's steps
pushing the arriving copy beside it; `explore` pulls nothing; `dav` puts it on `davserve.py`; `sy`
on rclone's WebDAV server, the server's file and the cache stated and pulled after; `sftp` the same
over rclone's SFTP server beside it. A `sy` or `sftp` case keeps the device log's fatal exceptions
in `<tag>.logcat.txt` beside its step log.

**The steps** are `steps.py`'s vocabulary, each case a list of them in `k2a_cases.py`,
`k2a_bg_cases.py`, `kpdx_cases.py` and `kpd_cases.py`. Every step is logged with its UTC time under
its label, the name its case file gives the routine and the step's number in it
(`k2a-ow-edit:14 sleep 4`), a host script named by the path the step runs it from, which the checks
find steps by; a press is logged with the center pressed and the label of the element. A case's
batch line names its routine (`ROUTINE=`), which its step log's first line names, and the log ends
with the case's outcome (`### case rc=0`).
Where a case measures the file written, a save is followed by a wait for the thing itself: the
device's file written and steady (`devsaved`), the cache's (`cachesaved`), the server's
(`serversaved`), or a request reaching the server and 2 s of quiet (`davrequest`). Where it measures
the moment the program writes against a file replaced under it, the wait is the measurement's own
fixed sleep: 4 s after Keepass2Android's save and 5 s after KeePassDroid's in the overwrite cases.
KeePassDX's merges that may never end are watched to a bound of 150 s (`WATCH`), the screen and
KeePassDX's processor time sampled at 15, 60 and 150 s. A listing taken after a dump or after the
write waits 2.5 s first, the time a dump of the screen took when the measurements were made. A
long press holds 1.2 s, KeePassDX's 2 s. A password is typed whole by the session and held to its
length (`typepw`), or by adb's keys and read back from the field where the measurement typed it so
(`typepwck`, `typepwdx`).

**The pace.** A case whose outcome is a race inside the program, or whose timing is what it
observes, runs at its own pace: `PACE=<name>` holds it to `scripts\pace\<name>.txt`, a line a step,
the step's moment from the case's first step; before each step the file has, the case waits until
as long has passed since its last paced step as the file has between the two, and a step that runs
longer is not made up for (`steps.py`, `pace.py`). Paced: every case of the background measurement,
the synchronize measurement's case 4 (the desktop writing between two presses) and the usage-count
race of its cases 5 B, 6 and 7, and the attempts whose timing is their observation (`mfPD-r3`, the
two SFTP host key runs, 5 B's attempt).

**What a run leaves**, below the WSL work directory `~/kpg-emulator` (`KPG_EMULATOR_WORK`): each
case's step log in `out/runs/<program>/<tag>.log`, its files in `work/runs/<program>/<tag>/`, the
bases a case made (`KEEP`) in `work/bases/`, the files of the k2a-store measurement's cases in
`files/pulled/`, the servers' logs in `out/`, and the run's log `out/run-<utc>.log`: a `PART` line
for each part of the run with the uptime, a `CASE` line for each case with its outcome and its
parts' times, a line for each snapshot load with what it cost, the emulator's version and the
programs' installed APKs.

### 5.3 The batches

Each case runs as often as its measurement ran it, in the measurement's order. A deliberate attempt
is a case of its own, under the attempt's tag, and fails where the attempt failed: it is what the
paper reports of an attempt that could not be made (the setting left on screen, the host key's
second question, the write-protected mode's missing add button).

| Batch | Measurement, paper | What it measures | Cases | State |
| --- | --- | --- | ---: | --- |
| `k2a-store.txt` | k2a-store, `measured-k2a-store.md` 3 | Keepass2Android over the files the product writes: whether it asks before writing over a changed file, and the question's words, at a save (merge, both directions) and at "Synchronize cache copy with source" (dav, both directions), each twice; and the plain save twice | 10 | `a` |
| `k2a-device.txt` | first, `measured-android.md` 2; overwrite, `measured-overwrite.md` 2 | Keepass2Android on device files: the rename of G, the delete, the six merges of C and P; the storage list and the group menu; every overwrite of OLD by an arriving copy, in the foreground, in the background, at a close, a look and a synchronize | 38 | `none` |
| `k2a-settings.txt` | overwrite 2.5, 2.6; synchronize 6, 7, 9 | Keepass2Android's File handling settings and QuickUnlock: the check for modifications turned off, reopened, the two attempts at the setting (shown, turned off with the question left), "Always merge on conflict", and QuickUnlock over a replaced file | 11 | `none`, `none-pin`, `sa`, `sa-pin` |
| `k2a-webdav.txt` | synchronize 2, 3, 5, 8; overwrite's WebDAV exploration | Keepass2Android over WebDAV with no desktop writer: cases 1 to 3c, 5 and 8, and the storage's refusal of cleartext with nothing stored | 13 | `none`, `sa` |
| `kpd.txt` | first, `measured-android.md` 3; overwrite 3 | KeePassDroid: the four saves, the edits, the delete, the menus, the edit at step 2 with its password not typed, E1's editor saved with nothing changed (twice); the overwrite in the foreground and at a lock | 15 | `kpd` |
| `k2a-crash.txt` | the k2a-store measurement's race (5.8) | twelve WebDAV cases (`davquick`) with no pause before "Synchronize cache copy with source", for whether a release still has the crash there | 12 | `a` |
| `kpdx-first.txt` | first, `measured-android.md` 4 | KeePassDX: the six "Merge from ..." of C and P, the edits, the rename of G | 9 | `dx` |
| `kpdx-bases.txt` | `measured-keepassdx.md` 2.1, 8.2 | KeePassDX's save of B41 and of B41aes and chain E's first four steps, whose files are the bases DXSAVE, DXAES and DXEDIT of the cases after them | 3 | `dx` |
| `kpdx-hang.txt` | keepassdx 3.1, 6.3 | "Merge from ..." that may never end: the main pair watched to 150 s and by the hang routine, the nested pair; the attempt pulled after 10 s with nothing written; the first that ends makes DXMFPD | 8 | `dx` |
| `kpdx-merge.txt` | keepassdx 3, 6, 7 | "Merge from ..." that ends, the external-change path (merge, reload, save), the attachment, history and nesting pairs, the history limit, the stale merge on DXMFPD | 25 | `dx` |
| `kpdx-k2a.txt` | keepassdx 8.2 | Keepass2Android 1.15-r6 on KeePassDX's files, and its merge of DXEDIT with DESK | 5 | `none` |
| `kpdx-ro.txt` | keepassdx 5 | the write-protected opening, which offers no add button | 1 | `dx` |
| `kpdx-overwrite.txt` | keepassdx 4 | KeePassDX's overwrite of OLD by an arriving copy at times from equal to an hour later, in the foreground, the background, in place, after a kill, at a lock, with autosave off | 27 | `dx` |
| `kpdx-chains.txt` | keepassdx 2, 6, 7 | the saves of every base, the refusal of B41unk, the chains of edits (entry, records, groups, delete, move, copy), the history limit | 16 | `dx` |
| `k2a-background.txt` | `measured-k2a-background.md` 2, 3; synchronize 5 B | "Synchronize in background" with the server held at its first request, states a to d with the merge setting off and on, Cancel at the question, case 5 B with its attempt | 15 | `sa`, `b` |
| `k2a-bg-restart.txt` | background 2 | state c with the merge setting on twice more, for the program's first screen after the kill | 2 | `sa` |
| `k2a-desk.txt` | synchronize 4; background 4 | the desktop writing between two presses (`mksnew.sh`, `deskstep.sh`): cases 4, 4b and 4 B, and the six alternating turns | 6 | `sa`, `b` |
| `k2a-sftp.txt` | background 5 | Keepass2Android over SFTP, with the first run of each case, whose host key question stands | 4 | `sa` |
| `k2a-race.txt` | 5.8 | the six alternating turns three times more and state d with the merge setting on five times more, at their cases' pace, for the rate of the race | 8 | `sa` |
| `k2a-bg-off.txt` | background 2 | state b with the merge setting off twice more, at its case's pace, for whether the synchronization the save starts reaches the server | 2 | `b` |
| `k2a-bg-off-cause.txt` | background 2 | state b with the merge setting off eight times more, at its case's pace, watched beside the harness (`probe\bgmon.sh`), for what decides whether the synchronization the save starts reaches the server | 8 | `b` |
| `k2a-bg-off-silent.txt` | background 2 | state b with the merge setting off eight times more, at its case's pace, watched as `k2a-bg-off-cause.txt` is, for whether the synchronization the save starts ends with nothing at the server and what the server and the device did at its thaw | 8 | `b` |
| `k2a-race-again.txt` | 5.8 | `k2a-race.txt`'s eight cases again under tags of their own, at their cases' pace, for the rate of the race | 8 | `sa` |
| `k2a-bg-off-silent-more.txt` | background 2 | state b with the merge setting off eight times more after `k2a-bg-off-silent.txt`, as it runs them, for the outcome its eight did not bring | 8 | `b` |
| `k2a-bg-off-pass-again.txt` | background 2 | the two runs of `k2a-bg-off-silent-more.txt` a pass of the watch came during, again under their own tags (5.7) | 2 | `b` |
| `k2a-bg-off-combining.txt` | background 2 | state b with the merge setting off eight times more, at its case's pace, watched as `k2a-bg-off-cause.txt` is, with Windows' page combining on (5.1), as it was for `bg-b-amcoff-r1` to `r3`: for whether the synchronization the save starts ends with nothing at the server, as in `r1` and `r3`; a pass during a case is the condition under test and is not run again | 8 | `b` |
| `k2a-bg-off-combining-again.txt` | background 2 | the two cases of `k2a-bg-off-combining.txt` its session did not run, as it runs them (5.5) | 2 | `b` |
| `k2a-bg-off-combining-plain.txt` | background 2 | state b with the merge setting off eight times more after `k2a-bg-off-combining.txt`, as it runs them, each load plain (`WARM=off`, 5.2): the snapshot loaded after a pass with nothing read first, as `bg-b-amcoff-r1` to `r3` were loaded, for the outcome the eight warmed did not bring | 8 | `b` |
| `k2a-bg-off-combining-plain-again.txt` | background 2 | the four cases of `k2a-bg-off-combining-plain.txt` its session did not run, as it runs them (5.5) | 4 | `b` |
| `k2a-bins.txt` | bins, `measured-bins.md` 3.3, 4.4 | Keepass2Android: its delete in a database that keeps a bin and has none, then the bin deleted for good and a delete again, and a delete where the bin was deleted for good; its Synchronize over WebDAV ("Yes, merge" at a save) of the pairs of copies of the design's cells 2, 3, 4a, 4b, 4d and 4e, both forms, the program opening each copy | 26 | `none`, `sa` |
| `kpd-bins.txt` | bins 3.3 | KeePassDroid: its delete in the same two databases | 2 | `kpd` |
| `kpdx-bins.txt` | bins 3.3, 4.4 | KeePassDX: its deletes as Keepass2Android's, its bin selected where Keepass2Android deletes it; its "Merge from ..." of the same pairs, cells 4a and 4b in both forms and the others without the second item | 20 | `dx` |
| `kpdx-bins-ext.txt` | bins 4.4 | KeePassDX's external-change path, OK and Merge data, over the pairs of 4a in both forms and 4e without the second item | 6 | `dx` |

340 cases in all. The bases the KeePassDX measurement made of its own runs' files (DXSAVE, DXAES,
DXEDIT, DXMFPD) are made by the cases of `kpdx-bases.txt` and `kpdx-hang.txt` (`KEEP`), so those two
run before `kpdx-merge.txt` and `kpdx-k2a.txt` in the same session; a case whose base no case made
is not run.

**The release.** A batch drives the release of Keepass2Android its session names (5.1), 1.15-r6
unless the session names another, and the batch files' comments name 1.15-r6, the ground's. Every
batch above that drives Keepass2Android ran once more on 1.16-r2, `kpdx-k2a.txt` over the ground's
DX bases staged in WSL in the place of a session that makes them, and was laid out apart and held
to the ground (5.10); the watched batches of state b, `k2a-race-again.txt` and the kpd and KeePassDX
batches did not.

**What the emulator does not run.** The files a save, an edit or a move leaves, where the screen
shows nothing a paper reports, come from the program's own database code run on Windows by the
source harness (`spikes\storage\probes\source-harness\`, `measured-source-harness.md`), which is
held to the emulator there: the first measurement's Keepass2Android saves of the four bases, its
edits and its move, and KeePassDX's saves, delete and move (`calibrate.py k2a kpdx`, laid out by
`scripts\source_work.py` as a run's work directory); and the k2a-store measurement's edit and its
record edited by hand (`scripts\source\run-source.ps1`, the jobs of
`scripts\source\k2a-store.jobs`).

### 5.4 From a run to a record

A run's work directory, copied out of WSL (`out\runs\`, `work\runs\`, `work\bases\`, the servers'
logs, the device-log excerpts), is laid out as the papers' evidence is laid out and read back by the
families' own scripts, in Git Bash on the Windows side:

```powershell
uv run --no-project python -I -X utf8 spikes\storage\android\scripts\layout.py <run work> <record> --family <family>:<tag regex>... --dump
sh spikes/storage/android/scripts/console.sh <record> <scratch>
```

`layout.py` puts each case in the first family whose regex matches its tag (`reread.py`'s `FAMILIES`
are the ground's): the first measurement's part at the record's root (`runs\<program>\ <tag>\`,
`logs\runs\<program>\<tag>.log`), the overwrite measurement's below `overwrite\`, the synchronize
measurement's below `k2a-synchronize\`, the KeePassDX measurement's below `keepassdx\` (its merge
paths below `B\`), the background measurement's below `k2a-background\`, and an attempt where its
measurement keeps attempts (`not-counted\`, `sync-not-counted\`); a synchronize or background case's
device-log excerpt, `<tag>.logcat.txt`, goes beside its step log. It copies the bases' dumps
`run.ps1` made into each part's `base\`, and a base a case made (`KEEP`) from the run. With `--dump`
each file is read back by the family's own script: `collect.sh <run> <opened base>` (first),
`verdict.sh` into `logs\verdicts.txt` (overwrite), `sverdict.sh` into `logs\sverdicts.txt`
(synchronize and background), and the KeePassDX measurement's `chain.sh` for a chain and its
`collect.sh` for any other run. Beside the KeePassDX part, KeePass's own merges of its pairs
(`expect\`, which `run.ps1` makes with `mexpect.sh`; `K2AM` from the run's DXEDIT), the probe's
`mverdict` of KeePassDX's four results (`expect\PD\verdicts-dx.txt`), and D22's diff against DESK.
`console.sh` then makes the console steps over the record: step 8 (`sync-all.sh`), the KeePassDX
measurement's way back (`item7.sh`, `sync.sh`) and item 8 (`item8.sh`), the part of its final
verdicts about the two overwrite runs it read back, and KeePass 2.62's own Synchronize of the
synchronize and background runs that changed both sides (`expect.sh`).

The runs beyond a measurement's batches (`k2a-race.txt`, `k2a-race-again.txt`, `k2a-bg-restart.txt`
and the `k2a-bg-off` batches) are laid out alone, as the background family, into a record of their
own (`repeats\`), so that the checks count the measurement's runs and nothing else; each repeat but
the watched runs of state b is read in the place of its case's run (5.6), and the background check
reads those where they lie. A session whose cases were given the ground's `SOLD` and `SNEW-fixed`
is laid out with their dumps in `sync\base\`, and its diffs are made again over the record's dumps,
LF, as `sverdict.sh`'s `diff` makes them: the probe writes a dump CRLF, and a diff between the two
endings changes every line. The
k2a-store measurement's files (`files/pulled/`) are read by the product's reader,
`run-test.ps1 -Test Read_the_runs -Files <files>` in a product tree at `master` `7a728d2d`, into
`read.txt`; its step logs are kept as they are. The source harness's cells of the first measurement
are laid out with the run's cases by `source_work.py <work>`, before them, so that a case of the
emulator takes the place of a cell of the same tag; the k2a-store measurement's source jobs are read
as its files are.

The bins measurement's cases (`bn-`) are laid out as the family `bins`, `--family bins:^bn-`, below
`bins\`: `runs\<program>\<tag>\` and `logs\runs\<program>\<tag>.log`, a WebDAV case's device-log
excerpt beside its step log. Its files are read by the store-as-a-whole family's
`probe\bins_phone.py read <record>\bins <bases>` into `bins\read.txt`, where `<bases>` is the
directory `bins_phone.py make` wrote the session's bases into: the reading takes back the model's
state of those same bases (`work\phone-bins\` of that family), so a later run is read over the bases
it was given, and its files are held to the ground by the check alone (5.6).

A record holds no database: what is kept of it is its text (dumps, diffs, verdicts, step logs, the
console steps' labels), each file with LF line ends, the WSL home written `<home>` and the
throwaway files' password `<the password>`.

### 5.5 The ground

<!-- cspell:ignore bgmon bginst idlerace dxmf -->

Every batch of 5.3 ran once, on 2026-12-08, in six sessions back to back as 5.2 has them, and its
four lines the six did not run in a seventh, g6, `k2a-bg-off-cause.txt` on 2026-12-11 in an
eighth, g7, the three batches after it on 2026-12-12 in a ninth, g9, the batch after those in a
tenth, g10, the four bins batches in an eleventh to a thirteenth, g11 to g13, and the four
batches of page combining on in a fourteenth to a sixteenth, g14 to g16, on 2026-12-13 and
2026-12-14 (below), WSL's page cache dropped before and after each (5.7), the programs, the
emulator and the tools the pinned ones of 5.1, each held to its pin at the start of each session,
the bases `run.ps1`'s of that day and the bins cases' those `bins_phone.py make` wrote that day
(5.4). The harness ran as it stands
but for its guards against the emulator's end: sessions g1 to g3 ran without `guarded` in
`run.py`, which fails a case under which the device leaves an adb call unanswered past its bound,
where without it the session ended (g2, below), and the sessions after them up to g15 with
`guarded` taking an adb call past its bound alone for the emulator's failure, no stale lock taken
away before a start, `wait-boot.sh` waiting without a bound and a preparation that failed after a
start again ending the run (5.7), which ended g14 at r34 and held g15's first start (below).
None of these guards changes a case that ran to its end. Each session's run log is
`ground\sessions\<session>.log`.

| Session | UTC | Batches | Cases | Failed, and why |
| --- | --- | --- | ---: | --- |
| g1 | 00:52 to 03:26 | `k2a-store`, `k2a-device`, `k2a-settings`, `k2a-webdav`, `kpd`, `k2a-crash` | 97 | `dav-AB-r2`, the crash of 5.8, run again; the four attempts at the setting of overwrite 2.5, as they failed there; `x-webdav`, the WebDAV browser listing no file, the refusal it explores; `crash-BA-04` and `crash-BA-08`, the crash of 5.8 |
| g2 | 03:26 to 04:55 | `kpdx-first`, `kpdx-bases`, `kpdx-hang`, `kpdx-merge` to its 11th case | 31 | `edit-carriers`, KeePassDX's password check field gone stale as the case typed into it and not there when the step was made again: run again; then the emulator hung under `extmPD-r3`, an adb call of its failure path unanswered, and the session ended: `extmPD-r3` and every case after it run again |
| g3 | 04:55 to 06:19 | `kpdx-overwrite`, `kpdx-chains` | 43 | `save-B41unk-r1` and `r2`, KeePassDX's refusal of B41unk at the unlock, which keepassdx 2.1 reports |
| g4 | 06:19 to 08:17 | `k2a-background`, `k2a-bg-restart` | 17 | 5 B's attempt, the question shown, as synchronize 2 reports it |
| g5 | 08:17 to 10:53 | `k2a-desk`, `k2a-sftp`, `k2a-race` | 18 | the two first runs of the SFTP cases, the second host key question left standing, as background 1 reports them |
| again | 10:56 to 11:46 | the cases run again, in their batches' order | 22 | `ro-r1-a1`, the write-protected opening, which offers no add button (keepassdx 5) |
| g6 | 14:51 to 15:14 | `kpd`'s two saves with nothing changed, `k2a-device`'s case 3b again, `k2a-bg-off` | 5 | none |
| g7 | 2026-12-11, 20:35 to 21:40 | `k2a-bg-off-cause` | 8 | none |
| g9 | 2026-12-12, 09:15 to 12:31 | `k2a-bg-off-silent`, `k2a-race-again`, `k2a-bg-off-silent-more` | 24 | none |
| g10 | 2026-12-12, 12:32 to 12:50 | `k2a-bg-off-pass-again` | 2 | none |
| g11 | 2026-12-12, 15:20 to 15:59 | `k2a-bins`, `kpd-bins` | 28 | none |
| g12 | 2026-12-12, 16:00 to 16:40 | `kpdx-bins` | 20 | none |
| g13 | 2026-12-12, 16:41 to 16:57 | `kpdx-bins-ext` | 6 | none |
| g14 | 2026-12-13, 07:55 to 08:46 | `k2a-bg-off-combining` to its 7th case | 6 | `bg-b-amcoff-r34`, the emulator's end after its load (5.7), which ended the run: run again in g15 with the case after it |
| g15 | 2026-12-13, 09:06 to 09:55 | `k2a-bg-off-combining-again`, `k2a-bg-off-combining-plain` to its 4th case | 6 | none; stopped after `bg-b-amcoff-r39` for the proof of 5.7 |
| g16 | 2026-12-14, 10:38 to 11:12 | `k2a-bg-off-combining-plain-again` | 4 | none |

**What ran again**, in the session `again`, each ending without a failure but the deliberate
`ro-r1-a1`: KeePassDX's `edit-carriers`; `kpdx-merge.txt` from `extmPD-r3` on (14 cases),
`kpdx-k2a.txt` (5) and `kpdx-ro.txt` (1), which g2 did not reach; and the k2a-store measurement's
`dav-AB-r2`, so that each of its configurations has its two runs. The ground keeps the earlier
session's step log of each beside the later one's, `<tag>.log.<session>`: `edit-carriers.log.g2`,
`extmPD-r3.log.g2`, the case the emulator hung under, cut off there, and `dav-AB-r2.log.g1`, the
crash.

**The session g6**, the same day, ran the cases the six sessions did not have, each ending without
a failure: KeePassDroid's E1 editor saved with nothing changed, twice (`edit-e1-unchanged-r1` and
`r2`, `measured-android.md` 3.4); state b of the background measurement with the merge setting off
twice more (`bg-b-amcoff-r2` and `r3`, background 2), laid out as repeats; and the overwrite
measurement's case 3b again (`openclose-later-diff-r1`), its lock screen listed before Close
database is pressed. The ground keeps g6's run of case 3b in the place of g1's. Its bases: the
KeePassDroid and background cases were given the ground's `S-argon`, `SOLD` and `SNEW-fixed`, case
3b the `OLD` and `NEW-diff` `run.ps1` made again that day, whose dumps are the ground's but the first
line (overwrite 1.4).

On 2026-12-08, 230 cases, 233 with the two run again and case 3b, in 11.3 hours of sessions. Loads
of a state's snapshot: 233, 43 of them over 15 s (5.7); the emulator was started again, cold, once,
before the first case of g5, the device leaving adb unanswered before the load, and every state
prepared and saved again in 41.2 s.

**The session g7**, on 2026-12-11, ran `k2a-bg-off-cause.txt`: state b of the background
measurement with the merge setting off eight times more (`bg-b-amcoff-r4` to `r11`), each ending
without a failure, laid out as repeats, with Windows' page combining off (5.1). Beside it,
`scripts\probe\bgmon.sh` kept, apart from the cases' steps, the device log, the device's and the
host's packets of the server's port, every change of the connections to the server, and the
device's network, jobs, alarms and policy at the save and the thaw; `scripts\probe\bginst.py` cut
them to each case, `<tag>.inst.txt` beside its step log. `scripts\probe\idlerace.py` holds the
server as those cases hold it, without the emulator (`recorded\idlerace.txt`). What they decide is
background 2. Its 8 loads took 1.9 to 2.9 s at the console and 0.2 to 0.7 s for adb, none after a
pass.

**The session g9**, on 2026-12-12, ran `k2a-bg-off-silent.txt`, `k2a-race-again.txt` and
`k2a-bg-off-silent-more.txt`: state b of the background measurement with the merge setting off
sixteen times more (`bg-b-amcoff-r12` to `r27`), watched as in g7, and `k2a-race.txt`'s eight
cases again (`adv-r5` to `r7`, `bg-d-amcon-r9` to `r13`), each ending without a failure, laid out
as repeats, with Windows' page combining off; its bases the ground's `SOLD` and `SNEW-fixed`. The
watch marked a pass during two of its cases, `bg-b-amcoff-r20` and `r26`, a read slowed and not a
pass of page combining (5.7 item 6), and **the session g10**, the same day, ran them again,
`k2a-bg-off-pass-again.txt`, watched, each ending without a failure; the watch marked a pass
during its `r20` too. The ground holds g10's run of each in the place of g9's, whose step log and
cut it keeps beside, `<tag>.log.g9` and `<tag>.inst.txt.g9`. What the watched runs decide is
background 2, what the race's runs count 5.8; their loads are in 5.7.

**The sessions g11 to g13**, the same day, ran the bins batches, `k2a-bins.txt` and
`kpd-bins.txt` in g11, `kpdx-bins.txt` in g12 and `kpdx-bins-ext.txt` in g13, each case ending
without a failure. What they decide is `measured-bins.md` 3.1, 3.3 and 4.4. The watch marked two
passes in g12, at 16:01:52, as the state `dx` was prepared, and at 16:11:12 in `bn-dxmf-2kxx-0`'s
steps, reads slowed and not passes of page combining (5.7 item 6); no bins case times anything,
so none was run again. Windows' page combining was not read for these sessions, the reading being
elevated. Their loads, by the `CASE` line's "snapshot load", took 2.8 to 7.1 s.

**The sessions g14 to g16**, on 2026-12-13 and 2026-12-14, ran state b of the background
measurement with the merge setting off sixteen times more (`bg-b-amcoff-r28` to `r43`), watched as
in g7, with Windows' page combining on (5.1), laid out as repeats: `k2a-bg-off-combining.txt`, the
loads after a pass warmed, and `k2a-bg-off-combining-plain.txt`, every load plain (`WARM=off`).
g14 ran the first six; under `r34` the emulator ended after the load (5.7) and the run ended. g15
ran `r34` and `r35` (`k2a-bg-off-combining-again.txt`) and the plain batch's first four, and was
stopped after `r39` for the proof of the restart (5.7); g16 ran the plain batch's other four
(`k2a-bg-off-combining-plain-again.txt`), the first session with the guards of 5.7 that the
sessions before it lacked. Each case ended without a failure. A pass during a case is the
condition these cases measure, and none was run again for a pass; the passes and the loads are in
5.7 item 6. The ground holds g15's `r34`, g14's step log of it beside it as
`bg-b-amcoff-r34.log.g14`. What they decide is background 2. In all, 334 cases, 337 with the
cases run again, in 19.7 hours of sessions.

**Laid out** (5.4) into `ground\`: the source harness's cells first, then each session's cases in
turn, a later session's tag over an earlier one's; `ground\sessions\layout.txt` and `console.txt`
are the layout's and the console steps' output. The bins family was laid out apart, g11 to g13 in
turn into a record of its own, read over the bases those sessions were given, and its `bins\`
copied into `ground\` without its databases.

### 5.6 Holding a run to the ground

A later run, of every batch or of some, is laid out as 5.4 has it and held to the ground:

```powershell
uv run --no-project python -I -X utf8 spikes\storage\android\scripts\reread.py <out> <record> [--batch <batch file>]...
```

Each part the ground holds is read by the comparisons, both ways: a file, a verdict key, a step log
or a reading block of the ground with no counterpart in the run fails (`MISSING`), and so does one
of the run with none in the ground (`NO RECORD`).

- **`compare_dumps.py`**: every dump, diff and verdict line of a case held to the ground's of the
  same tag. Set aside, and nothing else: a dump's first line, which names the file's hash (the salts
  and IVs of every save move it); an identifier the program made at random, `~` and eight hex
  digits; and the moments of the run, every time on or after 2026-11-15 that no base fixes. What the
  moments were is then held on its own: the lines paired by their masked text, any two moments must
  come in the same order in both files, and two equal in one file may be at most 1 s apart in the
  other, since the files keep whole seconds and the pace alone decides whether two events a second
  apart fall in one second or two. So a time in the wrong zone, a time moved against the others or
  two history versions exchanged differ, and the run's own moment does not. NEW-same's padding,
  searched until the file is OLD's length, is read as the ground's. With `--reads`, every entry's
  and group's access time and usage count are set aside as well: which file holds the touch of an
  entry shown again is a race in Keepass2Android (the synchronize measurement's cases 5 B, 6 and 7).
- **`compare_dialogs.py --all`**: every dialog a case met, in order, by its title, message and
  buttons, and every wait for something to come or not, with its answer; a local date and time, a
  size, a host key's fingerprint and the log's own tag set aside.
- **`compare_screens.py`**: every listing of a screen (each node by its id, text and description),
  every check box read, every preference, device state and notification a host script logged, in
  order; with `--aside`, the facts a run's moment decides set aside: KeePassDX's "modified" image
  and its drawer's button, the SFTP login's password field, whose dots are as many as the run's
  invented password's characters, and the unlock screen's password field.
- **`compare_classes.py`**: KeePassDX's merges that may never end, by outcome class and not run for
  run, each run held to a ground run of its own class and its class held by its signs in the step
  log (the samples at 15, 60 and 150 s, the progress dialog, KeePassDX's processor time above 50 %).
- **`compare_times.py`**: the background measurement's times, each held to the paper's number with
  a tolerance of 4 s, two of `watch.sh`'s polls, the ground's time beside it.
- **`compare_read.py`**: the k2a-store measurement's reading, block by block, the file's size set
  aside.
- **The checks**, each pointed at the record with `--root`; for a run of every batch, each check's
  output held by `claims.py` to its list in `scripts\expect\`, the ground's claims that do not hold,
  each with why.

With `--batch`, each part is held only to what those batches' cases make: `reread.py` writes each
family's scope (`scope.py`, from the batch lines, with the console steps' labels of
`scripts\scopes\<batch>-<family>-console.txt`) and the comparisons expect nothing else. The runs of
`repeats\` are each read in the place of the ground's run of their case, its directory, step log,
verdicts and KeePass's merges put in that run's place in a copy of the ground's background part.

**The tools' own tests**, `scripts\proofs.py`: every comparison holds the ground to itself, and
fails on copies of the ground with one thing taken away, added, moved or exchanged (a dump, a diff,
a step 8 label, a step log, a dialog, a listing, a verdict key, a reading block, a background run; a
moment moved by an hour or a day, two history versions exchanged; a never-ended and an ended run's
logs or directories exchanged, a sample taken away, the processor time set to KeePassDX's idle 10 %;
a run of another kind in a background run's place), while a copy with only what a comparison sets
aside changed holds (every moment moved alike; two runs of the same kind exchanged, for the times).
On the ground: 48 tests, 48 as they must.

**The ground against itself**, `reread.py <out> ground`: every part the same as itself (the first
measurement's 304 files and 41 step logs, the overwrite measurement's 122 and 43, the synchronize
measurement's 338 and 22, the KeePassDX measurement's 1,869 and 85 with its 11 classes, the
background measurement's 461 and 18 with its 16 times, the k2a-store measurement's 14 and 18 blocks
and 10 step logs), and every check's claims as its list has them. The repeats read in their cases'
places differ where their runs do, a race's outcome or a moment, which is what they are kept for.

### 5.7 What the emulator costs time with

<!-- cspell:ignore pread pthread syscr rchar aemu googlesource nocompress userfaultfd Quickboot -->
<!-- cspell:ignore snapload ppoll sigsuspend MultiDisplay -->

**A snapshot saved compressed loads in 40 s; saved plain, in 1.2 to 3.5 s.** Found with the probes
of `scripts\probe\` (outputs in `scripts\probe\recorded\`), each run as root inside WSL, where gdb,
strace and gcc come from Ubuntu's archive: `snapload-threads.sh` (the emulator's threads during a
load, with gdb and strace), `snapload-variant.sh` (a load timed, with the emulator's own counters)
and `handoff.sh` (the loader's loop outside the emulator, `handoff.c`).

1. **The emulator takes the disk for a hard disk and compresses the guest's memory.** With no word
   from the environment, `Saver.cpp` compresses when there is little free memory or the snapshot's
   disk is a hard disk, and `System.cpp` decides that on Linux from
   `/sys/block/<device>/queue/rotational`. Every virtual disk of WSL 2 reports 1 there. The
   emulator's log at `-debug snapshot`: "Enabling RAM compression: snapshot is on HDD"
   (`snapload-verbose.txt`).
2. **A compressed snapshot is loaded a page at a time through a thread pool.**
   `RamLoader::readAllPages` reads each page's compressed bytes with a `pread` of its own and hands
   them to a pool of as many threads as the machine has processors, 12 here, in turn, each thread
   with a queue and a condition variable of its own (`ThreadPool.h` over `WorkerThread`). A pool
   thread with nothing queued sleeps, and decompressing a page is quick, so nearly every page wakes
   a sleeping thread. gdb found the one busy thread in `readAllPages`, `readDataFromDisk`,
   `WorkerThread::enqueueImpl`, `pthread_cond_signal`, both times it looked
   (`snapload-threads.txt`).
3. **The counts** (`snapload-plain.txt`): a load made 572,000 read calls for 1,300 MB, and the
   reading thread spent 38.5 s in the kernel and 1.1 s outside it, 67 microseconds a page; no pool
   thread used more than 2 s.
4. **Waking a thread is what costs, on this machine** (`handoff.txt`). A `pread` of 2 KB from the
   page cache took 0.30 microseconds and a system call that does nothing 0.07; a thread waking a
   sleeping thread and sleeping until woken back took 46 microseconds with both on the same
   processor and 186 on two. The loader's loop over 300,000 pages took 21.4 s with 12 workers, 18.3
   s with 4, 0.5 s with 1, whose queue never runs empty, 0.09 s with none, and 2.7 s with 12 workers
   and the whole program held to a single processor.
5. **Saved without compression, each page is read straight to its place by the reading thread**,
   with no pool (`snapload-nocompress.txt`): the same 572,000 read calls, for 2,444 MB, in 2.0 and
   1.2 s by the console where the compressed load took 40.0 and 39.0 s. The cost: `ram.bin` 2,240
   MB in place of 1,094 MB, and the save 6.2 s in place of 3.9 s.

So `run.py` starts the emulator with `ANDROID_SNAPSHOT_COMPRESS=0`. The source read is
`platform/external/qemu` at `emu-master-dev` (`RamLoader.cpp`, `Saver.cpp`, `MemoryWatch_linux.cpp`,
`System.cpp`) and `platform/hardware/google/aemu` at `main` (`ThreadPool.h`), as
android.googlesource.com served them on 2026-12-05; the revision emulator 37.2.13 was built from was
not established, and the function names in its backtrace are the source's. A wake-up a page, and
trusting a virtual disk's word that it rotates, are the emulator's on any machine; that a wake-up
costs 46 to 186 microseconds is this machine's, WSL 2 inside a virtual machine, where a sleeping
processor is woken through two hypervisors. The guest does not run during a load (asked for its
uptime over adb, it answered before the load and not once during it), `read_bytes` in
`/proc/<pid>/io` counts only what reaches the disk where `syscr` and `rchar` count every read call,
and the headless emulator's main thread sleeps in `sigsuspend` at all times. Measured with the
compressed snapshot and not helping: `-feature -MultiDisplay` (39.4 and 39.0 s), the snapshot loaded
at startup (42.9 s, the same loader), and emulator 37.3.10 (39.6 and 38.8 s; `snapload-37.3.10.txt`,
pinned in `tools.sha256` and fetched by `fetch-tools.sh emulator`). The loader's other way, loading
a page when the guest touches it, is refused while `QuickbootFileBacked` is on, as it is by default,
and needs `userfaultfd`, which `vm.unprivileged_userfaultfd = 0` denies a user here.

**A slow load.** On the ground a case's load, the console's wait and adb's, took 2.4 s at the median
and 1.4 s at the least, and 40 of the 233 took over 15 s, up to 51.1 s: 19 of the 52 loads of the
states `sa`, `sa-pin` and `b`, those of the synchronize and background measurements, and 21 of the
other 181 (`scripts\probe\load_gaps.py`, `recorded\load-gaps-ground.txt`; by the `CASE` line's
"snapshot load", which counts the program's stop and the clock's setting as well, 43). The state is
not what decides; the moment is. **About every 15 minutes Windows takes out of every process's
memory the pages that hold one byte value over and over, zeros above all, WSL's memory among them,
and the first touch of each such page afterwards waits on the host**, at about 50 MB/s to a thread
where memory is read at gigabytes a second. The first load after such a pass touches about a
gigabyte of them and took 17.8 to 24.8 s in the probes below, the others 1.4 to 7.4 s. The probes,
run inside WSL beside a running emulator, root where they read another user's process (outputs in
`recorded\`):

<!-- cspell:ignore vmmem dupread trimwatch loadwatch vmwatch hostmem slowstack memcpy smaps qcow vmstate -->
<!-- cspell:ignore leftalone winzero guestbench firstpass SIGSEGV gfxstream SIGSTOP aerr -->
<!-- cspell:ignore adbd multiinstance -->

1. **The passes.** `dupread.py` keeps three files and three buffers of 32 MB beside the emulator,
   one of each holding zeros, one the same 4 KB page over and over and one random bytes, and reads
   each every 30 s (`dupread.txt`): in 40 minutes, three times, 15.6 and 14.8 minutes apart, the
   zeros were read at 23 to 93 MB/s from memory and from the page cache alike, while every other
   read ran at gigabytes a second and nothing came from the disk. At each pass Windows' own figure
   for WSL, the working set of `vmmemWSL`, fell at once, by 3.7 GB at the first, its private bytes
   staying where they were (`hostmem.ps1`, run unelevated on the Windows side), and inside WSL
   nothing moved: no page reclaimed, none read from the disk (`vmwatch.sh`). `trimwatch.py` marks
   each pass by 16 MB of zeros of its own read every 2 s, and 15 s later reads 128 MB more of zeros
   back with one thread and with eight: 48 to 52 MB/s, and 187 to 240 MB/s; six passes in a row
   came 15.1 to 15.3 minutes apart (`snapload-trim\trimwatch.txt`). Which pages, and whose:
   `leftalone.py` holds 64 MB each of zeros, of 0xFF bytes, of one random 4 KB page over and over
   and of random bytes untouched across a pass, and at the pass of 17:22:59 the zeros and the 0xFF
   bytes read back at 51 and 53 MB/s and wrote at 51 and 25, the other two read at 8,750 and 3,749
   MB/s (`leftalone.txt`); and `winzero.ps1`, a Windows process of its own run unelevated, had its
   64 MB of zeros taken in the same second, 33,632 page faults on the read after it, while its 64
   MB of a repeated page stayed (`winzero.txt`). So the pass is Windows' memory manager, working
   on every process alike, and not WSL's free page reporting, which reports free pages and only
   WSL's: by the test of zeros and 0xFF taken and unique pages kept it is page combining, which
   `Get-MMAgent` showed on, though pages repeating a random 4 KB block were kept too. Turning page
   combining off ended the passes (item 6).
2. **A slow load is the first after a pass.** `snapload-gap.sh` loads a snapshot every 4 minutes
   with Settings drawn between, `loadwatch.sh` beside it (`snapload-gap\`): the two loads after a
   pass took 17.8 and 24.8 s, the six others 2.3 to 7.4 s. `snapload-trim.sh` loads 40 s after
   every pass and every 3 minutes between, `warm.py` before every second load of each kind
   (`snapload-trim\`, whose `run.txt` names the forms `warm.py` took): the three plain loads after
   a pass took 18.7, 21.9 and 19.8 s, the 26 loads between passes 1.4 to 5.8 s. In a slow load
   the loading thread spends 9 to 15 s, most of it in user mode, and gdb found it writing the
   snapshot's RAM into the guest's (`RamLoader::readDataFromDisk`) and copying the device state's
   blocks of memory shared with the graphics into memory of the emulator's heap
   (`MemBlock::load`, `memcpy`; `slowstack.sh`, `snapload-trim\slowstack.txt`), the blocks
   zero-filled for the most part; the working set of `vmmemWSL` grew by 0.9 to 1.2 GB over each
   such load, the pages the pass had taken coming back one at a time. The earlier repeat,
   `snapload-repeat.sh`, ran without a watch for 6.5 and 5 minutes, loads 16 s apart: its one slow
   load in 60 fits a pass, one coming in 11.5 minutes of loads, and so do its two threads at a
   whole processor each, the block's loader in `ppoll` and the reader at 21 MB/s, which read the
   device state back from the page cache (`snapload-repeat-slow.txt`).
3. **Why `sa` and `b` more often.** Their cases run 7 to 12 minutes, against 1 to 4 for most
   others, so most of their loads come after a pass. On the ground no load within 9 minutes of a
   slow load was slow (0 of 112), and 31 of the 62 loads 12 to 21 minutes after one were; by the
   time since the run's load before, 4 of 73 loads under 90 s were slow, and 16 of 31 at 300 s and
   more.
4. **The change, and the guard.** Eight threads bring the pages back about four times as fast as
   one. `run.py` keeps a watch through the run (`warm.py`): a thread that reads 4 MB of random
   bytes and then 4 MB of zeros of its own every 2 s, each in under 1 ms where no pass has come,
   and marks a pass where the zeros turn more than 10 ms and eight times as slow as the bytes,
   since a machine merely busy, or swapping, slows both alike; a stall of the machine that falls
   in the zeros' read alone is marked all the same (item 6). Before a load that a pass came before,
   `run.py` reads the emulator's writable memory, every mapping holding 1 MB or more, about 4.9
   GB, through `/proc/<pid>/mem` with eight threads, which Yama's ptrace scope 1 allows the
   emulator's parent, and the snapshot's device state where the page cache holds it, its clusters
   found in `cache.img.qcow2`'s own tables (`vmstate`, 194 MB for a snapshot at the launcher): 0.8
   to 2.2 s where nothing was taken. After the pass of 17:22:59 it read 5.3 GB in 5.1 s and the load
   then took 3.9 s, 9.0 s in all against 18.7 to 21.9 s for the plain loads after the passes before
   (`snapload-trim\run.txt`, loads 29 and 4, 14, 24). A pass can still come during a load or
   during a case's steps, and whatever the guest or the emulator then touches of the pages taken
   waits on the host in the middle of what the case times. The guest's own fresh memory did not
   show it: `guestbench.sh`, the guest's `dd` over 256 MB of new memory every 5 s, took 740 ms
   across the pass of 17:22:59 against 200 at the median and up to 1,250 between passes
   (`snapload-trim\guestbench.txt`), since the guest's free pages hold old data and not zeros;
   the guest's zero-filled data, a program's cleared buffers among them, was not measured before
   page combining was turned off. So the watch is a guard: each pass is a `PASS` line in the run's
   log with the zeros' milliseconds, a case it came during gets a line `A PASS at <moment>, in the
   case's <part>: the canary's zeros read slow against its random bytes` in its step log (`A PASS
   of Windows at <moment>` in the ground's, written before item 6) and `; A PASS at <moment> in its
   <part>` on its `CASE` line, and the run's last lines name every such case. **A case a pass came
   during whose timing is what it observes is run again**: the background measurement's, the races
   of 5.8, the paced cases of 5.2.
5. **What was not taken.** Reading the snapshot's two files whole before each load
   (`snapload-gap.sh`'s even loads): `ram.bin` holds no page of zeros and was never slow, while
   `cache.img.qcow2` held 1.6 GB of zeros no load reads, 41 and 45 s to one thread after a pass.
   Dropping `cache.img.qcow2` from the page cache after a pass, for the device state to come from
   the disk: 4 s more a load, the block layer reading it at about 50 MB/s. The guest's memory alone
   (`snapload-trim.sh`'s first form of `warm.py`): the pass had taken little of it, 3 GB read in
   0.7 s after it, and the load still took 15.7 s. Fewer or smaller graphics blocks, through
   `-gpu`, `-feature -HasSharedSlotsHostMemoryAllocator` or a smaller `hw.ramSize`: each changes the
   device the program sees, and none was measured.
6. **Page combining turned off.** A setting outside WSL's working area is not the harness's to
   change; proposed to the machine's owner, who turned it off at 17:39 (5.1), with no restart.
   The pass due at 17:53, 15.1 minutes after the one of 17:38:03 that `winzero.ps1` still saw, did
   not come, nor the three after it (`combining-off\`). Over the hour after, the working set of
   `vmmemWSL` fell only where WSL gave memory back, its private bytes falling with it
   (`hostmem.txt`); `winzero.ps1` saw no page of its zeros taken; `trimwatch.py`'s three marks,
   its canary slowed by the loads beside it, found its 128 MB of zeros read back at 1.1 to 4.0
   GB/s; and `leftalone.py`'s zeros and 0xFF bytes, left alone 16 and 18 minutes, read back at 3.8
   to 35 GB/s. The gate of 5.9 ran through the moment due at 17:53 with no `PASS`, its loads 1.5
   to 3.2 s, and `snapload-gap.sh` over 60 loads 45 s apart, plain, from 17:57 to 18:43 through
   the moments due at 18:08, 18:23 and 18:38, took 1.3 to 2.1 s a load, none slow
   (`snapload-gap.txt`), where with page combining on the loads after a pass took 17.8 to 24.8 s.
   The states `sa` and `b`, whose cases run 7 to 12 minutes, met it off on 2026-12-11 in g7
   (5.5) and in a session after it, g8, `k2a-background.txt` again with the watch and `bgmon.sh`
   beside it, its runs not laid out, and on 2026-12-12 in g9 and g10 (5.5), g9 with
   `k2a-race.txt`'s cases again: over the four, 33 loads of `b` took 1.8 to 8.4 s and 16 of `sa`
   1.7 to 7.0 s, the console's and adb's waits together, none over 15 s. That is 49 loads of the
   120 proposed, 60 of each state. Neither g7's nor g8's log holds a `PASS`; g9's holds four `PASS`
   lines and g10's a single line, page combining off (the main session's `Get-MMAgent` after g10:
   `PageCombining` false, `MemoryCompression` true, the machine up since 00:44:21 UTC that day): at
   09:16:20, as state b's snapshot was saved, at 11:27:56 in the load of `bg-b-amcoff-r20`, the
   first load of state b after the race's eight cases, 3172 MB of its snapshot read from the disk,
   at 11:31:20 in that case's steps, at 12:17:01 in `r26`'s and at 12:34:26 in g10's `r20`'s, the
   canary's zeros read in 20 to 79 ms each time; g12's log holds two more (5.5), 23 and 16 ms. The
   closest two came 3.4 minutes apart, where page combining's came 15.1 to 15.3 minutes apart
   (item 1). The two loads over 8 s were g9's `r20`, 8.4 s, the load the mark came during, and
   `r21`, 8.2 s, the first load after it, warmed; the four loads after a mark, warmed, took 3.2 to
   8.2 s.

   <!-- cspell:ignore passwatch memmoments emumoments winalloc memsettings firstread bykind -->
   <!-- cspell:ignore pswpout pgmigrate pagecache hostwatch hostinfo zswap madvise NUMA -->

   **None of the seven marks is a pass of page combining: with it off, the watch marks a read
   slowed by whatever slows a read**, and it was watched doing so on 2026-12-14 from 12:12 to 13:28
   UTC, page combining off since 11:51:43 (5.1): `canaries.py` inside WSL, beside the harness's own
   watch run alone (`passwatch.py`, the two started by `canaries.sh`) and `hostwatch.ps1` on the
   Windows side, the guest's settings read by `memsettings.sh`, through the moments the seven came
   at, brought about again. Those were the page cache dropped, 3 GB read from the disk into it,
   memory compacted, and 3 GB of anonymous memory written and let go (`memmoments.sh`); the
   emulator started, a state prepared and saved, and twelve stretches of steps with a load after
   each, the page cache dropped before every second load (`emumoments.sh`); 8 and then 15 GB of
   Windows' memory taken up (`winalloc.ps1`); the gate of 5.9; and WSL's page cache filled from the
   disk and churned, its free memory about 100 MB (`stalls\`, where `tallies.txt` counts each
   stretch by `stalls.py`, `firstread.py` and `bykind.py`). Three things slowed the reads, and
   none of them took the zeros alone:

   - **Stalls while WSL gives memory back.** About 2 s after WSL frees memory at volume, its page
     cache dropped (by hand, or by WSL itself a minute or two into a quiet spell, vmstat's
     `drop_pagecache`) or anonymous memory let go, the working set of `vmmemWSL` falls about 300
     MB/s, the guest reporting its free pages to the host (`page_reporting_order=5` on its command
     line, `memsettings.txt`). Through those falls the guest's thread that sleeps 5 ms at a time
     overslept 30 ms to 3.0 s, 33 times in the first 16 minutes, and the Windows side's thread that
     sleeps 1 ms 40 ms to 5.0 s, 37 times, both together at 12:22:48 for 3.0 s. All but three of
     the guest's stalls fell in the four falls of those minutes, and the three within 2 s of a drop
     that found little to free, 46 to 313 ms. A drop by hand, with no compaction, brought the same
     falls and stalls as WSL's own, which come with a pass of compaction. While the emulator ran,
     12 of the guest's 26 stalls came with no fall, 30 to 189 ms, as it booted, as a state was
     prepared and saved and in the cases, none of them in a mark's read. A read in progress through
     a stall is slow whatever it holds: in those 16 minutes 9 reads over 10 ms were of the seven
     canaries of zeros and 4 of the three of random bytes, the harness's test marking zeros against
     random bytes twice and random bytes against zeros twice. Taking memory brought no stall: 3 GB
     read into the page cache, `vmmemWSL` faulting in about 145,000 pages a second. Which layer
     holds the stall, Hyper-V taking the pages back or the host below it, the readings do not tell.
   - **The first read after the watch's sleep, while the emulator runs.** In looks with no stall,
     zeros read first in the look took over 1 ms in 49 of 516 looks and random bytes read first in
     71 of 520, against 17 of 520 and 25 of 516 read third (`firstread.py`, the emulator's two
     stretches); without the emulator 6 of 220 and 5 of 218 read first, 4 of 218 and 4 of 220 read
     third. The harness's watch read its zeros first. The marks at 12:30:19 (zeros 27.4 ms against
     0.6, 16 s after a snapshot was saved) and 13:04:23 (32.9 against 0.9) were each the first
     megabyte of the first read, 26.7 and 32.4 ms, with no stall. The second came as the gate's
     driver started, 66 s after its emulator: g12's mark at 16:01:52 came 66 s after g12's
     emulator, and g9's at 09:16:20 74 s after g9's, each between the driver's start and the end
     of the first state's snapshot save.
   - **WSL's memory short.** With its page cache churned and its free memory about 100 MB, the
     guest swapped the canaries' pages out and moved their frames (vmstat's `pswpout` and
     `pgmigrate_success`), its thread overslept up to 0.47 s and the Windows side's up to 0.71 s
     with no give-back, and the random bytes came back slower than the zeros: the test the other
     way marked 22 times and the harness's test none, while the harness's own watch, its zeros
     read first, marked two passes, 26 and 99 ms (`passwatch.txt`).

   Ruled out by reading: Windows taking WSL's pages, since 15 GB of Windows' memory taken, its
   available memory falling to 1.4 GB, left the working set of `vmmemWSL` at 805 MB and slowed no
   read on either side, and 8 GB likewise; memory compression, its store growing from 47 to 100 MB
   meanwhile; and inside the guest KSM (`run` 0), zswap (not built), huge pages for the canaries
   (THP `madvise`, shared memory `never`), NUMA balancing (not built), and swap and migration
   outside the churn, the canaries' frames staying where they were. One moment of the gate fits
   none of the three: at 13:12:14 and 13:12:16 the zeros of `canaries.py`'s `z2` read 15.9 and
   8.5 ms and those of `zp` 1.1 and 16.6, neither read first, and those of `z` 6.7 and 3.4, while
   every canary of random bytes read in 1.0 ms or less and the young zeros and the 0xFF bytes in
   0.7 or less, with no stall and no frame moved, `vmmemWSL` faulting in at most 48 pages a second
   meanwhile. And the Windows side's own canary, in the 1,324 lines of the emulator's stretch, each
   reading an old set and a young set, read its zeros over 1 ms 37 times, its 0xFF bytes 15 times
   and its random bytes 10, its zeros read first of each set and its process's faults at their
   usual count. What below the guest could single out zeros, the host the Windows machine runs on
   among it (QEMU on Proxmox, `hostinfo.txt`), is out of reach of these readings.

   **So the watch reads its random bytes first** (`warm.py`), the first read of a look being slowed
   most often while the emulator runs: a pass still marks, its zeros slow wherever they are read,
   and a stall that falls in the zeros' read alone still marks. A mark is named by what the watch
   measured: the `PASS` line gives the zeros' milliseconds, eight times the bytes' and more, and
   the step log's line is `A PASS at <moment>, in the case's <part>: the canary's zeros read slow
   against its random bytes` (item 4). The warming and the watch stay in `run.py`: should page
   combining come back on, as an update or another machine may have it, the watch marks the
   passes, the loads after them are warmed, and a case a pass came during is named; with it off,
   a case a mark came during is named all the same, a stall having held the case as well. The
   gate of 5.9 ran with the watch so, from 13:03 to 13:15, with no `PASS`.
7. **Page combining on again.** Its owner turned it on again at 07:49:40 UTC on 2026-12-13, with no
   restart, for the sessions g14 to g16 (5.1, 5.5), to run state b of background 2 with it on, as
   `bg-b-amcoff-r1` to `r3` ran. The watch, run alone inside WSL from 07:53:16, marked its first
   pass at 07:53:42, 4.0 minutes after (`combining-on\firstpass.txt`): the setting took effect with
   no restart. Through the sessions the working set of `vmmemWSL` fell by 0.5 GB and more within
   20 s, its private bytes flat, every 15.0 to 15.3 minutes (`combining-on\hostmem.txt`,
   `hostmem-g16.txt`, sampled as `hostmem.ps1` samples), and the watch's `PASS` lines fell with
   those falls but three: two in the load of g16's `bg-b-amcoff-r43`, at 11:04:02 and 11:04:06,
   and the third at 10:39:20 as g16's emulator started, with no such fall at either. A pass came
   during nine of the sixteen cases, in the steps or the load; none was run again, a pass during a
   case being what they measure. The loads, the console's and adb's waits together: with no pass
   since the load before, 2.1 to 4.9 s (8 loads); after a pass, warmed, 2.8 to 4.6 s after 4.5 to
   5.9 s of warming (`r30`, `r32`, `r35` and g14's `r34`); after a pass, plain, 14.3 to 33.7 s
   (`r37`, `r39`, `r41`, `r43`); and 2.5 s after the mark at g16's start, where no pass had come
   (`r40`).
   In `r31` a pass came during the open, and the group list showed 22.9 s after the step waiting
   for it began, against 7.0 s at most in the state's other 41 runs; and in five of the sixteen
   the server's answer at the thaw reached the device 1.50 to 1.76 s after it left the server,
   against 0.06 s at most in the 23 runs with page combining off whose device was captured
   (background 2). What held it is not measured.

`run.py` writes a line for each load into the step log: the share of `ram.bin` in the page cache
before it, whether a pass came since the load before, what was warmed and in how long, what the
emulator then read from the disk, and the console's and adb's waits.

<!-- cspell:ignore WHPX emubench uiautomator -->

**Windows' own hypervisor runs the guest faster and the emulator slower, and leaves the device
unanswered after some loads.** Here the emulator runs on KVM inside WSL 2, which runs on Windows'
hypervisor in a machine that is itself a guest. With the Windows feature `HypervisorPlatform` turned
on, which takes a restart, the emulator built for Windows runs on Windows' hypervisor directly
(WHPX), one level less. `scripts\probe\emubench.py` measures one emulator the same way on either
host: emulator 37.2.13.0 and the system image of 5.1 on both, Windows' fetched by `whpx-setup.ps1`
and pinned in `tools.sha256`; an AVD made from `kpg30`'s `config.ini` with data of its own, booted
with its data wiped, then cold, with the harness's flags and `ANDROID_SNAPSHOT_COMPRESS=0`; the
hosts one at a time, three rounds each on 2026-12-12, the median of each round (`recorded\whpx\`):

| | WSL, KVM | Windows, WHPX |
| --- | --- | --- |
| A cold boot | 39.6, 37.9, 81.1 s | 62.5, 61.5, 59.6 s |
| A snapshot saved | 10.2, 11.7, 11.4 s | 6.1, 6.5, 9.4 s |
| A snapshot loaded, the console's wait | 1.20, 1.05, 1.06 s | 2.36, 2.38, 2.38 s |
| Loads after which adb never answered in 120 s | 0 of 10, 0 of 10, 0 of 30 | 0 of 10, 1 of 10, 3 of 30 |
| adb's round trip | 32, 29, 35 ms | 27, 27, 27 ms |
| The guest's shell loop | 780, 730, 770 ms | 670, 620, 700 ms |
| `dd` over 256 MB of fresh memory | 340, 550, 670 ms | 90, 80, 60 ms |
| `md5sum` over a file of 128 MB | 550, 480, 390 ms | 170, 200, 170 ms |
| 256 MB written and synced | 2.38, 1.81, 2.30 s | 0.74, 0.84, 0.71 s |
| Settings started cold, `am start -W` | 1.63, 1.71, 1.66 s | 1.18, 1.22, 1.44 s |
| A `uiautomator dump` | 2.00, 1.94, 1.92 s | 1.65, 1.84, 1.78 s |

The guest's own work is quicker on WHPX, by most where it touches memory and the disk: `dd` over
fresh memory took a quarter to a tenth as long, `md5sum` and the write a third to a half, a cold
start of Settings 12 to 31 percent less and a dump of the screen 4 to 18 percent less. The
emulator's work around the guest is slower: a cold boot 59.6 to 62.5 s against WSL's 37.9 and
39.6 s (its third took 81.1 s, longer than any of Windows'), and a load about 1.2 s longer;
only the save, which writes the guest's memory out, is quicker. After 4 of the 50 loads on Windows
the device answered adb for none of the probe's 120 s, and the load after each was answered in
0.24 or 0.25 s; after none of the 50 in WSL. The emulator's `WHPX: Failed to set virtual
processor context, hr=c0350015` is in the logs of the three cold boots that loaded, 1, 2 and 14
times against their 0, 1 and 3 loads left unanswered, and in none of the three first boots, which
load nothing. When it was written the logs do not show: piped, the emulator writes through a
buffer, whose lines arrived 67 at a time while the loads ran (`win-3-emulator.txt`). **So the
harness stays in WSL.** Of the 15.3 h the 267 `CASE` lines of `ground\sessions\` account for,
13.9 h are the cases' steps, and most of the longest batches' time goes to the pace and the
program's own timers, which no hypervisor shortens; each load would take about 1.2 s more; and a
device left unanswered after a load is a case run again after a cold start with every state
prepared again (5.2), at the rate measured about 21 of those 267 loads. Windows Defender's
real-time scanning was on for the emulator's files on Windows, and nothing was measured without
it. `HypervisorPlatform` stays on: the WSL rounds above ran with it.

**A load keeps the device's connections on the emulator's side.** A WebDAV case ends with the
program holding its connection to the server open. The load that starts the next case takes the
device back to a state that knows nothing of that connection, and the emulator's network side keeps
it. After a load the device gives the program's next connection the source port it gave it the time
before, so its first packet reaches the emulator as a packet of the kept connection. The device's
kernel (5.4) starts a connection's sequence numbers from its clock, a full turn every 274.9 s (2^32
steps of 64 ns): where the new numbers start above the kept connection's, the emulator drops the
kept one and the device's second try, a second later, is answered; where they start below, the
emulator discards the packet and every repeat of it, and the program gives up after its 25 s with
"The server could not be reached" in its file chooser. `scripts\probe\stale-syn.sh` does this on
purpose (`scripts\probe\recorded\stale-syn.txt`): a connection held, the snapshot loaded, the
device's clock set D seconds on, a connection from the same port; with D of 30, 100 and 130 s it was
answered after 1.7 to 3.4 s and the kept connection was gone, with D of 145, 200 and 260 s there was
no answer in 12 s, and with D of 290 s it was answered after 3.2 s. So a case failed when its
connection came, by the device's clock, in the second half of a turn after the connection of the
WebDAV case before it. **`run.py` stops the program before every load**, which closes its
connections while the device still knows them. On the ground no case met it: no step log of the
101 loads of a case on a server, over WebDAV or SFTP, holds "The server could not be reached".

**A load that ends or hangs the emulator.** `run.py` starts the emulator again, cold, up to three
times, prepares and saves every state again, and runs the stopped case again;
`scripts\probe\kill-in-load.sh` ends the emulator in a load on purpose, beside a run, and the run
went on so (`scripts\probe\recorded\kill-in-load\`). On the ground the device left adb unanswered
once before a load, g5's first: the emulator started again, the states saved again in 41.2 s, the
case run, its load 146.3 s. And the emulator hung once inside a case, under g2's `extmPD-r3`, an adb
call of the case unanswered: `guarded` fails such a case and, the emulator found hung, the case
runs again on the emulator started again (5.2); g2 ran without it and ended there (5.5). The ending
in a load does not share the slow load's cause. No load ended the emulator in the ground's 267, nor
in the 113 of `snapload-gap.sh`, `snapload-trim.sh` and the gates of 5.9, 9 of them after a
pass; the endings in a load came on 2026-12-06, five in one run within 15 minutes, each in the
second or third load after the emulator started, where the passes come once in 15 minutes and slow
the memory a load touches without failing it. `warm.py` reads the emulator's memory and writes
none of it.

**The emulator ending after a load.** Under g14's `bg-b-amcoff-r34` the emulator ended 29 s after
the load, at 08:45:04 UTC, by a SIGSEGV at address 0x28 in gfxstream's cleanup thread as it
destroyed a GL context (`scripts\probe\recorded\combining-on\crash-r34.txt`), while the driver made
the new session the load called for. The request went unanswered for its 120 s, and the
`TimeoutError` out of `wd.py` ended the run, `guarded` taking an adb call past its bound alone for
the emulator's failure. `guarded` fails a case on every form the end of the device, adb or the
session takes (5.2): a request to the session unanswered, refused or broken off, and an error
answer of the driver or of adb where `gone` then finds the emulator ended or hung, the case's
`CASE` line naming which and the request or the call left unanswered. The run's loop then finds
the emulator ended or hung, starts it again, prepares and saves the states again and runs the case
again (`restart`). A start whose preparation meets the device not answering or not showing what it
waits for counts among the three starts, a line naming what failed, and the run ends after
the third. Driven with stand-ins for the device and the driver, the emulator ended under the new
session after a load as under r34, `run.main` ran the case again on the emulator started again and
ended with 2 cases, 0 failed.

**The emulator hung by a SIGSEGV, and a dialog over the start screen.** The emulator proof of the
two guards above, on 2026-12-14, sent a SIGSEGV to the emulator's process, the process `run.py`
started, once a load's `device clock set` line was written. Unlike r34's emulator it lived on, adb
unanswered, for 2 min 39 s, until `restart` stopped it, and `gone` answered `adb did not answer`.
Started again, it booted in 117 s, against 41 to 51 s at the other starts of 2026-12-13 and
2026-12-14, and Android reported System UI not responding to a service, the load average 26.44.
Keepass2Android's start screen was displayed 20 s after the boot and not found in 90 s, and the
preparation's `RuntimeError` ended the run (`scripts\probe\recorded\harness-proof\first\`).
Android's dialog for a program not responding hides the screen under it from UI automation, which
sees the dialog's window alone: shown for Keepass2Android stopped by SIGSTOP, its dump holds the
title `Keepass2Android isn't responding` (`android:id/alertTitle`) over Close app
(`android:id/aerr_close`) and Wait (`android:id/aerr_wait`) (`harness-proof\anr-dialog.txt`).
Each wait of a preparation for the program's start screen presses Wait where the dialog shows, a
line naming its title (`not_responding`), and `restart` counts the start that does not bring the
states about as a failed start (above). Driven with stand-ins, the dialog over the start screen
was answered once and the preparation went on; a dialog shown again after each Wait ended the
preparation at 90 s as a start screen not found; the proof's case, the emulator hung and the first
start again unable to show the start screen, ran again on a second start again and the run ended
with 2 cases, 0 failed; three such starts ended the run with its line; and a
`KeyError` in a preparation after a start again ended the run at once. Run again on the harness so
fixed, from 10:23 to 10:35 UTC, the proof ended with 2 cases, 0 failed (`harness-proof\second\`):
the locks it planted, naming pid 1, a process of `init`, taken away before the first start; the
first load of `proof-r34` left adb unanswered for 240 s, and the emulator was started again and the
states prepared and saved again in 52.0 s, as for a load that hangs the emulator; the SIGSEGV after
the next load ended the emulator, exit -11, the driver answering the new session with an error,
and the case failed and ran again on a start again, the states prepared and saved again in 47.0 s.

**A lock that outlives its emulator.** The emulator writes its process number into each lock of
the AVD it takes, `hardware-qemu.ini.lock` and `multiinstance.lock`, and refuses to start on a lock
whose process is alive. g14's emulator left both, naming pid 510; WSL, started again before g15,
had given 510 to another process, and the emulator refused g15's first start while
`wait-boot.sh` waited in `adb wait-for-device` without end. The locks were taken away by hand.
Before every start `run.py` takes away each lock of `kpg30` while no emulator of `kpg30` runs,
naming the pid it named and what that pid is (`stale_locks`): a process of another program, an
emulator of another AVD, a process that has ended, or no process. With an emulator of `kpg30`
running every lock is left, and the emulator refuses the start. An emulator stopped at a run's
end leaves `multiinstance.lock` empty, taken away at the next start as naming no process. Every
wait of `wait-boot.sh` is bounded, `adb wait-for-device` by the boot's own bound and each adb call
after the boot by 30 s, the wait for the device after adbd's restart as root by 60 s; a wait that
runs out ends it with exit 1 and a `NOT BOOTED` or `NOT READY` line naming what it waited for, and
`restart` starts the emulator again, up to three starts.

**A press in the picker taken as a long press.** With touch and hold at Android's 0.4 s, which the
measurements' states keep, a press on the file in the system picker can be taken as a long press:
the file is marked and not opened. No case of the ground failed at a pick. The k2a-store
measurement's state sets touch and hold to its longest, 1.5 s; no case of its holds an element.

**KeePassDX's Unlock taking no press** after the password the session typed: the case presses it
until the group view comes (`tapuntil`). On the ground that took three presses in 86 of
KeePassDX's 92 unlocks, two in 3 and one in 3, and B41unk's two, which KeePassDX refuses, went to
the bound, 11 presses.

**WSL's page cache** grows to its cap over a long session and starves Windows; dropping it as root
before and after each session (`sync; echo 1 > /proc/sys/vm/drop_caches`) keeps the machine usable.

### 5.8 Keepass2Android's findings

<!-- cspell:ignore Uuids -->

Two races inside Keepass2Android, the program's and not the store's: in the cases that met neither,
the files read as the papers report.

**The crash at "Synchronize cache copy with source"**, in 1.15-r6 and in 1.16-r2 alike, read from
the device's system log, which `run.py` keeps whole on a failure, and from the program's source at
both tags. `SynchronizeCachedDatabase.cs` runs on a thread of its own. Finding the file changed on
both sides, it starts the save, which logs "Conflict. True True True", puts the "Merge changes?"
question on the screen and returns; and then, still on its own thread, it calls
`Database.UpdateGlobals`, which empties and refills the set of the database's elements
(`Database.Elements`, a `HashSet` under no lock). Its other branch, for a file changed on the server
only, posts the same call to the main thread. The main thread is laying out the group list at that
moment, the menu having just closed, and looks each group up in that set
(`Kp2aApp.TryFindDatabaseForElement`, from `PwGroupView.PopulateView` under
`PwGroupListAdapter.GetView`). 8 to 124 ms after the "Conflict" line (32 to 124 ms in the ground's
three crashes, 8 to 54 ms in 1.16-r2's five) the lookup finds nothing, in 4 of the eight after an
`InvalidOperationException` of the set's enumerator that it logs and swallows (2 of each
release's), and `FindDatabaseForElement` throws "Database element KeePassLib.PwUuid not found in
any of 1 databases!" out of the layout pass, which ends the process. The program's issue 1936,
"Synchronizing/reloading database causes a crash", opened 2022-02-21 with this stack and closed
2026-11-18 as "should be fixed", is this crash.

On the ground (`ground\crashes.txt`, the lines of every crash): the crash batch, twelve WebDAV cases
with no pause before the synchronization, reached it in all 12 and crashed there in 2, `crash-BA-04`
and `crash-BA-08` (`ground\k2a-crash\`); the k2a-store measurement's four WebDAV cases, with the
pauses, crashed there in 1, `dav-AB-r2`, which ran again and ended without it. No case of the
synchronize and background measurements crashed. **On 1.16-r2**, the newest release on 2026-12-06,
whose `SynchronizeCachedDatabase.cs` is 1.15-r6's line for line and whose lookup in `App.cs` is the
same code: installed for this question alone by `scripts\probe\k2a-release.sh`, with 1.15-r6 put
back after (`scripts\probe\recorded\k2a-release.txt`), the twelve cases of `k2a-crash.txt` had 11
reach the synchronization and 2 crash there, with the same exception from the same place
(`scripts\probe\recorded\crash-1.16-r2\`). Run through every batch of 5.3 that drives
Keepass2Android (5.10, `ground-k2a-1.16-r2\crashes.txt`), 1.16-r2 crashed there in 2 of the crash
batch's 12, which all reached it, `crash-BA-06` and `crash-AB-07`, and in 1 of the k2a-store
measurement's four WebDAV cases, `dav-BA-r1`, which ran again and ended without it; no case of the
synchronize and background measurements crashed. Over the runs of the crash batch and of those
four cases that reached it, the case run again counted: 1.15-r6 crashed there in 3 of 17, 1.16-r2
in 5 of 28 with the probe's 11.

**The `DuplicateUuidsException` in the background merges.** The same `UpdateGlobals`, refilling the
set after a merge, throws "Same UUID for entries ... and ..." from `Database.PopulateGlobals` when
it meets an identifier twice; in `SynchronizeCachedDatabase.Run()` the program catches and logs it.
Every case of the synchronize and background measurements keeps its device log's exceptions
(`<tag>.logcat.txt` beside its step log), 84 runs on the ground: the exception came in 1,
`bg-b-amcon-r2` ("Same UUID for entries 'Q3' and 'Q3'", in `SynchronizeCachedDatabase.Run()`, caught
and not fatal), and no run crashed. The two cases the race's batches repeat met neither: state d
with the merge setting on in its thirteen runs (`bg-d-amcon-r1` to `r13`) and the six alternating
turns in their seven (`adv-r1` to `r7`), 0 of 20. On 1.16-r2 (5.10) the same cases kept 52 device
logs, `bg-b-amcon-r2`'s among them, and none holds an exception.

### 5.9 What holds as the branch stands

- `ruff` passes over every Python file of this directory
  (`uv run --no-project --with ruff ruff check --no-cache spikes\storage\android`, ruff 0.17.6 with
  its defaults).
- `run.ps1` ends green on the ground, in 70 s: the bases made again are the ground's line for line
  but the first, every check holds every claim, and `compare.py` finds nothing that differs.
- The tools' own tests, `scripts\proofs.py`: 48 of 48 as they must (5.6).
- The ground read against itself, `reread.py <out> ground`: every part and every check as 5.6 has
  it.
- The k2a-store measurement's batch on the emulator, run on 2026-12-11 from 17:42 to 17:56 UTC with
  `run.py`'s watch and warming, staged by `stage.ps1`: 9 of 10 cases ended, `dav-AB-r1` at the
  crash of 5.8 at "Synchronize cache copy with source", and ended when run again from 18:44 to
  18:47; no pass came, Windows' page combining being off (5.1), and its loads took 1.5 to 3.2 s.
  Held to the ground with the case run again in the place of its first run: its reading 14 blocks
  of 14 the same and its questions 10 logs of 10. Run again on 2026-12-14 from 13:03 to 13:15 UTC
  with the watch reading its random bytes first (5.7 item 6), page combining off: 10 of 10 cases
  ended, no pass came, and its loads took 1.4 to 2.9 s, the console's and adb's waits together;
  its run not laid out. Run again the same day from 14:14 to 14:26 UTC, with the release a
  session's choice (5.1) and the session naming none: the run log's first line naming
  Keepass2Android 1.15-r6, 10 of 10 cases ended, no pass came, its loads took 1.4 to 2.5 s, and
  held to the ground its reading was 14 blocks of 14 the same both ways and its questions 10 logs
  of 10; its run not laid out.

### 5.10 Keepass2Android 1.16-r2

Every batch of 5.3 that drives Keepass2Android ran once more on 2026-12-14 with the program at its
release 1.16-r2 (5.1), case for case in the ground's order, in four sessions back to back as 5.2
has them, each naming the release (`session.sh <user> --k2a 1.16-r2 <batch>...`), WSL's page cache
dropped before and after each (5.7) and Windows' page combining off throughout (5.1). The harness
ran as it stands, the emulator, the tools and KeePassDX the pinned ones of 5.1, each held to its pin
at the start of each session. The cases were given the ground's own bases where a session of the
ground made them (`DX*`, staged in WSL, 5.3), the ground's bins bases, `big-A` and `big-B`, and
`run.ps1`'s of that day for the others, whose dumps are the ground's but the first line and the
length of `NEW-same`'s notes, 1316 characters against the ground's 1313, which follows the file's
compressed size and which `run.ps1` masks. Every step found its control on 1.16-r2's screens, and
no routine changed. Each session's run log is `ground-k2a-1.16-r2\sessions\<session>.log`.

| Session | UTC | Batches | Cases | Failed, and why |
| --- | --- | --- | ---: | --- |
| n1 | 14:28 to 16:42 | `k2a-store`, `k2a-device`, `k2a-settings`, `k2a-webdav`, `k2a-crash`, `kpdx-k2a` | 89 | `dav-BA-r1`, the crash of 5.8, run again in n4; the four attempts at the setting of overwrite 2.5 and `x-webdav`, as on the ground; `crash-BA-06` and `crash-AB-07`, the crash of 5.8 |
| n2 | 16:42 to 18:36 | `k2a-background`, `k2a-bg-restart` | 17 | 5 B's attempt, as on the ground |
| n3 | 18:38 to 21:06 | `k2a-desk`, `k2a-sftp`, `k2a-race` | 18 | the two first runs of the SFTP cases, as on the ground |
| n4 | 21:07 to 22:05 | `k2a-bg-off`, `k2a-bins`, and `k2a-store.txt`'s line of `dav-BA-r1` again | 29 | none |

In all, 152 cases, 153 with the case run again, in 7.6 hours of sessions, 7.8 with the gate of 5.9
before them. Loads of a state's snapshot: 153, 2.5 to 9.5 s; the emulator booted cold once a
session, in 41 or 42 s, and never needed starting again. The watch (5.7 item 6) marked a slow read
once, during `s4-both-cacheonly-merge-r2` in n3. After n4, `scripts\probe\k2a-release.sh` put
1.15-r6 back on the device.

**Laid out** as the ground is (5.4), into `ground-k2a-1.16-r2\`: `layout.py` over each session's
work directory, the case run again in the place of its first run, whose step log is kept beside it
(`k2a-store\logs\k2a-dav\dav-BA-r1.log.n1`); the runs of `k2a-race.txt`, `k2a-bg-restart.txt` and
`k2a-bg-off.txt` into `repeats\`; the bins cases into `bins\`, read over the ground's bins bases;
`console.sh` over the record, `K2AM` by `mexpect.sh` from the ground's DXEDIT, the k2a-store
measurement's files by the product's reader at `7a728d2d`, and the source harness's cells by
`source_work.py <work> --k2a 1.16-r2`, the cells `calibrate.py --k2a 1.16-r2 k2a` made with the
program's code at `v1.16-r2` (`probes\source-harness\RUN.md` 7.4). `crashes.txt` holds every line
of every crash from the device log each failed case kept, as the ground's. `sessions\` holds the
four run logs, the layout's and the console steps' output and `source-work.txt`.

**Held to the ground** with the tools of 5.6, both ways: `reread.py <out> ground-k2a-1.16-r2` with
each of the thirteen batches named by `--batch`, the bins reading block by block and its step logs
by `compare_dialogs.py --all`, and the crash batch's step logs by `compare_dialogs.py`. Every dump
of every part is the ground's, 1,218 of them, but those of state b with the setting off: its three
runs (`bg-b-amcoff-r1` to `r3`) went the way 41 of the ground's 43 runs of the state went and its
`r1` and `r3` did not (background 2), and each, held to the ground's `bg-b-amcoff-r2`, has that
run's files and questions both ways. Every question is the ground's but those of the crash and of
state b; the k2a-store reading 14 blocks of 14, its source jobs 18 of 18, the bins reading 26 of 26,
the times of the background measurement 16 of 16. What differs on the screens is the descriptions
of seven views and a group menu's item that the source at `v1.16-r2` adds, and what varies from
run to run on the ground as well. `measured-k2a-1.16-r2.md` holds the record case by case and
traces every difference.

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
- `compare.py`: the fresh bases against the ground's, the first line masked; every diff of the
  ground against the difference of the two dumps it names, and each run's diff again against the
  fresh base; step 8 again where `work\sync\` exists, with KeePassDroid's `M settingsChanged`
  masked; the MD5 pair; the overwrite and synchronize measurements' bases and diffs, and KeePass's
  own Synchronize of their runs where `work\keepass-sync\` exists; the KeePassDX measurement's
  bases, its sets of KeePass's own merges and its way back where they were made again. It exits 0
  when nothing differs.
- `checks\`, a check for each paper but k2a-store, whose reading is the k2a-store measurement's own
  (`compare_read.py`): `tables.py` (measured), `overwrite.py`, `k2a_synchronize.py`, `keepassdx.py`
  and `k2a_background.py`. Each states the paper's claims over the ground's dumps, diffs, verdicts
  and step logs, every cell of every table among them; each exits 0 when exactly the claims its list
  in `scripts\expect\` names do not hold (`checks\expected.py`), `-v` prints the lines behind every
  claim, and `--root` points it at another record of the same layout.
- `scripts\sync-all.sh`, step 8 for every label the ground holds: each label with the phone file it
  used (run 1 of a merge cell) and KeePass's copy.
- the harness of section 5, and `ground\`.
- `.gitignore`, for what a run writes outside `work\` and `out\`: `sync\`, `server\rclone-dl\` and
  `server\root\`; `.gitattributes`, which keeps the pins, the batch files and the pace files at LF,
  since they are read under Linux, and the published `SHA256SUMS` from normalization.

## 8. What a run made again shows beside the ground

1. **KeePassDroid's step 8 counts move by two lines.** `sync.sh` prints a line count for each result
   against each input. Made again, a count of a result against the phone's file can come out two
   lines away from the ground's for KeePassDroid's labels, and the two lines are always
   `M settingsChanged`: KeePassDroid writes none, each read answers its own second, and whether the
   result and the phone's file were read in the same second decides the pair. `compare.py` masks
   that line for KeePassDroid's labels.
2. **"72,707 random tries"** in ground 5.1. The probe draws nothing at random: it tries the nonces
   1, 2, 3 and so on in order, which is why the count comes out the same every time.
3. **The side fact in measured 1.3 cannot be made again from here.** Its record,
   `probe\recorded\keepasslib-memprot-reset.txt`, is 42 lines, one heading and 41 lines of diff,
   and those are exactly the `UserName` lines of the diff of the two dumps in
   `probe\recorded\base-memprot\`: all
   19 in that `S-argon` are protected and none of the 22 in `C`. The source that made them was
   replaced eight seconds later and not kept, and the probe here, run unchanged, cannot make a base
   with "protect user name" on. So the finding stands on that record alone. "42 lines" counts the
   file, heading included.
4. **The base sizes.** They are not quoted, and are reported by `compare.py` rather than compared:
   a save's random IVs change the compressed size by a 16-byte block now and then.

## 9. Claims with no probe or output here

What the papers state as measured that nothing under this directory shows:

| Claim | Quoted in | What there is |
| --- | --- | --- |
| the claims `ground-android.md` marks "measured (spike)" | ground 1.1, 1.2, 1.4, 2, 3.3, 4.1, 4.2, 5.5, 6 | they rest on the branch `spikes/revocation-merge`: its `RESULTS.md` holds at the lines cited what is quoted, and its `output\` holds the files named. Not carried here |
| "about 1% at 10,000 attachments" | ground 5.1 | arithmetic, marked assumed: `10000**2 / 2**33` is 1.16% |
| KeePassDX's APK, 16,786,874 bytes | keepassdx 1.1 | the pinned file's size; the sessions' run logs hold its hash, not its size |

## 10. What is not kept, and the sources read

- **Every `.kdbx`**: the bases, the files the cases left and the step-8 results. A database is never
  kept; its dump is, and a run makes the bases again (`run.ps1`) and the files again (section 5).
- **A failed case's whole device log and network state** (`<tag>.logcat`, `<tag>.net`), which name
  the device's packages and this machine's paths. What the papers read of them is kept: the lines
  of every crash in `ground\crashes.txt`, and the fatal and caught exceptions of the synchronize and
  background cases in each case's `<tag>.logcat.txt`.
- `probe\bin\` and `probe\obj\`, build output.

The papers cite the programs' sources by path and line at these releases, which no file here holds:
a shallow clone of each, at its tag, reproduces every citation.

| Program | Repository | Tag | Commit |
| --- | --- | --- | --- |
| Keepass2Android | `https://github.com/PhilippC/keepass2android` | `v1.15-r6` | `bbcf3787c75bd5b8a9769576191129b5dd9e8bc0` |
| Keepass2Android | `https://github.com/PhilippC/keepass2android` | `v1.16-r2` | `0130bb8207e6d95aa65d08331ee105351f2f450c` |
| KeePassDX | `https://github.com/Kunzisoft/KeePassDX` | `4.5.8` | `77ecfa8654a5bd0d79d512f8fa71c0af8a29b554` |
| KeePassDX | `https://github.com/Kunzisoft/KeePassDX` | `3.2.0` | `5baf91dc779dfafc7936e78d69c29ef09e968c3e` |
| KeePassDroid | `https://github.com/bpellin/keepassdroid` | `v2.7` | `f4212ee4cd08704b94c0004254e54ad5bffa45e0` |

KeePassDX 3.3.0 was not cloned, as ground 0 states.

**What the ground writes in place of this machine's paths** is section 1's last two rows. The
probes' outputs under `scripts\probe\recorded\` write the home the same way.
