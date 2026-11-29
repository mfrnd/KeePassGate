# Measured: the compaction at the plugin's own write

The compaction's fourth step compacts the store by itself: every write of the plugin's own (a
pairing, a renewal, a revocation, a certificate given up, an act of the KPG tab at OK, a standing
answer to a renewal) first compacts where the store is whole and its room for the summary entry's
names is half or more taken, the compaction composed first in the same write, as Compact store held
before other acts is written; the press stays. This report measures that trigger before anything of
it is built in the product: in the model, over the files the model's writes make, and on real files.
It was run on 2026-11-29 in the family `spikes\storage\probes\store-as-a-whole\` on the branch
`spikes/storage-survival`, as `run.ps1 -Auto`, with its record in `recorded-auto\`; the family's
`RUN.md`, section "The compaction at the plugin's own write", has the commands, both runs' times and
the comparisons. Nothing ran in a window or on a phone: the files of the parts on files were made
and changed by KeePassLib 2.62 and merged by KeePassLib or `keepassxc-cli` 2.4.2, 2.6.6, 2.7.12 and
2.8.0.

**How to read it.** As `measured-compaction` reads: a copy's **ideal** is the same file had every
record it ever received arrived by a perfect transport; **every decision** is the file holding every
record any gate ever made; a file is **beyond** an ideal where it grants what the ideal does not.
**The store with no compaction** is the same history with every press left out, every press held
beside acts written as its acts, and the line off. **The line** is where a write compacts first: in
the model, a count of the summary entries the next summary entry names in its `after` (`AUTO_LINE`),
since the model holds no ceiling; on files at the plugin's ceilings, a share of the room for those
names. A **counterexample** is a history that fails a property of the compaction and is of none of
the classes `STORE.md` §639 and the evaluation's decision 9 accept.

## 1. The verdict

**The trigger holds wherever the line is put.** No history of any part is a counterexample: no write
that compacted first leaves its store stopped or a summary entry in force naming anything
(`compact-left-stopped`), no such compaction changes an answer (`compact-changed-an-answer`), no
such write reads otherwise than the compaction and the act written apart (`auto-reads-otherwise`,
C13's equality held at every write that compacted), no copy serves while a deletion record of a
summary entry or a ledger is unanswered (`ledger-unanswered-and-served`), and no copy ends beyond
its ideal outside the accepted classes. On files no cell is beyond both copies, wider than the store
with no compaction, served where it stops or stopped where it serves. Every failing history, once
shrunk, holds no write that compacted first.

**Safety does not depend on the line; room does.** The line decides only at which write a compaction
is composed, and the compaction composed there is the press's over the reading of that write: it
changes no answer and, beside the act, reads as the two written apart, which every part held at
every such write. What the line decides is how many names copies apart can bring to a merge, and so
whether the merged store has room for its next write. **At 50%, two copies that each write apart up
to just below the line meet with room for their next write, which compacts, only where the line is
measured so that twice the line fits**: measured on the next summary entry's `after` against the
longest string the plugin writes (the measure of `StoreRoom.PastHalf`), the line is 3,972 names and
two copies meet 2 names over the ceiling, a frozen store; on its content, 3,970 names and room in
every two-copy case measured; on its names against the most that fit, 3,971 names and room from a
common compaction, 1 name over where both copies compacted apart. Three copies meet over the ceiling
at every 50% measure; at 90% two copies meet over it by about 6,350 names. **The first write after a
merge that left the store with no room is a client's write answered `503 frozen`, which writes
nothing, or an operator's write at OK, which compacts first and leaves the store whole.**

## 2. The design measured

- **The trigger**: at every write of the plugin's own over a store that is whole (frozen counts as
  whole, `StoreReading.IsWhole`), where the summary entry the write would write names the line or
  more summary entries in its `after`, as `StoreRoom.Named` counts them, and the compaction has
  something to do (`CompactActs.Compact` does not refuse it with `Nothing`): Compact store first, in
  the same write, composed over the reading of the write, and the act over the store it leaves, as
  `StoreWrite.Plan` takes a compaction held first (`PendingRecords`, C13).
- **What compacts nothing**: a write that does not apply; a write over a store that is not whole, as
  the press does; Seal again, which writes its own ledger over a stopped store; Start store again,
  beside which `StoreWrite.Plan` leaves a compaction out, since the start sets aside the store it
  would compact; a save; the press itself.
- **The press stays**: Compact store held beside acts is the compaction of that write where it has
  something to compact; where the write before it compacted already, nothing is left, the press is
  left out at OK and the acts are written, as `PendingChanges` logs "nothing was left to compact at
  OK".
- **A compaction that would leave no entry holding the store key** beside the act is left out and
  the act is written alone.

## 3. What was implemented

**In the model** (`crdt_model.py`, each addition marked "ADDED (auto compaction)"; with the switch
off every output prints as before, the 21 parts named `earlier-` in section 4). `AUTO`, `AUTO_LINE`
and `AUTO_ACTS`; in `World.act`, the trigger for every act of `AUTO_ACTS`: `auto_named`, the names
the next summary entry would name, `auto_due`, and `auto_write`, the compaction and the act played
as `compact_with` plays them and written in a single write of their own, the act's elements before
the reading the summary entry restates and the ledger after it, saved where the act alone is saved;
`auto_key_refused`, the count of a compaction left out for the store key. With `AUTO`, a press held
beside acts with nothing to compact writes its acts. In `run`, `auto_check` at every write that
compacted: the properties of the press over the copy after it, the compaction written alone over the
world before it, and that world with the compaction and the act written apart held to the single
write (`seal_with_differs`).

**On files.** `probe\auto.py` plays C1 to C16 with the line on through `bridge.Bridge`, held cell by
cell to the store with no compaction, and synthesizes writes apart at the plugin's ceilings as
`compact.py ceiling` does: summary entries replaced, each with its deletion record, and a summary
entry over them. `model\auto_runs.py` holds the parts in the model; `vectors.py --auto` prints the
vectors of section 8 and `compare_auto.py` holds them.

## 4. What was run

| Part | What it is | Size |
| --- | --- | --- |
| `hand-3`, `hand-6` | C1 to C16 but C11 in the model at the line of 3 and of 6 names, every merge both ways by Synchronize, Overwrite if newer, KeePassXC and Create new IDs, each cell held to its own ideal, every decision, both copies just before and the store with no compaction; C13 beside the acts written apart | 152 cells each |
| `cells-3` | C1 to C16 but C11 on real files at the line of 3 names, every merge both ways by KeePassLib's five methods and four `keepassxc-cli` releases, held as `hand` holds them | 342 cells, 252 held to the store with no compaction |
| `merge` | copies from a common compaction that each write apart up to just below the line and meet, two and three copies at lines of 2 to 13 names, and copies that compacted apart first, in the model | 13 histories |
| `merge-files` | the same at the plugin's ceilings on real files, the line at 50% and 90% under three measures, two copies from a common compaction, two that compacted apart once, three; and pairs of writes apart at the edge of the room | 24 merges |
| `search-2`, `search-3` | the design's twelve configurations with their seeds, the line at 2, from the design's start and from the seeded compacted store | 960,000 histories |
| `compact-two`, `-three`, `-long`, `-seeded`, `-seeded-three` | the compaction's alphabet as `-Compaction` draws it, with its seeds, the line at 2 | 200,000, 100,000, 100,000, 200,000 and 100,000 histories |
| `lines-3`, `lines-5`, `lines-3-seeded-three` | the same alphabet at the lines of 3 and 5 names, and of 3 over three copies from the seeded start | 100,000, 100,000 and 50,000 histories |
| `exhaustive-4` | every sequence of 4 steps of `-Compaction`'s narrow alphabet of 38 from the seeded compacted store, the line at 2 | 2,085,136 histories |
| `bridge` | the Encoder's files of 2,000 histories with the line at 2, read by read.py and held to the model's fold | 10,262 steps |
| `earlier-<part>` | 21 parts of earlier configurations run again with the line off: `crdt_model.py full`; `compact_runs.py` `warning`, `hand`, `bridge` and `compact` two, three, long and seeded; `compact.py cells` and `ceiling` on files; the drop's `product`, `d3` and `d3-shrunk`; `store_runs.py scenarios` and `section6`; `answer_runs.py hand`; `seal_runs.py hand` and `bridge`; `restart_runs.py hand` and `bridge hand`; `restates_runs.py hand` | each printed its record line for line |

The line at 2 compacts at every write with something to compact: from a store whose summary entry
names nothing, the second write compacts. The seeded start is built with the line off, as
`-Compaction` built it, and every history from it is played with the line on. Everything ran twice,
under an ordinary user token; both runs printed the same outputs (`RUN.md`).

## 5. Copies that write apart and meet

**What a merged copy names.** Each copy brings the summary entries it wrote since its last
compaction and that compaction's summary entry; the common summary entry is named once where no copy
compacted apart. A copy writes up to just below the line, each write taken where its next summary
entry names fewer than the line, so it stops with its next summary entry naming the line L. So k
copies from a common compaction meet naming k(L - 1) + 1, and k copies that each compacted apart
once meet naming kL: in the model, at lines of 2 to 13, two copies meet naming 2L - 1 and three 3L -
2, and with the line at 3, two copies that compacted apart meet naming 6 and three naming 9.
**However far apart the copies write, the line bounds each copy's share, so the merged store never
names more than kL.** In every history of the model the first write after the merge compacted first
and left its summary entry naming nothing; the model holds no ceiling, so it never meets a store
with no room.

**At the ceilings, on files.** A summary entry fits where its content is at most 262,144 characters,
so it names at most 7,941 summary entries once its height has four digits. The line at a share of
that room:

| Share | Its `after` against the longest string (`StoreRoom.PastHalf`) | Its content against the longest string | Its names against the most that fit |
| --- | --- | --- | --- |
| 50% | 3,972 names | 3,970 names | 3,971 names |
| 90% | 7,150 names | 7,148 names | 7,147 names |

What the merged copy's next summary entry names, and whether it fits (7,941 at most):

| Line | Two copies from a common compaction | Two copies, each compacted apart once | Three copies from a common compaction |
| --- | --- | --- | --- |
| 50%, `after`, 3,972 | 7,943, no room, 2 over | 7,944, no room, 3 over | 11,914, no room |
| 50%, content, 3,970 | 7,939, room | 7,940, room | 11,908, no room |
| 50%, names, 3,971 | 7,941, room | 7,942, no room, 1 over | 11,911, no room |
| 90%, `after`, 7,150 | 14,299, no room, 6,358 over | 14,300, no room | 21,448, no room |
| 90%, content, 7,148 | 14,295, no room | 14,296, no room | 21,442, no room |
| 90%, names, 7,147 | 14,293, no room | 14,294, no room | 21,439, no room |

**The first write after the merge.** Where the merged file has room, a pairing applies and compacts
first, and the store's next summary entry then names 2. Where it has none, read.py stops the file
and the product reads it frozen (`b976899a`): a pairing is answered `503 frozen` and writes nothing,
as every client's write is, and an operator's write at OK (a name added) compacts first, after which
the file reads whole, its next summary entry naming 1 and a single ledger in force. **So a store
merged past its room waits for the operator's next act on the tab, or the press, and serves every
read meanwhile.**

**How far apart two copies can write.** From a common compaction, copy 0 writing a and copy 1
writing c apart, the merged next summary entry names a + c + 1: on files 3,970 and 3,970 meet with
room, 3,970 and 3,971 do not; 7,149 and 791 meet with room, 7,149 and 792 do not. **The merged store
has room while the two copies' writes since their last compactions number 7,940 or fewer.** Each
copy stops at L - 1 writes since its last compaction, so at a line of 3,970 names two copies always
meet with room, at 3,971 they do only where at most one of them compacted apart, at 3,972 they meet
2 over; at 90%, two copies meet with no room once their writes apart pass 7,940 together, about
3,971 each.

## 6. The sequences, with the line on

C1 to C16 of `measured-compaction`, played with every write of the plugin's own compacting first:

| Part | Writes that compacted first, before the merges | Cells | Beyond their own ideal | Of them outside the accepted classes | Held to the store with no compaction | Wider, or served where it stops |
| --- | --- | --- | --- | --- | --- | --- |
| `hand-3`, the model, line 3 | 82 | 152 | 4, §639 rows 2 and 3 | 0 | 112 | 0 |
| `hand-6`, the model, line 6 | 39 | 152 | 4, §639 rows 2 and 3 | 0 | 112 | 0 |
| `cells-3`, files, line 3 | 82 | 342 | 14, §639 rows 2 and 3 | 0 | 252 | 0, and none stopped where it serves |

The cells beyond their own ideal are C3 and C3s merged into copy 0 by the methods that carry no
deletion record, as with the press alone; in the model, seven imports by Create new IDs into a copy
that stays stale are wider than every decision and within their own ideal (§640). On files no cell
is beyond both copies just before it, and the file and the model disagree at the two steps of C15
they disagreed at before (the model merges Overwrite existing and Keep existing as Overwrite if
newer). With the line at 3, most presses of C1 to C16 have nothing left to compact, since a write
before them compacted: C2's two presses apart do not apply, C12's first two do not and its third
does, and C13's press beside a revocation and Recreate writes its acts. **C13's equality holds with
the line on**: the press, the revocation and Recreate in a single write read as the same acts
written apart, but for the summary entries, at both lines; and at every write that compacted first
in every part, the single write reads as the compaction and the act written apart.

## 7. The searches

| Part | Histories with a write that compacted first | Failing, by class |
| --- | --- | --- |
| `compact-two` | 60,740 | `safety` 33: decision 9 25, rows 2 and 3 7, row 4 1; `one-loss` 5, rows 2 and 3; `sealed-after-a-loss` 1, row 5 |
| `compact-three` | 25,890 | `safety` 5: decision 9 3, rows 2 and 3 1, a store started again whose new key's carrier was deleted 1 |
| `compact-long` | 45,405 | `safety` 50: decision 9 36, rows 2 and 3 12, row 3 1, row 4 1; `one-loss` 9: rows 2 and 3 7, row 3 1, row 4 1 |
| `compact-seeded` | 57,193 | `safety` 34: decision 9 27, rows 2 and 3 7; `one-loss` 5, rows 2 and 3; `sealed-after-a-loss` 1, row 5 |
| `compact-seeded-three` | 24,996 | `safety` 6, decision 9 |
| `lines-3` | 8,070 | `safety` 23: decision 9 13, rows 2 and 3 10; `one-loss` 5, rows 2 and 3; `sealed-after-a-loss` 2, row 5 |
| `lines-5` | 237 | `safety` 7, decision 9; `sealed-after-a-loss` 1, row 5 |
| `lines-3-seeded-three` | 2,385 | `safety` 3: decision 9 2, rows 2 and 3 1 |
| `search-2`, `search-3`, each start | 168,637 together | the classes of `measured-started-again`: decision 9, rows 2 and 3, row 4, a whole file written over another (row 1), and the new key's carrier and the stop deleted by hand beside a start |
| `exhaustive-4` | 96,271 | `safety` 32 and `one-loss` 8, rows 2 and 3 and row 3, the counts and first shortest histories of `-Compaction`'s |

**No failing history holds a write that compacted first**: the 148 histories the random parts and
the searches printed once shrunk, replayed with the line on, compact at no write, and the 128 of
them that the replay reproduces fail the same property with the line off.

**A compaction and every deletion record cleared**: 6,895, 3,303, 6,384, 7,085 and 3,314 histories
of the five random parts, 2,881, 2,620 and 1,339 of the lines, 72,765 sequences of the exhaustive
part and every count of the searches, each with a compaction, pressed or written first, and every
deletion record cleared, were played again with no compaction at all; **no copy was wider with the
ledger than without it.** The first run held them to `compact_runs.py`'s check, which leaves a press
held beside acts out together with its acts; with the line on, such a press writes its acts where it
has nothing to compact, so that check compared two different histories, and it counted two copies
wider (compact-two 113,684 and compact-seeded 31,436). Replayed with every press written as its acts
and the line off, both copies are beyond their own ideal in the same way, of the classes their
histories were counted in. The check was mended to that control and every part was run again.

**A compaction left out for the store key**: in 82 histories of the random parts and the lines and 6
of the searches. In 68 of the first and all 6 of the second, the act alone leaves no entry holding
the key either, the model's write, which the product refuses (decision 9). In the other 14, the
shortest of each part shrunk to Create after the authority or its retirement was deleted by hand and
a merge by KeePassXC: the compaction alone would leave no key and Create's own authority keeps it;
the model, which plays the compaction first, writes Create alone, and the product's plan, which
holds the key over the whole write, may take both.

**The ledger lost and sealed over**: a seal over a copy whose ledger was lost in 15, 4, 29, 308, 84,
2, 3 and 46 histories of the random parts and lines, and 16,982 sequences of the exhaustive part; in
none did the copy end beyond its ideal for it.

**The bridge.** 10,262 files read by read.py with the line at 2 gave the model's state, authority,
admissions, ledgers in force and names at every step.

## 8. The vectors

`vectors.py --auto` prints every file `--seal-ledger` prints and adds the family `auto`, a file of
its own, `StoreWriteAutoVectors.json`.

| File | Held today | Printed |
| --- | --- | --- |
| `StoreRecordVectors.json`, `StoreMeaningVectors.json` | as `recorded-compaction\vectors\` | the same bytes but the line ends, and the same as `tests\Shared` at `b976899a` |
| `StoreWrite<Family>Vectors.json`, the nine families | as `recorded-seal-ledger\vectors\` and `recorded-families\vectors\` | the same bytes but the line ends, and the same as `tests\Shared` at `b976899a` |
| `StoreWriteAutoVectors.json` | none | 6 sequences, 598,588 bytes; its `about` opens with the text every family's opens with and adds 1,361 characters |

**Nothing held today changed**, checked by `compare_auto.py vectors`. Each sequence holds
`autoLine`, its line in names, and each step adds `namedBefore`, how many summary entries the
summary entry a write over the copy's store before the step would write names in its `after` (null
where that store is not whole), and `compactedFirst`:

| Sequence | Line | What it holds |
| --- | --- | --- |
| U1 | 3 | a name added and removed, then the pairing at the line compacts first; a name added and removed, then the revocation at the line compacts first |
| U2 | 2 | a pairing, then a renewal that compacts first, a refusal of renewals that does not, a rule that does |
| U3 | 3 | two copies each writing apart up to just below the line, Synchronize naming 5, the pairing after it compacts first |
| U4 | 2 | a summary entry deleted by hand stops the store; a pairing does not apply and compacts nothing; Seal again; a name, then its removal past the line compacts first |
| U5 | 3 | Compact store held beside a revocation and Recreate with the store past the line: the press is the compaction of that write, no second compaction |
| U6 | 2 | the removal of a name compacts first; Compact store held beside a name has nothing left to compact, and the name is written |

## 9. What the product needs

- **The line from a single constant, measured so that two copies at the line meet with room**:
  `StoreRoom.Named` at or above half of the most names a summary entry holds and still fits (7,941),
  rounded down, 3,970, which is also where the next summary entry's content reaches half of the
  longest string; at that line two copies meet with room however far apart they wrote. The line of
  `StoreRoom.PastHalf`, the `after` against the longest string, is 3,972, and two copies at it meet
  frozen (section 5). Three copies meet frozen at every 50% line.
- **The trigger at every write of the plugin's own**, over a store that `IsWhole` (a frozen store
  among them), where `StoreRoom.Named` reaches the line and `CompactActs.Compact` has something to
  compact: the compaction composed over the write's own reading and placed first in the acts
  `StoreWrite.Plan` takes, as `PendingRecords` places a held compaction; never beside Seal again or
  Start store again; a held press with nothing left to compact left out and the acts written.
- **The vectors**: the family `auto` of `StoreWriteAutoVectors.json` by shape and by answer, with
  the trigger's line taken from each sequence's `autoLine` and `namedBefore` held to
  `StoreRoom.Named` before each step; the trigger has to take its line as a value its callers pass,
  the constant in the product, so that its tests can play the model's small lines.
- **The frozen store**: a store merged past its room is frozen, and a client's write there is
  answered `503 frozen` before any write; with the trigger, the next act at OK compacts it. Whether
  a client's write over a frozen store should compact first instead, which would fit wherever the
  items have room, is a design question this measurement leaves open: the model compacts there and
  is safe, and the gate as built answers first.
- **A compaction left out for the store key**: where the compaction beside the act would leave no
  entry holding the key, the act alone is written, or refused where it alone leaves none.

## 10. What was not run, and why

- **The drop and the versions' lists**: the drop as planned is not built (`measured-drop`), and the
  versions' lists are measured apart.
- **A ceiling in the model**: the model holds none, so its line is a count of names and its merged
  stores never lack room; the room is measured on files with synthesized writes, which replace
  summary entries alone and add no items.
- **The items' measure**: the compaction gives no item back, so the trigger is measured on the names
  alone; the line shown on the page for items is not measured here.
- **Three copies on files beyond the merge**, **a merge apart from Synchronize at the ceilings**,
  **the slow key derivation**, **a phone**, **the page, the dialog and the line's text in a
  window**, and **the product**.
