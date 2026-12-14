# Measured: Keepass2Android's background synchronization with nobody to answer

Measured on an Android emulator on 2026-12-08, state b with the merge setting off again on
2026-12-11, 2026-12-12, 2026-12-13 and 2026-12-14, and the race's runs again on 2026-12-12, on the
setup of
`measured-k2a-synchronize.md`, to close the questions that report leaves
open: what "Synchronize in background" does when the program
is not in front to ask, what "Cancel" at the question during a synchronize leaves, and whether the
settings considered for a phone (the program's own access to the server, "Always merge on conflict"
on, background synchronization as the File handling screen leaves it) lose anything over a longer
sequence.

**Everything in the tables is measured**: the server's file and Keepass2Android's cached copy at
named points of each run, read with KeePassLib 2.62. What is read from its source (`v1.15-r6`,
commit `bbcf3787c75b`) is in prose and marked **read**.

## 1. How the runs are made

Only what differs from `measured-k2a-synchronize.md` 1 is written here; the emulator `kpg30` and
the harness that drives it, the WebDAV server (rclone v1.68.2 under WSL, the session's invented
password), the opening (`sy_open`), the preference states A and B, and the two copies SOLD and
SNEW-fixed with their items are that report's. The read-back is that report's `sverdict.sh` in this
measurement's copy, `spikes\storage\android\scripts\k2a-background\sverdict.sh`, reading with this
measurement's probe.

- **The program**: Keepass2Android 1.15-r6 (versionCode 254). At the start of each session the APK
  the installed package runs from hashes to the pinned file,
  `5c446a4fff3ac3fe29b07724dff59e756738eb1fd6611281cd594e421817891d` (the session's run log). The
  emulator boots cold and without wiping (RUN.md 5.2): in 66 s in session g4, in 50 s in g5, in
  38 s in g6, in 45 s in g7, in 45 s in g9, in 42 s in g10, in 49 s in g14, in 45 s in g15 and
  in 46 s in g16.
  Keepass2Android 1.16-r2 through the same cases, held to these: `measured-k2a-1.16-r2.md`.
- **The sessions**, their run logs `spikes\storage\android\ground\sessions\g4.log`, `g5.log`,
  `g6.log`, `g7.log`, `g9.log`, `g10.log`, `g14.log`, `g15.log` and `g16.log`, each case from its
  state's snapshot (`sa` for preferences A, `b` for B):

  | session | UTC | batch | cases | each case |
  | --- | --- | --- | --- | --- |
  | g4 | 06:21 to 07:54 | `k2a-background.txt` | the 13 of sections 2 and 3 (the batch then runs case 5 B of `measured-k2a-synchronize.md` and its attempt) | 269.1 to 516.2 s |
  | g4 | 08:01 to 08:17 | `k2a-bg-restart.txt` | state c with the merge setting on, twice more | 484.9 s, 492.1 s |
  | g5 | 09:10 to 09:22 | `k2a-desk.txt` | section 4 (after cases 4, 4b and 4 B of `measured-k2a-synchronize.md`) | 701.1 s |
  | g5 | 09:22 to 09:42 | `k2a-sftp.txt` | section 5: each case's attempt, then the two cases | 152.7 to 626.5 s |
  | g5 | 09:42 to 10:53 | `k2a-race.txt` | the six turns three times more, state d with the setting on five times more | 410.2 to 721.0 s |
  | g6 | 14:58 to 15:14 | `k2a-bg-off.txt` | state b with the setting off twice more | 470.6 s, 499.3 s |
  | g7 | 20:37 to 21:39 on 2026-12-11 | `k2a-bg-off-cause.txt` | state b with the setting off eight times more, watched | 464.8 to 475.3 s |
  | g9 | 09:16 to 10:19 on 2026-12-12 | `k2a-bg-off-silent.txt` | state b with the setting off eight times more, watched | 465.5 to 475.7 s |
  | g9 | 10:19 to 11:27 on 2026-12-12 | `k2a-race-again.txt` | the six turns three times more, state d with the setting on five times more | 409.9 to 686.6 s |
  | g9 | 11:27 to 12:30 on 2026-12-12 | `k2a-bg-off-silent-more.txt` | state b with the setting off eight times more, watched | 465.9 to 474.8 s |
  | g10 | 12:33 to 12:49 on 2026-12-12 | `k2a-bg-off-pass-again.txt` | two of those eight again, watched | 476.3 s, 469.5 s |
  | g14 | 07:56 to 08:44 on 2026-12-13 | `k2a-bg-off-combining.txt` | state b with the setting off six times more of the batch's eight, watched, Windows' page combining on | 471.2 to 480.1 s |
  | g15 | 09:07 to 09:23 on 2026-12-13 | `k2a-bg-off-combining-again.txt` | the batch's other two, watched, page combining on | 472.2 s, 476.3 s |
  | g15 | 09:23 to 09:55 on 2026-12-13 | `k2a-bg-off-combining-plain.txt` | state b with the setting off four times more of the batch's eight, watched, page combining on, each load plain | 468.0 to 487.9 s |
  | g16 | 10:39 to 11:11 on 2026-12-14 | `k2a-bg-off-combining-plain-again.txt` | the batch's other four, watched, page combining on, each load plain | 467.4 to 498.0 s |

  Before the first case of g5, a case of the synchronize report, the device left adb unanswered
  before its load, and the harness started the emulator again, cold, and ran the case. In g9 the
  harness's watch marked a pass during `bg-b-amcoff-r20` and `r26`, each before the freeze, and
  g10 ran both again; the ground holds g10's runs, g9's step log and cut of each beside them as
  `<run>.log.g9` and `<run>.inst.txt.g9` (RUN.md 5.5). In g14 the emulator ended after the load of
  `bg-b-amcoff-r34`, before its steps, and the run ended; g15 ran it and `r35` again, and was
  stopped after the plain batch's first four for a proof of the harness's restart (RUN.md 5.7),
  and g16 ran the other four. The ground holds g15's `r34`, g14's step log of it beside it as
  `<run>.log.g14` (RUN.md 5.5).
- **The pace.** Every case runs at its pace (RUN.md 5.2): each step kept at least as far after the
  step before it as `spikes\storage\android\scripts\pace\k2a-background\<case>.txt` has it, a
  repeat at the pace of a counted run of its case (`bg-b-amcoff-r1`, `bg-c-amcon-r1`,
  `bg-d-amcon-r2`, `adv-r1`).
- **Holding the background synchronization at its first request.** With "Synchronize in
  background" on, a save writes the cache only and starts a synchronization at once (read, below).
  To put the program in the state a case names before that synchronization reaches the server, the
  case stops the server's process (`scripts\rclone.sh freeze`, SIGSTOP) before the save: the kernel
  still accepts the connection and the request waits unanswered; after the state is set the process
  is continued (`thaw`, SIGCONT). The server stands stopped 46 to 61 s, the save coming 19 to 31 s
  before the thaw; the program's read timeout for WebDAV is 60 s (read:
  `WebDavStorage.java:233-235`). In every run of states a, b and d the server's log holds the
  synchronization's request in the second of the thaw, except in `bg-b-amcoff-r1`, whose request
  never reaches it (section 2), and so in its repeat `bg-b-amcoff-r3`; in the other 41 repeats of
  the state it does, within 2 s of the thaw in five whose answer at the thaw reached the device
  late (section 2).
- **Watching** (`scripts\k2a\watch.sh`): every 2 s, the server's file hash, the cache's `.version`
  and `.baseversion`, and the title and text of every notification of the program, each change
  logged with its time, the server's hash by its first 12 digits; the expression that cuts it also
  cuts a run of more than 12 decimal digits in a version, which the program writes in capitals, to
  12 (in `bg-b-amcoff-r32` and `r33`). `notif.sh` logs the notifications in full from `dumpsys
  notification --noredact` (channel, flags, title, text, actions). `devstate.sh` logs the screen's
  state, the program's process and its foreground service. `snap.sh` keeps the server's file and
  the cache at a named point; `kill9.sh` kills the process with SIGKILL as root. Each is in
  `scripts\k2a\`, run on the host by the case's steps (`scripts\k2a_bg_cases.py`).
- **Watching beside the harness** (sessions g7, g9, g10 and g14 to g16): `scripts\probe\bgmon.sh`
  starts with the session and keeps, apart from the case's steps, which stay those of the other
  runs: the device log as it comes; the device's packets of port 8080 on its wlan0, by its own
  tcpdump, the way the program's connections leave it (they reach the host through the emulator's
  network process, `netsimd`); the host's packets of port 8080 on its loopback; every change of
  the host's and the device's connections to the server and of the server process's state, each
  second; and at the press on
  Save, at the thaw and 5 s after it the connectivity service, the program's jobs, alarms and
  network policy, the idle state, the screen and the program's services (`bgmon.py`).
  `bginst.py` cuts all of it to each case, `<run>.inst.txt` beside its step log. The device's
  packets are there from `bg-b-amcoff-r5` on, `r5`'s in part.
- **The desktop's turns** in section 4 are `scripts\k2a\deskstep.sh`: the probe's `deskstep`
  command (`spikes\storage\android\probe\k2a-background\Store.cs`) applied to the server's file as
  it is at that moment, written beside it and renamed over it.
- **The device log.** Every case keeps the device log's lines of a fatal exception or a
  `DuplicateUuidsException`, with the twelve lines after each, in `<case>.logcat.txt` beside its
  step log, and the session's run log counts each case's fatal exceptions (RUN.md 5.2).
- **SFTP** (section 5): the same rclone serving the same directory with `rclone serve sftp` on port
  2022, password authentication (the user `kpg` and the session's password, no authorized keys),
  its host keys rclone's own (`scripts\rclone.sh sftp-start`); opened through the program's "SFTP
  (SSH File Transfer)" storage (`sftp_open` in `scripts\k2a_bg_cases.py`).

**Counted**: the cases that end without a failure, **16 runs**: 11 in section 2, 2 in section 3, 1
in section 4 and 2 in section 5; 11 + 2 + 1 + 2 = 16. **Not counted**: the first run of each SFTP
case (2 runs, `sftp-s2-r1-hostkey` and `sftp-s4-merge-r1-hostkey`), a deliberate attempt of its own
on its case's file name, run before it: it leaves the program's second host key question
("…/files/known_hosts does not exist. Are you sure you want to create it?") unanswered and fails at
the file list; both left the server's file as put there. **The repeats**, not counted either and
laid out apart: state c with the merge setting on twice more (`bg-c-amcon-r2`, `r3`), for the
screen the program shows first after the kill; for the race of section 2, state d with the
setting on ten times more (`bg-d-amcon-r4` to `r13`) and the six alternating turns of section 4
six times more (`adv-r2` to `r7`); and state b with the setting off 42 times more
(`bg-b-amcoff-r2` to `r43`), for whether its synchronization reaches the server and what decides
it. All 60 end without a failure.

**The evidence** is the ground's background part, `spikes\storage\android\ground\k2a-background\`:
`base\` the dumps of SOLD and SNEW-fixed; `runs\<run>\` the dumps of the server's file and the cache
at each named point (`server-<point>`, `cache-<point>`, the run's end as `server` and `cache`), the
local backup copy, the desktop's turns (`desk-*`), the phone's copy before the last synchronize and
the run's SNEW where a run has them, and KeePass's own Synchronize (`keepass-sync\`), each with its
diffs against SOLD and SNEW; `logs\sync\<run>.log` every step, dialog, notification, watch line,
preference and file hash, and beside it `<run>.logcat.txt`; `logs\sverdicts.txt` the read-back line
of every file; `logs\expect-*.txt` the comparisons with KeePass's Synchronize;
`runs\sync-not-counted\`, `logs\sync-not-counted\` and `logs\sverdicts-not-counted.txt` the same for
the two attempts; `server\` the WebDAV and SFTP servers' logs. The repeats are laid out the same way
in `spikes\storage\android\ground\repeats\k2a-background\`, each watched run with its
`<run>.inst.txt` beside its step log. rclone held as the cases hold it, without the emulator, is
`spikes\storage\android\scripts\probe\idlerace.py`, its output `probe\recorded\idlerace.txt` there.
The files are read back by
`scripts\layout.py --dump`. Machine paths are written `<work>` and `<home>`. No database is copied.

## 2. Background synchronization with nobody to answer

Every run: opened over WebDAV; SNEW-fixed put on the server (the desktop's later save); the
server frozen; P2's password edited and saved (the cache then held the phone's copy, the server
SNEW-fixed, in every run); back to the group list; the state set; the server thawed and 45 s
watched with nobody pressing anything; then the program taken up again ("on return"); a question
that stood logged, BACK pressed, left for 30 s with the program at HOME, the program force-stopped,
started and unlocked again; and, where the group list could be reached, a second save (Q1's
password). **Off** is "Always merge on conflict" off, preferences B as written (stored:
"Synchronize in background", "Database caching", "Check for modifications" and file
transactions true, the merge setting false). **On** is preferences A with the File handling
screen shown and "Always merge on conflict" pressed on it: in every such run the screen showed
"Synchronize in background" checked, and afterwards both were stored true.

| state | merge setting | counted runs | did a synchronization start by itself, and when | did it ask | the server's file afterwards | the cache afterwards | on return | the question left unanswered, a second save |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| a, in front on its Settings screen (`DatabaseSettingsActivity`) | off | 1 | yes, the synchronization the save started, at the thaw | **the "Merge changes?" dialog over the Settings screen**, at the first look, 50 s after the thaw | SNEW-fixed byte for byte, through the end of the run | the phone's copy (P2 `p2-old-phone`, nothing of the desktop's), its base version SOLD's hash | the dialog | BACK: the dialog stayed; HOME 30 s: nothing written, the notification "User interaction required. Please open the app."; force-stopped, started, unlocked: **the dialog again** at the first look after the unlock; no second save could be made |
| a | on | 1 | yes, at the thaw | no | **the merge within 3 s of the thaw** | the same file | no dialog | second save merged on the server within 3 s of reaching the cache |
| b, in the background (HOME), `BackgroundSyncService` running | off | 1 | yes, the synchronization the save started, its notification there at the thaw; **its request never reached the server**, and 41 s after the thaw, 62 s after the save, the notification and `BackgroundSyncService` were gone | **no**: the notification "Synchronizing cached database…" / "Loading source file…" alone, never "User interaction required" | SNEW-fixed byte for byte, through the end of the run | the phone's copy (P2, and after the second save Q1, the phone's; nothing of the desktop's), its base version SOLD's hash | **no dialog**: the group list | no question stood; **a second save** (Q1) went to the cache, its synchronization read the server's file at once, and **the dialog** stood over the entry at the first look, 31 s after the press on Save |
| b | on | 2 | yes, at the thaw | no | **the merge within 3 s**, the program still in the background | the same file | no dialog | second save merged on the server within 3 s of reaching the cache |
| c, the process killed (SIGKILL) after the save reached the cache | off | 1 | **no**: Android started the program again at once (a new process, `FileSelectActivity` at the first look and the password screen in front within the 45 s, the database not loaded); nothing in 45 s | | SNEW-fixed | the phone's copy | password screen; unlocked: the open read the cache and synchronized, **the dialog** at the first look after the unlock | as state a, off |
| c | on | 1 | no, until the unlock | no | **the merge within 5 s of the press on Unlock** | the same file | no dialog | second save merged |
| d, the screen off (`mWakefulness=Asleep`), `BackgroundSyncService` running | off | 1 | yes, at the thaw | **a notification only**: "Synchronizing cached database…" / "Loading source file…", within 2 s "Synchronizing cached database…" / **"User interaction required. Please open the app."**; ongoing, silent, channel `BackgroundSyncServiceChannel`, no action (tapping it opens the program) | SNEW-fixed | the phone's copy | woken: **the dialog at once** over the group list | as state a, off |
| d | on | 3 | yes, at the thaw | no | **the merge within 3 s** (all three runs), the screen still off | the same file | woken: the group list, no dialog | second save merged on the server within 3 s of reaching the cache |

Totals, checked against the table: off 1 + 1 + 1 + 1 = 4 runs, on 1 + 2 + 1 + 3 = 7 runs, **11
counted runs**. No run failed; none is kept apart.

**What the server and the cache held**, read back (`logs\sverdicts.txt`): in every "off" run,
at every named point, the server's file was SNEW-fixed byte for byte and the cache the phone's
copy, with P2 `p2-old-phone` (and in `bg-b-amcoff-r1`, after its second save, Q1 `q1-old-phone`)
and none of the desktop's items: nothing of either side was lost, and nothing of the phone's
reached the server. In every "on" run, after the merge, the server's file and the cache were one
file holding KG3, `KPG.NewKey`, DZ, X1 deleted with its record, P1, Q1, Q2 and Q3 the desktop's and
P2 the phone's; after the second save, in all 7, Q1 was the phone's with the desktop's in its
history.

**The race** (`bg-b-amcon-r2`, 1 of the 7 "on" runs): its device log holds
`keepass2android.DuplicateUuidsException: Same UUID for entries 'Q3' and 'Q3'.`, thrown in
`Database.PopulateGlobals` from `Database.UpdateGlobals` called by
`SynchronizeCachedDatabase.Run()`, logged by the program at level D at 07:51:43.503 UTC, in the
second the server's log shows the merged file moved into place, and no fatal exception
(`logs\sync\bg-b-amcon-r2.logcat.txt`, `server\rclone.log`). The process lived on (one process
from the save to the return), the merge had reached the server and the cache, and the run went on
as `bg-b-amcon-r1`. **Read**, consistent with this: after a merge without a question,
`SaveDB.cs:280-283` posts `UpdateGlobals` to the main thread, and
`SynchronizeCachedDatabase.cs:105-107` calls it again at once on its own thread;
`Database.cs:295-300` clears the two dictionaries and `:253-269` fills them, throwing on an
identifier already present, so the two calls racing each other throw; here the synchronization's
own thread threw, and `SynchronizeCachedDatabase.Run()` catches and logs what it throws (RUN.md
5.8). Every other case of this report keeps a device log with neither the exception nor a fatal
exception, the race's repeats among them: state d with the setting on in thirteen runs
(`bg-d-amcon-r1` to `r13`) and the six alternating turns of section 4 in seven (`adv-r1` to
`r7`), 0 of 20. No case of the sessions crashed (their run logs: 0 fatal exceptions in every
case).

Each run, in the order run:

- `bg-b-amcoff-r1` (state b, HOME, "Always merge on conflict" off, preferences B): after the
  save the cache held the phone's P2 and the server SNEW-fixed; the program went to the
  background with `BackgroundSyncService` running; at the thaw its notification read
  "Synchronizing cached database…" / "Loading source file…". The server's log holds no request of
  the program from its open to its second save: the synchronization the save started never reached
  the server. The first look without the notification came 41 s after the thaw, 62 s after the
  press on Save, a little over the program's 60 s read timeout, `BackgroundSyncService` gone with
  it; nothing was written to the server or the cache, and no question came. Started from its
  launcher: the group list, no dialog. A second save (Q1's password) went to the cache, its
  synchronization read the server's file at once (the server's log), and the "Merge changes?"
  dialog stood over the entry at the first look, 31 s after the press on Save, unanswered at the
  run's end. The server's file stayed SNEW-fixed byte for byte throughout, the cache the phone's
  copy (P2, then Q1 as well, the phone's; none of the desktop's items).
- `bg-b-amcon-r1` (state b, "Always merge on conflict" pressed on its screen, which showed
  "Synchronize in background" checked and stored it true): within 3 s of the thaw the server's
  file and the cache were one merged file (every desktop item, P2 the phone's), the program still
  in the background; on return no dialog; a second save (Q1) reached the server merged within 3 s.
- `bg-a-amcoff-r1` (state a, the program in front on its Settings screen,
  `DatabaseSettingsActivity`): nothing written in 45 s after the thaw; at the first look the
  "Merge changes?" dialog stood over the Settings screen. BACK left it standing; HOME for 30 s,
  nothing written, the notification "User interaction required. Please open the app.";
  force-stopped, started, unlocked with the password: the dialog again at the first look after the
  unlock. No second save could be made. The server's file stayed SNEW-fixed byte for byte
  throughout, the cache the phone's copy (P2 `p2-old-phone`, none of the desktop's items).
- `bg-a-amcon-r1`: merged on the server and in the cache within 3 s of the thaw while the Settings
  screen stood; no dialog; the second save merged within 3 s.
- `bg-c-amcoff-r1` (state c, SIGKILL 11 s after the save had closed the editor, from the group
  list): Android started the program again at once (a new process, `FileSelectActivity` at the
  first look, `PasswordActivity` in front by the end of the 45 s, the database not loaded); nothing
  written in 45 s; unlocked with the password: the "Merge changes?" dialog at the first look after
  the unlock (the open read the cache, which held the phone's P2, and synchronized); then as
  `bg-a-amcoff-r1`. Server SNEW-fixed, cache the phone's copy throughout.
- `bg-c-amcon-r1`: after the kill nothing in 45 s; at the unlock the server's file and the cache
  became one merged file within 5 s; no dialog; the second save merged. The state's two repeats
  (`bg-c-amcon-r2`, `r3`): at the first look after the kill no activity of the program in front,
  then the password screen (r2), and the password screen at once (r3); the merge 9 and 7 s after
  the press on Unlock; no dialog; the second save merged.
- `bg-d-amcoff-r1` (state d, the screen off, `mWakefulness=Asleep`): `BackgroundSyncService`
  started; within 2 s of the thaw its notification read "User interaction required. Please open
  the app."; nothing written in 45 s; the screen woken: the dialog at once over the group list;
  then as `bg-a-amcoff-r1`. Going to HOME with the question standing put the same notification
  back.
- `bg-d-amcon-r1`, `bg-d-amcon-r2` and `bg-d-amcon-r3`: the merged file on the server and in the
  cache within 3 s of the thaw, the screen still off; one process throughout; woken, the group
  list, no dialog; the second save merged within 3 s. The race's ten repeats of the state
  (`bg-d-amcon-r4` to `r13`) ran the same way.
- `bg-b-amcon-r2`: the merge within 3 s of the thaw; no dialog on return; the second save merged;
  in its device log the race's exception, caught (above).

**State b with the setting off, 42 times more** (`bg-b-amcoff-r2` and `r3` in session g6, `r4`
to `r11` in g7 and `r12` to `r27` in g9, watched, `r20` and `r26` again in g10, and `r28` to `r43`
in g14 to g16, watched, with Windows' page combining on; repeats at the pace of `bg-b-amcoff-r1`,
laid out apart). In all 43 runs the save reached the cache, the program
went to the background with `BackgroundSyncService` running, and the server's file stayed
SNEW-fixed byte for byte and the cache the phone's copy throughout; the synchronization the save
started ended in two ways:

| runs | the synchronization's request at the server | what came | on return | a second save |
| --- | --- | --- | --- | --- |
| `bg-b-amcoff-r1`, `r3` | none from the open to the second save | "Synchronizing cached database…" / "Loading source file…" at the thaw, gone 41 s after it, 62 s after the save; no question | the group list | went to the cache, its synchronization read the server's file at once, the dialog 31 s after the press |
| `bg-b-amcoff-r2`, `r4` to `r43` | in the second of the thaw, within 2 s of it in `r29`, `r36`, `r38`, `r40` and `r41` (below, item 4) | within 2 s "Synchronizing cached database…" / "User interaction required. Please open the app.", as in state d | the dialog | none: as state a with the setting off, BACK left the dialog, HOME 30 s wrote nothing and showed the same notification, and after a force-stop, a start and an unlock the dialog came again |

**What decides it**, measured in the 45 runs of states a, b and d with the setting off and the 16
with it on, by the server's log, and in the 40 watched runs of g7, g9, g10 and g14 to g16 by what
was watched beside them; the program's part is read in section 6. The synchronization's request at
the server, in the second of the thaw (within 2 s of it in five runs, item 4):

| the request | runs with the setting off |
| --- | --- |
| on the open's connection, answered | `bg-a-amcoff-r1`, `bg-b-amcoff-r2`, `r5`, `r6`, `r8`, `r9`, `r11` to `r14`, `r16` to `r21`, `r23` to `r25`, `r29` to `r41`, `r43` |
| on a new connection, after the server reset the open's | `bg-d-amcoff-r1`, `bg-b-amcoff-r4`, `r7`, `r10`, `r15`, `r22`, `r26` to `r28`, `r42` |
| none | `bg-b-amcoff-r1`, `r3` |

1. **The request waits on the open's connection.** The synchronization's request goes out about a
   second after the press on Save (0.65 to 1.36 s after the step pressing Save began, by the host's
   packets), with the server stopped, on the connection the open's last request came on, and waits
   in the server's socket until the thaw (136 or 137 bytes in rclone's receive queue): 40 runs of
   40.
2. **The server's time for an idle connection runs out while it is stopped.** rclone closes a
   connection left idle for 60 s (`idlerace.py`, without the emulator: closed after 60.0 s). In all
   45 runs with the setting off the open's last request came 34 to 40 s before the freeze, 53 s in
   `bg-b-amcoff-r31`, and 83 to 110 s before the thaw, so the 60 s passed with the server stopped
   and the request waiting. In `r31` a pass of Windows (RUN.md 5.7) came during the open: the group
   list showed 22.9 s after the step waiting for it began, against 7.0 s at most in the state's
   other runs.
3. **At the thaw the server answers the request or resets the connection, a race inside the
   server.** Continued (SIGCONT), rclone either reads the waiting request first, or first closes
   the connection whose time ran out, which with the request unread is a reset. Held so without the
   emulator (`idlerace.py`), it answered 10 of 18 connections and reset 8; with the thaw inside the
   60 s, it answered 6 of 6. In the 40 watched runs it answered on the open's connection in 31
   and reset it in 9 (`r4`, `r7`, `r10`, `r15`, `r22`, `r26` to `r28`, `r42`), each within 0.01 s
   of the thaw.
4. **After a reset the program sends the request again.** The reset reached the device (its
   connection tracking closed the connection at the thaw in each of those 9; on its wlan0 the reset
   came before the new connection's first packet in each of them but `r4`, whose device was not
   captured), and the program sent the request again on a new connection within 0.1 s, which the
   server answered. Either way the program read the server's file and logged the conflict within
   2 s of the thaw ("Conflict. True True True"), and the question waited: 40 runs of 40. The
   server's answer at the thaw, or its reset, reached the device's wlan0 within 0.06 s of leaving
   the server in every watched run whose device was captured but five, `r29`, `r36`, `r38`, `r40`
   and `r41`, all with Windows' page combining on (item 7), where the answer took 1.50 to 1.76 s.
   The device keeps its own clock: each crossing is read against the offset between its packet of
   the open's request and the host's, and by that offset the request after the answer reached the
   host within 0.01 s in every run. What held the answer in the emulator is not measured. The
   program sent its next request 0.006 to 0.18 s after the answer reached it, so in those five the
   server's log holds the request with the program's credentials up to 2 s after the thaw.
5. **With the setting on** the File handling screen comes between the open and the freeze: the
   open's last request came 105 to 128 s before the freeze, the server had closed the connection
   before it stopped, and in all 16 runs of states a, b and d the request came on a new connection
   in the second of the thaw.
6. **Not what decides it.** At the press on Save, at the thaw and 5 s after it, in every watched
   run: the device's default network was its Wi-Fi, connected, and the mobile network connected
   too; the program had no job, its one alarm was the database's lock after its timeout, its network
   was not restricted, the device was active with its screen on, the program in standby bucket 10
   (active), and from the thaw `BackgroundSyncService` was in the foreground. The steps and their
   pace are the same in every run.
7. **Not decided: `bg-b-amcoff-r1` and `r3`** (2026-12-08). Their synchronization ended 62 s after
   the press on Save with nothing at the server: the program waited out its 60 s read timeout on a
   connection that brought neither the answer nor a reset, and gave up without a question (read,
   section 6), which none of the 40 watched runs did: the 24 with Windows' page combining off
   (RUN.md 5.1), 8 in g7, 14 in g9 and 2 in g10, nor g9's first runs of `r20` and `r26`, which
   the watch marked a pass during before the freeze (RUN.md 5.5, 5.7), and which ended as the
   others: in `r20` the server reset the open's connection, in `r26` it answered on it
   (`<run>.log.g9`, `<run>.inst.txt.g9`); and the 16 with page combining on, as it was for `r1` to
   `r3`: `r28` to `r43` in g14 to g16 on 2026-12-13 and 2026-12-14, the loads after a pass in the
   first eight warmed as the harness warms them, every load in the last eight plain, as `r1` to
   `r3` loaded (RUN.md 5.7). Windows' passes came every 15.0 to 15.3 minutes, each a fall of WSL's
   working set by 0.5 GB and more within 20 s, its private bytes flat
   (`spikes\storage\android\scripts\probe\recorded\combining-on\hostmem.txt`, `hostmem-g16.txt`),
   and a pass came in nine of the sixteen cases: `r29` with the server stopped, 25 s before the
   thaw; `r31` in the open (item 2); `r33`, `r34`, `r36`, `r40` and `r42` 41 to 143 s before the
   freeze; `r38` in its load; `r39` 174 s after the thaw. The watch's marks in `r43`'s load, in a
   load of 33.7 s, and at g16's start fell with no such fall. In the sixteen the server answered
   on the open's connection in 14 and reset it in 2, the program read the server's file, and the
   question waited, as in the others; in five the answer reached the device late (item 4), which
   none of the 23 with page combining off whose device was captured did, and which the passes'
   moments do not set apart:
   `r41` had none, and `r31`, `r33`, `r34` and `r42` theirs before the freeze as `r36` and `r40`.
   **So page combining alone does not bring the outcome back at the rate `r1` to `r3` had it**:
   it ended so in 2 of 3 runs unwatched and in 0 of 16 watched with it on. Were the 2 such runs of
   the 19 placed at random, both would fall among the 3 with a chance of 3 in 171, 0.018; and 0 of
   16 puts a chance of more than 17 % per run, under the conditions of the 16, outside a one-sided
   95 % bound. What the server did at the thaw of `r1` and `r3`, and why nothing of it reached the
   program, is not decided: those runs kept no packets and the device log only for exceptions.
   What still sets them apart from all 40 watched runs is the watch beside the harness
   (`bgmon.sh`: the packets on the device and on the host's loopback, the connections read every
   second, the snapshots at the save and the thaw), the harness's own watch for the passes, which
   reads 8 MB of its own every 2 s and came after them (RUN.md 5.7), and the day; which of these,
   if any, decides it is not measured.

## 3. "Cancel" at the question during a synchronize

| case | counted runs | sequence | what the program showed | after Cancel: server, cache | the next synchronize |
| --- | --- | --- | --- | --- | --- |
| A, "Synchronize database..." (preferences A) | 1 | open; server stopped; P2 edited and saved (to the cache, no question); SNEW-fixed put on the server; server started; More options, Synchronize database... | the "Merge changes?" dialog (the text and buttons of the earlier reports); **Cancel**: it closed onto the group list, which went on showing the phone's copy ("KeePassGate, Group - 2 entries", no KPG revocation) | 15 s watched, nothing written: **the server SNEW-fixed byte for byte, the cache the phone's copy**, its base version still SOLD's hash | Synchronize database...: **the same dialog again**; Yes, merge: one merged file on the server and in the cache, every desktop item and the phone's P2 |
| B, the background synchronization after a save (preferences B) | 1 | open; SNEW-fixed put on the server; P2 edited and saved | the dialog within seconds of the save, while the entry's screen stood; **Cancel**: it closed onto the entry's screen, the edit staying saved | nothing written in 15 s: **the server SNEW-fixed, the cache the phone's copy** | Synchronize database...: the same dialog; Yes, merge: the merged file on both |

Totals: 1 + 1 = 2 counted runs. **Read**, consistent with both: Cancel ends the save that the
synchronize runs with `Finish(false)` (`SaveDB.cs:191-195`), so the synchronize finishes without
writing, the cache keeps its local changes and its base version, and the next synchronize finds
the same difference and asks again (`SynchronizeCachedDatabase.cs:84-110`). Cancel lost nothing:
the desktop's file stayed whole on the server and the phone's change stayed in the cache until the
next answer.

## 4. The advised settings over six alternating changes

Run `adv-r1` (1 counted run). Opened over WebDAV from preferences A; More options, Settings, App,
File handling: "Synchronize in background" shown checked, "Always merge on conflict" pressed
(false, then true); stored `SyncOfflineCacheInBackground_key` true and `AlwaysMergeOnConflict`
true. Then six turns, the server's file and the cache kept after each:

| turn | who | server | what was done | what the program showed | server afterwards | cache afterwards |
| --- | --- | --- | --- | --- | --- | --- |
| 1 | the desktop | reachable | step a: KG3 (`KPG.Revoked.c2`), `KPG.NewKey`, P1 `p1-desktop` | | SOLD with step a | SOLD |
| 2 | the phone | reachable | P2 `p2-old-phone` saved | no dialog | **merged** by the first look, 30 s after the press on Save: step a and P2 the phone's | the same file |
| 3 | the desktop | reachable | step b: X1 deleted with its record, DZ, Q1 `q1-desktop` at 2026-11-01T18:00Z | | turn 2's file with step b | turn 2's file |
| 4 | the phone | **stopped** | Q1, Q2, Q3 saved | no dialog, no message (the accessibility events at each save: the entry's keyboard notification and the program's window, at two of them the progress window "Working…") | turn 3's file | the phone's three passwords, nothing of step b |
| 5 | the desktop | stopped for the phone (the file changed on its disk) | step c: Q2 `q2-desktop` an hour after the phone's edit, Q3 `q3-desktop` at the phone's edit's second | | SNEW (turn 3's file with step c) | as turn 4 |
| 6 | the phone | stopped | `phone-new` added and saved | no dialog, no message | SNEW | the phone's copy (`phone-before-sync`) |
| then | | started | 60 s watched, nothing pressed | nothing | **SNEW: no synchronization started by itself** | unchanged |
| then | | reachable | More options, Synchronize database... | no dialog | **a merge**, below | the same file |

The server's final file, item by item, read back:

| item | the final file | KeePass 2.62's Synchronize of the same two copies (phone open / SNEW open) |
| --- | --- | --- |
| KG3, the write-once `KPG.` entry (turn 1) | yes | yes / yes |
| `KPG.NewKey` (turn 1) | yes (per-key time dropped) | yes / yes |
| DZ, a deletion record naming no entry (turn 3) | yes | yes / yes |
| X1 deleted with its record (turn 3) | yes | yes / yes |
| P1, only the desktop (turn 1) | `p1-desktop` | the same / the same |
| P2, only the phone (turn 2) | `p2-old-phone` | the same / the same |
| Q1, both, the desktop's older (turns 3 and 4) | the phone's current, the desktop's in history | the same / the same |
| Q2, both, the desktop's newer (turns 4 and 5) | the desktop's current, the phone's in history | the same / the same |
| Q3, both, **equal second** (turns 4 and 5) | **the phone's current, the desktop's in history** | the desktop's only / the phone's only |
| `phone-new` (turn 6) | yes | yes / yes |
| KG1, KG2 | yes | yes / yes |

Compared line by line with KeePass's result opened on the phone's copy
(`scripts\k2a-background\expect.sh`, access times and the database's custom data times left out),
the final file differs in two entries only: Q3 as in the table, and P2, which holds one more
history item, a copy of its own current version (`p2-old-phone` at the phone's edit's time).
Nothing that KeePass's Synchronize keeps is missing; both extra items are kept versions, not lost
ones. The file is KDBX 4.0 with the per-key time of the database's custom data dropped, as every
Keepass2Android write in the earlier reports. The race's six repeats of the six turns (`adv-r2`
to `r7`) ended with the same final file, item for item in the read-back, with no dialog in any.

## 5. A server other than WebDAV

SFTP, served by the same rclone (section 1). Opening it: Open file..., "SFTP (SSH File Transfer)",
the dialog "Enter SFTP login data:" (host, port, user, password, initial directory `/`), OK; then
the program asked twice, "The authenticity of host '[10.0.2.2]:2022' can't be established. ECDSA
key fingerprint is SHA256:… Are you sure you want to continue connecting?" [No] [Yes], and
"/data/user/0/keepass2android.keepass2android/files/known_hosts does not exist. Are you sure you
want to create it?" [No] [Yes], both answered Yes; its file browser listed the server's directory;
the password screen named the file `sftp://kpg@10.0.2.2/kpg-<run>.kdbx`. Preferences A. Cases 2
and 4 of `measured-k2a-synchronize.md`, with the same steps but the opening:

| case | counted runs | what the program showed | server afterwards | cache afterwards |
| --- | --- | --- | --- | --- |
| 2, only the server changed, Synchronize database... | 1 | no dialog; afterwards KeePassGate listed KPG revocation (the server's) | SNEW-fixed byte for byte, unchanged | **SOLD**, its `.version` and `.baseversion` SOLD's hash, in `no_backup/OfflineCache/` as over WebDAV; the local backup copy (`no_backup/sftpkpg@10.0.2.2kpg-<run>.kdbx`) rewritten as SNEW-fixed |
| 4, both changed in "Work on internal cache only", "Synchronize cache copy with source", Yes, merge | 1 | the four password edits and `phone-new` saved with no question; **the "Merge changes?" dialog** at "Synchronize cache copy with source"; nothing at the Synchronize database... after it | **a merge**: KG3, `KPG.NewKey`, DZ, X1 deleted with its record, P1 the desktop's, P2 and `phone-new` the phone's, Q1 the phone's with the desktop's in history, Q2 the desktop's with the phone's in history, Q3 (equal second) the phone's with the desktop's in history | the same file |

Totals: 1 + 1 = 2 counted runs. Both cases took the cache path of the WebDAV runs, file for file
and result for result: case 2 as WebDAV's case 2 (the cache left at the older copy), case 4 as
WebDAV's case 4 with "Yes, merge". KeePass's own Synchronize of the same two copies
(`logs\expect-sftp-s4-merge-r1.txt`) kept the same items, Q3 apart (one side whole, the arriving
copy's), as in section 4 and the synchronize report.

## 6. Read from the source

**Read**, `src/Kp2aBusinessLogic/database/edit/SaveDB.cs:127-135`: with "Synchronize in background"
on, a save switches the cached storage to offline, writes the cache only and marks that a
synchronization must follow; `:230-243` starts it (`SynchronizeCachedDatabase`) through the
operation runner when the save finishes. The conflict check of the save itself is skipped in that
mode (`:152`, `!requiresSubsequentSync`). `SynchronizeCachedDatabase.cs:84-110`: when the server's
file differs from the cache's base version and the cache holds local changes, it runs a save with
the server's data as the original file, which asks "Merge changes?" unless "Always merge on
conflict" is stored true (`SaveDB.cs:157-197`).

**Read**, where the question goes: `app/App.cs:777-806` posts it to the main thread and
`:668-774` shows it only if the program's active context is an activity; otherwise it leaves the
question pending and sets the operation's sub-message to "User interaction required. Please open
the app." (`Resources/values/strings.xml:1336`). An activity that resumes sets the active context
and shows the pending question (`app/App.cs:1570-1578`, `LifecycleAwareActivity.cs:92,109`). When
the program goes to the background with an operation running, the operation runner starts
`BackgroundSyncService` (`OperationRunner.cs:231-242`), a foreground service whose ongoing, silent,
low-priority notification carries the operation's message as its title and the sub-message as its
text, with no action but opening the program (`services/BackgroundSyncService.cs:81-110`); the
service makes itself the active context (`:68`), which is not an activity, so the question is not
shown while the program is away. The dialog is built non-cancelable (`app/App.cs:736-739`).

**Read**, what starts a synchronization by itself: a save (above); opening the database from the
cache when the cache may differ from the server (`PasswordActivity.cs:1654-1673`,
`LoadDB.cs:112-119`); and, only while a group list is on screen, a check every 20 s
(`GroupBaseActivity.cs:345-366`) that starts a synchronization when a synchronization is pending
for want of the allowed Wi-Fi or when the periodic background synchronization is on and its
interval has passed (`SyncUtil.cs:148-169`); the periodic synchronization is off by default
(`Resources/xml/pref_app_file_handling.xml:41-45`). Nothing else: no timer, no network listener,
no job outside the program's own screens.

**Read**, the synchronization's request and how it ends unanswered: the program's WebDAV access is
OkHttp 4.12.0 (`src/java/JavaFileStorage/app/build.gradle:36`), every client of it built from one
`baseClient` and so sharing its pool of connections (`WebDavStorage.java:204-216`), so that the
synchronization's GET (`:186-202`) can take the connection the open left there (section 2). A client
waits 25 s to connect and 60 s for each read (`:232-235`). A read that waits out its 60 s ends as a
`SocketTimeoutException`, which `src/Kp2aBusinessLogic/Io/JavaFileStorage.cs:139-144` turns into
"The server could not be reached. Please check your internet connection and the server address."
(`Resources/values/strings.xml:505`); `SynchronizeCachedDatabase.cs:178-183` ends the
synchronization with it, nothing written, and the handler that `SaveDB.cs:234-241` gave it hands the
text to the program's message presenter (`app/App.cs:1508-1515`), which while the program's screens
are paused keeps it for the next of them (`LockingActivity.cs:83`, `:92-106`,
`app/App.cs:1517-1541`). No question and no notification come of it. The one alarm a paused
screen sets is the database's lock after its timeout (`LockingActivity.cs:82`). At `v1.16-r2`
each file cited in this paragraph is the same line for line but `app/App.cs` and `strings.xml`,
where the same code and string stand 42 and 14 lines further down (`app/App.cs:1550-1583`,
`strings.xml:519`).

## 7. Not run, and why

- **More repeats.** With the merge setting off, state b runs 43 times (42 of them repeats, 40 of
  them watched) and each other state once; with it on, state a runs once, state b twice, state c
  three times (two of them repeats, for the first screen after the kill) and state d thirteen
  times (ten of them repeats, for the race of section 2). The measurement's budget goes to the
  other items. A synchronization that never reaches the server came in 2 of the 43 runs of state b
  with the setting off (`bg-b-amcoff-r1`, `r3`, both on 2026-12-08, unwatched, with Windows' page
  combining on) and in none of the 40 watched runs, 16 of them with page combining on; in the
  other 41 the request reached the server and the question stood as in the other states. What
  decides between the server's answer and its reset at the thaw is measured (section 2); what kept
  both from the program in those two runs is not, and whether it comes in the other states with
  more runs is not measured.
- **A second save while the question stands**: not possible on this release. The dialog is not
  cancelable (BACK left it in all 44 "off" runs where it stood, the repeats `bg-b-amcoff-r2` and
  `r4` to `r43` among them), it comes back whenever any of the program's screens resumes, and
  after a restart the open synchronizes and raises it again before the group list can be reached
  (44 runs of 44).
  So the case "the question never answered, then a second save" has no second save; what is
  measured is the question left standing through HOME, a force-stop and a restart, with nothing
  written to the server or the cache. In `bg-b-amcoff-r1` and `r3` no question stood on return,
  and the second save made there asked it itself (section 2).
- **The periodic background synchronization** and "Synchronize only on Wi-Fi": off by default
  (read, section 6), not turned on.
- **A long time with the screen off** (Doze, app standby, battery optimization): the screen is
  off for 50 to 56 s per run, the emulator on external power; not run.
- **A kill by the system under memory pressure**, and a kill in the middle of an upload: SIGKILL
  after the save is used instead; not run.
- **The race on demand**: no run provokes it. Its exception came once, caught, in
  `bg-b-amcon-r2`, and in none of the race's 20 runs (state d with the setting on, thirteen; the
  six turns, seven); no run crashed.
- **The six-turn sequence with the merge setting off**: not run; with it on, seven runs (section
  4).
- **HTTPS, Nextcloud or ownCloud, Google Drive, Dropbox, OneDrive, FTP, Samba**: not run; SFTP is
  section 5.
- **KeePass on the desktop** reading the merged files: read with KeePassLib 2.62 headless, and
  KeePass's own Synchronize run headless on the same copies (section 4); KeePass's window not
  started.
- **Any device but this emulator**, any Android but 11.

## 8. What a phone with "Always merge on conflict" loses

Measured on Keepass2Android 1.15-r6, the file opened through the program's own WebDAV access (and,
for section 5's two cases, its SFTP access), "Always merge on conflict" turned on on the File
handling screen, which in every such run also showed and stored "Synchronize in background" on.

**No sequence measured here lost another writer's change.** With the setting on, no "Merge
changes?" question appeared in any of the 8 runs that had it (7 in section 2, 1 in section 4) or
in the 18 repeats, and every synchronization that met a changed server's file merged: with the
program in front on another screen, in the background, with the screen off, at the first unlock
after the process had been killed, at a second save, and over the six alternating turns with the
server away twice. The server's file afterwards held every item the desktop had written (the
write-once `KPG.` entry, the database custom data key, both deletion records and the deletion they
record, every password) and every change of the phone; where both sides changed a password, the
newer was current and the other in the entry's history, and at the equal second both were kept
(the phone's current, the desktop's in history). Compared with KeePass's own Synchronize of the
same two copies, nothing KeePass keeps was missing.

**Every sequence found that loses another writer's change** needs the question, which the setting
takes away (read: `SaveDB.cs:161-167` merges without asking whenever the setting is stored true,
on a save and on a synchronize alike): the server's file changed since the phone last loaded it,
the phone has an unsent change, and **"No, overwrite"** is answered
(`measured-overwrite.md` 5, 18 runs of 18; `measured-k2a-synchronize.md` 7, 3 runs of 3). On a
phone where the setting is off, that answer stays reachable at every save and synchronize,
including on return after a background synchronization (section 2: the question waited, with
nothing written, through HOME, a screen off, a force-stop and a restart, for whoever next opened
the program; where the synchronization never reached the server, the next save asked it).
**Cancel** loses nothing (section 3).

**What the setting does not cover**, each measured or read here, none of them a loss of another
writer's change:

- **The setting belongs to the installation, not to the database.** It is a stored preference of
  the program; cleared data, a reinstall or another phone start without it (read: its default is
  false, `Resources/xml/pref_app_file_handling.xml:136-142`), and then the question, with its "No,
  overwrite", is back.
- **A phone's own change made while the server is unreachable waits in its cache**, with no
  question, message or notification (section 4, turns 4 and 6), and **no synchronization starts by
  itself when the server is back** (section 4: 60 s watched; read, section 6: a synchronization
  starts only at a save, an open, the menu, or the periodic synchronization when turned on). A
  synchronization whose request brings nothing back ends after 60 s with nothing sent, no question
  and no notification about it (section 2, `bg-b-amcoff-r1` and its repeat `r3`, 2 of the 43 runs
  of state b with the setting off; read, section 6: its message waits for the program's next
  screen). Until the next save, open or "Synchronize database...", the desktop does not see that
  change, and a phone lost or cleared in between loses it: its own change, not another writer's.
- **The race after a background merge** (section 2: its exception once, caught, in 1 run of 7 with
  the setting on; no crash in any run): the merged file had reached the server and the cache, and
  nothing was lost. Read: the race can only begin after the merged file is written
  (`SaveDB.cs:279-283`, the save before the post), so it cannot cost the merge.

**Whether the advice can be given as worded.** For the measured server types, "open the database
through the program's own access to the server, turn 'Always merge on conflict' on, never answer
'No, overwrite'" held in every run here, and with the setting on the third clause has nothing left
to act on. It needs a condition added, and a habit recommended: the setting must be checked on
**every** phone and again after any reinstall or cleared data (the screen shows it; the question
appearing at all means it is off), and after working away from the server, "Synchronize
database..." once the server is reachable, so that the phone's own changes reach the desktop. Not
measured, and so not covered: servers other than WebDAV and SFTP, long screen-off periods under
Doze, and a kill during an upload (section 7).
