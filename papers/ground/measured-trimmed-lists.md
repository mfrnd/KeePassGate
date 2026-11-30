# Measured: the versions' lists trimmed by the ledger

A version of a rule or of a standing answer names in `after` every version of its object it
replaces, and every later version carries that list on, so the list grows by 33 characters at every
edit of its row and at every renewal by a write above, for good (`STORE.md` §617, §643). The
compaction's plan, section 2.4, takes that growth away with the ledger of replaced entries: the
ledger names every version a write of the plugin's own replaced, a write composes a version's
`after` less what a ledger in force names, a deletion record under the tag of `version` that a
ledger names is answered, and `StoreReplaced` counts a ledger's names as named; nothing is rewritten
at a compaction, so a version is written short when its row is edited or a write above renews it.
Its cost, and the reason it is a step of its own (the plan's question 5): once the ledger names
versions, the ledger's loss leaves a deletion record nothing answers at the place of every trimmed
version, and every such object refuses until the seal's row takes them as the plugin's own. This
report measures that design before anything of it is built in the product, on the model as the
product on `master` (`20429a1d`) builds it: the ledger, the statements carried with the record
staying, and the compaction at the plugin's own write. It was run on 2026-11-30 in the family
`spikes\storage\probes\store-as-a-whole\` on the branch `spikes/storage-survival`, as `run.ps1
-Trim`, with its record in `recorded-trim\`; the family's `RUN.md`, section "The versions' lists
trimmed", has the commands, both runs' times and the comparisons. Nothing ran in a window or on a
phone: the files of the parts on files were made and changed by KeePassLib 2.62 and merged by
KeePassLib or `keepassxc-cli` 2.4.2, 2.6.6, 2.7.12 and 2.8.0.

**How to read it.** Every history is played in three worlds over the same acts: **trim**, the lists
trimmed; **untrimmed**, the same compactions with the ledger naming summary entries and statements
alone, the store on `master`; and **plain**, **the store with no compaction**, every press left out,
a press beside acts written as its acts and no compaction at the plugin's own write. A copy is
**wider** than another where it serves a capability the other does not, served answers only. A
widening of the trim world over the plain world is **its own** where the untrimmed world does not
serve the same beyond the plain world at the same step, and otherwise belongs to the compaction as
built and was measured before (`measured-carry` 15, answer 4's class among it). A copy's **ideal**
is the same file had every record it ever received arrived by a perfect transport; for the trimmed
lists the ideal reads every ledger the copy received, less what a seal took as the plugin's own
(section 3). A **counterexample** is a history whose trim world is wider than the plain world by its
own widening with no ledger deleted or edited by hand, wider than the exact reading of its own file,
or failing a property of the compaction.

## 1. The verdict

**No counterexample.** In no history of any part, with no ledger deleted or edited by hand, is a
copy with the lists trimmed wider than the store with no compaction, wider than the exact reading of
its own file, or served while a deletion record of a summary entry or a ledger is unanswered, and no
press of Compact store changes an answer; the design's twelve configurations with the lists trimmed
fail only in the classes they failed in with the lists untrimmed. On files, L1 to L4 by KeePassLib's
five methods and four `keepassxc-cli` releases both ways agree with the model in the read at every
step and entry by entry but at a single import, and no cell is wider than the store with no
compaction outside the ledger's loss.

**Section 14 measures the seal in the form that writes the refusals**, and holds a history this
verdict did not draw: with no ledger by hand, a copy with the lists trimmed served where the store
with no compaction stops, within its own ideal (section 14.6).

**The ledger's loss costs more than question 5 names.** The plan named the class as rules that
refuse until the seal's row takes their deletion records as the plugin's own. Measured, it has three
parts:

- **While the ledger is lost**, every object whose versions were trimmed refuses, and with two names
  whose tags meet, the other name's row at the same place as well (L2: 4 objects). That is the
  plan's class, fail closed.
- **The seal over a lost ledger takes every unanswered deletion record of a version**, and the file
  cannot tell a trimmed name from a version lost by hand. Where a narrowing was lost as well (its
  version and the summary entry restating it deleted for good), the seal takes it as replaced and
  the row grants what the lost version took away: **wider than the store with no compaction and
  beyond the copy's own ideal** (L2d, in the model and in 17 of 18 cells on files). In the searches
  the seal over a lost ledger widened 19 histories, none beyond the copy's own ideal, the shortest
  of each part over a lost version whose content no file held (`lose`); with the seal's control,
  which writes the refusals as with the lists untrimmed, none. The class is §639 row 5's shape (a
  decision lost with its summary entry, reached by a second deletion) extended from summary entries
  to rules, and it gives access away, which the ledger's loss with the lists untrimmed never does.
- **A ledger deleted with no deletion record**, as a script deletes, is told lost by nothing, so the
  seal writes a refusal for every trimmed object and those rules refuse after it, until the operator
  sets each again (L2s: 4 objects, narrower in 17 of 18 cells on files). With the lists untrimmed
  the same deletion costs no rule.

**The gain is what an OK above versions rewrites.** Over 2,000 versions naming 400,000 renewals the
versions and the items restating them hold 27.1 MB of strings, every name rewritten at each OK
above; after the renewal that trims them, 0.86 MB, while the ledger holds the 400,000 names once in
13.2 MB. Over 9,000 versions naming 360,000 renewals, 27.0 MB against 3.9 MB, the ledger 11.9 MB. In
the growth run after 10,000 writes the longest version names 23 against 332. The deletion records
stay, and a hold still passes over each of them, answered by the ledger's names in the place of the
lists.

## 2. The design measured

- **The ledger names versions** (the plan's 4.1 item 5): every ledger a compaction or a seal writes
  names, beside what it names already, every version that a version present or restated by a summary
  entry in force names in `after`.
- **The reading**: a deletion record under the tag of `version` that a ledger in force names is
  answered for every object it tells of, as where a version in force of any of those objects names
  it in `after` (§617); a version present or restated whose identifier a ledger in force names is
  out of force wherever versions are read, as a summary entry a ledger names is (§623).
- **The write**: every version an act writes names in `after` only what no ledger in force names in
  the act's reading (a row set, taken off or settled, the switch, a single version removed, the
  renewals of the write above, an answer to a renewal, Seal again's refusals). `lost` is untouched.
  Nothing is rewritten at a compaction.
- **Something to compact**: a compaction has something to do while a version names in `after` what
  no ledger in force names.
- **The seal over a lost ledger** (the plan's 2.5): where a ledger was told lost by a deletion
  record or by damage, Seal again takes every deletion record of a version that nothing answers as
  the plugin's own, its ledger naming them, and writes no refusal for an object that refuses for
  those alone. The control, `TRIM_SEAL refuse`, writes the refusals as with the lists untrimmed.

## 3. What was implemented

**In the model** (`crdt_model.py`, each addition marked "ADDED (trimmed lists)"; with the switch off
every output prints as before, the six parts named `earlier-` in section 4). `TRIM` and `TRIM_SEAL`.
In `fold`, `vrep`, the names of the ledgers in force, added to every list a deletion record of a
version is answered by (`deadall`, `judge_dels`, the stop for a version no summary entry restates),
and every version it names taken out of the versions read; `act` sets `trim_names` from the act's
reading and `mk` writes a version's `after` less them; `ledger_names` names `version_names`;
`compact_gives` has something to do while a version names what no ledger names; `seal_write` takes
the lost versions over a lost ledger. **The oracle**: a ledger the seal writes over a lost ledger
keeps the names it took in its data as `taken`, written to no file, and the ideal reads every ledger
the copy received less those names, so that a lost version the seal took is not counted as replaced
in the ideal; without it the ideal would follow the seal and the class of section 6 would not show.

**On files.** `read.py` with `TRIM` reads as the product would: the ledgers' names answer a deletion
record of a version and take a version present out of force, and the seal's row for a lost ledger
counts `versionsTakenAsOwn` and `objectsRefusing`; its ledger answer holds `versionAfter`, the most
identifiers a version in force names. `store.py` needed nothing: a ledger's names are identifiers
whatever their kind. `model\trim_runs.py` plays the three worlds, `probe\trim.py` the parts on
files, `vectors.py --trim` and `compare_trim.py` the vectors, and `auto_runs.py` takes `TRIM` from
the environment for the design's configurations.

## 4. What was run

| Part | What it is | Size |
| --- | --- | --- |
| `hand` | L1 to L4 in the model, two copies, the profiles `pf`, p and q, p and q two names whose tags meet; each step in the three worlds; L1 with 400 edits and 400 renewals; then every merge both ways by Synchronize, Overwrite if newer, KeePassXC and Create new IDs and a pairing | 9 sequences, 72 cells |
| `search-<c>-<n>` | `measured-lost-settled`'s alphabets, `two`, `three` (a group between the root and N), `zero` (a name whose tag is 0 and the object with no slash), `hand` (a person's deletions) and `long` (8 to 16 steps), over two and three copies, with Compact store, the press beside a row, the ledger deleted with a deletion record and with none and edited, the seal's dialog, Seal again and every deletion record cleared, and the compaction at the plugin's own write at the line of 2 names | 10 parts, 20,000 histories each |
| `control-<c>-<n>` | `hand` and `long` over two and three copies again with `TRIM_SEAL refuse` | 4 parts, 20,000 each |
| `design-2`, `design-3` | the design's twelve configurations from the design's start and from the seeded compacted store, with `TRIM` and the items trigger at 3, the line at 2, as `-Items` runs them | 960,000 histories |
| `bridge-hand`, `bridge-three` | the Encoder's files of 2,000 histories each, trimmed and untrimmed, read by read.py and held to the model's fold | 49,310 steps |
| `cells` | L1 to L4 on real files, L1 with 20 edits and 20 renewals, each in the three worlds, every merge both ways by KeePassLib's five methods and four `keepassxc-cli` releases, then a pairing | 9 sequences, 162 cells in each world |
| `growth-trim`, `growth-untrimmed` | the growth run of `b-growth` with a compaction every 500 writes to 10,000 writes, on real files | 2 runs |
| `big` | stores of 2,000 and 9,000 versions naming 400,000 and 360,000 renewals, composed and read from a dump | 4 stores, 3 states |
| `earlier-<part>` | six earlier parts with `TRIM` unset: `lost_runs.py hand`, `compact_runs.py hand`, `auto_runs.py hand 3` and `bridge`, `carry_runs.py hand` and `d3` | each printed its record line for line |

Everything ran twice under an ordinary user token, with the same outputs (`RUN.md`).

## 5. L1 to L4

| Sequence | What it holds | The trim world, against the untrimmed and the plain worlds |
| --- | --- | --- |
| L1 | q's row at N edited 400 times; p's row at N taken off and renewed 400 times by the write above as the root's row of p widened and narrowed; compacted; one more edit and one more write above; copy 1 from before holding the replaced versions merged both ways | the newest versions of q, p and the root's row of p name 1 identifier each, the version each replaces, against 401 and 402 untrimmed; every step equal; in every cell equal, the replaced versions a stale copy brings back out of force by the ledger |
| L2 | L1, the ledger deleted for good with a deletion record, the seal's dialog, Seal again | while the ledger is lost N/p, N/q, root/p and root/q refuse (with the lists untrimmed nothing refuses), and the store is stopped in both; the seal takes 2,402 deletion records of versions as the plugin's own; after it, every node and profile as just before the ledger went; every cell equal |
| L2e | L1, the ledger edited past the history limit | as L2 |
| L2s | L1, the ledger deleted with no deletion record | the seal is told of no lost ledger and writes a refusal for the 4 objects, which grant nothing after it where they granted before; narrower in every cell |
| L2d | L1, p's row at N emptied, that version and the summary entry restating it and the ledger deleted for good, each with a deletion record, Seal again | the seal takes the lost empty rule with the rest: N gives p read and write, and q read, where the untrimmed and plain worlds give neither; **beyond its own ideal**, in every cell |
| L3 | a loss at the place of p and q (tags meet); p set again, settling it in `lost`; p edited, compacted, edited | the trimmed version carries `lost` on and the ledger does not name it; q refuses until set, as untrimmed; equal throughout |
| L4 | p's row trimmed; q's newest version deleted by hand while a summary entry restates it, copy 1's replaced version of q brought back beside its deletion record | q's text held, nothing refuses; the deletion records of p's trimmed versions refuse neither row; equal throughout |
| L4l | p's row trimmed; a loss at q's place, which is p's | both refuse, as untrimmed; p settles it and q refuses alone; equal throughout |
| L4h | p's row trimmed; q's newest version and its summary entry deleted for good; Seal again with the ledger in force | the seal writes the refusals the lost version calls for, for p and q as untrimmed, and takes none of p's trimmed versions; equal throughout |

**L2's control** is the untrimmed world of the same history: the ledger naming summary entries
alone, its loss stops the store and no rule refuses, and the seal lifts it with every rule as
before. Every step of every sequence is held: no counterexample, and the class of section 6 in L2d
alone.

## 6. The ledger's loss, the class question 5 asks about

**Before the seal.** A ledger lost by its deletion record or by damage stops the store, as it does
with the lists untrimmed (answer 4), and every object whose replaced versions only the ledger named
refuses, with every object of a name whose tag meets theirs. In L2, 4 objects of 2 names at 2 nodes,
2,402 deletion records unanswered.

**After the seal, as designed.** The seal takes every unanswered deletion record of a version as the
plugin's own. Where nothing but the ledger was lost, every object answers as before the loss (L2,
L2e; in the searches, 27 seals over a lost ledger, each held). Where a version was lost besides, its
deletion record is taken as well, and the file cannot tell it from a trimmed name: the seal gives
access the lost version took away. **Counted**:

| | The seal as designed | The control, refusals written |
| --- | --- | --- |
| histories of `long` over two and three copies wider than the store with no compaction after a seal over a lost ledger, by the trimmed lists' own widening | 13 and 2 | 0 and 0 |
| the same in `zero` over two and three copies | 2 and 2 | not run |
| L2d in the model, and its cells on files | wider, beyond its own ideal, in 8 of 8 and 17 of 18 (Create new IDs into the copy from before stays stale) | not run |
| every object answering as before the loss after a seal where only the ledger was lost (L2, L2e) | yes | no: every trimmed object refuses, as an empty rule, until set again |

No widening the searches drew of this class is beyond its copy's own ideal, and the shortest of each
part holds a version lost whose content no file held (`lose`), which the ideal never received; L2d's
version was deleted by hand, and the copy ends beyond its ideal. Its shortest drawn: `lose 1 sw:N ;
row 1 root q rw ; compact 1 ; del 1 (led) 1 ; reseal 1`, where N's switch refused for its lost
version and gives every profile what arrives after the seal.

**With no deletion record.** A ledger deleted with none is told lost by nothing unless an earlier
ledger it folded left a deletion record, so the seal writes refusals for every trimmed object (L2s),
fail closed: the rules refuse until the operator sets each again.

**Widenings without a seal.** Seven histories (`hand`, `long`, `zero`) are wider than the store with
no compaction with the ledger deleted or edited by hand and no seal, the untrimmed world not: in
each the copy whose ledger was lost is stopped and refuses a write the store with no compaction
makes, and the other copy takes the older rule from it, answer 4's class; the untrimmed world does
not reach it because its compaction comes later, the lists trimmed giving the compaction something
to do sooner. None is beyond its copy's own ideal, and the control, where it ran, counts the same.

## 7. The searches

| Search, 20,000 histories each | Over two copies | Over three copies |
| --- | --- | --- |
| `two`: wider by its own widening, no ledger by hand; a ledger by hand, unsealed; sealed | 0; 0; 0 | 0; 0; 0 |
| `three` | 0; 0; 0 | 0; 0; 0 |
| `zero` | 0; 0; 2 | 0; 1; 2 |
| `hand` | 0; 1; 0 | 0; 1; 0 |
| `long` | 0; 1; 13 | 0; 3; 2 |
| seals over a lost ledger: `two`, `three`, `zero`, `hand`, `long` | 1, 0, 3, 0, 17 | 0, 0, 3, 0, 3 |
| the control, `hand` and `long`: sealed widenings | 0 and 0 | 0 and 0 |

Wider than the exact reading of its own file, served with a deletion record of a summary entry or a
ledger unanswered, a press of Compact store changing an answer, beyond its own ideal: never, in any
search. Wider than the store with no compaction as the untrimmed world is as well, answer 4's class
and the classes measured before: 46 in `long` over two copies, 24 over three, and 7 or fewer in each
of the others, each with the ledger deleted or edited by hand. Narrower than the store with no
compaction with no ledger by hand: 2 histories of `hand` over two copies, a summary entry deleted by
hand with no deletion record, as untrimmed.

**The design's twelve configurations** with the lists trimmed (`design-2`, `design-3`): every
failing history, played again with the lists untrimmed, fails the same: decision 9, §639 rows 1 to
3, a store started again whose carrier and stop were deleted by hand, a store raised to a later
format or split, a carried statement lost with the ledger by hand (answers 4 and 11), and the
ledger lost by hand and sealed over (answer 4). None is of the trimmed lists. The classes and their
shortest histories are those of `recorded-items\search-2.txt` and `search-3.txt`, every property
that ends a history counted as there; of the counts that end none, three are higher by one (a copy
served where the store with no compaction stops, twice, and narrower than it, once), and seals over
a lost ledger that take versions are counted besides.

**The bridge**: 24,662 steps of trimmed files and 24,648 untrimmed, read by read.py and held to the
model's fold, the ledgers' names and the longest `after` among it: none differs.

## 8. On files

`cells`: L1 to L4 on two real databases in each world, every merge both ways by KeePassLib's five
methods and four `keepassxc-cli` releases, then a pairing, 18 cells a sequence.

| Sequence | The trim world against the untrimmed and the plain worlds |
| --- | --- |
| L1, L2, L2e, L3, L4, L4l, L4h | equal in 18 of 18 cells each |
| L2s | narrower in 17 of 18, the trimmed rules refusing after the seal; equal in Create new IDs into the copy from before, which stays stale |
| L2d | wider in 17 of 18, the seal taking the lost narrowing; equal in Create new IDs into the copy from before |

The file and the model agree at every step of every world but a single cell: in L4, Create new IDs
into copy 0 with the lists trimmed, three entries the model holds the file does not, the read the
same.

## 9. The gain

**The shapes of `STORE.md` §643**, composed and read from a dump (sizes of the strings; read.py's
read in Python, median of 5 after a first, as run 1 timed it beside the other parts, no figure for
the product):

| Store | Versions' strings | Summary entry | The ledger | Longest `after` | read.py |
| --- | --- | --- | --- | --- | --- |
| 2,000 versions, 400,000 renewals, before a compaction | 13,642,222 bytes | 13,486,343 | none | 200 | 2.0 s |
| after Compact store | 13,642,222 | 13,486,311 | 13,200,672 | 200 | 2.3 s |
| after the renewal that trims them | 510,222 | 354,343 | 13,200,672 | 1 | 1.9 s |
| after the same renewal untrimmed | 13,710,222 | 13,554,343 | 222 | 201 | 2.1 s |
| 9,000 versions, 360,000 renewals, before a compaction | 13,869,222 | 13,167,343 | none | 40 | 2.2 s |
| after Compact store | 13,869,222 | 13,167,311 | 11,880,627 | 40 | 2.5 s |
| after the renewal that trims them | 2,295,222 | 1,593,343 | 11,880,627 | 1 | 2.4 s |
| after the same renewal untrimmed | 14,175,222 | 13,473,343 | 222 | 41 | 2.3 s |

What an OK above those versions reads, checks, composes and writes again is the versions and their
items: with the lists trimmed 0.86 MB and 3.9 MB, untrimmed 27.3 MB and 27.6 MB, so the OK's
per-renewal cost of §643 (3.2 microseconds a renewal above 2,000 versions, 4.7 above 9,000) has
nothing left to grow on; the ledger is written once at each compaction. A hold still passes over
every deletion record, about 0.25 microseconds a renewal in the product as measured, each answered
by the ledger's names, which the reading keeps with their checked form (§620); read.py reads the
trimmed store in about the time it reads the untrimmed. **The product's own times**, the hold and
the OK of `StoreReadingCostTests` (plan 4.4), are owed to the pull request that builds it.

**The growth run** (`b-growth`, one gate, 10 clients, 5 names, 20 ruled nodes, a compaction every
500 writes, on real files):

| After | Longest version `after`, trimmed and untrimmed | Versions' strings | Summary entry | The ledger | Strings of the store |
| --- | --- | --- | --- | --- | --- |
| 1,000 writes | 25, 37 | 35,568, 45,732 bytes | 43,566, 53,730 | 60,744 (1,836 names), 37,380 (1,128) | 183,992, 180,956 |
| 10,000 writes | 23, 332 | 210,366, 404,208 | 311,727, 505,569 | 602,292 (18,246), 365,706 (11,077) | 1,537,250, 1,688,348 |

The lists trimmed stay below the edits since the last compaction; untrimmed they grow with every
edit for good, and a version reaches the plugin's ceiling of 262,144 characters at about 7,940
names.

## 10. The vectors

`vectors.py --trim` prints every file the product reads today the same bytes as the records and as
`tests\Shared` at `20429a1d`, line ends aside (13 files), checked by `compare_trim.py vectors`, and
adds `StoreTrimVectors.json`, a family file of its own, about 5.1 MB, into `recorded-trim\vectors\`
and no product tree: L1, L2, L2d, L2e, L2s, L3, L4, L4h and L4l played by the model with the lists
trimmed (L1 to L2e with 8 edits and 8 renewals), each step with read.py's answer, `ledgerRead` with
`versionAfter` and the seal's row with `versionsTakenAsOwn` and `objectsRefusing`. The check: after
each first compaction no version in copy 0 names more than 2; L2's seal takes deletion records of
versions and L2s's none; every sequence ends whole.

## 11. Where the model sharpens the plan

1. **A version a ledger names is out of force wherever versions are read**, not only answered as a
   deletion record: without it a replaced version a stale copy brings back by a merge with no
   deletion record would stand beside the newest, where with the lists untrimmed the newest names it
   (reasoning; the model holds the rule, and L1's cells by KeePassXC into the copy from before end
   equal with it). 2.4's text has the deletion record alone.
2. **"Nothing to do" gains the versions**: a compaction has something to do while a version names
   what no ledger names, or the lists are never moved. It moves compactions earlier than with the
   lists untrimmed, which changes no answer but where answer 4's class lands (section 6).
3. **The seal's row over a lost ledger is wider than fail closed.** Question 5 names the cost as
   rules refusing until the seal; the seal as designed then gives back a narrowing lost beside the
   ledger, beyond the copy's ideal (L2d). The two forms measured: take the deletion records (as
   designed: every object answers as before, a lost narrowing included), or write the refusals (the
   control: never wider, every trimmed object refusing after the seal until set again).
4. **A ledger deleted with no deletion record has no row** (`measured-compaction` 9 item 5), so the
   seal writes refusals for every trimmed object (L2s): with the lists untrimmed that deletion costs
   no rule.
5. **The seal's row has two counts**, the deletion records of versions taken and the objects
   refusing, and the dialog's sentences have to cover a rule lost by hand being taken with them.
6. **`lost` stays as it is**: the ledger names `after`'s identifiers and never `lost`'s, so a loss
   settled for a single name stays settled for it alone (L3).

**Pull request 4's commits** hold: commit 1 (the reading) gains the out-of-force rule of item 1 and
the seal's row of item 5; commit 2 (the composition) gains item 2 and the seal's form of item 3,
whichever the maintainer takes; commit 3 owes `StoreReadingCostTests`.

## 12. What the product needs

- **A decision on section 6** before building: the class gives access away where a version was lost
  beside the ledger, so either it is accepted as §639 row 5's shape for rules, with the documents
  stating that a seal over a lost ledger can restore what a narrowing lost by hand took away, or the
  seal writes refusals and every trimmed rule waits for the operator.
- `StoreInForce`: `Replaced` answering a deletion record under the tag of `version`, and a version
  whose identifier a ledger in force names out of force in every reading of versions, the standing
  versions the grant editor shows among them; `StoreReplaced` counting a ledger's names as named.
- `RuleActs`, `RenewalActs`, `SealActs`: `after` less the ledgers' names of the write's reading.
- `CompactActs`: the ledger naming every version a version present or restated names in `after`, and
  something to do while a version names what no ledger names; `SealActs` over a lost ledger in the
  form decided, with the row's counts.
- Tests from `StoreTrimVectors.json`, `StoreCompactionMergeTests` playing L1, L2, L2d and L2s by
  each of KeePass's five methods both ways, and `StoreReadingCostTests` of plan 4.4 against §643's
  figures.

## 13. What was not run, and why

- **The product**: nothing of it is built; the hold and the OK in C# are owed to its pull request.
- **A seal over a lost ledger in `hand`'s search**: drawn in no history of that alphabet; L2d holds
  the version deleted by hand.
- **The seal's control on files**, and on `two`, `three` and `zero`.
- **L1 on files with 400 edits**: 20 on files, 400 in the model; the vectors hold 8.
- **A deletion record landing under an open dialog**, three copies on files, a phone, the slow key
  derivation, and a merge program outside KeePassLib and `keepassxc-cli`.

## 14. The seal writing the refusals

Answer 16 asks for the seal over a lost ledger in the form that writes refusals (`TRIM_SEAL
refuse`, the control of section 6) measured as the form the product would build, before anything is
decided. In that form Seal again over a lost ledger takes no deletion record of a version as the
plugin's own and writes, for every object refusing for a lost version, the refusal it writes with
the lists untrimmed; read.py's seal row reads the same form (`versionsTakenAsOwn` 0). Run on
2026-11-30 as `run.ps1 -TrimRefuse`, its record `recorded-trim-refuse\`; `RUN.md`, section "The seal
writing the refusals", has the commands, both runs' times and the comparisons.

### 14.1 The verdict

**Never wider through the seal, the ledger lost by hand included.** No seal over a lost ledger in
the refusing form leaves a copy wider than the store with no compaction, in the model (L2, L2d,
L2e, L2s and the four sequences set again after them; 1,622 refusing seals in the searches) or on
files (no cell of any sequence wider); no copy is ever beyond its own ideal, and no seal grants an
object it found refusing (`seal-granted-a-lost-object`, held in the design's twelve configurations).
Where the seal taking the records widened (L2d, 17 of 18 cells on files; 19 histories of the
searches), the refusing seal is narrower or equal.

**What is still wider than the store with no compaction**, every history shrunk and classed, none
beyond its own ideal and none through the seal:

- **A write refused by a store stopped by the ledger's loss**: 20 histories (`hand` 1 and 1,
  `long` 1 and 3, `zero` over three copies 1, `handw` 9 and 4), each wider by an act on a rule that
  the copy stopped by its lost ledger refused and the store with no compaction made, and holding
  once that act is left out of every world. Answer 4's stop; the searches run in both forms fail
  the same with the seal taking the records, and the untrimmed world reaches the same class
  wherever its compaction has run (`info:wider-than-no-compaction-as-untrimmed`, shortest `row 0 N
  r  ; row 0 root p rw ; del 0 (led) 1 ; row 0 root r off ; merge kp_other 1 0`). The trimmed lists
  reach it sooner because their compaction has something to do sooner (section 6).
- **One history with no ledger lost by hand** (section 14.6): a copy served where the store with no
  compaction stops, within its own ideal, `measured-carry` 8's counted exception, the same in both
  forms of the seal. It holds against section 1's verdict as worded.

**The cost**: every object whose replaced versions only the lost ledger named refuses after the
seal until the operator sets it again, one act of its row or switch each, which puts it back in
force. The ledger's loss by its deletion record, by damage and with no deletion record (L2, L2e,
L2s) then costs the same.

### 14.2 L1 to L4 in the model

`hand`: the sequences of section 5, L1 with 400 edits and 400 renewals, and L2, L2s, L2e and L2d
once more with a plus, every object the seal left granting nothing set again by one act each to its
value just before the ledger went. L1, L3, L4, L4l and L4h print as with the seal taking the
records.

| Sequence | Objects refusing before the seal | Granting nothing after it: refusing seal, seal taking the records, untrimmed | Set again | Cells: refusing seal (taking) |
| --- | --- | --- | --- | --- |
| L2 | N/p, N/q, root/p, root/q | 4, 0, 0 | | narrower 8 (equal 8) |
| L2+ | | | 4 acts (`row 0 N p off ; row 0 N q r ; row 0 root p rw ; row 0 root q r`): every object as before the ledger went | equal 6, narrower 2 |
| L2s | the same, the ledger told lost by nothing | 4 in both forms, 0 untrimmed | | narrower 8 (narrower 8) |
| L2s+ | | | 4 acts, every object as before | equal 6, narrower 2 |
| L2e | the same | 4, 0, 0 | | narrower 8 (equal 8) |
| L2e+ | | | 4 acts, every object as before | equal 6, narrower 2 |
| L2d | the same, N/p and N/q for the lost empty rule as well | 4, 0 and wider, 2 | | narrower 8 (wider 8) |
| L2d+ | | | 2 acts (root/p, root/q); N/p and N/q stay empty rules, as untrimmed and with no compaction | equal 6, narrower 2 |

Every cell of the sequences set again is equal but two: copy 1, the copy from before, merged into by
Overwrite if newer and by KeePassXC, which carry no deletion record, keeps the replaced version of
root/p that the lost ledger named and nothing in force names any more; it stands beside the row set
again and the two read together give p read where the other worlds give read and write. Narrower,
fail closed, and set right by setting the row in that copy.

### 14.3 The searches

The five alphabets of section 7 over two and three copies with the seeds of section 7, and `handw`:
`hand`'s alphabet with Compact store, the ledger deleted with a deletion record (or edited, a
quarter of the time) and Seal again placed at random in every history, in that order, at a copy
drawn, since `hand` drew no seal over a lost ledger that versions were lost under. 20,000 histories
each. Every seal over a lost ledger is counted with the objects it found refusing and left granting
nothing, beside the same seal in the untrimmed world and the same seal taking the records played on
a clone; then every object it left granting nothing that granted in the copy's reading just before
its ledger was first told lost is set again on clones of the three worlds.

| Search | Sealed and wider than the store with no compaction: taking, refusing | Ledger by hand, not sealed, wider: both forms | Refusing seals |
| --- | --- | --- | --- |
| `two`, two and three copies | 0 and 0, 0 and 0 | 0 and 0 | 1 and 0 |
| `three` | 0 and 0, 0 and 0 | 0 and 0 | 0 and 0 |
| `zero` | 2 and 2, 0 and 0 | 0 and 1 | 3 and 3 |
| `hand` | 0 and 0, 0 and 0 | 1 and 1 | 0 and 0 |
| `long` | 13 and 2, 0 and 0 | 1 and 3 | 17 and 3 |
| `handw` | not run taking, 9 and 5 | none drawn | 1,101 and 494 |

The searches of `hand` and `long` print every row and every shortest history of section 6's control
of the same seed (`control.txt`), and every search with no seal over a lost ledger prints as with
the seal taking the records but for the lines of the refusing seal. Wider than the exact reading of
its own file, served with a deletion record of a summary entry or a ledger unanswered, a press of
Compact store changing an answer, beyond its own ideal: never. The sealed widenings of `handw` are
13 writes refused by the stopped store and the history of section 14.6.

### 14.4 The cost, counted

Over the 1,622 refusing seals of the searches:

| | `handw` over two and three copies | The other searches |
| --- | --- | --- |
| objects refusing before the seal | 1,852 and 793 | 43 |
| granting nothing after the refusing seal | 1,852 and 793 | 43 |
| the same seal taking the records: refusing or granting nothing after it | 122 and 44 | 2 |
| the untrimmed world at the same seal | 1,625 and 677 | 34 |
| objects set again, one act each | 732 and 307 | 21 |
| still granting nothing after the act; wider than the store with no compaction after it | 0; 0 | 0; 0 |
| narrower than the untrimmed world after the acts | 1 history | 0 |

Every object the refusing seal leaves granting nothing either refused or granted nothing in the copy
just before its ledger was first told lost (1,120 and 486, and 22), or is set back in force by a
single act (732 and 307, and 21). The refusing seal leaves 227 and 116 objects granting nothing in
`handw`, and 9 elsewhere, beyond what the untrimmed world leaves at the same seals: the price of the
objects whose replaced versions only the lost ledger named. The seal taking the records leaves fewer
than the untrimmed world, since it takes versions lost by hand as well, which is the widening of
section 6.

**How the operator sets them again**: the refusal is what the seal writes with the lists untrimmed,
an empty rule for a row and a refusing switch for a switch; choosing the row's value again writes a
version naming the refusal, carrying the lost names in `lost`, and that version is in force at
once. One act per object, including the row of a name whose tag meets a trimmed name's (root/q in
L2, whose own versions were never trimmed); no compaction, seal or second act is needed.

### 14.5 L2s, the ledger deleted with no deletion record

**The store shows a stop, and nothing names the ledger.** Read by read.py on files before the
seal, the copy is stopped with the reason "a summary entry was deleted that nothing in force
replaces": the ledger named the summary entries it replaced, and their deletion records are
unanswered once it is gone. The seal's ledger row reads no ledger lost (`versionsTakenAsOwn` 0 and
`objectsRefusing` 0 in that row), and the seal's list holds a refusal for each of the four trimmed
rows. With the lists untrimmed the same deletion stops the copy with the same reason and the seal
writes no refusal. The operator sees the stop and the four refusals Seal again writes; after the
seal the four rows grant nothing until each is set again (L2s+), in either form of the seal. With
the refusing seal L2 and L2e cost exactly what L2s costs.

### 14.6 The history with no ledger lost by hand

Drawn in `handw` over three copies and shrunk to six steps with no act on a ledger:

```text
row 0 root q rw ; merge kp_other 2 0 ; compact 2 ; merge xc 1 0 ; del 1 (head new) 1 ; merge xc 1 2
```

Copy 1's newest summary entry deleted by hand with a deletion record stops copy 1 in every world.
KeePassXC brings copy 2's ledger into it; that ledger names the summary entry copy 1 deleted, so
the deletion record is answered and copy 1 serves again, with every rule it served before the
deletion. In the untrimmed world and with no compaction the press at copy 2 had nothing to compact
and wrote no ledger, so copy 1 stays stopped and serves nothing: the copy with the lists trimmed is
wider by serving where the store with no compaction stops, within its own ideal. Replayed: the same
with the seal taking the records and with the compaction at the plugin's own write off; without
the press, nothing flagged. This is `measured-carry` 8's counted exception (a ledger answering a
deletion record of a summary entry deleted by hand), reached with the lists trimmed because their
press has something to do where the untrimmed press has nothing; it grants nothing the copy did not
grant before the deletion. The first run's searches drew no such history with no ledger by hand.

### 14.7 On files

`cells`: every sequence of section 14.2 on two real databases in each world, L1 with 20 edits and
renewals, every merge both ways by KeePassLib's five methods and four `keepassxc-cli` releases, then
a pairing, 18 cells a sequence.

| Sequence | The trim world against the untrimmed and the plain worlds, refusing seal (taking) |
| --- | --- |
| L1, L3, L4, L4l, L4h | equal in 18 of 18 each (the same) |
| L2, L2e | narrower in 17 of 18, equal in Create new IDs into the copy from before (equal in 18) |
| L2s | narrower in 17 of 18 (the same) |
| L2d | narrower in 17 of 18 (wider in 17) |
| L2+, L2s+, L2e+, L2d+ | equal in 11, narrower in 7: into the copy from before by every method but Synchronize and Create new IDs, the replaced version standing beside the row set again |

File and model agree at every step but the single cell of section 8 (L4, Create new IDs into copy 0,
the read the same). The bridges with the refusing seal (`bridge-hand`, `bridge-three`): 12,196 and
12,186, 12,466 and 12,462 steps, trimmed and untrimmed, none differing.

### 14.8 The design's twelve configurations

`design-2` and `design-3` with the lists trimmed, the refusing seal and the items' line at 3 print
every class and count of the record with the seal taking the records, line for line, but the
header and a single seal over a lost ledger in configuration J over two files (`del 0 (led) 1 ; del
0 (head new) 1 ; del 0 (ver rule:root new) 1 ; reseal+ 0 (revoke 0 c0)`), which writes the refusals
where the other form took the records. `seal-granted-a-lost-object` never fails.

### 14.9 What the product needs, in this form

- `SealActs` over a lost ledger writing a refusal for every object refusing for a lost version, as
  with the lists untrimmed; the seal's row counts the objects refusing, and its sentences tell that
  each such row grants nothing until set again.
- Nothing else of section 12 changes.

### 14.10 What was not run

- **The product**, its hold and OK (the other half of answer 16), a window and a phone.
- **`handw` with the seal taking the records**: its widenings in that form are those of section 6.
- **Three copies on files**, and the sequences set again with values other than those just before
  the ledger went.
- **The vectors** in this form were printed afterwards, for the product (`RUN.md`, "The vectors in
  this form"): `StoreTrimVectors.json` with the seal writing the refusals and the sequences with a
  plus, in `recorded-trim-refuse\vectors\`, differing from the form taking the records only from a
  seal over a lost ledger on. Printed with the lists trimmed, every other vector is the same as
  `tests\Shared` at `20429a1d` but the members the trimmed reading adds, except eight sequences of
  Seal again (R3, R10, R12, R14, R16, R18, R19, R20), whose seal's ledger names the versions as
  well; that `StoreWriteSealVectors.json` is kept beside it.
