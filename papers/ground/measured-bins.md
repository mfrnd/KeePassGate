# Measured: the recycle bin as a record of the store

Review 4's T049: a database names a single recycle bin, `RecycleBinUuid`, so where two copies each
made a bin before a merge, the merge keeps a single bin and the other is an ordinary group from then
on, which a gate of release 0.3.0, keeping no record of the bin, serves with what was deleted into
it. This report measures the design chosen on 2026-12-12, before anything of it is built in the
product:

1. **A record kind `bin`**, a record for each group, naming the group, written at every write of the
   plugin's own where the database keeps a bin and the current bin, the group `RecycleBinUuid`
   names, has no record in force.
2. **A bin made with the store**: at Create, where the database keeps a bin and has none, the
   plugin makes the bin and records it in the same write.
3. **Reading**: every group a `bin` record in force names, wherever it sits, is out of the API's
   reach with everything in it; the current bin stays out of reach as in 0.3.0, recorded or not.
4. **Kept for good**: a record is never retired or deleted with its group, the summary entry
   restates it, and the history rule applies to it.
5. **Release by the operator alone**: a later version `released`, from the Store page at the
   settings dialog's OK, serves the group again; a `bin` version and a `released` version that
   neither saw meet as the narrower, hidden.
6. **The new kind moves the store's format number** (`STORE.md` §650).

The rulings that bound it: no bin recognized by how it was built; nothing written at an open or a
read, nothing repaired after a synchronize, nothing decided by a time or by the place of a record,
and nothing put on the operator's entries or groups (`STORE.md` §630). A write at the moment
KeePass's own delete makes a first bin is not part of the design; section 5.2 counts what leaving
it out costs.

It was run on 2026-12-12 in the family `spikes\storage\probes\store-as-a-whole\` over `9f1067c2`
of the branch `spikes/storage-survival`, as `run.ps1 -Bins`, with its record in `recorded-bins\`;
the family's `RUN.md`, section "The recycle bin as a record of the store", has the commands, both
runs' times and the comparison. Nothing there ran in a window or on a phone: the files were made
and changed by KeePassLib 2.62, KeePass 2.62's own `EnsureRecycleBin` was called by reflection with
no window, and the merges were KeePassLib's five methods and `keepassxc-cli merge -s` in 2.4.2,
2.6.6, 2.7.12 and 2.8.0.

**The phone programs** ran the same day on the emulated Android 11 device of the family
`spikes\storage\android\`, its cases at `503097b9` of the same branch: Keepass2Android 1.15-r6,
KeePassDX 4.5.8 and KeePassDroid 2.7, each driven through its own screens, in the sessions g11 to
g13 of that family's `RUN.md` section 5.5 (sections 3.1, 3.3 and 4.4 here). The bases they were
given are those `probe\bins_phone.py make` writes, the copies of section 4 under the harness's
password; the files they left were read at `62fa57ad` by `probe\bins_phone.py read` into the
family's `ground\bins\read.txt`, and its `checks\bins.py` holds every claim of those three
sections about them to that ground.

Keepass2Android 1.16-r2 through its cases here, held to these: `measured-k2a-1.16-r2.md`.

**How to read it.** On files, `NA` and `NB` are the operator's entries that copy 0 (file A) and
copy 1 (file B) delete; in the model they are `x1` and `x2`. `a` is the first bin a sequence makes
in either copy, `b` the second and `c` the third; `0` is a bin made with the store. A label with a
prime, `b'`, is the group Create new IDs makes of `b` under a new identifier. A group that was a
bin is **the bin** where `RecycleBinUuid` names it, **out of reach** where a `bin` record in force
names it and it is not the bin, **unrecorded** where no record names it, and **gone** where the
file holds it nowhere. A **cell** is a sequence, a merge and its direction, followed by a write of
the plugin's own in each file the merge wrote; it is **open** where an entry deleted into a group
that was a bin is reachable in such a file, and **closed** otherwise. "With the second item" and
"without it" are the two forms of the design, item 2 on and off.

## 1. The verdict

**The design closes T049 for every bin a write of the plugin's own recorded before the merge.** On
real files, where both copies' bins were recorded (cell 2, four pairs of makers), no merge that
matches identifiers left an entry deleted into a former bin reachable: 64 of 64 cells, under
KeePassLib's Synchronize, Overwrite if newer, Overwrite existing and Keep existing and every
`keepassxc-cli` release, in both directions. A recorded bin deleted for good and brought back by a
KeePassXC merge stays out of reach by its record (cell 3, 4 of 4 releases). In the model no history
of 20,000 over two copies or of 20,000 over three ended with a recorded former bin reachable, and
none ended with a released group held out of reach.

**With the second item, a bin made with the store**, every copy shares a recorded bin from the
Create on, so the operator's first deletes, in KeePass or in KeePassXC, go into that bin and no
first bin becomes a former bin. The cells of the first deletes merged before any write (4a) go from
14 open of 18 to 2, and those of a bin made in KeePassXC losing at the merge into KeePass (4b) from
7 to 2; the 2 left in each are Create new IDs.

**The phone programs choose the bin as KeePass's Synchronize does, and the design holds over their
merges as over KeePass's** (sections 3.3 and 4.4). Keepass2Android and KeePassDroid make a bin and
leave `RecycleBinChanged` as it was, as KeePass does; KeePassDX stamps it, as KeePassXC does. Over
the 48 phone merges of the cells of section 4, 40 cells are closed and 8 open, every open cell a
first delete merged before any write without the second item: class 5.2. With the second item 16
of 16 are closed. Every entry of the store either copy held arrived intact, 316 over the 48 files.
KeePassDX's merge put an entry the opened copy's KeePass deleted back in General in 5 of its 18
Merge from cases: it is the delete that is undone, which no record of a bin reaches, and the entry
is served in General as row 9 of `EVALUATION.md` section 6 has a moved node served.

**Two classes stay open**, both outside what the rulings let the design do.

- **Create new IDs** (section 5.1). The import makes every group of the source again under a new
  identifier, so the copy of a former bin is a group no record names: 18 of 180 cells in each form,
  every cell where a bin of the source holds a deleted entry, and 1,011 and 844 histories
  of 20,000 in the model over two and three copies. Recognizing the copy would mean recognizing a
  bin by how it was built. It is the import of rows 6 and 10 of `EVALUATION.md` section 6.
- **A bin no write of the plugin's own recorded before a merge** (section 5.2). With the second
  item: the shared bin deleted for good, a new bin made by a delete in each copy, merged before a
  write, 7 cells of 4e beyond Create new IDs, and 26 and 16 histories of 20,000 in the model,
  shrunk to the bin deleted for good, a delete that makes a new bin and a merge before a write.
  Without the second item the first deletes are open as well: 24 cells (4a 12, 4b 5, 4e 7), 910
  and 853 histories, and 8 of the 32 phone cells (4a 6, 4b 2). This is what leaving out the write
  at KeePass's delete costs; such a write would reach KeePass's deletes alone, not KeePassXC's or
  a phone's.

**The rest of the store holds with the new kind** (section 7). The summary entry restates the
record; a record deleted or edited by hand, Compact store and Seal again leave the group out of
reach; a release alone serves the group, and a release that meets a concurrent `bin` version hides
it; a reading that knows no type `bin` stops the store as `outdated` and serves nothing. The single
loss of the record that ends wider is the store's own class of `STORE.md` §639 row 3: the record
and the summary entry that restates it both deleted with no deletion record, then Seal again, which
cannot know what was deleted.

**What the design needs** (section 8): no change to items 1, 3, 4 and 5 for what was run; item 2
extended to Start store again, as the model has it; item 6's raise of the format as the first write
that records a bin in a store of 0.3.0's format; and three statements in the documents, for the
open classes and for a store started again.

## 2. What was implemented

**On files** (`probe\bins.py`, `Store.cs`, `read.py` with `BINS`). Every database is invented,
with the store of `bridge.compaction()` written in both copies: the store as decided with the
ledger, as the compaction's configuration has it. A bin is recorded as a version of the object
`bin:<group>` holding `const:`, which reads out of reach, naming every version of the object
present, and restated by the summary entry of the same write; a release is a version `const:rw`.
`read.py` reads every group of the file as such an object, and the API reaches an entry where the
store serves and the entry sits in a group that is not the current bin and that no version out of
reach names. A delete by KeePass is `kpdel`, which imitates the window's delete: the step
`EnsureRecycleBin`, which makes a bin where the database keeps a bin and has none, then the move
into the bin. `stamps` holds the imitation to KeePass's own step for the stamp (section 3.1). A
delete by KeePassXC is `keepassxc-cli rm` of 2.8.0.

**In the model** (`model\bin_runs.py`), the configuration of the compaction with a tree of the
operator's beside each copy: a flat tree, the group `G` and every bin under the root, two entries
in `G`. Its acts: KeePass's delete (`kdel`, a bin made where the copy keeps none, no stamp),
KeePassXC's (`xdel`, the moment's stamp), the API's removal (`adel`, a write of the plugin's own),
a restore by hand, Empty Recycle Bin, the bin deleted for good (`purge`), a former bin deleted for
good (`gpurge`), and a release. The merges choose `RecycleBinUuid` as section 3.2 measured it and
move entries and apply deletion records as `RESULTS.md` section 2 has it. The oracle is every group
that was a bin in a history that reached the copy, carried by every merge and by a copy under a new
identifier, and what the copy's own ideal holds of its object.

**Where a record is written**: in the model at every act of the plugin's that writes a summary
entry, Compact store and Seal again among them; on files at each write of the sequence and at the
write after the merge. With the second item the base holds bin `0`, made with the store and
recorded with it.

## 3. Which bin each program keeps (measurement 1)

### 3.1 Who stamps `RecycleBinChanged`

| Program | What it did | `RecycleBinChanged` |
| --- | --- | --- |
| KeePass 2.62, `MainForm.EnsureRecycleBin`, on a database with no bin | made a bin, a new group with icon 43, which `RecycleBinUuid` names | as it was |
| the same, called again | kept that bin | as it was |
| the same, once the bin is deleted for good | made a new bin | as it was |
| `keepassxc-cli rm` 2.4.2, 2.6.6, 2.7.12, 2.8.0 | exit 0; the entry in a bin the command made | the moment of the command, 4 of 4 |
| Keepass2Android 1.15-r6, its delete, on a database with no bin | asked "Delete permanently?", "Press No to recycle.", with Cancel, No and Yes; on No made a bin, a new group "Recycle Bin" with icon 43 | as it was |
| the same, the bin itself deleted | asked "Delete permanently?" with Cancel and Yes alone; on Yes deleted it for good, `RecycleBinUuid` left naming it | as it was |
| the same, a delete after that | asked as at the first; made a new bin | as it was |
| the same, on a database whose bin KeePass deleted for good | asked as at the first; made a new bin | as it was |
| KeePassDroid 2.7, its delete, on a database with no bin and on a database whose bin was deleted for good | asked nothing; made a bin, a new group "RecycleBin" with icon 43 | as it was, 2 of 2 |
| KeePassDX 4.5.8, its delete, on a database with no bin | asked nothing; made a bin, a new group "Recycle bin" with icon 43 | the moment of the delete |
| the same, a second delete | into that bin | as the first delete left it |
| the same, its bin selected | offered Move and Open and no Delete, so the bin was not deleted | as it was |
| the same, on a database whose bin KeePass deleted for good | asked nothing; made a new bin | the moment of the delete |

So two KeePass copies tie, at whatever time the database held before (its creation here), and a
bin KeePassXC makes is newer than a bin KeePass makes in a copy of the same database. The window
itself could not be driven (section 9); `EnsureRecycleBin` is the step of its delete that makes the
bin. On the phones, as review 4 read in their sources, KeePassDX stamps and Keepass2Android does
not; KeePassDX stamps at the delete that makes its bin and not at a later delete into it, and
KeePassDroid does not stamp either. A bin Keepass2Android or KeePassDroid makes therefore ties with
a KeePass bin, and a KeePassDX bin is newer than both, as a KeePassXC bin is. A database whose bin
was deleted for good gets a new bin at the next delete in all three, and Keepass2Android, like
KeePass, leaves `RecycleBinUuid` naming the deleted bin until then.

### 3.2 The choice

**Two copies of a database that never had a bin, each making its own first bin**: A deletes `NA`
into its bin `a`, B deletes `NB` into its bin `b`, with KeePass or KeePassXC 2.8.0 as the maker of
each (the first maker is A's). Which bin the file the merge wrote names, 72 cells:

| Merge | kp, kp into A | into B | kp, xc into A | into B | xc, kp into A | into B | xc, xc into A | into B |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| Synchronize | a | b | b | b | a | a | b | b |
| Overwrite if newer | a | b | b | b | a | a | b | b |
| Overwrite existing | b | a | b | a | b | a | b | a |
| Keep existing | a | b | a | b | a | b | a | b |
| Create new IDs | a | b | a | b | a | b | a | b |
| `keepassxc-cli`, each release | a | b | a | b | a | b | a | b |

- **Synchronize and Overwrite if newer** take the arriving copy's bin where its
  `RecycleBinChanged` is strictly newer or the open copy names none, and keep the open copy's
  otherwise: between two KeePass bins the direction decides, and a KeePassXC bin wins over a
  KeePass bin. Synchronize writes both files, so both end naming the same bin.
- **Overwrite existing** takes the arriving copy's bin always; **Keep existing** and every
  `keepassxc-cli` release keep the open copy's always.
- **Create new IDs** keeps the open copy's bin and takes the arriving copy's `RecycleBinChanged`
  where it is newer, so the identifier and the stamp come from different copies.
- **The losing bin** is an ordinary group in the file the merge wrote, and what it holds depends on
  the method. Under Synchronize and `keepassxc-cli` it holds what its own copy deleted into it,
  since both carry the move. Under Overwrite if newer, Overwrite existing and Keep existing an entry
  stays where the open copy has it, so the group holds what the open copy itself deleted into it,
  which is something only where the open copy's own bin lost: under Overwrite existing always, and
  under Overwrite if newer where the arriving bin's stamp is newer. Under Create new IDs the
  arriving bin is a new group under a new identifier, icon 43, holding copies of what was deleted
  into it.

**A single copy making a first bin** (A deletes `NA` by KeePass or by KeePassXC, B keeps none; 36
cells): Synchronize, Overwrite if newer and Overwrite existing name `a` in both directions; Keep
existing, Create new IDs and every `keepassxc-cli` release name what the open copy names, `a` into
A and no bin into B. Into B, `a` arrives as an ordinary group, holding `NA` under `keepassxc-cli`
and nothing under Keep existing, and Create new IDs brings a copy of it holding `NA`.

**A bin made with the store** (the base holds `0`, A deletes `NA` into it, B deletes `NB`): every
merge names `0`, 36 of 36.

**That bin deleted for good in A** (`RecycleBinUuid` left naming it), B having deleted `NB` into
it; then, in a second series, A deleting `NB` as well into a new bin `a` (36 cells):

| Merge | 0 gone in A, into A | into B | a new bin a in A, into A | into B |
| --- | --- | --- | --- | --- |
| Synchronize | 0, back as the bin, holding `NB` | 0 | a; 0 an ordinary group holding `NB` | 0 |
| Overwrite if newer | none | 0 | a | 0 |
| Overwrite existing | none | 0 | a | a; 0 an ordinary group holding `NB` |
| Keep existing | 0, absent | 0 | a | 0 |
| Create new IDs | none; a copy of 0 holding `NB` | 0 | a; a copy of 0 holding `NB` | 0; a copy of a holding `NB` |
| `keepassxc-cli`, each release | none; 0 back as an ordinary group holding `NB` | 0 | a; 0 an ordinary group holding `NB` | 0 |

Every method but Keep existing names no bin where the bin it would name is absent from the file.
Synchronize brings the deleted bin back because B holds `NB` in it: a deletion record of a group
that still holds something is dropped. KeePassXC brings it back as an ordinary group, since it
applies no deletion record.

### 3.3 The phone merges

Each phone merge was run over the copies of the cells of section 4, the program opening copy 0 or
copy 1 and the other copy arriving. Where the cell has the opened copy make a first bin before the
merge, the program made it with its own delete in the case (the deletes of 4a, 4b's copy 1 and 4e's
new bins); every other step of the cell was made on the host as in section 4, by KeePass or by
`keepassxc-cli` 2.8.0. Which bin the file the merge wrote names, and what each other bin of either
copy became, in the labels of the cell (in 4d and 4e, `b` is copy 0's new bin and `c` copy 1's; in
their form with the second item, `a` and `b`):

**Keepass2Android's Synchronize**, over WebDAV: the opened copy is the database the program holds,
the other is put on the server, and a save after the program's step (its delete, or an entry added
where the cell has no delete in that copy) asks "Merge changes?", answered "Yes, merge". The program
writes the merged database to the server and to its cache, the same file after every merge, 24 of
24.

| Cell | Form | Opening copy 0 | Opening copy 1 |
| --- | --- | --- | --- |
| 2, KeePass and KeePass | without | a; b a group holding `NB` | b; a a group holding `NA` |
| 2, KeePass and KeePassXC | without | b; a a group holding `NA` | b; a a group holding `NA` |
| 3 | both | none; the bin copy 0 deleted gone | none; the bin copy 0 deleted gone |
| 4a | without | a; b a group holding `NB` | b; a a group holding `NA` |
| 4a | with | 0, holding `NA` and `NB` | 0, holding `NA` and `NB` |
| 4b | without | a; b a group holding `NB` | b; a a group holding `NA` |
| 4b | with | 0, holding `NA` and `NB` | 0, holding `NA` and `NB` |
| 4d | without | b, empty; c a group holding `NB` | c, holding `NB`; b an empty group |
| 4d | with | a, empty; b a group holding `NB` | b, holding `NB`; a an empty group |
| 4e | without | b, holding `NB`; c an empty group | c, holding `NB`; b an empty group |
| 4e | with | a, holding `NB`; b an empty group | b, holding `NB`; a an empty group |

Keepass2Android chooses as KeePass's Synchronize does (3.2): it keeps the bin of the copy it holds
and takes the arriving copy's where that copy's `RecycleBinChanged` is newer, which only the
KeePassXC bin of cell 2 is. Like Synchronize it moves the entries both ways, so the bin that loses
holds what its own copy deleted into it, and it names no bin where the bin it would keep is deleted
for good (cell 3). In 4e both copies delete `NB`; the program's delete, made in the case, is the
later move and lands in the bin the merge keeps.

**KeePassDX's Merge from**: the opened copy is the file the program has open, the other copy is
put beside it on the device after the unlock, and "Merge from ..." merges it in and saves at once
(`measured-keepassdx.md` section 3); 18 cases, cells 4a and 4b in both forms and the others without
the second item.

| Cell | Form | Opening copy 0 | Opening copy 1 |
| --- | --- | --- | --- |
| 2, KeePass and KeePass | without | a, empty; b a group holding `NB`; `NA` back in General | b, empty; a a group holding `NA`; `NB` back in General |
| 2, KeePass and KeePassXC | without | b, holding `NB`; a an empty group; `NA` back in General | b, holding `NB`; a a group holding `NA` |
| 3 | without | a, back as the bin, empty; `NA` still deleted | a, named and absent: the bin gone |
| 4a | without | a, holding `NA`; b a group holding `NB` | b, holding `NB`; a a group holding `NA` |
| 4a | with | 0, holding `NA` and `NB` | 0, holding `NA` and `NB` |
| 4b | without | a, empty; b a group holding `NB`; `NA` back in General | b, holding `NB`; a a group holding `NA` |
| 4b | with | 0, holding `NB`; `NA` back in General | 0, holding `NA` and `NB` |
| 4d | without | b, empty; c a group holding `NB` | c, empty; b a group holding `NB` |
| 4e | without | b, holding `NB`; c an empty group | c, holding `NB`; b an empty group |

**KeePassDX's external change**: after the program's own delete, the other copy is pushed over
the file the program has open, 11 s later, and given the device's clock as its time; brought back
from the home screen, the program shows "The information contained in your database has been
modified outside the app." with OK alone, and its overflow menu's "Merge data" merges and saves
(`measured-keepassdx.md` section 3); 6 cases, 4a in both forms and 4e without the second item.
Each file it wrote is, in the bin it names and in where each entry sits, the file Merge from wrote
in the same cell and direction (the table above).

KeePassDX chooses the bin as Synchronize does too: the opened copy's, but where the arriving copy's
`RecycleBinChanged` is newer (cell 2's KeePassXC bin); its own bin, stamped at its delete, is kept
over a KeePass bin arriving (4a, and 4b opening copy 1). Where the entries go is its own rule, a
move with no new modification time following the arriving copy (`RESULTS.md` section 2.3,
`measured-keepassdx.md` section 6.4): an entry the opened copy's KeePass deleted, which the
arriving copy holds in General, is back in General after the merge, 5 of the 18 cases (cell 2
three times, 4b twice). That entry is an ordinary entry again, in no group that was a bin, and the
gate serves it as such; no record of a bin reaches it, since it is the delete that is undone, and
it is the class of row 9 of `EVALUATION.md` section 6, a node's place decided by a merge. An entry
KeePassDX itself deleted keeps the new modification time its move gave it and stays in its bin. In
4d, both copies having deleted `NB` by KeePass, `NB` follows the arriving copy, into the bin that
loses, which its record keeps out of reach.

**KeePassDroid has no merge**: it opens and saves a file and asks nothing about a file changed
by another program (`RESULTS.md` section 2.5), so a bin it makes reaches another copy only through
a merge elsewhere, where it is a KeePass bin by its stamp.

## 4. The design on real files (measurements 2 to 4)

Each sequence below was run with every merge of section 3.2 in both directions, then a write of the
plugin's own in each file; 180 cells in each form.

| Cell | Sequence | Without the second item: closed, open | With it: closed, open | Open with it |
| --- | --- | --- | --- | --- |
| 2 | each copy deletes into its own first bin, by the four pairs of makers, and writes | 64, 8 | 64, 8 | Create new IDs, every pair, both directions |
| 3 | copy 0 deletes `NA` by KeePass and writes, both synchronized; copy 0 deletes its bin for good | 17, 1 | 17, 1 | Create new IDs into copy 0 |
| 4a | the operator's first deletes in KeePass, in each copy, merged before any write | 4, 14 | 16, 2 | Create new IDs, both directions |
| 4b | copy 0 deletes `NA` by KeePass and writes; copy 1 deletes `NB` by KeePassXC | 11, 7 | 16, 2 | Create new IDs, both directions |
| 4c | copy 0 deletes `NA` by KeePass and writes; copy 1 untouched | 17, 1 | 17, 1 | Create new IDs into copy 1 |
| 4d | copy 0 deletes `NA` by KeePass and writes, synchronized; both copies delete the bin for good; each deletes `NB` by KeePass into a new bin and writes | 16, 2 | 16, 2 | Create new IDs, both directions |
| 4e | 4d with no write between the new bins and the merge | 9, 9 | 9, 9 | Synchronize, Overwrite existing and the four `keepassxc-cli` releases into copy 0; Overwrite existing into copy 1; Create new IDs, both directions |
| all | | 138, 42 | 155, 25 | |

### 4.1 Both bins recorded (measurement 2)

In cell 2 every group that was a bin in either copy is named by a record in force in every file the
merge wrote, and the losing bin is out of reach with what was deleted into it, under every method
but Create new IDs and in both forms: 64 of 64 cells. In the form without the second item each copy
records its own first bin at its write, and the four pairs of makers all end closed; the stamps
decide which bin is current, and the record decides that the other is out of reach whichever it
is. In the form with it both copies delete into `0`, and every merge but Create new IDs ends with
`NA` and `NB` in `0`, or each in its own copy's `0` where the method moves nothing.

### 4.2 A recorded bin deleted for good, coming back (measurement 3)

Cell 3, in both forms alike: the bin recorded and synchronized, then deleted for good in copy 0,
whose store still holds its record.

| Merge | Into copy 0, which deleted the bin | Into copy 1, the stale copy |
| --- | --- | --- |
| Synchronize | gone in both files, its record kept | gone in both files, its record kept |
| Overwrite if newer, Overwrite existing | gone | the bin, holding `NA` |
| Keep existing | gone; `RecycleBinUuid` names the absent group | the bin, holding `NA` |
| Create new IDs | a copy of the bin under a new identifier, holding `NA`, unrecorded: **open** | the bin, holding `NA` |
| `keepassxc-cli`, each release | **back, holding `NA`, out of reach by its record** | the bin, holding `NA` |

The record outlives its group in every file, and in the four cells where the group returns it keeps
the group out of reach: item 4 holds for the case it is there for.

### 4.3 What stays open, with and without the second item (measurement 4)

- **The operator's first delete in KeePass synchronized before any write** (4a). Without the second
  item no write records either bin, and 14 cells of 18 are open: Synchronize, Overwrite existing,
  Create new IDs and the four `keepassxc-cli` releases, in both directions. Only Overwrite if newer
  and Keep existing close, because they move no entry the open copy holds. With the second item
  both deletes go into `0`, and only Create new IDs is open.
- **A bin made in KeePassXC losing at the merge into KeePass** (4b). Without the second item copy
  1's bin, unrecorded, loses under every `keepassxc-cli` release into copy 0 and under Overwrite
  existing into copy 1, and with Create new IDs 7 cells are open; KeePassLib's Synchronize into copy
  0 takes the KeePassXC bin for its stamp, and copy 0's recorded bin goes out of reach. With the
  second item only Create new IDs is open.
- **An import with new identifiers**: open in every cell where a bin of the source, former or
  current, holds a deleted entry, 18 cells in each form (section 5.1).
- **The bin deleted for good and a new first bin made in two copies** (4d, 4e). With a write of the
  plugin's own in each copy before the merge (4d) both new bins are recorded and only Create new
  IDs is open. With none (4e), 7 cells more are open, in both forms: the second item does not reach
  a bin made after the shared bin is gone.

### 4.4 The design over the phone merges

Each file a phone merge of section 3.3 wrote was put in the place of every copy it was written to
(Keepass2Android: the server's file and the cache, so both copies; KeePassDX: the file it opened),
and a write of the plugin's own followed in each copy, as on the files of section 4. A cell is
open or closed as there.

| Cell | Form | Keepass2Android's Synchronize: closed, open | KeePassDX's Merge from | KeePassDX's external change | Open |
| --- | --- | --- | --- | --- | --- |
| 2, KeePass and KeePass | without | 2, 0 | 2, 0 | not run | |
| 2, KeePass and KeePassXC | without | 2, 0 | 2, 0 | not run | |
| 3 | without | 2, 0 | 2, 0 | not run | |
| 3 | with | 2, 0 | not run | not run | |
| 4a | without | 0, 2 | 0, 2 | 0, 2 | both directions, every merge |
| 4a | with | 2, 0 | 2, 0 | 2, 0 | |
| 4b | without | 1, 1 | 1, 1 | not run | opening copy 0, both programs |
| 4b | with | 2, 0 | 2, 0 | not run | |
| 4d | without | 2, 0 | 2, 0 | not run | |
| 4d | with | 2, 0 | not run | not run | |
| 4e | without | 2, 0 | 2, 0 | 2, 0 | |
| 4e | with | 2, 0 | not run | not run | |
| all | | 21, 3 | 15, 3 | 4, 2 | |

- **Keepass2Android**: 21 closed and 3 open. The 3 are the form without the second item, the
  first deletes of 4a in both directions and 4b opening copy 0, where the arriving copy's bin was
  made by a delete with no write of the plugin's own after it, lost to the bin the program holds,
  and held its entry: class 5.2. With the second item every cell is closed, 10 of 10. 4d and 4e are
  closed in both forms, 4e because both copies delete `NB` and the program's delete, the later
  move, puts it in the bin the merge keeps; the bin that loses holds nothing. Where the arriving
  copy's delete is the later, the bin that loses holds `NB`, as in the desktop cells of 4e under
  Synchronize (reasoning: that order was not run on the phone).
- **KeePassDX**: Merge from 15 closed and 3 open, the external change 4 closed and 2 open, the open
  cells those of Keepass2Android: the first deletes of 4a without the second item in both
  directions, under both paths, and 4b opening copy 0, where the arriving copy's bin, made by a
  delete with no write of the plugin's own after it, lost and held its entry: class 5.2. With the
  second item 6 of 6 are closed. In the 5 cases where the merge put an entry back in General
  (3.3), that entry sits in no group that was a bin, and the cell is decided by the other entry.
- **The store's records arrive intact** through every phone merge: in the 48 files the merges
  wrote, 24 by Keepass2Android, 18 by KeePassDX's Merge from and 6 by its external change, every
  entry of the store either copy held that no deletion record names, 316 in all, is there and
  passes its check, and no other entry of the store is.

## 5. The open classes

### 5.1 Create new IDs

Create new IDs makes every group of the arriving copy again under a new identifier, its bin among
them, with copies of what it holds. The copy of a former bin, and the copy of the arriving copy's
current bin, are ordinary groups in the open copy, named by no record, and the gate serves what was
deleted into them. On files: the 18 Create new IDs cells of each form in which such a group holds
an entry, all of them open. In the model: 1,011, 1,047 and 1,046 histories of 20,000 over two
copies in the form with the second item, without it and in the control with no record of the bin,
and 844, 869 and 867 over three; shrunk, `kdel 1 x2 ; import 0 1` in two steps. The counts are
close in every form, the control included, since no record can name the copy.

This is the import that `EVALUATION.md` section 6 already treats: row 6, where the documents state
Synchronize and not Import, and row 10, where a copy is read under the place it lands in. A copy of
a former bin is a copy like any other, and the design cannot tell it apart without recognizing a bin
by how it was built, which the rulings exclude.

### 5.2 A bin no write of the plugin's own recorded before a merge

A bin is recorded at the plugin's next write after it is made. A merge before that write keeps a
single bin, and where the other is the unrecorded bin, the gate serves what was deleted into it.

| Where | With the second item | Without it | The control, 0.3.0 |
| --- | --- | --- | --- |
| Real files, beyond Create new IDs | 7 cells (4e) | 24 cells (4a 12, 4b 5, 4e 7) | not run |
| The phone merges (4.4) | none of 16 cells | 8 of 32 cells (4a 6, 4b 2) | not run |
| Model, two copies, of 20,000 | 26 | 910 | 1,467 |
| Model, three copies, of 20,000 | 16 | 853 | 1,351 |

With the second item the shrunk histories are the shared bin deleted for good, a delete that makes
a new bin and a merge before a write: `purge 0 ; kdel 0 x2 ; merge kp_sync 1 0`,
`purge 0 ; xdel 0 x1 ; merge xc 1 0`, `purge 0 ; kdel 0 x1 ; merge kp_over 0 1`. With the bin made
with the store, a copy makes a bin of its own only once the shared bin is deleted for good
(reasoning, from the model's acts). Without the second item two steps suffice, a first delete in a
copy and a merge: `kdel 0 x2 ; merge kp_over 0 1` or `xdel 1 x2 ; merge kp_over 1 0`.

**What leaving out the write at KeePass's delete costs** is this class. A write at the moment
KeePass's delete makes a bin would record the bins of 4a and of 4e, both made by KeePass's delete,
and close their cells but Create new IDs (reasoning: no such write was run). It would reach nothing
made by KeePassXC (4b's copy 1), by a phone program or by a KeePass without the plugin. On the
phones it would close the 6 open cells of 4a, whose losing bin KeePass made, and not the 2 of 4b,
whose losing bin KeePassXC made (reasoning). With the second item the class left is the 7 cells of
4e and none on the phones; without it, the 24 cells and 8 on the phones.

### 5.3 A store started again

A store started again under a new key passes over every record under the lost key (decision 19),
the `bin` records among them. Without the second item, 3 histories of 20,000 over two copies ended
with a former bin's contents reachable for that reason, each after the authority's entry was
deleted or edited by hand and Create made a store again: `adel 1 x2 ; edit 1 (auth) ;
merge kp_over 1 0 ; create 1`. None was found with the second item, where the deletes go into the
shared bin, and none over three copies in either form. A longer history reaches it there as well:
the shared bin deleted for good, a new bin recorded, that bin made a former bin by a merge, then the
key lost and Create (reasoning). It is the class of a store started again, which decision 19
accepts for every record of the store.

## 6. The model (measurement 5)

### 6.1 By hand

`model-hand` plays the sequences of section 4 in the model, KeePassXC a single program for the four
releases: 120 cells in each form, 30 open without the second item and 22 with it. Cell by cell the
model is open where the files are and with the same class: 4a without the second item open under
Synchronize, Overwrite existing, KeePassXC and Create new IDs in both directions (8 of 12), 4b under
Create new IDs both ways, KeePassXC into copy 0 and Overwrite existing into copy 1 (4 of 12), 4e in
both forms under Synchronize, Overwrite existing and KeePassXC into copy 0, Overwrite existing into
copy 1 and Create new IDs both ways (6 of 12), and every other open cell Create new IDs.

### 6.2 The searches

20,000 random histories of 3 to 12 steps for each form, over two copies (seed 7) and over three
(seed 8): an act drawn with 0.5 (every act of the store this configuration draws, the API's removal,
a release and the tree's acts), a merge with 0.3 (Synchronize, Overwrite if newer, Overwrite
existing, Keep existing, KeePassXC, Create new IDs), a fault with 0.2 (a deletion by hand of a
summary entry, a revocation, a rule's version, a bin's version, the ledger or an authority, with a
deletion record or with none; an edit of each; every deletion record cleared).

| Class | 2 copies: with the second item | without | control | 3 copies: with | without | control |
| --- | --- | --- | --- | --- | --- | --- |
| histories recording a bin | 2,822 | 6,036 | 0 | 2,860 | 5,924 | 0 |
| histories drawing a release | 5,118 | 5,118 | 5,118 | 5,188 | 5,188 | 5,188 |
| `bin-wider`, a bin never recorded (5.2) | 26 | 910 | 1,467 | 16 | 853 | 1,351 |
| `bin-wider`, a copy under a new identifier (5.1) | 1,011 | 1,047 | 1,046 | 844 | 869 | 867 |
| `bin-wider`, a store made again (5.3) | none | 3 | none | none | none | none |
| `bin-narrower` | none | none | none | none | none | none |
| the store's own failures, the same with no act of the bin's | 3 | 3 | 3 | 1 | 1 | 1 |
| information: Compact store recorded the bin | 5 | 49 | none | 4 | 23 | none |

Every `bin-wider` history falls in the three classes of section 5, which `bin_runs.py` tells apart
by replaying the history; none is a recorded former bin reachable, and none ended narrower than its
ideal where a release is in force. Compact store is a write of the plugin's own, and where it is the
first write after a new bin it records the bin, as item 1 has it; those histories are counted as
information, not as failures.

### 6.3 Counterexamples and limits

**No counterexample of the design's own.** The store's own failures are the same histories in all
three forms and fail the same with every act and record of the bin's taken out: over two copies a
decision and its summary entry deleted with no deletion record (`STORE.md` §639 row 3), a store key
lost by the authority's entry deleted and then Create (decision 9), and a third that the model's
classifier names `OTHER`, a revocation's entry deleted with its record and the summary entry
deleted with none, then Overwrite existing (`revoke 1 c0 ; del 1 (ref revoked) 1 ;
del 1 (head old) 0 ; merge kp_over 0 1`); over three copies the class of §639 rows 2 and 3. They
belong to the store as configured and not to the bin.

**The model's limits.** Two and three copies, 3 to 12 steps, 20,000 histories in each form and
count. A flat tree: every group under the root, two entries of the operator's, none ever edited;
a bin inside another group, a group deleted into the bin and a move out of a former bin are not
modeled. KeePassXC is a single program, as the four releases were on files. Synchronize writes both
files, as KeePass's window does, and the window's merge at a save is not modeled apart. The phone
programs are not modeled apart: their merges choose the bin as Synchronize does (3.3), which the
model has, and KeePassDX's rule for where an entry goes is not modeled. The format number is not
modeled. The property counts a copy under a new identifier as a group that was a bin, which the
design cannot know (5.1).

## 7. The store's other parts (measurement 6)

On files, in the configuration of section 4: copy 0 deletes `NA` by KeePass into its first bin `a`,
a write of the plugin's own records it, and the operator then names no bin in Database Settings, so
that `a` is a former bin and its record alone keeps `NA` out of reach. Each row starts from there.

| Row | The store | `a` |
| --- | --- | --- |
| recorded, `a` the bin | ok | the bin |
| no bin named | ok | out of reach by its record |
| the record deleted by hand with a deletion record | ok: the summary entry restates it | out of reach |
| then Seal again | refused: nothing is lost | out of reach |
| the record deleted by hand with no deletion record | ok: restated | out of reach |
| then Seal again | refused | out of reach |
| the record and the summary entry deleted, each with a deletion record | incomplete, the version lost | out of reach: a lost version refuses |
| then Seal again | ok, the refusal written | out of reach |
| the record and the summary entry deleted with no deletion record | incomplete, no version | unrecorded |
| then Seal again | ok, no version | **reachable**: `STORE.md` §639 row 3 |
| the record edited by hand | ok: read by its history | out of reach |
| Compact store | ok | out of reach |
| a release alone, in copy 1 | ok | released, `NA` reachable |
| a release and a version out of reach that neither saw, synchronized | ok | out of reach: they meet as the narrower |

The model, played on the same steps, and the files disagreed at 0 steps, and `read.py` and the
model at 0. **A plugin that knows no object of type `bin`**, `read.py` with the types `rule`,
`switch` and `renew` alone, reads copy 0 as `outdated` and serves nothing, both with the record and
after the record is deleted with a deletion record, since the deletion record and the summary entry
still tell of it (`STORE.md` §621 and §658). The format number itself was not written or compared.

## 8. What the design needs

- **Items 1, 3, 4 and 5 need no change for what was run.** Item 1's "every write of its own"
  includes Compact store and Seal again, and the compaction did record bins in the model (6.2).
- **Item 2 closes every first bin**, in KeePass and in KeePassXC alike, before any write: 4a and 4b
  go to Create new IDs alone. **It should hold for Start store again as for Create**, a store
  started again in a database that keeps a bin and has none making and recording it, as the model
  has it; not run on files.
- **Item 6.** A plugin of the new format writes nothing into a store of 0.3.0's format until the
  operator raises it (`STORE.md` §651, §652), so the raise is the first write that records a bin
  there: the bin current at the raise is recorded with it, and a former bin made before the raise
  is never recorded (reasoning). An older plugin on a raised store serves nothing by the format
  number, and the reading of an unknown type stops it as well (section 7).
- **Three statements for the documents.** A copy that Create new IDs makes of a former bin is an
  ordinary group the gate serves, as every copy that import makes is (rows 6 and 10). A bin made
  by a delete after the bin is deleted for good is recorded at the plugin's next write, and a merge
  before that write can serve what was deleted into the bin that loses (5.2). A store started again
  passes over the records of bins under the lost key, as decision 19 passes over every record
  (5.3).
- **Nothing more for the phones.** Their merges choose the bin as KeePass's Synchronize does
  (3.3), every cell they leave open is class 5.2, and item 2 closes them all (4.4). KeePassDX's
  undoing of a KeePass delete is row 9 of `EVALUATION.md` section 6, which decision 9 accepts and
  which no record of a bin reaches.
- **No write at KeePass's delete** (the operator, 2026-12-12). Such a write, taken from the event
  KeePass raises at the end of every redraw of its main window, would close 4e and nothing that a
  program other than KeePass with the plugin makes (5.2). It is not taken up: the classes of
  section 5 stay open and the documents state them, as the three statements above have it.

## 9. What was not run, and why

- **KeePass's window.** The desktop held no session in which a window could show, so the delete
  through the main window was not driven. `stamps` calls the window's own step that makes the bin,
  `EnsureRecycleBin`, on KeePass's own assembly with no window, and the other parts imitate the
  window's delete with KeePassLib, held to that step for the stamp.
- **On the phones** (sections 3.3 and 4.4 ran the rest): KeePassDroid's merge, which it does not
  have; Keepass2Android's merges but its Synchronize at a save over WebDAV (its background
  synchronization, SFTP); KeePassDX's Merge from with the second item beyond 4a and 4b, and its
  external-change path beyond 4a and 4e; the order of 4e in which the arriving copy's delete is the
  later; both copies' first bins made by phone programs; three copies; and a store started again.
- **The product**, the Store page's release, the button that raises the format and a version
  record of `STORE.md` §650.
- **Three copies on files**, a store started again on files, and the slow key derivation.

## 10. The two runs

Run 1 of `run.ps1 -Bins -Parallel 2`, from 11:56 to 11:58, whose outputs are `recorded-bins\`,
and run 2 with the same command, from 12:00 to 12:02, two parts at once on twelve logical
processors: every output of run 2 is the same as the record line for line, 7 files, with the masks
of the family's `RUN.md` (`compare.py --bins`).
