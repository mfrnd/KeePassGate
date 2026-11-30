# Measured: the ledger taking over the deletion records it answers

With the versions' lists trimmed and the seal writing the refusals (the store as the fifth pull
request builds it, `measured-trimmed-lists` 14, answer 17), every deletion record a write of the
plugin's own leaves stays in the file for good, answered by the ledger's names in the place of the
lists: about 90 of the 130 ms of a hold above 2,000 versions naming 400,000 renewals is those
deletion records (`trim-cost\REPORT.md`). This report measures removing them: **at a compaction,
once its write stands, every deletion record (KeePass's `DeletedObjects`) of an entry that a ledger
in force names is removed**, since the ledger answers it; a ledger's own deletion record is never
removed, and nothing a ledger does not name is removed. It was run on 2026-11-30 in the family
`spikes\storage\probes\store-as-a-whole\` on the branch `spikes/storage-survival`, as `run.ps1
-Prune`, with its record in `recorded-prune\`; the family's `RUN.md`, section "The deletion records
pruned by the ledger", has the commands, both runs' times and the comparisons. Nothing ran in a
window or on a phone: the files of the parts on files were made and changed by KeePassLib 2.62 and
merged by KeePassLib or `keepassxc-cli` 2.4.2, 2.6.6, 2.7.12 and 2.8.0.

**How to read it.** Every history is played in three worlds over the same acts: **pruned**, the
deletion records a ledger answers removed at every compaction; **unpruned**, the store as the fifth
pull request builds it; and **the store with no compaction**, every press left out, a press beside
acts written as its acts and no compaction at the plugin's own write. A copy is **wider** than
another where it serves a capability the other does not, served answers only; a widening of the
pruned world is **its own** where the unpruned world is not wider the same way at the same step. A
copy's **ideal** is the same file had every record it ever received arrived by a perfect transport
(`measured-trimmed-lists`, how to read it). The precedent is `measured-carry`: moving the records of
kind `withdrawn` into the ledger looked like the same idea, a carrier the ledger makes redundant,
and failed open with a ledger deleted by hand (answer 15).

## 1. The verdict

**Not safe: a new class, beyond the copy's own ideal, with the ledger lost by hand.** A deletion
record of a replaced version is the last thing in the file that tells of the replacement once the
ledger and the replacing version are both gone. Removed, a copy that lost a narrowing in both its
carriers with no deletion record (the version and its summary entry, as a script deletes) and its
ledger by hand seals over a store that shows no loss, and a copy from before then brings the
replaced, wider version back into force by Synchronize, Overwrite if newer, Overwrite existing, Keep
existing or KeePassXC: **wider than the store with no compaction and beyond its own ideal**, where
the unpruned store and the store with no compaction keep that deletion record, refuse, and the seal
writes the refusal. Shrunk to seven steps in the search, played as P7 in the model and on files in
8 of 18 cells, every method but Create new IDs into the copy that lost it (section 5). It is §639
row 5 (a decision lost in both carriers with no deletion record, then sealed), which the store
accepts only because "with deletion records present the press writes the refusal down": the pruning
takes away the deletion record that row relies on, once the ledger is lost by hand as well. Answer
17 accepted the ledger's loss as fail closed, rules refusing until set again; this is not that, and
it is reported as found. Nothing was designed around it.

**Three more widenings of the pruning's own, each with the ledger lost by hand, none beyond the
copy's own ideal**:

- **A loss told by nothing** (10 histories of `handw`): with the replaced version's deletion record
  gone, a version lost by hand with no deletion record beside the ledger reads as never made, so the
  seal writes no refusal, and the row of the other name whose tag meets it is not refused
  either: the copy gives what its ideal gives, where the store with no compaction refuses for the
  deletion record at the shared place (fail closed there, exact here).
- **A write the stopped store refused, left standing** (11 histories in five alphabets): a ledger
  deleted with no deletion record stops the unpruned store, the deletion records of the summary
  entries it named telling of it; with those deletion records removed nothing tells of it, so a
  copy whose damaged ledger is then deleted serves again with no seal, and a seal over a lost
  ledger finds no trimmed object to refuse. A write the stopped store refused meanwhile, which the
  store with no compaction made, is then missing from a copy that serves: answer 4's stop
  (`measured-trimmed-lists` 14.1), which the unpruned world's seal hides behind its refusals, here
  reached with no seal and, where the ledger went with no deletion record, with the operator never
  told.
- **Served where the store with no compaction stops** (3 histories of `handw`, and 108 more in the
  design's configurations than with the pruning off): a summary entry a ledger names, brought back
  by a merge that the target's removed deletion record does not keep out, still covers what it
  restated, so a copy that lost its newest summary entry by hand serves within its own ideal where
  the other worlds stop: `measured-carry` 8's counted exception.

**With no ledger deleted or edited by hand**, no copy of any part is wider than the store with no
compaction by the pruning's own widening outside the last item, wider than the exact reading of its
own file, served with an unanswered deletion record of a summary entry or a ledger, or changed by a
press of Compact store; the design's twelve configurations fail in no class of their own with the
pruning (section 7).

**The cost is lower, the gain is about half the file.** While a ledger is lost the pruned world
refuses fewer objects (P2: 0 against 4; the searches 4,895 against 5,783 as the ledger is told
lost), and after a seal over a lost ledger fewer grant nothing (2,412 against 2,688). After a
compaction the shapes of §643 hold 0 deletion records against 400,002 and 360,002; after the
renewal that trims them the file is 3.87 MB against 7.40 MB and 4.83 MB against 8.24 MB (section
9).

## 2. The deletion records the plugin writes, and which a ledger names

Every kind of entry `STORE.md` has the plugin delete with a deletion record, whether a ledger names
it, and whether the pruning removes its deletion record (`PRUNE_KINDS` in the model: a summary
entry, and a version of any object).

| What the plugin deletes with a deletion record | A ledger names it | Pruned |
| --- | --- | --- |
| a summary entry at every write, with a deletion record for every summary entry named and not held (§627 steps 3 and 5) | yes, the compaction's ledger names every summary entry the next summary entry would name (§643) | yes |
| a version of a row, a switch or a plain rule that a version staying names, with a deletion record for such a version not held (§627 step 3, §617) | yes, with the lists trimmed: every version a version in force names in `after` | yes |
| a version of an answer to a renewal replaced the same way (§618) | yes, the same | yes |
| an entry present that a ledger in force names, brought back by a merge (§643) | yes | yes, a summary entry or a version |
| a ledger a later compaction or the seal folds (§643, §625) | yes, the later ledger | never |
| a profile addition that does not name a removal of its name (§616) | no | no |
| an admission whose client is revoked, whose issuer is retired or whose certificate was taken away (§615, §648) | no | no |
| an authority that is retired (§614) | no | no |
| an entry that is damage, at Seal again (§625) | a damaged summary entry or ledger by the seal's ledger; nothing else | a damaged summary entry's, at the next compaction; never the rest |
| a record written again (§628) | no deletion record: the same entry, its history | nothing |
| a record of kind `withdrawn`, a revocation, a retirement, a removal of a name | the plugin never deletes them | nothing |

**A rule the model had to take from the product.** The model's write wrote a deletion record for
every identifier a version in force names in `after` that the copy does not hold, or set its time
again, at every write: the untrimmed `after` of a version written before a compaction then put back
every deletion record the compaction removed, at the next write (measured in the first smoke run:
0, then 27 after the next write, 25 of them a ledger's names). The product as built writes none for
a name a ledger holds (`StoreWrite`, step 5 on `feature/store-trimmed-lists`). The pruned world
follows the product; the control `held` (that rule alone, nothing removed) fails no property in
`hand` and `long` over two and three copies and reads as the unpruned world at every step of every
history but a single history, after every deletion record was cleared (section 7), so the model's
extra deletion records change no measured verdict of the unpruned world.

## 3. What was implemented

**In the model** (`crdt_model.py`, each addition marked "ADDED (pruned deletions)"; with the switch
off every output prints as before, the six parts named `earlier-` in section 4). `PRUNE` and
`PRUNE_KINDS`: `prunable` lists the deletion records of a copy that a ledger in force names, of a
kind in `PRUNE_KINDS` under a key held; `prune_dels` removes them once the write of Compact store,
of the press beside acts or of the compaction at the plugin's own write stands, counted as
`pruned-deletion-records`; Seal again removes nothing. `write_head` under `PRUNE` (or
`HELD_NO_RECORD`, the control) writes no deletion record for a name a ledger in force holds that the
copy does not hold. `auto_runs.py` takes `PRUNE` from the environment and classes a failing history
by playing it again with the pruning off.

**On files.** Store.cs's patch takes `P uuid`, the deletion record of that identifier removed, and
finds deletion records by identifier in one pass; `bridge.py` writes it for a deletion record a gate
write removed; `read.py` with `PRUNE` counts the deletion records a file holds and those a ledger in
force answers; `store.py` needed nothing, a deletion record being an identifier and a time.
`model\prune_runs.py` plays the three worlds, `probe\prune.py` the parts on files, and
`compare_prune.py` holds the parts with the switch off to their records and the design's
configurations to `-TrimRefuse`'s.

## 4. What was run

| Part | What it is | Size |
| --- | --- | --- |
| `hand` | P1 to P7 in the model, two copies, the profiles `pf`, p and q, p and q two names whose tags meet; 200 rounds of an edit and a renewal by a write above in each half of P1; each step in the three worlds; then every merge both ways by Synchronize, Overwrite if newer, KeePassXC and Create new IDs and a pairing | 12 sequences, 96 cells |
| `search-<c>-<n>` | `measured-trimmed-lists`'s alphabets `two`, `three`, `zero`, `hand`, `long` and `handw` with `-TrimRefuse`'s seeds, over two and three copies, the compaction at the plugin's own write at the line of 2 names | 12 parts, 20,000 histories each |
| `control-<c>-<n>` | `hand` and `long` over two and three copies in the form `held` | 4 parts, 20,000 each |
| `design-2`, `design-3` | the design's twelve configurations with `TRIM`, `TRIM_SEAL` `refuse`, `AUTO_ITEMS` 3 and `PRUNE`, from the design's start and from the seeded compacted store | 960,000 histories |
| `bridge-hand`, `bridge-three` | the pruned world's files of 2,000 histories each read by read.py and held to the model's fold, the deletion records and those a ledger answers among it | 24,658 steps |
| `records` | what each merge program does with KeePass's deletion records, both ways | 18 cells |
| `cells` | P1 to P7 on real files, 20 rounds, each in the three worlds, every merge both ways by KeePassLib's five methods and four `keepassxc-cli` releases, then a pairing | 12 sequences, 216 cells in each world |
| `growth-prune`, `growth-trim` | the growth run of `b-growth` with a compaction every 500 writes to 10,000 writes, on real files | 2 runs |
| `big` | the shapes of §643 written into real files, pruned and kept | 4 stores, 3 states |
| `earlier-<part>` | with `PRUNE` unset: `-TrimRefuse`'s `search-long-2`, `search-handw-2`, `bridge-hand` and `cells`, `-Trim`'s `compact_runs.py hand` and `auto_runs.py hand 3` | each printed its record line for line |

Everything ran twice under an ordinary user token, with the same outputs (`RUN.md`).

## 5. P1 to P7

| Sequence | What it holds | Pruned against unpruned and the store with no compaction |
| --- | --- | --- |
| P1 | 200 rounds; copy 1 synchronized; 200 rounds more; Compact store; an edit and a write above; copy 1, holding the versions and summary entries the second half replaced, merged both ways | 2,005 deletion records removed, 1,009 held at the end against 3,014; the replaced entries copy 1 brings back are out of force by the ledger and deleted at the next write; equal in every cell |
| P2 | P1, the ledger deleted for good with a deletion record, the seal's dialog, Seal again | while the ledger is lost 0 objects refuse against 4; the seal writes no refusal against 4; served after it as the store with no compaction, where unpruned grants nothing in 4 objects |
| P2e | P1, the ledger edited past the history limit, Seal again | as P2 |
| P2m | P1, copy 1 synchronized in first, then as P2 | the replaced entries come back with no deletion record and stand once the ledger is lost, beside the versions that replaced them: narrower than the store with no compaction, never wider |
| P3 | P1, the ledger deleted with no deletion record (L2s's shape), Seal again | nothing tells of the loss: the store is not stopped, the seal does not apply, every rule as before; unpruned stops and refuses 4 objects after the seal |
| P3m | P3 with copy 1 synchronized in first | served with the replaced entries in force beside the newer: narrower, never wider |
| P4 | P2 with p's row at N emptied and that version, its summary entry and the ledger deleted for good (L2d's shape), Seal again | 2 objects refuse for the lost narrowing against 4, and the seal refuses them: N gives p nothing, as the store with no compaction |
| P5 | copy 0 and copy 1 compact apart, each pruning | 4 deletion records held against 3,024; equal in every cell |
| P5l | P5, synchronized, a ledger deleted for good, Seal again | 0 objects refusing against 2; never wider |
| P6 | copy 1 writes apart and never compacts | equal in every cell |
| **P7** | q's row at the root taken off; Compact store, removing the deletion record of the version it replaced; that newest version deleted with no deletion record, the ledger with a deletion record, the summary entry with none; Seal again | **beyond its own ideal**: the seal sees no loss; merged with copy 1, which holds the version replaced, by Synchronize, Overwrite if newer and KeePassXC into copy 0, the root gives q read where q's row was taken off; unpruned and with no compaction q refuses |
| P7k | P7 with the ledger kept | the ledger keeps the replaced version out of force; never wider by the pruning's own |

**On files** (`cells`, 18 cells a sequence): P1, P5 and P6 equal in 18 of 18; P2, P2e, P3 and P4
narrower than the store with no compaction in 16 and wider than unpruned only where unpruned refuses
after its seal; P2m and P3m narrower in 17; P5l wider than unpruned in 17, never than no compaction;
**P7 wider than the store with no compaction in 17**: into copy 0 by KeePassLib's Synchronize,
Overwrite if newer, Overwrite existing, Keep existing and the four KeePassXC releases the root gives
q read, the replaced version back, beyond the ideal; into copy 1 and by Create new IDs into copy 0,
p read where the store with no compaction refuses p for the deletion record at the shared place,
within the ideal. P7k: wider than the store with no compaction in 17 the same way as unpruned. **The
file and the model agree at every step of every world**, entry by entry, the deletion records among
them, and in the read.

## 6. What each merge program does with deletion records

`records`: copy 0 deletes an entry with a deletion record and holds a deletion record of a version
no file holds; copy 1 holds that entry and neither record.

| Program | Into the copy holding the entry | Into the copy holding the deletion record |
| --- | --- | --- |
| KeePass Synchronize | both records arrive, the entry is deleted | the target keeps its records, the entry does not come back |
| Overwrite if newer, Overwrite existing, Keep existing | no record arrives, the entry stays | the target's own record keeps the entry out |
| Create new IDs | no record arrives, the entry stays | the target's own record keeps the entry out |
| `keepassxc-cli` 2.4.2, 2.6.6, 2.7.12, 2.8.0 | no record arrives, the entry stays | the target keeps its records, **and the entry comes back** |

So KeePassXC neither carries KeePass's deletion records nor applies its target's own to an arriving
entry; only Synchronize carries them; KeePassLib's other methods apply the target's own. Every
target keeps its own records. The model has each of these as measured (C 0 in every cell). For the
pruning this means: once a copy's deletion records are removed, only that copy's ledger keeps a
replaced entry out of force there, by every method; and a Synchronize with a copy from before puts
the removed deletion records back, until the next compaction removes them again.

## 7. The searches

| Search, 20,000 histories each, two and three copies | The pruning's own widening, by class | Served where no compaction stops | Beyond the copy's own ideal, its own |
| --- | --- | --- | --- |
| `two`, `three`, `long` over three copies, `zero` over three copies, `hand` over three copies | none | 0 | 0 |
| `hand` over two copies | 1, a refused write left standing | 0 | 0 |
| `long`, `three`, `zero` over two copies | 1 each, a refused write left standing | 0 | 0 |
| `handw` over two copies | 10: 4 refused writes, 6 losses told by nothing | 1 | **1** |
| `handw` over three copies | 7: 3 refused writes, 4 losses told by nothing | 2 | 0 |

Every history above holds the ledger deleted or edited by hand; every history with no ledger by hand
holds. Shortest of each class:

```text
beyond its own ideal: row 0 root q off ; compact 0 ; del 0 (ver rule:root/q new) 0 ;
  merge kp_other 0 1 ; del 0 (led) 1 ; del 0 (head new) 0 ; reseal 0
a loss told by nothing: row 0 root q off ; compact 0 ; del 0 (ver rule:root/q new) 0 ;
  del 0 (led) 1 ; del 0 (head new) 0 ; reseal 0
a refused write left standing: switch 1 N deny ; row 1 N p r ; edit 1 (led) ; row 1 root q  ;
  del 1 (led) 0
```

Wider than the exact reading of its own file, served with a deletion record of a summary entry or a
ledger unanswered, a press of Compact store changing an answer: never, in any search. Beyond its own
ideal the same way in both worlds (the accepted classes measured before): in `hand` 2 histories over
two copies and 4 over three, 3 of them with no ledger by hand; in `handw` 4 and 2.

**The control `held`** (`hand` and `long`, two and three copies): no property failing, and the
reading the unpruned world's at every step of every history but a single history (`row 0 root q rw
; compact+ 0 (row 0 N q r) ; clear 0 ; row 0 root q r ; del 0 (led) 0`): with every deletion record
cleared, the model writes the summary entries' deletion records again at the next write and the
product's rule does not, so the ledger then deleted with no deletion record stops the unpruned
model and not the copy under the product's rule, which serves no wider than the store with no
compaction. Deletion records held at the end 78,860 against 78,932 in `hand` over two copies, the
difference the model's extra records.

**The design's twelve configurations** with the pruning (`against-unpruned.txt`): no class a failing
history ends in differs from `-TrimRefuse`'s, and none is the pruning's own; the counts that differ
are `served-where-no-compaction-stops` (124 histories against 16 in the configurations where the
count differs, the counted exception), how many histories narrow or compact first, and the
pruning's own count.

**The bridges**: 12,194 and 12,464 steps of pruned files read by read.py and held to the model's
fold, the deletion records and those a ledger answers among it: none differs.

## 8. The cost, in objects refusing

| | Pruned | Unpruned |
| --- | --- | --- |
| objects refusing as a ledger is told lost, the twelve searches | 4,895 | 5,783 |
| objects granting nothing after a seal over a lost ledger, the twelve searches | 2,412 | 2,688 |
| P2, P2e: refusing while the ledger is lost; granting nothing after the seal | 0; 0 | 4; 4 |
| P4: the same | 2; 2 | 4; 4 |
| P5l: the same | 0; 0 | 2; 2 |

The pruned world refuses fewer objects because the deletion records that made the trimmed objects
refuse are gone: where the replaced versions' content is gone too, every object answers as before
the loss, and where a copy from before brings them back, they stand beside the newer versions and
narrow. That lower cost is the same mechanism as the widenings of section 1: the deletion record
that refused is what told of a loss.

## 9. The gain

**The shapes of §643**, written into real files by KeePassLib (the file's bytes vary by some bytes
from save to save; read.py's read in Python, median of 5 after a first):

| Store | Deletion records, pruned and kept | File, pruned and kept | read.py, pruned and kept |
| --- | --- | --- | --- |
| 2,000 versions, 400,000 renewals, before a compaction | 400,001 | 10.89 MB | 2.0 s |
| after Compact store | 0 and 400,002 | 10.89 MB and 14.42 MB | 1.0 and 2.3 s |
| after the renewal that trims them | 2,001 and 402,003 | 3.87 MB and 7.40 MB | 0.71 and 2.03 s |
| 9,000 versions, 360,000 renewals, before a compaction | 360,001 | 11.32 MB | 2.0 s |
| after Compact store | 0 and 360,002 | 11.24 MB and 14.65 MB | 1.5 and 2.7 s |
| after the renewal that trims them | 9,001 and 369,003 | 4.83 MB and 8.24 MB | 1.0 and 2.2 s |

**The growth run** (`b-growth`, a gate, ten clients, a compaction every 500 writes, on real files):

| After | Deletion records, pruned and kept | File, pruned and kept |
| --- | --- | --- |
| 1,000 writes, just compacted | 159 and 1,994 | 78,087 and 98,967 bytes |
| 10,000 writes, just before a compaction | 2,544 and 19,846 | 651,191 and 853,463 bytes |
| 10,000 writes, just compacted | 1,621 and 19,848 | 643,447 and 856,183 bytes |

What stays after a compaction is what no ledger names: an admission deleted for its revocation
(1,005), a profile addition (597) and the ledgers folded (19). The product's hold is timed by the
other measurement and not here.

## 10. Where the model sharpens the question

1. **A deletion record of a replaced version is a carrier.** With the ledger in force it answers
   nothing the ledger does not; once the ledger and the replacing version are both lost by hand it
   is the only record that the version was replaced, and §639 row 5's acceptance ("with deletion
   records present the press writes the refusal down") rests on it. The pruning removes that
   carrier, as `measured-carry` removed the record of kind `withdrawn`.
2. **The summary entries' deletion records are what tell of a ledger deleted with no deletion
   record** (`measured-compaction` 9 item 5): removed, nothing does, and the stop answer 4 accepted
   ends unseen.
3. **The pruning needs the product's write rule**, no deletion record for a name a ledger holds,
   or the next write puts every removed deletion record back; the model wrote them, which changes
   no failing property and a single reading, after every deletion record was cleared (the control
   `held`, section 7).
4. **A Synchronize with a copy from before puts the removed deletion records back**, every
   KeePassLib method keeps them out where the target holds them, and KeePassXC applies none.

## 11. What the product would need, were the class accepted

The class is not accepted by any answer, and nothing of this is proposed for the product before a
decision. Were it accepted: `CompactActs` removing the deletion records of the summary entries and
versions its ledger names once the write stands, `StoreWrite` as built (no deletion record for a
name a ledger holds), §639 gaining a row (a narrowing lost in both carriers with no deletion record,
the ledger lost by hand, a copy from before merged: the replaced version in force, beyond the
ideal), §625 stating that a ledger deleted with no deletion record is told by nothing, and the
merge tests playing P7 by each of KeePass's five methods both ways.

## 12. What was not run, and why

- **The product**, its hold and OK: timed by the other measurement.
- **Removing the summary entries' deletion records alone, or the versions' alone**: the class of
  section 1 rests on a version's deletion record, the silent stop on the summary entries'; neither
  half was run apart.
- **Three copies on files**, a window, a phone, the slow key derivation, and a merge program outside
  KeePassLib and `keepassxc-cli`.
- **The vectors**: nothing of this is for the product before a decision.
