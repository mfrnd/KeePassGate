# Measured: Keepass2Android with the store as master writes it

Measured on an Android emulator on 2026-12-08, for the list of programs a KeePassGate database may
be shared with (`STORE.md` §637 on `master`, `7a728d2d`). `STORE.md` §644 item 5 owes this run
before that list names Keepass2Android: the other measurements run Keepass2Android on the emulator
only with earlier forms of the store (`measured-android.md`, `measured-overwrite.md`,
`measured-k2a-synchronize.md`, `measured-k2a-background.md`, whose records are the evaluation's
stand-ins and none of them a summary entry), and with the store's records only inside its own code
compiled for the desktop (`measured-source-harness.md` 4). The question is the three criteria of
`STORE.md` §602, asked of Keepass2Android 1.15-r6 over files the product at `7a728d2d` wrote:

1. its save keeps every place in the file the store uses;
2. it merges, or asks, before writing over a file that changed underneath it;
3. its merge keeps what KeePass's own Synchronize keeps, in every place the store relies on.

**Everything in the tables is measured**: a file Keepass2Android left on the emulator, pulled back
and read by the product's own reader at `7a728d2d`, or, for the edit and the record edited by hand,
a file Keepass2Android's own database code wrote on Windows in the source harness (1.3,
`measured-source-harness.md`, which holds that code to the emulator), read by the same reader. What
is read from a program's source is marked **read** in the prose; nothing read is in a table.

**The evidence** is the ground's part for this measurement,
`spikes\storage\android\ground\k2a-store\`: `read.txt`, the product's reading of every file the
emulator's cases left (a WebDAV case's server file under its tag, its cache under `<tag>-cache`);
`source\read.txt`, the same reader over the source harness's files; `made.txt`, the product's
reading of the two files it wrote; `logs\k2a\` and `logs\k2a-dav\`, every step a case took with its
UTC time, every dialog's title, message and buttons, the hashes of the files put in place and
pulled, and for a WebDAV case the server's requests and the cache's versions (`dav-AB-r2.log.g1`
the run that crashed, `dav-AB-r2.log` its case run again, section 3). The sessions' run logs,
`spikes\storage\android\ground\sessions\g1.log` and `again.log`, hold the program's pin, the
starting state and every case's outcome and times; `spikes\storage\android\ground\crashes.txt` holds
the crash's lines from the device log, and `spikes\storage\android\ground\k2a-crash\` the step logs
of the crash batch (section 3). Machine paths in the logs are written `<home>`, the password
`<the password>`. The ground holds no database.

**The answer, in short.** Every save and merge on the emulator, and the edit and the hand edit of a
record in Keepass2Android's own code, kept every entry of the store, string for string, with its
protection, its history and its group, and every deletion record; the product read every file as
whole and gave every certificate the answer it gives the file it was handed, or, for a merge, the
answer KeePass's own Synchronize of the same two files gives. A content edited by hand counted by
its history, as §622 has it, and the product's next write set it back. The question came before any
write over a changed file, on the phone's storage and over WebDAV; in 1 of the 4 WebDAV runs of the
batch in session g1 the program crashed at the synchronization, its own race and not the store's,
and wrote nothing to the server, and its case, run again, ended as the others did (section 3).
Nothing ended wider and nothing ended narrower, in 18 files of 9 configurations, each run twice with
the same outcome.

## 1. How the cases run

### 1.1 Program and emulator

Keepass2Android 1.15-r6 (versionCode 254). At the start of the ground's session g1, on 2026-12-08
from 00:52 to 03:26 UTC, `verify-apks.sh` holds each pinned APK to its SHA-256, a verifying
signature and the pinned signer, and it passed; the APK the installed package runs from hashed to
the pinned `5c446a4fff3ac3fe29b07724dff59e756738eb1fd6611281cd594e421817891d` (the session's run
log); the same held at the start of the session `again`, from 10:56 UTC the same day, where the case
that crashed in g1 ran again (1.5). The emulator is `measured-android.md` 1.2's: `kpg30`, Android
11, API 30, the `google_apis` x86_64 image, emulator 37.2.13.0 (build 16740729), under WSL 2,
headless, started cold and without wiping. Every case starts from its starting state's snapshot
(1.3), and the device's clock is set to the host's after each load; the device's time zone is an
hour ahead of UTC, so the logs print file times at +0100 and the steps' times in UTC. No window is
shown on the desktop and no picture is taken.

Keepass2Android 1.16-r2 through the same cases, held to these: `measured-k2a-1.16-r2.md`.

### 1.2 The two files

Written by the product's own acts at `7a728d2d` over a real database, by the explicit host-tier
fixture `K2aStoreFilesTests.Write_the_bases` (`spikes\storage\android\k2a-store\probe\`), which
seeds through `StoreSeeds`, the commands a test seeds a store with: Create, the Profiles page's
additions and removal, a pairing's and a renewal's admission, the clients page's revocation, a
client's giving up of a certificate, the renewal dialog's refusal, a rule dialog's OK, and Compact
store at the settings dialog's OK through the real writer. Invented content; saved under the
invented password the cases type, Argon2d at 2 iterations and 1 MiB, by KeePassLib 2.62.

| | `big-A` | `big-B` |
| --- | --- | --- |
| what it is | the store as built, with ordinary entries beside it | `big-A` a second later, with one more write of the product: the revocation of the client `third`, which deletes its admission with a deletion record and replaces the summary entry |
| size, format | 312,133 bytes, KDBX 4.0 | 311,829 bytes, KDBX 4.0 |
| entries of the store | 1,198: an authority (content protected), a version record, 2 profile additions, a removal, 262 admissions (two pairings and a chain of 260 renewals; the given-up certificate's and the revoked client's admissions gone with their deletion records), 771 revocations, 151 certificates taken away, 7 rule versions (rules for two profiles at a group, at two entries and a sealed group), a ledger, a summary entry | 1,198: 261 admissions, 772 revocations, the rest as `big-A` |
| strings of the store | 10,441, 1,199 of them protected | 10,442, 1,199 protected |
| the summary entry | 855 items (`KPG.S.0001` to `KPG.S.0855`), `after` naming 725 summary entries, `KPG.Data` 23,995 characters | 856 items, `after` 726, 24,028 characters |
| the ledger | `KPG.S.0001` naming 471 summary entries (15,542 characters), `KPG.W.0001` carrying 76 statements (25,032 characters) | the same |
| the longest content of a record | the given-up certificate's record, whose `renewed` names every renewal: 17,037 characters | the same |
| history | the profile addition's record edited by hand and set back by the next write of the product: 2 items; the ordinary entry `P1` edited three times: 3 items | the same |
| deletion records | 1,199 | 1,201 |
| renewal answers | the client `second` refused for ever | the same |

**The product reads both as whole** (`spikes\storage\android\ground\k2a-store\made.txt`): state
Whole, no damage, nothing passed over, nothing counting by its history; the authority served; the
names `ops` and `read`; rules at General (`ops` `CRUSDL..`, `read` `.R...L..`), at `P1` (`read`
`.R...L.P`), at Banking (sealed, `ops` `.R...L..`) and at `B1` (`ops` `.R...LAP`). The
certificates: the first certificate refused (given up), its two kept renewals admitted for `ops`,
the revoked client refused, `second` admitted for `read`, and `third` admitted for `ops` and `read`
in `big-A` and refused in `big-B`.

### 1.3 The cases

Every case is a line of the batch `spikes\storage\android\scripts\batches\k2a-store.txt`
(`<case> <opened base> <arriving base> <tag>`), run once and in the batch's order, in session g1,
the case that crashed there run again in the session `again` (1.5). Its steps are the routine
`k2a_cases.py` gives the line's case, in the vocabulary of `steps.py`
(`spikes\storage\android\scripts\`); every step is logged with its UTC time, every dialog with its
title, message and buttons, and a wait for the program is for the thing it waits for (the file
written and steady, the server's file written, a request reaching the server), not a fixed time;
the `dav` cases' two pauses before the synchronization are fixed (section 3). Each case starts from
the starting state `a`, prepared once in the session and saved as a snapshot: Keepass2Android's data
cleared, of its settings only "Allow cleartext HTTP" stored (preferences A of
`measured-k2a-synchronize.md` 1.1, every other preference its code's default, "Always merge on
conflict" off among them), the program started, its change log answered, and the system file picker
opened once from its start screen and left in Download. The case loads the snapshot, sets the
device's clock, puts the opened base in place (alone in `/sdcard/Download`, or on the WebDAV server
as `kpg-<tag>.kdbx`), takes its steps, and pulls back the file left in Download, or the server's
file and the program's cache.

| case | tags | opened, arriving | what it does |
| --- | --- | --- | --- |
| `save` | `add-r1`, `add-r2` | `big-A` | Open file..., System file picker, the file, the password, unlocked; an entry `phone-entry` added at the root ("Add templates?" answered No), Save; the file written |
| `merge` | `merge-AB-r1`, `merge-AB-r2` | `big-A`, `big-B` | opened as in `save`; `big-B` pushed over the open file; `phone-entry` added, Save; "Merge changes?" read and answered "Yes, merge"; the file written |
| `merge` | `merge-BA-r1`, `merge-BA-r2` | `big-B`, `big-A` | the same, the two exchanged |
| `dav` | `dav-AB-r1`, `dav-AB-r2` | `big-A`, `big-B` | Open file..., "HTTP (WebDav)", the address `10.0.2.2:8080/`, the user and password, OK, the file in the program's browser, the password, unlocked; More options, "Work on internal cache only"; `phone-entry` added and saved to the cache; 4 s; `big-B` put on the server; More options, 2 s, "Synchronize cache copy with source"; "Merge changes?" read and answered "Yes, merge" if it shows within 25 s; the server's file and the cache written; then More options, "Synchronize database...", its request reaching the server, a question answered "Yes, merge" if it shows within 5 s, the cache steady |
| `dav` | `dav-BA-r1`, `dav-BA-r2` | `big-B`, `big-A` | the same, the two exchanged |

<!-- cspell:ignore davserve -->

The WebDAV server is `davserve.py` (`spikes\storage\android\scripts\k2a\`, started by `dav.sh` on
port 8080, which the emulator reaches as `10.0.2.2`), a server of Python's standard library: it
serves one directory with basic authentication, the user `kpg` and an invented password, keeps no
listing cache, and logs every request with its status. For each WebDAV case the server's file and
the program's cache are read.

**The source harness's cells.** Where an operation leaves a file and the screen shows nothing this
report uses, the cell comes from Keepass2Android 1.15-r6's own database code run on Windows by the
source harness (`spikes\storage\probes\source-harness\`, `measured-source-harness.md`, which holds
that code to the emulator): the edit of `P1`'s password and the record edited by hand. They are jobs
of `spikes\storage\android\scripts\source\k2a-store.jobs`, run on 2026-12-08 by
`scripts\source\run-source.ps1` over the same two files, every job twice:

| configuration | tags | opened | what it does |
| --- | --- | --- | --- |
| `edit` | `edit-r1`, `edit-r2` | `big-A` | the ordinary entry `P1` shown, `-phone` appended to its password, saved |
| `rec` | `rec-r1`, `rec-r2` | `big-A` | the record of the removed name (`C3118398CC6F`) shown, `PHONE` appended to its `KPG.Data`, saved |

The same jobs run the emulator's five configurations as well, step for step (an entry added and
saved; the merge of "Yes, merge"; a WebDAV merge written to the server and to the cache), 18 files
in all. Each of the 14 files the emulator's cases left reads in `read.txt` line for line as the
source harness's file of the same tag in `source\read.txt`, but for its size: the emulator's are
8,544 to 8,672 bytes longer.

### 1.4 The reading

`K2aStoreFilesTests.Read_the_runs` reads each file with the product's reader, in a product tree at
`master` `7a728d2d` (`run-test.ps1 -Test Read_the_runs`), and writes `read.txt` for the emulator's
files and `source\read.txt` for the source harness's:

- **the meaning**: the state and its counts (damage, passed over, counting by history); the
  authorities and the authority served; the format; the names; what each kind that takes access
  away takes, as a count and a digest of the sorted subjects; the admissions as a count and a
  digest; each client's renewal answer; the rules at every node; the summary entries and ledgers in
  force, their items, their `after` and the counts of what they tell; and the answer to every
  certificate, through the gate's own targets and `ClientCredentials`, with its profiles. Compared
  line for line with the meaning of the file opened, and for a merge with the meaning of KeePassLib
  2.62's Synchronize of the same two files (`PwDatabase.MergeIn`, `PwMergeMethod.Synchronize`, the
  opened file the target);
- **every entry of the store, string by string**: each string's length, protection and digest, the
  history the same way, and the group, against the same entry in the files given and in KeePass's
  Synchronize; an entry is "as given" only where all of these are; and every deletion record, gone
  or new;
- **the longest strings** with their digests, and every ordinary entry;
- **the next write of the product** (a pairing), saved and opened again.

### 1.5 What is counted

A case counts when it ends without a failure. The batch's ten cases ran in session g1 from 00:57 to
01:10 UTC (the sessions' `CASE` lines). Nine ended without a failure, 45.3 to 102.7 s each. The
tenth, `dav-AB-r2`, ended after 156.2 s at "Synchronize cache copy with source" in
Keepass2Android's crash (section 3); run again in the session `again`, its case line at 11:46 UTC,
it ended without a failure in 93.8 s. Counted: all ten cases, 6 on the device's storage and 4 over
WebDAV, 14 files read (each WebDAV run's server file and cache); the run that crashed is reported
in section 3 and is not among the files read. The source harness's jobs left all 18 of their
files, each read in `source\read.txt`.

## 2. Criterion 1: what a save keeps

`add` ran on the emulator; `edit` and `rec` are the source harness's cells (1.3,
`measured-source-harness.md`).

| configuration | runs | the store's entries | deletion records | the product's reading | after the next write |
| --- | --- | --- | --- | --- | --- |
| add, the emulator | 2 | 1,198 of 1,198 as given | 1,199 of 1,199 | the same meaning as `big-A`, line for line | whole, nothing by history |
| edit, the source harness | 2 | 1,198 of 1,198 as given | 1,199 of 1,199 | the same meaning as `big-A` | whole |
| rec, the source harness | 2 | 1,197 as given; the removal's record changed in `KPG.Data` (59 to 64 characters) with one history item, the version the product wrote, string for string | 1,199 of 1,199 | whole; the record counts by its history (by history 1); every other line of the meaning as `big-A`, the name `audit` still removed | whole, nothing by history: the product set the record back |

In every file: all 10,441 strings, each with its protection flag (1,199 protected), the
history items (2 on the store's entries, 3 in rec with the edit's), the group, and the four longest
strings with their digests, `KPG.W.0001` 25,032, the summary entry's `KPG.Data` 23,995, the given-up
record's `KPG.Data` 17,037 and `KPG.S.0001` 15,542 characters, as in `big-A`. The file stayed KDBX
4.0 under Argon2d. The ordinary entries: the entry added (add), `P1`'s password `p1-third-phone`
with a fourth history item (edit), `P1` untouched in rec. The source harness's own two `add` files
read as the emulator's (1.3).

**§622, borne out.** "A record counts in its current version when that version passes, or else in
the newest version in the entry's history that passes": the edit, made as Keepass2Android's entry
editor makes it (`EntryEditActivity.SaveEntry` in the source harness), put the version the product
wrote into the history, the reading counted the record by it, and nothing the record decides
changed. §628, "an edited record is written again at the plugin's next own write": after the next
write the record counted in its current version again.

## 3. Criteria 2 and 3: a file changed underneath, and the merge

**What it asks.** In every counted run where the file had changed (1.5), the 4 on the phone's
storage and the 4 over WebDAV, the save (merge-AB, merge-BA) or "Synchronize cache copy with source"
(dav-AB, dav-BA) raised the question of `measured-overwrite.md` 2.1, word for word, before anything
was written; the run that crashed never came to it (below). The question: "Merge changes?", "The
database file was modified externally. Do you want to load and merge the changes before saving?
Select No if you want to overwrite the external changes.", with Cancel, No, overwrite and Yes,
merge. It was answered "Yes, merge" in every run. "Synchronize database..." after it asked nothing:
its requests were GETs of the server's file (the first answered 401, for the login), the server's
file kept the time of the merge's write, and the cache stayed as it was.

| configuration | runs | files read | against KeePass's Synchronize of the same two | the revocation | deletion records |
| --- | --- | --- | --- | --- | --- |
| merge-AB | 2 | the phone's file | the same meaning, line for line; 1,198 of 1,198 entries as KeePass's result holds them | in force: `third` refused, its admission gone with its record, 772 revocations, the summary entry of `big-B` (856 items, `after` 726) in force | 1,201 of 1,201: none gone, none new |
| merge-BA | 2 | the phone's file | the same | in force, as in `big-B`; the older copy brought back nothing it had deleted | 1,201 of 1,201 |
| dav-AB | 2 (`dav-AB-r2` the run of the session `again`) | the server's file and the cache | the same, both files | in force | 1,201 of 1,201 |
| dav-BA | 2 | the server's file and the cache | the same, both files | in force | 1,201 of 1,201 |

**Nothing deleted came back.** The summary entry `big-A` holds and `big-B` replaced, and `third`'s
admission, which `big-B` deleted with deletion records, are absent from every result, their
deletion records kept, as in KeePass's own result. Every entry of the store in every result is
KeePass's entry string for string, with its history and group; the entry the phone added is the
only difference, and it is an ordinary entry. Every result read as whole, and stayed whole after
the product's next write. The cache, in each WebDAV run that ended, was the server's file byte for
byte (the same SHA-256 in the step log).

**The run that crashed.** In 1 of the 4 WebDAV runs of the batch in g1, `dav-AB-r2`, no question
showed within 25 s of "Synchronize cache copy with source": at the press the program logged
"Conflict. True True True", then "Database element KeePassLib.PwUuid not found in any of 1
databases!" thrown under `PwGroupListAdapter.GetView` while the group list was laid out, and
`FATAL EXCEPTION: main` (`crashes.txt`). Nothing reached the server: its file stayed `big-B` as
put, and the cache held the phone's save with `big-A` its base version
(`logs\k2a-dav\dav-AB-r2.log.g1`). This is Keepass2Android's own race at the synchronization, the
program's and not the store's: its issue 1936, still in 1.16-r2 (`spikes\storage\android\RUN.md`
5.8). The cases wait 4 s after the save to the cache and 2 s after the menu opens; the ground's
crash batch, `k2a-crash.txt`, twelve of these cases without the two waits, crashed at the same press
with the same lines in 2 of 12, the other 10 showing the question (`ground\k2a-crash\`,
`crashes.txt`). Run again in the session `again`, the case came to the question at the same press,
merged, and wrote the server's file and the cache as `dav-AB-r1` did
(`logs\k2a-dav\dav-AB-r2.log`); its two files are the table's.

## 4. The record kinds built since, in Keepass2Android's own code

The source harness of `measured-source-harness.md` (Keepass2Android 1.15-r6's own copy of
KeePassLib and its format object, compiled for the desktop, driven as its screens drive them) ran
its store measurement again on 2026-12-05 with the kinds of record built after it ran, in the shapes
`STORE.md` on `master` gives them, still with a stand-in check: `StoreLab gen2`
(`spikes\storage\probes\source-harness\kplib\StoreLab.cs`; its `RUN.md` 9.2). The ancestor of every
history holds a version record (`format`); every write of the plugin's own writes a summary entry
as §611 has it, `after` in `KPG.Data` naming every summary entry replaced less what a ledger names,
and an item `KPG.S.nnnn` for each standing decision; and the plugin's writes add certificates taken
away with a `renewed` list (`withdrawn`), a rule's version for a node and a profile replacing the
row's earlier version (`version`, with `object` `rule:<node>/<profile>`), keep records (`kept`) and
compactions' ledgers (`replaced`, with `KPG.S.nnnn` names and `KPG.W.nnnn` statements); a
person's acts add a record's content edited by hand with the version before in its history. The
Keepass2Android source was the pinned commit `bbcf3787c75b` (`measured-source-harness.md` 1.1);
KeePassDX was not run.

450 histories (300 of two copies and 150 of three, seed 20261205), whose steps drew 263 rows, 129
certificates taken away, 136 keep records, 122 ledgers and 177 hand edits of records among the
earlier kinds' steps. Each program: 1,050 saves, 1,050 edits, 1,500 merges of two and 900 of
three (`spikes\storage\probes\source-harness\recorded\store2-*.txt`).

| | KeePassLib 2.62's Synchronize | Keepass2Android |
| --- | --- | --- |
| saves and edits | | every store entry and every deletion record of the store as the copy held it, strings, protection, group, times, usage and history, in all 2,100; the version 4.0 to 3.1 in all 2,100, as `measured-source-harness.md` 5 found for AES-KDF |
| merges, against the copies | an entry kept beside its deletion record and the record dropped, 20 and 48 merges (KeePassLib's tie of `measured-source-harness.md` 4); a history combined from both copies, 8 and 6 | the same findings, merge for merge |
| merges, against KeePassLib's result of the same copies in the same order | | **no difference in any of the 2,400** |

Run twice from the same seed: the same steps and the same findings, line for line. So
Keepass2Android's own code treats the record kinds built since, the summary entry's items, the
ledger's two families of strings and a record's hand-edited history as it treated the earlier
kinds: every save keeps them and its merge is KeePassLib's Synchronize.

## 5. Against `STORE.md`

- **§644 item 5** is run: a summary entry with a long list (`after` 725 and 726 names) and strings
  of tens of thousands of characters (up to 25,032) through Keepass2Android's save and merge on the
  emulator and its edit in its own code (the source harness, 1.3), and what an edit of a record
  leaves in its history there. It bears out criteria 1 and 3 for Keepass2Android; nothing in it
  could overturn them.
- **§602**, criterion 1: borne out for every place the store used in these files: the entries of
  the plugin's group, their custom strings and protection, history items, and deletion records.
  Criterion 2: the question comes before the write, at a save and at "Synchronize cache copy with
  source"; the run in which the program crashed at that press wrote nothing. Criterion 3: the
  merge's result reads as KeePass's own Synchronize's, place for place.
- **§622**: borne out, quoted above. **§628**: borne out.
- **§637**, Keepass2Android 1.15-r6 "Compatible, with conditions": borne out on the store as built.
  No condition of the store's beyond the three it names was found: "No, overwrite" was not answered
  here and stays the losing answer (`measured-overwrite.md` 2.1, `measured-k2a-synchronize.md` 2);
  "Always merge on conflict" was off in every run; and the cache's wait for a synchronize was not
  met in any of the 4 counted WebDAV runs, each of which synchronized. The run of the batch that
  crashed at the synchronization in g1 left the phone's save in the cache and nothing on the server,
  the program's race and not a place of the store, and its case, run again, synchronized as the
  others did (section 3).
- **§612**, "nothing of the store needs more than KDBX 4.0": the files stayed 4.0 under Argon2d.
- Nothing ended wider: no certificate admitted that the file opened or KeePass's Synchronize
  refuses, no rule, name or authority served beyond theirs, and no store read as whole that holds a
  loss.

## 6. Not run

- **"No, overwrite"** and **Cancel** on these files, and **"Always merge on conflict"** on: their
  outcome is the file's, measured on the earlier forms (`measured-overwrite.md` 2.1 and 2.5), and
  depends on no place of the store.
- **A record deleted, moved or copied in Keepass2Android**, a group edited, and the recycle bin: the
  operations `STORE.md` §637 names as unsupported on a KeePassGate database were not run.
- **A third copy**, and a history at the database's limit.
- **The summary entry's own editor**: opening it, 855 strings, is not among the cases.
- **What §644 item 9 lists**: a long time with the screen off, a kill in the middle of an upload,
  the periodic and Wi-Fi-only options, servers other than WebDAV, and a device that is no emulator.
- **SFTP** (`measured-k2a-background.md` 5) and the background synchronization with these files.
