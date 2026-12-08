# The Android measurements

<!-- cspell:ignore drvfs SHASUMS devsaved cachesaved serversaved davrequest DXSAVE DXAES DXEDIT DXMFPD -->

Keepass2Android 1.15-r6, KeePassDroid 2.7 and KeePassDX 4.5.8 against databases holding every
candidate carrier for KPG data and the store as `master` writes it, on an emulated Android 11
device, every file they leave read back with KeePassLib 2.62 and synchronized into KeePass again.
Six papers report it, each named after its question:

| Paper | What it asks | Short name here |
| --- | --- | --- |
| `papers\ground\measured-android.md` | what each program's save, edit and merge does to every carrier of KPG data | measured |
| `papers\ground\measured-overwrite.md` | when Keepass2Android and KeePassDroid write an older copy over a newer file | overwrite |
| `papers\ground\measured-k2a-synchronize.md` | Keepass2Android's own synchronization of a database on a WebDAV server | synchronize |
| `papers\ground\measured-keepassdx.md` | KeePassDX 4.5.8 in full: every operation, both merge paths, its overwrite | keepassdx |
| `papers\ground\measured-k2a-background.md` | Keepass2Android's background synchronization with nobody to answer | background |
| `papers\ground\measured-k2a-store.md` | Keepass2Android over two files the product at `master` `7a728d2d` wrote | k2a-store |

"measured 2.1" means section 2.1 of the first, and so on. `papers\ground\ground-android.md` read
the same programs' source and measured the MD5 pair of its section 5.1 on the console; "ground
5.1" is that section.

Everything behind them is here: the database builders and readers (`probe\`), the MD5 probe
(`md5pair\`), the emulator's harness (`scripts\`, section 5), and **the ground** (`ground\`): one
full run of every batch of the harness, laid out as the papers name their evidence, which every
paper cites and every check of `checks\` reads. A later run is held to the ground (5.6).

The ground ran on 2026-12-08: 226 cases in six sessions on the emulator, and in a seventh, g6, four
cases more and one case again (5.5), laid out into `ground\`, where every claim of the five checks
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
| the sessions | `ground\sessions\<session>.log` (each session's run log: the emulator, the pins, every load and case), `layout.txt`, `console.txt` |
| the bases' making, the side fact of measured 1.3 | `probe\` (section 4), `probe\recorded\base-memprot\`, `probe\recorded\keepasslib-memprot-reset.txt` |
| `logs\md5pair.log` and `out\md5pair\` in ground 5.1 | `md5pair\recorded\md5pair.log` and `md5pair\recorded\md5pair\` |
| `spikes\storage\probes\ground-android\src\` in ground 0 | not here: the sources' clones, section 10 |
| `<home>`, `<the password>`, `<invented>` | the WSL user's home; the throwaway files' password; the WebDAV and SFTP password a run invents |
| `<scratch>`, `<scratchpad>`, `<worktree>` | the directory the ground was laid out in, the session's scratch directory above it, and the branch's worktree, in the layout's and the console steps' outputs |

## 2. The runs

| Run | Command, from the branch root | Writes | Takes |
| --- | --- | --- | --- |
| R1, the console part | `powershell.exe -NoProfile -ExecutionPolicy Bypass -File spikes\storage\android\run.ps1` | `work\base\`, `work\keepassdx\`, `sync\base\`, `md5pair\out\`, `out\*.txt` | 59 s |
| R2, the emulator | section 5.2 | inside WSL, `~/kpg-emulator/` | the ground's seven sessions, 11.3 hours (5.5) |
| R3, a run laid out | section 5.4 | a record of the ground's layout | the ground's, 33 minutes |
| R4, a record held to the ground | section 5.6 | `<out>\`, and prints | the ground against itself, 60 s |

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
| background | `checks\k2a_background.py` | 158 | 158 | `expect\k2a-background.txt`: none |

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
- **The programs.** `kpd\fetch.sh` fetches the three APKs into `~/storage-measure/dl`, and
  `kpdx\fetch-kpdx.sh` KeePassDX's into `~/kpdx-measure/dl`, Keepass2Android's there a copy of the
  first's. Each is pinned three times over: its file's SHA-256, the SHA-256 of the one certificate
  that signed it, and where it is downloaded from, in `kpd\android.sha256` (the three programs and
  the SDK) and `kpdx\android.sha256` (KeePassDX, Keepass2Android and the SDK), each line a line of
  the root `android.sha256`. `run.py` holds every pinned APK to its hash and its signer through
  `verify-apks.sh` at the start of a run, and installs a program from its pinned file where the
  device's installed APK is another (`programs_in_place`).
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
   with `ANDROID_SNAPSHOT_COMPRESS=0` in its environment (5.7); `k2a\wait-boot.sh` waits for the
   boot and sets root, animations off and the screen kept on. Each program the batches drive is held
   to its pin, as 5.1 has it.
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
   10 s is taken to Download by the device's root.
4. **Each case**: the program stopped, so that it closes its connections while the device still
   knows them (5.7); its state's snapshot loaded, 1.2 to 3.5 s; the device's clock set to the
   host's, since a load brings back the clock as it was saved; a new session, since a load ends the
   driver's instrumentation; the opened base put in place as the case's kind has it; the case's
   steps; and, 2 s after its last step in the measurements' kinds (all but the k2a-store
   measurement's), as their runs waited, everything it left pulled: every file in Download, or the
   server's file and the cache, into `work/runs/<program>/<tag>/`, each with a line of its hash,
   size and time. A case that ended without a failure copies its file to
   `files/pulled/<program>/<tag>.kdbx` with a line in `files/pulled/manifest.txt`. A failed case
   keeps the device's whole system log and its network state beside its step log (`<tag>.logcat`,
   `<tag>.net`; they name the device's packages and paths and are not committed). An emulator that
   ended or hung before a load or in it is started again, cold, up to three times, every state
   prepared and saved again, and the case it stopped runs again, once. A case under which the device
   leaves an adb call unanswered past its bound fails (`guarded`); with the emulator found ended or
   hung after a failed case, the case runs again the same way, its first step log kept beside as
   `<tag>.log.ended`.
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

230 cases in all. The bases the KeePassDX measurement made of its own runs' files (DXSAVE, DXAES,
DXEDIT, DXMFPD) are made by the cases of `kpdx-bases.txt` and `kpdx-hang.txt` (`KEEP`), so those two
run before `kpdx-merge.txt` and `kpdx-k2a.txt` in the same session; a case whose base no case made
is not run.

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

The runs beyond a measurement's batches (`k2a-race.txt`, `k2a-bg-restart.txt`, `k2a-bg-off.txt`)
are laid out alone, as the background family, into a record of their own (`repeats\`), so that the
checks count the measurement's runs and nothing else; each repeat is read in the place of its case's
run (5.6). The
k2a-store measurement's files (`files/pulled/`) are read by the product's reader,
`run-test.ps1 -Test Read_the_runs -Files <files>` in a product tree at `master` `7a728d2d`, into
`read.txt`; its step logs are kept as they are. The source harness's cells of the first measurement
are laid out with the run's cases by `source_work.py <work>`, before them, so that a case of the
emulator takes the place of a cell of the same tag; the k2a-store measurement's source jobs are read
as its files are.

A record holds no database: what is kept of it is its text (dumps, diffs, verdicts, step logs, the
console steps' labels), each file with LF line ends, the WSL home written `<home>` and the
throwaway files' password `<the password>`.

### 5.5 The ground

Every batch of 5.3 ran once, on 2026-12-08, in six sessions back to back as 5.2 has them, and its
four lines the six did not run in a seventh, g6 (below), WSL's page cache dropped before and after
each (5.7), the programs, the emulator and the tools the pinned ones
of 5.1, each held to its pin at the start of each session, the bases `run.ps1`'s of that day. The
harness ran as it stands but for one guard: sessions g1 to g3 ran without `guarded` in `run.py`,
which fails a case under which the device leaves an adb call unanswered past its bound, where
without it the session ended (g2, below). Each session's run log is `ground\sessions\<session>.log`.

| Session | UTC | Batches | Cases | Failed, and why |
| --- | --- | --- | ---: | --- |
| g1 | 00:52 to 03:26 | `k2a-store`, `k2a-device`, `k2a-settings`, `k2a-webdav`, `kpd`, `k2a-crash` | 97 | `dav-AB-r2`, the crash of 5.8, run again; the four attempts at the setting of overwrite 2.5, as they failed there; `x-webdav`, the WebDAV browser listing no file, the refusal it explores; `crash-BA-04` and `crash-BA-08`, the crash of 5.8 |
| g2 | 03:26 to 04:55 | `kpdx-first`, `kpdx-bases`, `kpdx-hang`, `kpdx-merge` to its 11th case | 31 | `edit-carriers`, KeePassDX's password check field gone stale as the case typed into it and not there when the step was made again: run again; then the emulator hung under `extmPD-r3`, an adb call of its failure path unanswered, and the session ended: `extmPD-r3` and every case after it run again |
| g3 | 04:55 to 06:19 | `kpdx-overwrite`, `kpdx-chains` | 43 | `save-B41unk-r1` and `r2`, KeePassDX's refusal of B41unk at the unlock, which keepassdx 2.1 reports |
| g4 | 06:19 to 08:17 | `k2a-background`, `k2a-bg-restart` | 17 | 5 B's attempt, the question shown, as synchronize 2 reports it |
| g5 | 08:17 to 10:53 | `k2a-desk`, `k2a-sftp`, `k2a-race` | 18 | the two first runs of the SFTP cases, the second host key question left standing, as background 1 reports them |
| again | 10:56 to 11:46 | the cases run again, in their batches' order | 22 | `ro-r1-a1`, the write-protected opening, which offers no add button (keepassdx 5) |
| g6 | 14:51 to 15:14 | `kpd`'s two saves with nothing changed, `k2a-device`'s case 3b again, `k2a-bg-off` | 5 | none |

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

230 cases in all, 233 with the two run again and case 3b, in 11.3 hours of sessions. Loads of a
state's snapshot: 233, 43 of them over 15 s (5.7); the emulator was started again, cold, once,
before the first case of g5, the device leaving adb unanswered before the load, and every state
prepared and saved again in 41.2 s.

**Laid out** (5.4) into `ground\`: the source harness's cells first, then each session's cases in
turn, a later session's tag over an earlier one's; `ground\sessions\layout.txt` and `console.txt`
are the layout's and the console steps' output.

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

**A slow load.** On the ground a case's load, from the program stopped to the device answering
after the snapshot, took 4.1 s at the median and 2.5 s at the least, and 43 of the 233 took over 15
s, up to 52.9 s: 20 of the 52 loads of the states `sa` and `b`, those of the synchronize and
background measurements, and 23 of the other 181. `snapload-repeat.sh` loads the
snapshot over and over with nothing running and dumps every thread of a load still going after 4 s
and after 8 s: 1 slow load in 60, 32.9 s (`snapload-repeat-1.txt`, `snapload-repeat-2.txt`). In it,
the stretch of the emulator's own lines from the boot properties to the multi-display pipe, 0.2 s in
a fast load, took 20.5 s, and two threads used a whole processor each throughout it
(`snapload-repeat-slow.txt`): one in `AddressSpaceSharedSlotsHostMemoryAllocatorContext::MemBlock::
load`, restoring a block of the memory the graphics share with the host, waiting in `ppoll` for the
stream it reads the block from, and one feeding that stream with `pread` 1 MB at a time, at about 21
MB/s. The file was wholly in the page cache before every load, slow or not, and no load read more
than 7 MB from the disk: the time is not the disk. Why in one load and not the next was not found.
`run.py` writes a line for each load into the step log: the share of `ram.bin` in the page cache
before it, what the emulator then read from the disk, and the console's and adb's waits.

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
connections while the device still knows them. On the ground no case met it: no step log of the 69
loads of a case on a server, over WebDAV or SFTP, holds "The server could not be reached".

**A load that ends or hangs the emulator.** `run.py` starts the emulator again, cold, up to three
times, prepares and saves every state again, and runs the stopped case again;
`scripts\probe\kill-in-load.sh` ends the emulator in a load on purpose, beside a run, and the run
went on so (`scripts\probe\recorded\kill-in-load\`). On the ground the device left adb unanswered
once before a load, g5's first: the emulator started again, the states saved again in 41.2 s, the
case run, its load 146.3 s. And the emulator hung once inside a case, under g2's `extmPD-r3`, an adb
call of the case unanswered: `guarded` fails such a case and, the emulator found hung, the case
runs again on the emulator started again (5.2); g2 ran without it and ended there (5.5).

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
`PwGroupListAdapter.GetView`). 10 to 20 ms after the "Conflict" line the lookup finds nothing, on
1.15-r6 after an `InvalidOperationException` of the set's enumerator that it logs and swallows, and
`FindDatabaseForElement` throws "Database element KeePassLib.PwUuid not found in any of 1
databases!" out of the layout pass, which ends the process. The program's issue 1936,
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
(`scripts\probe\recorded\crash-1.16-r2\`).

**The `DuplicateUuidsException` in the background merges.** The same `UpdateGlobals`, refilling the
set after a merge, throws "Same UUID for entries ... and ..." from `Database.PopulateGlobals` when
it meets an identifier twice; in `SynchronizeCachedDatabase.Run()` the program catches and logs it.
Every case of the synchronize and background measurements keeps its device log's exceptions
(`<tag>.logcat.txt` beside its step log), 52 runs on the ground: the exception came in 1,
`bg-b-amcon-r2` ("Same UUID for entries 'Q3' and 'Q3'", in `SynchronizeCachedDatabase.Run()`, caught
and not fatal), and no run crashed. The two cases the race's batch repeats met neither: state d with
the merge setting on in its eight runs (`bg-d-amcon-r1` to `r8`) and the six alternating turns in
their four (`adv-r1` to `r4`).

### 5.9 What holds as the branch stands

- `ruff` passes over every Python file of this directory
  (`uv run --no-project --with ruff ruff check --no-cache spikes\storage\android`, ruff 0.17.6 with
  its defaults).
- `run.ps1` ends green on the ground, in 59 s: the bases made again are the ground's line for line
  but the first, every check holds every claim, and `compare.py` finds nothing that differs.
- The tools' own tests, `scripts\proofs.py`: 48 of 48 as they must (5.6).
- The ground read against itself, `reread.py <out> ground`: every part and every check as 5.6 has
  it.
- The k2a-store measurement's batch on the emulator, run on 2026-12-08 from 12:47 to 13:00 UTC with
  the steps its cases run as they stand, staged by `stage.ps1`: 10 of 10 cases ended, and held to the ground, its
  reading 14 blocks of 14 the same and its questions 10 logs of 10.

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
| Keepass2Android | `https://github.com/PhilippC/keepass2android` | `v1.16-r2` | read for 5.8 alone |
| KeePassDX | `https://github.com/Kunzisoft/KeePassDX` | `4.5.8` | `77ecfa8654a5bd0d79d512f8fa71c0af8a29b554` |
| KeePassDX | `https://github.com/Kunzisoft/KeePassDX` | `3.2.0` | `5baf91dc779dfafc7936e78d69c29ef09e968c3e` |
| KeePassDroid | `https://github.com/bpellin/keepassdroid` | `v2.7` | `f4212ee4cd08704b94c0004254e54ad5bffa45e0` |

KeePassDX 3.3.0 was not cloned, as ground 0 states.

**What the ground writes in place of this machine's paths** is section 1's last two rows. The
probes' outputs under `scripts\probe\recorded\` write the home the same way.
