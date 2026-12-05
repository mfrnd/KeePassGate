# Measured: Keepass2Android with the store as master writes it

Run 2026-12-05 on an Android emulator, for the list of programs a KeePassGate database may be
shared with (`STORE.md` §637 on `master`, `7a728d2d`). `STORE.md` §644 item 5 owes this run before
that list names Keepass2Android: until now Keepass2Android ran on the emulator only with earlier
forms of the store (`measured-android.md`, `measured-overwrite.md`, `measured-k2a-synchronize.md`,
`measured-k2a-background.md`, whose records were the evaluation's stand-ins and none of them a
summary entry), and with the store's records only inside its own code compiled for the desktop
(`measured-source-harness.md` 4). The question is the three criteria of `STORE.md` §602, asked of
Keepass2Android 1.15-r6 over files the product at `7a728d2d` wrote:

1. its save keeps every place in the file the store uses;
2. it merges, or asks, before writing over a file that changed underneath it;
3. its merge keeps what KeePass's own Synchronize keeps, in every place the store relies on.

**Everything in the tables is measured**: a file Keepass2Android left on the emulator, pulled back
and read by the product's own reader at `7a728d2d`. What is read from a program's source is said
so in prose and marked **read**; nothing read is in a table.

**The answer, in short.** Every save, edit and merge kept every entry of the store, string for
string, with its protection, its history and its group, and every deletion record; the product
read every file as whole and gave every certificate the answer it gives the file it was handed, or,
for a merge, the answer KeePass's own Synchronize of the same two files gives. A content edited by
hand counted by its history, as §622 has it, and the product's next write set it back. Nothing
ended wider and nothing ended narrower, in 18 files of 9 configurations, each run twice with the
same outcome.

## 1. How the runs were made

### 1.1 Program and emulator

Keepass2Android 1.15-r6 (versionCode 254), the APK pinned in the root `android.sha256` and
installed on `kpg30` by the earlier measurements: the APK the installed package runs from hashed
to the pinned `5c446a4fff3ac3fe29b07724dff59e756738eb1fd6611281cd594e421817891d` at the start of
both sessions (`recorded\logs\session-main.log`, `session-dav.log`). The emulator as in
`measured-android.md` 1.2: Android 11, API 30, x86_64, emulator 37.2.13.0, headless
(`-no-window`), under WSL 2; started without wiping, and every run clears the program's data
first (`pm clear`). No window was shown on the desktop and no picture was taken.

### 1.2 The two files

Written by the product's own acts at `7a728d2d` over a real database, by the explicit host-tier
fixture `K2aStoreFilesTests.Write_the_bases` (`spikes\storage\android\k2a-store\probe\`), which
seeds through `StoreSeeds`, the commands a test seeds a store with: Create, the Profiles page's
additions and removal, a pairing's and a renewal's admission, the clients page's revocation, a
client's giving up of a certificate, the renewal dialog's refusal, a rule dialog's OK, and Compact
store at the settings dialog's OK through the real writer. Invented content; saved under the
invented password the flows type, Argon2d at 2 iterations and 1 MiB, by KeePassLib 2.62.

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

**The product reads both as whole** (`recorded\made.txt`): state Whole, no damage, nothing passed
over, nothing counting by its history; the authority served; the names `ops` and `read`; rules at
General (`ops` `CRUSDL..`, `read` `.R...L..`), at `P1` (`read` `.R...L.P`), at Banking (sealed,
`ops` `.R...L..`) and at `B1` (`ops` `.R...LAP`). The certificates: the first certificate refused
(given up), its two kept renewals admitted for `ops`, the revoked client refused, `second` admitted
for `read`, and `third` admitted for `ops` and `read` in `big-A` and refused in `big-B`.

### 1.3 The flows

The flows of the earlier measurements, run by their driver `k.py`, the step logs naming every
press. Each run starts from cleared data, puts the opened file alone in `/sdcard/Download`, opens
it through the system's file picker, and pulls back every file left there.

| configuration | flow | what it does |
| --- | --- | --- |
| add | `k2a-A.flow` | open `big-A`, add an entry at the root, save |
| edit | `k2a-p1.flow` | open `big-A`, open the ordinary entry `P1`, Edit, append `-phone` to its password, save |
| rec | `k2a-removed.flow` | open `big-A`, the group KeePassGate, scroll to the record of the removed name (`KPG removed c3118398`, 53 and 54 swipes), Edit, type `PHONE` into its `KPG.Data` where the cursor lands, save |
| merge-AB | `k2a-merge.flow` | open `big-A`; `big-B` pushed over the file; add an entry; save; "Merge changes?" answered "Yes, merge" |
| merge-BA | `k2a-merge.flow` | the same, `big-B` opened and `big-A` arriving |
| dav-AB | `k2a-dav-merge.flow` | open `big-A` from a WebDAV server ("HTTP (WebDav)"); Work on internal cache only; add an entry, saved to the cache; `big-B` put on the server; "Synchronize cache copy with source"; "Merge changes?" answered "Yes, merge"; then "Synchronize database..." |
| dav-BA | `k2a-dav-merge.flow` | the same, `big-B` opened and `big-A` arriving |

The WebDAV server is `davserve.py`, a server of Python's standard library written for the
2026-11-18 runs in place of the family's rclone, which was not on the machine; it serves one
directory with basic authentication and an invented password, and caches no listing. The
preferences are the earlier measurements' A: only "Allow cleartext HTTP" stored, every other
preference its code's default, "Always merge on conflict" off among them
(`measured-k2a-synchronize.md` 1.1). For each WebDAV run the server's file and the program's cache
are read.

### 1.4 The reading

`K2aStoreFilesTests.Read_the_runs` reads each file with the product's reader and writes
`recorded\read-main.txt` and `recorded\read-dav.txt`:

- **the meaning**: the state and its counts (damage, passed over, counting by history); the
  authorities and the one served; the format; the names; what each kind that takes access away
  takes, as a count and a digest of the sorted subjects; the admissions as a count and a digest;
  each client's renewal answer; the rules at every node; the summary entries and ledgers in force,
  their items, their `after` and the counts of what they tell; and the answer to every certificate,
  through the gate's own targets and `ClientCredentials`, with its profiles. Compared line for line
  with the meaning of the file opened, and for a merge with the meaning of KeePassLib 2.62's
  Synchronize of the same two files (`PwDatabase.MergeIn`, `PwMergeMethod.Synchronize`, the opened
  file the target);
- **every entry of the store, string by string**: each string's length, protection and digest, the
  history the same way, and the group, against the same entry in the files given and in KeePass's
  Synchronize; an entry is "as given" only where all of these are; and every deletion record, gone
  or new;
- **the longest strings** with their digests, and every ordinary entry;
- **the next write of the product** (a pairing), saved and opened again.

### 1.5 What was counted

Every run ended without a failure of its flow, the first time: 10 runs on the device's storage and
4 over WebDAV, 14 in all, 18 files read (each WebDAV run's server file and cache). None was repeated
or set aside. The runs took 92 to 401 s each, from 09:56 to 10:45 UTC (`recorded\logs\`).

## 2. Criterion 1: what a save keeps

| configuration | runs | the store's entries | deletion records | the product's reading | after the next write |
| --- | --- | --- | --- | --- | --- |
| add | 2 | 1,198 of 1,198 as given | 1,199 of 1,199 | the same meaning as `big-A`, line for line | whole, nothing by history |
| edit | 2 | 1,198 of 1,198 as given | 1,199 of 1,199 | the same meaning as `big-A` | whole |
| rec | 2 | 1,197 as given; the removal's record changed in `KPG.Data` (59 to 64 characters) with one history item, the version the product wrote, string for string | 1,199 of 1,199 | whole; the record counts by its history (by history 1); every other line of the meaning as `big-A`, the name `audit` still removed | whole, nothing by history: the product set the record back |

In every file: every one of the 10,441 strings with its protection flag (1,199 protected), the
history items (2 on the store's entries, 3 in rec with the edit's), the group, and the four longest
strings with their digests, `KPG.W.0001` 25,032, the summary entry's `KPG.Data` 23,995, the given-up
record's `KPG.Data` 17,037 and `KPG.S.0001` 15,542 characters, as in `big-A`. The file stayed KDBX
4.0 under Argon2d. The ordinary entries: the entry added (add), `P1`'s password `p1-third-phone`
with a fourth history item (edit), `P1` untouched in rec.

**What §622 says, borne out.** "A record counts in its current version when that version passes,
or else in the newest version in the entry's history that passes": the edit in Keepass2Android's
entry editor put the version the product wrote into the history, the reading counted the record by
it, and nothing the record decides changed. §628, "an edited record is written again at the
plugin's next own write": after the next write the record counted in its current version again.

## 3. Criteria 2 and 3: a file changed underneath, and the merge

**What it asks.** In every run where the file had changed, the save (merge-AB, merge-BA) or
"Synchronize cache copy with source" (dav-AB, dav-BA) raised the question of
`measured-overwrite.md` 2.1, word for word, before anything was written: "Merge changes?", "The
database file was modified externally. Do you want to load and merge the changes before saving?
Select No if you want to overwrite the external changes.", with Cancel, No, overwrite and Yes,
merge. It was answered "Yes, merge" in every run. "Synchronize database..." after it asked nothing.

| configuration | runs | files read | against KeePass's Synchronize of the same two | the revocation | deletion records |
| --- | --- | --- | --- | --- | --- |
| merge-AB | 2 | the phone's file | the same meaning, line for line; 1,198 of 1,198 entries as KeePass's result holds them | in force: `third` refused, its admission gone with its record, 772 revocations, the summary entry of `big-B` (856 items, `after` 726) in force | 1,201 of 1,201: none gone, none new |
| merge-BA | 2 | the phone's file | the same | in force, as in `big-B`; the older copy brought back nothing it had deleted | 1,201 of 1,201 |
| dav-AB | 2 | the server's file and the cache | the same, both files | in force | 1,201 of 1,201 |
| dav-BA | 2 | the server's file and the cache | the same, both files | in force | 1,201 of 1,201 |

**Nothing deleted came back.** The summary entry `big-A` holds and `big-B` replaced, and `third`'s
admission, which `big-B` deleted with deletion records, are absent from every result, their
deletion records kept, as in KeePass's own result. Every entry of the store in every result is
KeePass's entry string for string, with its history and group; the entry the phone added is the
one difference, and it is an ordinary entry. Every result read as whole, and stayed whole after the
product's next write. The cache, in each WebDAV run, held the same store as the server's file.

## 4. The record kinds built since, in Keepass2Android's own code

The source harness of `measured-source-harness.md` (Keepass2Android 1.15-r6's own copy of
KeePassLib and its format object, compiled for the desktop, driven as its screens drive them) ran
its store measurement again with the kinds of record built after it ran, in the shapes `STORE.md`
on `master` gives them, still with a stand-in check: `StoreLab gen2`
(`spikes\storage\probes\source-harness\kplib\StoreLab.cs`; its `RUN.md` 9.2). The ancestor of every
history holds a version record (`format`); every write of the plugin's own writes a summary entry
as §611 has it, `after` in `KPG.Data` naming every summary entry replaced less what a ledger names,
and an item `KPG.S.nnnn` for each standing decision; and the plugin's writes add certificates taken
away with a `renewed` list (`withdrawn`), a rule's version for a node and a profile replacing the
row's earlier version (`version`, with `object` `rule:<node>/<profile>`), keep records (`kept`) and
compactions' ledgers (`replaced`, with `KPG.S.nnnn` names and `KPG.W.nnnn` statements); a
person's acts add a record's content edited by hand with the version before in its history. The
Keepass2Android source was the pinned commit `bbcf3787c75b`, checked out from the pack of the
earlier clone, which holds that commit, with nothing downloaded; KeePassDX was not run.

450 histories (300 of two copies and 150 of three, seed 20261205), whose steps drew 263 rows, 129
certificates taken away, 136 keep records, 122 ledgers and 177 hand edits of records among the
earlier kinds' steps. Each program: 1,050 saves, 1,050 edits, 1,500 merges of two and 900 of
three (`recorded\store2-*.txt`).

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
  of tens of thousands of characters (up to 25,032) through Keepass2Android's save, edit and merge,
  and what an edit of a record leaves in its history there. It bears out criteria 1 and 3 for
  Keepass2Android; nothing in it could overturn them.
- **§602**, criterion 1: borne out for every place the store used in these files: the entries of
  the plugin's group, their custom strings and protection, history items, and deletion records.
  Criterion 2: the question comes before the write, at a save and at "Synchronize cache copy with
  source". Criterion 3: the merge's result reads as KeePass's own Synchronize's, place for place.
- **§622**: borne out, quoted above. **§628**: borne out.
- **§637**, Keepass2Android 1.15-r6 "Compatible, with conditions": borne out on the store as built.
  No condition beyond the three it names was found: "No, overwrite" was not answered here and
  stays the losing answer (`measured-overwrite.md` 2.1, `measured-k2a-synchronize.md` 2); "Always
  merge on conflict" was off in every run; and the cache's wait for a synchronize was not met,
  since every WebDAV run synchronized.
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
- **The summary entry's own editor**: opening it, 855 strings, was not part of a flow here; the
  2026-11-18 run of an earlier form found its editor slow to open (90 s were given to it).
- **What §644 item 9 lists**: a long time with the screen off, a kill in the middle of an upload,
  the periodic and Wi-Fi-only options, servers other than WebDAV, and a device that is no emulator.
- **SFTP** (`measured-k2a-background.md` 5) and the background synchronization with these files.
