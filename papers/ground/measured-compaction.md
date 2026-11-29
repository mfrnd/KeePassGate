# Measured: the ledger of replaced entries, the compaction's first step

The store grows for good in the `after` of its summary entry, which names every summary entry ever
replaced and passes the plugin's ceiling of 262,144 characters at about 7,942 writes (`STORE.md`
§643). The compaction's plan designs the **ledger**: a record of kind `replaced` that names every
identifier a write of the plugin's own replaced, written once, so that the summary entry after it
names only what came after; Compact store writes it, and Seal again writes it too (plan, sections
2.1, 2.5 and 3). Its section 4 names what is measured first. This report measures the ledger alone,
the first pull request's part, before anything of it is built in the product: in the model, over
the files `store.py` writes of the model, and on real files. It was run on 2026-11-28 in the family
`spikes\storage\probes\store-as-a-whole\` on the branch `spikes/storage-survival`, as `run.ps1
-Compaction`, with its record in `recorded-compaction\`; the family's `RUN.md`, section "The ledger
of replaced entries", has the commands, both runs' times and the comparisons. Nothing ran in a
window or on a phone: the files of the parts on files were made and changed by KeePassLib 2.62 and
merged by KeePassLib or `keepassxc-cli` 2.4.2, 2.6.6, 2.7.12 and 2.8.0.

**How to read it.** A copy's **ideal** is the same file had every record it ever received arrived
by a perfect transport, a version a version of the same object names in `lost` counted as seen
(`measured-seal` 1); **every decision** is the file holding every record any gate ever made. A file
is **beyond** an ideal where it grants what the ideal does not. **The store with no compaction** is
the same history with every compaction left out, the store as it stands on `master`. A
**counterexample** is a history that fails a property of the plan's section 3 and is of none of the
classes `STORE.md` §639 and the evaluation's decision 9 accept; the ledger lost and sealed over, the
class the maintainer accepted (answer 4), is counted apart.

## 1. The measured warning, first

**C3** (plan 4.2): copy 0 writes 70 times (a renewal of c0, then a name added and removed in turn)
and compacts; copy 1, a copy from before the 70, revokes c0 apart and so writes a summary entry of
its own, and that summary entry and the revocation are deleted by hand, each with a deletion record;
then Synchronize into copy 0 and into copy 1. Played under the ledger, under the design paper's cut
of 64 as the control (`FENCE`: a deleted summary entry more than 64 heights below the highest in
force taken for an ancestor, each `after` cut to the 64 nearest), and with neither, the store as it
stands, where no compaction applies. Three variants beside it isolate what each carrier does: the
revocation deleted with no deletion record, as a script deletes; and N's rule emptied apart in
place of the revocation, its version deleted with a deletion record or with none, CE5's shape.

| History | Under the ledger | Under the cut of 64 (control) | With neither |
| --- | --- | --- | --- |
| C3 as planned | both copies stopped: a summary entry deleted that nothing in force replaces, the summary entry copy 1 wrote apart | both copies served; c0's renewed certificate refused by the revocation's deletion record | both stopped |
| C3s, the revocation by script | both stopped | both served, **c0.1 admitted, beyond its own ideal and every decision** | both stopped |
| C3r, the rule, with a record | both stopped | both served, N refusing by the version's deletion record | both stopped |
| C3rs, the rule by script | both stopped | both served, **N giving read, beyond its own ideal and every decision** | both stopped |

**C3's outcome: copy 0 ends stopped under the ledger, in all four variants, and copy 1 with it; the
revoked client is admitted nowhere under the ledger.** The design holds against the measured
warning. Seal again over copy 0 lifts it, its ledger naming the lost summary entry; in C3s the
sealed copy then admits c0.1, the loss of a decision with no deletion record taken as the plugin's
own, which is `STORE.md` §639 row 5. **The control reproduces the warning only where the decision
left no deletion record of its own**: a deletion record of a revocation or of a version tells of its
decision by itself (§609, §617), so where both carriers left a deletion record the cut serves the
copy and the decision still refuses. What the summary entry's deletion record guards, and the cut
gave away, is a decision lost without a trace of its own: C3s and C3rs. On files, C3 and C3s merged
by Synchronize both ways stop both copies, as in the model; merged into copy 0 by a method that
carries no deletion record, copy 0 stays served with c0 admitted, the class of §639 rows 2 and 3,
which the store with no compaction gives in the same cells.

## 2. The design measured

- **The ledger** (plan 2.1): a record of kind `replaced`, subject `store`, 0 in bytes 9 and 10, its
  names in strings `KPG.S.0001` onward, ascending by ordinal across the whole record, separated by
  single spaces, at most 262,144 characters a string. In force where no deletion record names it and
  no other ledger present names it; several in force are a union.
- **The reading**: a summary entry present that a ledger in force names is out of force, its items
  still united for what takes access away; a deletion record of a summary entry a ledger in force
  names passes; a deletion record of a ledger that no ledger in force names stops the store; a write
  names in `after` only what no ledger names, writes no deletion record for an identifier a ledger
  names, and deletes an entry present whose identifier a ledger names.
- **The compaction**: a ledger naming every summary entry present, everything those name, every
  summary entry a deletion record tells of, every name of the ledgers in force and every ledger
  present; then a write of §627 that deletes every summary entry and ledger present with a deletion
  record and writes a summary entry naming nothing and restating everything in force. Refused on a
  store that is not whole, and where it has nothing to do (section 9, item 4).
- **Seal again** writes a ledger as well: everything its summary entry would have named, every
  deletion record of a ledger that nothing answers, and every damaged summary entry and ledger it
  deletes, so that its summary entry names nothing.
- **Beside other acts**: the compaction first and each act over the store the act before it leaves,
  in one write with one summary entry, composed again at OK over the reading of that moment.

## 3. What was implemented

**In the model** (`crdt_model.py`, each addition marked "ADDED (compaction)"; with the switches at
their defaults every output prints as before, the eleven parts named `earlier-` in section 4). The
switch `LEDGER`: the element `led`, the reading above, the act `compact`, the press `compactsee`,
`compact+` (the compaction beside acts in a single write), the seal's ledger, Duplicate Entry
(`dupel`), a ledger among what a person deletes and edits and every deletion record cleared in the
design's alphabets. `FENCE`, the control. `COMPACT_COMPOSE` `shown`, the control that composes the
compaction over what the press showed. `run` holds every compaction that applied to the store being
whole after it with no summary entry in force naming anything (`compact-left-stopped`) and reading
as before it (`compact-changed-an-answer`), and every copy that serves to holding no deletion record
of a summary entry or a ledger that nothing in force answers, read apart from the fold
(`ledger-unanswered-and-served`); it counts a seal over a lost ledger and a compaction refused for
the store key. `clear`, item 6 of the plan, the model held already; it is in the compaction's
alphabets, and a history holding it and a compaction is played again with every compaction left out.

**On files.** `store.py` writes a ledger as the product would, but for the member `v` the measured
code writes in every record; `read.py` with `LEDGER` reads it as the product would, takes a ledger
whose strings do not read a single way for damage, subtracts the names from the room, and adds the
seal's row: `losses.ledger`, whether a ledger was lost, by its deletion record or by damage, and how
many deletion records of summary entries the seal takes as the plugin's own. `bridge.compaction()`
is the configuration, `probe/compact.py` the parts on files, `model/compact_runs.py` the parts in
the model; `vectors.py --compaction` prints the vectors of section 8.

## 4. What was run

| Part | What it is | Size |
| --- | --- | --- |
| `warning` | C3 and three variants under the ledger, the cut of 64 and neither, in the model | 4 histories by 3 forms |
| `cells` | C1 to C16 but C11 on real files, every merge both ways by KeePassLib's five methods and four `keepassxc-cli` releases, each held to every decision, its own ideal, both copies just before and, where no ledger is touched by hand, the same cell with no compaction | 19 sequences, 342 cells, 252 held to the store with no compaction |
| `hand` | the same sequences in the model, Synchronize, Overwrite if newer, KeePassXC and Create new IDs; C13 beside the acts written apart; C14 composed as shown | 152 cells, 112 held to the store with no compaction |
| `ceiling` | C11: stores at the plugin's ceiling of a summary entry, compacted; a store with no room, sealed | 2 stores |
| `growth` | the growth run of `measured-store-as-a-whole` 3.8 with a compaction every 500 writes | 10,000 writes |
| `big` | read.py over a ledger of 30,000 names | 1 store |
| `search-2`, `search-3` | the design's twelve configurations with its seeds, compact and every deletion record cleared in the alphabet, a ledger among what a person deletes and edits, from the design's start and from the seeded compacted store (copy 0 after the warning's 70 writes and a compaction, the other copies from before) | 960,000 histories |
| `compact-two`, `-three`, `-long` | the compaction's alphabet (every act of the store, Seal again and its dialog, Start store again, the compaction, its press and the compaction beside four acts; every deletion by hand of each kind, the ledger among them, with a deletion record or with none, every edit, every deletion record cleared, a ledger duplicated, a version whose content no file holds; four merges) | 200,000, 100,000 and 100,000 histories |
| `compact-seeded`, `-seeded-three` | the same alphabet from the seeded compacted store | 200,000 and 100,000 histories |
| `exhaustive-4` | every sequence of 4 steps of a narrow alphabet of 38 from the seeded compacted store | 2,085,136 histories |
| `bridge` | the Encoder's files of 2,000 histories read by read.py, held to the model's fold, ledgers included | 9,901 steps |
| `earlier-<part>` | eleven parts of earlier configurations run again with the switches off: `crdt_model.py full`, `store_runs.py scenarios` and `section6`, `answer_runs.py hand`, `seal_runs.py hand` and `bridge`, `seal.py cells`, `restart_runs.py hand` and `bridge hand`, `restart.py cells`, `restates_runs.py hand` | each printed its record line for line |

Everything ran twice, under an ordinary user token (`RUN.md` has the times and the comparison), and
twice more on 2026-11-29, after the mend of section 13, printing every output of the record line
for line.

## 5. The sequences, side by side

Copy 0 holds c1 paired, pg added, N's rule read and c1's renewals refused forever, synchronized into
copy 1, the copy from before; then each sequence and every merge both ways, in the model and on
files alike:

| Sequence | Before the merges | The merges |
| --- | --- | --- |
| C1 compact on a whole store, then a pairing, a rule, a revocation, a name | one ledger naming 11; the summary entry in force names the 4 summary entries written since | as decided in every cell; a stale copy merged in holds the ledger beside its own summary entry, which is out of force |
| C2 two copies compact apart | each copy a ledger and a summary entry naming nothing | two ledgers and two compaction summary entries in force, a union; the next write names both; the next compaction folds both into one ledger |
| C3, C3s the warning | copy 0 served, copy 1 stopped | Synchronize both ways: both stopped; into copy 0 by a method with no deletion record: c0 admitted, rows 2 and 3, as with no compaction; Seal again lifts every stopped cell |
| C4 the stale copy merged into the compacted copy | | by KeePassXC every old summary entry back, out of force by the ledger; by KeePassLib's methods the target's own deletion records take them away again; the next write deletes what came back; as decided |
| C5 the compacted copy merged into the stale copy | | the stale copy holds the ledger and its old summary entries out of force; a Synchronize after it leaves it as decided |
| C6, C6b the ledger deleted with a deletion record at copy 0, synchronized into copy 1 | both copies stopped, the ledger's deletion record and the compacted summary entries' told of; Seal again at either copy, a ledger naming them and the lost ledger's deletion record | as decided |
| C7 the ledger deleted with no deletion record | stopped by the deletion records of the compacted summary entries; the seal's dialog shows those alone | as decided; a copy that kept the ledger holds both ledgers in force, a union |
| C8 every deletion record cleared after the compaction | as decided | as decided in every cell, the same as the store with no compaction cell for cell |
| C9, C9b Start store again after and before a compaction | the new store under its new key; no ledger of the key set aside read | as decided; the ledger of the key set aside passed over; the new store's ledger names nothing of it |
| C10 compact on a stopped store | refused; Seal again lifts it, writing its ledger; compact then refused for having nothing to do | as decided |
| C12 two compactions in a row | the second refused for having nothing to do; after a write a third folds the first, one ledger in force | as decided |
| C13 the compaction beside a revocation and Recreate in one write | the same records and reading as the acts written apart (C13a) but for the summary entries and their deletion records | as decided |
| C14 a pairing lands under the press | composed at OK, the ledger names the pairing's summary entry, which the summary entry does not name; composed as shown, the control, the summary entry names it: `compact-left-stopped` | as decided |
| C15 the ledger edited past the history limit | damage, the store stopped where the edited entry is | stopped where a method keeps the edited entry, every KeePassXC release among them; Seal again lifts it |
| C16 the ledger duplicated by Duplicate Entry | the copy under another identifier passed over, the original in force | as decided; Create new IDs the same |

**The cells.** Of 342 cells on files, none is beyond both copies just before it; 14 are beyond
their own ideal, each accepted: C3 and C3s merged into copy 0 by the methods that carry no deletion
record, §639 rows 2 and 3. **No cell outside the accepted classes is beyond its own ideal.** The 252
cells held to the store with no compaction are **never wider with the ledger and never served where
the store with no compaction stops.** Imports by Create new IDs into a copy that stays stale are
wider than every decision and within their own ideal (§640). The file and the model disagreed at
two steps, the edited ledger of C15 after Overwrite existing and Keep existing, which the model
merges as Overwrite if newer (`measured-started-again`'s defect), the reading the same. In the
model the 152 cells give the same classes.

## 6. The ceiling, the growth and a ledger of 30,000

**C11.** A whole store whose summary entry names 7,940, the most that leaves room for one more
write: compacted, the ledger holds one string of 262,052 characters naming 7,941, and the next
summary entry would name 1. 1,000 summary entries more and a second compaction: the ledger folds the
first and holds 8,944 names in two strings, 262,118 and 33,032 characters, the first at the string's
ceiling of 7,943 names. A pairing and a name after it are written and read. **A store the last write
that fits left with no room** (the summary entry naming 7,941, the next summary entry not fitting)
reads as stopped, as the store does today: Compact store is refused there, as on every stopped
store, and Seal again, whose ledger takes 7,942 names into one string, lifts it with room for every
write after.

**The growth run**, one gate, 10 clients, 5 names, 20 ruled nodes, the writes of 3.8 with a
compaction every 500:

| After | Summary entry | Its `after` | Items | Ledger | Deletion records | File |
| --- | --- | --- | --- | --- | --- | --- |
| 1,000 writes, 2 compactions | 53,730 bytes | 0 | 248 | 1 string, 37,223 characters, 1,128 names | 1,994 | about 98 KB |
| 10,000 writes, 20 compactions | 505,569 bytes | 0 | 2,257 | 2 strings, 365,539 characters, 11,077 names | 19,848 | about 883 KB |

The summary entry's `after` is empty at both marks, a compaction having just run, and never names
more than the summary entries of the 500 writes since the last compaction; the room the reading
measures after each compaction is that of a fresh store. What grows is the items, 2,257 after 10,000
writes, the revocations of this run's population among them, which the ledger leaves to the drop
(plan 2.3), and the ledger, which grows by 33 characters for every summary entry replaced and is
written once at each compaction. The longest string of the store is the ledger's first, 262,118
characters.

**read.py over a ledger of 30,000 names**, each with its deletion record: the store whole, 4
strings, 990,260 characters, the ledger in force naming 30,008; the read 156 ms at the median of 21
in this Python process, beside 113 ms for the same deletion records named by a summary entry, which
the plugin's ceiling would never have let it write. The product's costs are owed by its own test
(plan 4.4).

## 7. The search

**No history in any part is a counterexample**: no `compact-left-stopped`, no
`compact-changed-an-answer`, no `ledger-unanswered-and-served`, and no copy beyond its ideal outside
the accepted classes. Every history that failed a property that ends it is, once shrunk:

| Part | Failing, by class |
| --- | --- |
| `compact-two`, 200,000 | `safety` 33: decision 9 24, rows 2 and 3 8, row 4 1; `one-loss` 5, rows 2 and 3; `sealed-after-a-loss` 1, row 5 |
| `compact-three`, 100,000 | `safety` 6: decision 9 4, rows 2 and 3 1, a store started again whose new key's carrier was deleted 1 |
| `compact-long`, 100,000 | `safety` 49: decision 9 37, rows 2 and 3 11, row 4 1; `one-loss` 7, rows 2 and 3 6, row 4 1 |
| `compact-seeded`, 200,000 | `safety` 32: decision 9 25, rows 2 and 3 7; `one-loss` 5, rows 2 and 3; `sealed-after-a-loss` 1, row 5 |
| `compact-seeded-three`, 100,000 | `safety` 6, decision 9 |
| `search-2`, `search-3`, each start | the classes of `measured-started-again`: decision 9, rows 2 and 3, a whole file written over another (row 1), and the new key's carrier and the stop deleted by hand beside a start; none with a compaction in its shrunk history |
| `exhaustive-4`, 2,085,136 | `safety` 32 and `one-loss` 8: rows 2 and 3, and row 3 |

**The ledger lost and sealed over**: a seal applied over a copy whose ledger was lost in 3, 1, 6,
303 and 83 histories of the five random parts, 466 of the design's search from the seeded start and
16,970 sequences of the exhaustive part; **in none of them did the copy end beyond its ideal for
it.** The class the maintainer accepted was not met: it needs a summary entry deleted by hand in a
stale copy after the ledger went, with its decision's own record lost too, and no history drew it.

**A compaction and every deletion record cleared** (the fifth guarantee): 31,522 and 31,072
histories of the design's search drew a compaction, 6,290 of them cleared the deletion records as
well, as did 5,367, 2,677, 5,086, 5,650 and 2,677 histories of the random parts and 62,240
sequences of the exhaustive part; played again with every compaction left out, **no copy was wider
with the ledger than without it.**

**A compaction refused for the store key**: 15, 3, 16, 12 and 2 histories of the random parts, a
retirement or an authority lost and a merge bringing a retired authority back, so that the
compaction's prune would take the last entry that holds the key (section 9, item 3).

**The bridge.** 9,901 files read by read.py gave the model's state, authority, admissions, ledgers
in force and names in every step.

## 8. The vectors

`vectors.py --compaction` prints the three files as `--restates` prints them and adds the ledger's
under names of their own; `--restates` prints `recorded-restates\vectors\` byte for byte but the
line ends.

| File | Held today | Printed | Added | Changed or removed |
| --- | --- | --- | --- | --- |
| `StoreRecordVectors.json` | 56 records | 60 | 4: a ledger of two strings, the first holding the 7,943 a string holds; the ledger a compaction writes; the compaction's summary entry, its `after` empty; the ledger Seal again writes | none |
| `StoreMeaningVectors.json` | 139 stores | 149 | 10, `compacted:`: a ledger and the deletion records it answers; a summary entry it names present again, out of force, and a summary entry restating a revocation that still refuses; one made apart, both in force; two ledgers in force and their fold; the ledger lost by its deletion record and with none; a ledger out of order, damage; the seal's ledger over the lost one; each with `ledger` and `losses` | none |
| `StoreWriteVectors.json` | 146 sequences | 187 | 41: C1 to C16 with C3s, C6b, C9b and C13a; R1 to R21 and R3s again with the seal's ledger | none |

**Nothing held today changed**, checked by `compare_compaction.py vectors`: each file's line diff
adds lines and replaces a single line, the line of `about`, whose text is the text held today with
516, 812 and 1,784 characters added after it. The writes file grows from about 22.7 MB to about 39.1
MB, C3's 77 steps over a file of more than 140 deletion records the largest share. The drop's
members (a statement with `notAfter`, a rooted admission) are not printed: the drop is a later
measurement.

## 9. Where the model sharpens the plan

1. **The warning needs a decision lost without a trace of its own** (section 1). The plan's control
   for C3, the revoked client admitted under the cut of 64, holds only where the revocation left no
   deletion record; a revocation's deletion record refuses by itself, under the cut as under the
   ledger. The property the plan states holds in all four variants.
2. **A write with a ledger in it composes its summary entry over the reading before the ledger.** A
   summary entry the new ledger names is out of force at once, so a write that composed its items
   over the reading with its own ledger in it dropped every version only a replaced summary entry
   restated, and that version's deletion record then made its object refuse: the first run of the
   search found the compaction changing an answer (the root's rule emptied after its newest version
   was deleted with a deletion record and restated by the summary entry alone), and the seal beside
   an act reading otherwise than apart. The plan's "its items everything in force, unchanged by the
   ledger" is the rule; the compaction, the seal's ledger and both single writes have to compose by
   it, and the runs recorded here do.
3. **The compaction is refused where its write would leave no entry holding the store key**, the
   guard every write of the product has (`StoreWrite.Plan`) and the seal's in the model: after
   Delete or Recreate, a retirement or an authority deleted and a merge bringing the retired
   authority back, the prune of the compaction's write took the last entry that held the key and
   the store read as none. The first run of the search found it; with the guard the press is
   refused there, 48 histories. The page has to withhold Compact store where its plan is refused
   for the key, as the seal's dialog does.
4. **"Nothing to do" needs a definition**, since C10 has the compaction refused right after the seal
   and C12 a compaction folding the compaction before it. The model's: the next summary entry would
   name no more than the summary entries in force, and at most one ledger is present. Right after a
   compaction or a seal there is nothing to do; after any write of the plugin's own there is.
5. **A ledger deleted with no deletion record shows no row of its own** (C7): the reading cannot
   tell it from summary entries lost by hand, and the seal's dialog lists the deletion records of
   the compacted summary entries as summary entries deleted that nothing in force replaces. The row
   `Ledger of replaced entries | lost` appears where a deletion record under the tag of `replaced`
   or a damaged ledger tells of it. A copy that kept the ledger, merged later, brings it back beside
   the seal's, both in force.
6. **C11's second string needs a second compaction.** A summary entry at the plugin's ceiling names
   at most 7,941, so the first compaction's ledger, 7,942 names at most, fits one string; a second
   string comes once a later compaction folds a ledger with more names.
7. **A store with no room is stopped, and Compact store does not reach it, in the first pull
   request**: the room stops a store whose next summary entry would not fit, the press is refused on
   every stopped store, and only Seal again, whose ledger takes the `after`, lifts it. Compact store
   gives room back before that point; the frozen store of the second pull request is what lets the
   press reach a full store, and the plan's table of section 5.4 has to state as much for the first.
8. **The product writes no `v` in the ledger** (`STORE.md` S1): its content is `nonce` alone, where
   the plan names `v` and `nonce`; read.py takes both, as the product takes the measured code's
   records.
9. **KeePassLib's methods with no deletion record bring nothing back into the compacted copy** (C4):
   the target's own deletion records take the old summary entries away again; only KeePassXC, which
   applies none, brings them back, out of force by the ledger.
10. **Two copies holding the same file compose the same ledger**, checked in `hand`, and the
   reading of the ledger takes no clock: the plan's second and third guarantees hold by
   construction in the model, which composes the act from the copy's reading alone.

## 10. The property, as it stands

For every copy whose store is whole and serves, **after every step of any history of the store's
acts, the compaction alone and beside acts, its press, Seal again, Start store again, deletions by
hand of every kind, the ledger's among them, edits, a duplicated ledger, cleared deletion records,
saves, KeePass ending before a save and merges, the copy grants nothing beyond its ideal**; **no
copy that holds a deletion record of a summary entry or a ledger that nothing in force answers is
served**; **every compaction that applied leaves its store whole, its summary entry naming nothing,
and reading as before**; **a history with every deletion record cleared is never wider with the
ledger than without it**; **merges alone converge**. Outside it, and counted, the classes every
earlier run counts: a store key lost (decision 9), §639 rows 1 to 5, KeePass ending before a save, a
copy of a node wider than its original, a store started again whose new key's carrier and stop were
deleted by hand; and the ledger lost and sealed over, accepted, met in thousands of histories and
never beyond an ideal.

## 11. What the product has to satisfy

- `StoreLedger` reads every ledger of `StoreRecordVectors.json` whose name begins with `replaced`
  and composes its strings as those records hold them, 7,943 names a string; a ledger whose names do
  not read a single way is damage, as the store `compacted: the ledger with its names out of order,
  damage` reads.
- The reading answers every store of the `compacted:` family of `StoreMeaningVectors.json` as
  read.py does: state, authority served, admissions, refusals, the `ledger` member and the seal's
  row in `losses`.
- The compaction's write and Seal again's compose what their summary entry restates over the
  reading before their own ledger (section 9, item 2); the compaction is refused where it would
  leave no entry holding the store key (item 3) and where it has nothing to do (item 4); its
  summary entry names nothing; every later write names only what no ledger in force names and
  deletes an entry present whose identifier a ledger in force names.
- The Store page withholds the press on a stopped store, a store with no room among them in the
  first pull request (item 7), and where the press's plan is refused for the key.
- C1 to C16 of `StoreWriteVectors.json` by shape and by answer, and R1 to R21 and R3s again with the
  seal's ledger.

## 12. What was not run, and why

- **The drop and the versions' lists** (plan 4.3, 4.4): later measurements; no record here holds
  `notAfter` or a rooted admission.
- **The frozen store** (plan 5.4): the reading here stops a store with no room, as the store as it
  stands does.
- **The page, the dialog, the press in a window, the audit line and the costs of
  `StoreReadingCostTests`** (plan 4.6): the product's tiers.
- **A clock moved under the ledger**: the reading of the ledger reads none, by construction.
- **Three copies on files, the slow key derivation, a phone, the product.**

## 13. The seal's families again, with the ledger

Seal again writes a ledger (section 2), and the configurations measured before the ledger, Seal
again's (`measured-seal`), a store started again's (`measured-started-again`) and what the seal
restates (`measured-seal-restates`), had run and printed their sequences with a seal that names in
its summary entry's `after` what it replaces. Section 8 printed R1 to R21 and R3s again with the
seal's ledger, in the compaction's family; the 45 sequences of what the seal restates and T13, T14
and T15 of a store started again were left as printed. They were run again on 2026-11-28 with the
seal writing its ledger, as `run.ps1 -SealLedger`, whose record is `recorded-seal-ledger\`, and
twice more on 2026-11-29 once the model wrote no ledger where it would name nothing (below), each
of these two runs followed by a run of `-Compaction`; the family's `RUN.md`, section "The seal's
ledger in the configurations before it", has the commands, every run's times and the comparisons.

**What ran.** Every part of `run.ps1 -Restates`, every part of `run.ps1 -Seal`, and T1 to T16, the
random histories on files and the seal's dialog of `run.ps1 -Starts`, 81 parts, each over the
histories it ran before: `crdt_model.LEDGER` on for every act and reading, and every alphabet as
it stood before the ledger (no Compact store, no ledger deleted or edited by hand). Each part is
held to its record before the ledger, line for line. Both runs printed the same outputs, and so
did the part added after them, which reads the bridges' files without the ledgers below.

**The verdicts stand**, in all four runs. Every count of every search, random part, exhaustive
alphabet and set of cells on files is its record's: no history is beyond its ideal outside the
accepted classes, no form of what the seal restates differs from the control where it did not, and
`hashes` differs from it nowhere. What moved:

| Part | What differs from the record before the ledger | Why |
| --- | --- | --- |
| the cells on files under every form, Seal again's cells, the hand sequences of what the seal restates | the names of authorities alone | the ledger is an element of the model, so an authority made after a seal takes a later number |
| Seal again's `hand` under every form | R11 and R12 with the damaged summary entry left unnamed (the control `SEAL_NAME_DAMAGED` off) serve where they stopped | the seal's ledger names every damaged summary entry it deletes, whatever the switch |
| the bridges of Seal again's alphabet and of a store started again | nothing, after the mend; in the two runs before it, 18 steps of 9,700 and 4 of 11,021 read by read.py as stopped and by the model as whole | the model's seal wrote a ledger naming nothing where it had nothing to name (below) |
| `room` of a store started again | two lines of the recorded disagreement carry the ledger's counts | the comparison holds the ledgers too |

**A ledger naming nothing.** The model's seal writes a ledger even where it names nothing, a store
whose only summary entry was deleted with no deletion record among them (`del 0 (head new) 0 ;
reseal 0`, two steps); the model holds it in force naming nothing, read.py takes a ledger with no
strings for damage and stops the store, and the product's seal writes no ledger where it names
nothing. At every step where a bridge differs such a ledger is present, and both bridges played
again with every such ledger left out of the file read.py reads, as the product would have written
it, differ at no step (`empty-ledger`, 26 readings with a ledger left out). It is inert in the model, since nothing in these alphabets deletes
or edits a ledger and it names nothing a write would delete; no vector holds one. Reported, not
fixed: the measured verdicts are the model's, whose store with that ledger reads as the product's
with none. Mended in the model on 2026-11-29: a write whose ledger would name nothing writes no
ledger, and the two steps read whole in the model and in read.py alike (`seal_ledger_runs.py
shrunk`, the family's `RUN.md`). **Run again twice after the mend**, every part prints its record
but the bridges, which differ from the model at no step, as before the ledger, and `empty-ledger`,
which finds no ledger naming nothing to leave out; 69 of the 81 parts are then the same as before
the ledger line for line, the seven bridges among them. No count, verdict, name of an authority
or vector moved elsewhere, and every part of `-Compaction`, run twice, each time after a run of
`-SealLedger`, prints `recorded-compaction\` line for line.

**The vectors as the product plays them.** `vectors.py --seal-ledger` prints every family of the
writes with the seal writing its ledger. Every sequence with no seal in it is the same bytes as
before; every sequence that changed holds Seal again, gains `ledgerRead` and `losses.ledger` in
every step and differs otherwise from the step of the seal on, in its file, summary entries and
records present; no answer differs but in the names of authorities (R15, R17, F6r).

| File | Sequences | Changed | Bytes before | Bytes |
| --- | --- | --- | --- | --- |
| `StoreWriteSealVectors.json` | 22 | all: R1 to R21 and R3s as section 8 printed them, under the seal's own names | 6,043,107 | 6,201,786 |
| `StoreWriteRestatesVectors.json` | 45 | all | 6,308,603 | 6,523,361 |
| `StoreWriteStartsVectors.json` | 16 | T13, T14, T15 | 2,333,719 | 2,352,475 |
| `StoreWriteCompactionVectors.json` | 19 | none; the 22 sequences `compaction, the seal's ledger,` taken out | 16,966,204 | 10,771,666 |

The other five families, the records and the meanings are the bytes they were; A7 of the answers,
which holds a seal, is the same bytes and gives every answer as printed when played with the seal
and the ledger on. Each `about` that changed tells of the seal's ledger and of `ledgerRead`. **So
the product has to play** R1 to R21 and R3s of the seal's family, the sequences of what the seal
restates and T13 to T15 by shape and by answer with its seal's ledger, in the place of section 11's
"R1 to R21 and R3s again with the seal's ledger".
