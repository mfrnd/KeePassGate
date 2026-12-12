# Probes of `store-as-a-whole`

The recommended store of `EVALUATION.md` section 4, run as a whole: the design of the option `crdt`
with the changes of section 4.1, in the design's executable model and over real files. Written on
this branch on 2026-11-16 for the report `papers\ground\measured-store-as-a-whole.md`, which quotes
every figure of the table at the end. The store is configured
from `EVALUATION.md` as it stood on 2026-11-16 at 12:50 UTC, SHA-256
`39f58d3095acce27f3850f16eb6c825854a5bd0700d10e582a742a10aebffd47`.

**A second configuration, the store as decided**, was added the same day for the report
`papers\ground\measured-decided-store.md`: no repair after a Synchronize, and every file read under
the history rule. `run.ps1 -Decided` selects it, its output goes to `out\decided\` and its record is
`recorded-decided\`. The section "The store as decided" at the end holds what it runs, its figures
and what was added for it. With the switch off, every part prints what it printed before: six
parts were run again after the addition and came out the same as `recorded\`.

**Two further configurations, the two readings of the store as decided**, were added the same
night for the report `papers\ground\measured-two-readings.md`: `run.ps1 -Rewrite`, an edited record
written again at the plugin's next own write, with its record in `recorded-rewrite\`, and
`run.ps1 -Copies`, a record that can only take access away read from a copy under another
identifier, with its record in `recorded-copies\`. The section "The two readings" at the end holds
both.

**Five further configurations, the wider readings of a copy**, were added on 2026-11-17 for the
report `papers\ground\measured-copies-extended.md`: `run.ps1 -Reading <name>`, the store as decided
read with a copy of a record applied as far as it can only take access away, with rules per profile
in the model and in the probe. Each has a record of its own, `recorded-reading-<name>\`. The section
"The wider readings of a copy" at the end holds them.

**A further configuration, rules per profile**, was added on 2026-11-17 for the report
`papers\ground\measured-rules-per-profile.md`: `run.ps1 -Rows`, the store as decided with a rule
stored as a record for each node and profile and the node's switch as a record of its own. Its
record is `recorded-rows\`. The section "Rules per profile" at the end holds it.

**A further configuration, the forms rules per profile left owed**, was added on 2026-11-20 for
the report `measured-rules-owed-forms.md`: `run.ps1 -Owed`, rules per profile with four profiles
and the full mask, a group between the root and N, a name off the list, two names whose tags meet,
and a row edited many times. Its record is `recorded-owed\`. The section "The forms rules per
profile left owed" at the end holds it.

**A further configuration, the two forms of a design for S34**, was added on 2026-11-20 for the
report `measured-rules-across-levels.md`: `run.ps1 -S34`, the forms of the design `S34-DESIGN.md`
(form B, a version that lets through records what arrived; form A, it names what stood above),
each played beside the store as decided. Its record is `recorded-s34\`. The section "The two forms
of S34" at the end holds it.

**A further configuration, the lost versions a version settles**, was added on 2026-11-21 for the
report `measured-lost-settled.md`: `model\lost_runs.py all`, three ways of answering a deletion
record of a rule's version played side by side on the same acts, in the model and in `read.py`
over the files `store.py` writes of the model, with no KeePass. Its record is `recorded-lost\`,
with the vectors it prints in `recorded-lost\vectors\`. The section "The lost versions a version
settles" at the end holds it.

**A further configuration, the standing answers to a renewal**, was added on 2026-11-22 for the
report `measured-renewal-answers.md`: `run.ps1 -Answers`, an answer as a version of `renew:` and
the client key holding the product's texts, refused forever, refused until a moment or lifted, read
on the chain of those texts at each position of a gate's clock, in the model, over the files
`store.py` writes of it, and on real files made by KeePassLib and merged by KeePassLib and
`keepassxc-cli`. Its record is `recorded-answers\`, with the vectors it prints in
`recorded-answers\vectors\`. The section "The standing answers to a renewal" at the end holds it.

**A further configuration, Seal again**, was added on 2026-11-26 for the report `measured-seal.md`:
`run.ps1 -Seal`, the press that lifts a stopped store as the plan of the pull request that builds it
designs it, over the configuration of the answers: in the model, over the files `store.py` writes of
it, and on real files made by KeePassLib and merged by KeePassLib and `keepassxc-cli`. Its record is
`recorded-seal\`, with the vectors it prints in `recorded-seal\vectors\`. The section "Seal again"
at the end holds it.

**A further configuration, a store started again**, was added on 2026-11-26 and 2026-11-27 for the
report `measured-started-again.md`: `run.ps1 -Starts`, the command that starts the store again under
a new key, sets every other key aside and stops the store it sets aside, with the keys of `STORE.md`
§649, over the configuration of Seal again: in the model, over the files `store.py` writes of it,
and on real files made by KeePassLib and merged by KeePassLib and `keepassxc-cli`. Its record is
`recorded-starts\`, with the vectors it prints in `recorded-starts\vectors\`. The section "A store
started again" at the end holds it.

**A further configuration, what a summary entry restates of a decision told by deletion alone**, was
added on 2026-11-27 for the report `measured-seal-restates.md`: `run.ps1 -Restates`, the forms of
`crdt_model.SEAL_RESTATES` (the product's, the control every configuration above was run in, and
two forms proposed) over the configuration of Seal again, each held to the control history by
history: in the model, over the files `store.py` writes of it, and on real files made by KeePassLib
and merged by KeePassLib and `keepassxc-cli`. Its record is `recorded-restates\`, with the vectors
it prints in `recorded-restates\vectors\`. The section "What a summary entry restates of a decision
told by deletion alone" at the end holds it.

**A further configuration, the ledger of replaced entries**, was added on 2026-11-28 for the report
`measured-compaction.md`: `run.ps1 -Compaction`, the record of kind `replaced` that Compact store and
Seal again write, naming every summary entry a write of the plugin's own replaced, over the
configuration of a store started again: in the model, over the files `store.py` writes of it, and
on real files made by KeePassLib and merged by KeePassLib and `keepassxc-cli`. Its record is
`recorded-compaction\`, with the vectors it prints in `recorded-compaction\vectors\`. The section
"The ledger of replaced entries" at the end holds it.

**A further configuration, a store kept among several**, was added on 2026-12-01 for the report
`measured-kept-store.md`: `run.ps1 -Keeps`, the choice that keeps the store under a key where
several keys are found (`STORE.md` §649), over the configuration of a store started again: in the
model, over the files `store.py` writes of it, and on real files made by KeePassLib and merged by
KeePassLib and `keepassxc-cli`. Its record is `recorded-keeps\`, with the vectors it prints that
differ from the files the product holds in `recorded-keeps\vectors\`. The section "A store kept
among several" at the end holds it.

| Path | What it is |
| --- | --- |
| `model\crdt_model.py` | a copy of `spikes\storage\model\crdt_model.py` with the switches of section "What was added" below; every new switch at its default is the design's model |
| `model\model_ext.py` | a copy of `spikes\storage\probes\crdt\survival\model\model_ext.py`, over the copy above |
| `model\store_runs.py` | the store in the model: the search, the replays, the cost of each decision, the sequences of `EVALUATION.md` section 6 |
| `model\repair_closes.py` | histories the repair of change 7 closes, and histories it leaves |
| `probe\Store.cs`, `probe\host.ps1` | a copy of the survival critique's `Crdt.cs` and `host.ps1`, extended: KeePassLib 2.62 makes and changes the files |
| `probe\kp.py` | a copy of the critique's `kp.py`: the host's driver and `keepassxc-cli merge -s` |
| `probe\store.py` | the store's entries: `KPG.Kind`, `KPG.Data`, `KPG.Mac` under a store key, the identifier of design 3.2 |
| `probe\read.py` | the store's read rule, once, over a dump of a real file |
| `probe\bridge.py` | the model's gate over real files, with the prediction compared at every step |
| `probe\cases.py` | the sequences of B over real files, and the bridge over random histories |
| `probe\growth.py` | the head and the store as the plugin writes, and the read's time |
| `run.ps1`, `compare.py` | the command, and the comparison of a fresh `out\` with `recorded\` |
| `recorded\` | the output of the run the report quotes |
| `recorded-decided\` | the output of the run of the store as decided, which `measured-decided-store.md` quotes |
| `probe\readings.py` | the parts of the two readings of the store as decided (section "The two readings") |
| `recorded-rewrite\`, `recorded-copies\` | the output of the runs of the two readings, which `measured-two-readings.md` quotes |
| `recorded-reading-nothing\`, `-profile\`, `-verb\`, `-cap\`, `-cap-items\` | the output of the runs of the wider readings of a copy, which `measured-copies-extended.md` quotes |
| `probe\rows.py` | the parts of rules per profile (section "Rules per profile") |
| `recorded-rows\` | the output of the runs of rules per profile, which `measured-rules-per-profile.md` quotes |
| `probe\owed.py` | the parts on real files of the forms rules per profile left owed (section "The forms rules per profile left owed") |
| `recorded-owed\` | the output of the runs of those forms, which `measured-rules-owed-forms.md` quotes |
| `probe\s34.py` | the parts on real files of the two forms of S34 (section "The two forms of S34") |
| `recorded-s34\` | the output of the runs of those forms, which `measured-rules-across-levels.md` quotes |
| `model\lost_runs.py`, `compare_lost.py` | the parts of the lost versions a version settles (section "The lost versions a version settles"), and the comparisons of their outputs and of the vectors |
| `recorded-lost\` | the output of those parts, which `measured-lost-settled.md` quotes; `recorded-lost\vectors\` the three files of vectors `vectors.py --lost` prints |
| `model\answer_runs.py`, `probe\answers.py`, `compare_answers.py` | the parts of the standing answers to a renewal in the model and on real files (section "The standing answers to a renewal"), and the comparisons of the vectors |
| `recorded-answers\` | the output of those parts, which `measured-renewal-answers.md` quotes; `recorded-answers\vectors\` the three files of vectors `vectors.py --answers` prints |
| `model\seal_runs.py`, `probe\seal.py`, `compare_seal.py` | the parts of Seal again in the model and on real files (section "Seal again"), and the comparisons of the vectors |
| `model\restart_runs.py`, `probe\restart.py`, `compare_starts.py` | the parts of a store started again in the model and on real files (section "A store started again"), and the comparisons of the vectors |
| `model\restates_runs.py`, `probe\restates.py`, `compare_restates.py` | the parts of what a summary entry restates of a decision told by deletion alone, in the model and on real files (section "What a summary entry restates of a decision told by deletion alone"), and the comparisons of the forms, of the parts run under a form and of the vectors |
| `recorded-restates\` | the output of those parts, which `measured-seal-restates.md` quotes; `recorded-restates\vectors\` the three files of vectors `vectors.py --restates` prints |
| `model\compact_runs.py`, `probe\compact.py`, `compare_compaction.py` | the parts of the ledger of replaced entries in the model and on real files (section "The ledger of replaced entries"), and the comparisons of the earlier parts and of the vectors |
| `recorded-compaction\` | the output of those parts, which `measured-compaction.md` quotes; `recorded-compaction\vectors\` the three files of vectors `vectors.py --compaction` prints |
| `recorded-seal\` | the output of those parts, which `measured-seal.md` quotes; `recorded-seal\vectors\` the three files of vectors `vectors.py --seal` prints |
| `model\keep_runs.py`, `probe\keep.py`, `compare_keeps.py` | the parts of a store kept among several in the model and on real files (section "A store kept among several"), and the comparisons of the earlier parts and of the vectors |
| `recorded-keeps\` | the output of those parts, which `measured-kept-store.md` quotes; `recorded-keeps\vectors\` the three files of vectors `vectors.py --keeps` prints that the product does not hold as they are |
| `recorded-keeps-stop\` | the output of the same parts with the keep's stop (section "A store kept among several, with the stop"), which `measured-kept-store.md` section 15 quotes; `recorded-keeps-stop\vectors\` the three files of vectors `vectors.py --keep-stops` prints that the product does not hold as they are |

**Everything ran twice**, on 2026-11-16, on a machine other measurements were sharing. Every
output of the second run is the same as the record line for line, apart from what `compare.py`
masks (section "Running it").

## What it measures

**A. The model.** The design's model, copied, configured to the store as decided: no witness, no
mark (and with it no link, no pin, no Adopt and no refusal written by Seal again for a marked node),
a revocation that refuses the client's key, the store key carried over a Recreate (the design) and
held by the retirement after a Delete with no Create (change 6), a rule from a node's dialog held in
memory until the next save (change 4), the repair after a Synchronize (change 7), and every file a
gate that writes. Changes 1 to 3 are what the design's model already does: it holds no place, no
limit of 64, and counts as damage only an entry under its own element's identifier. The store adds
acts to the alphabet: a renewal or a pairing again under a key already admitted, Delete of the
authority, Create, a save, and KeePass ending before a save. Then:

- the design's random search, its twelve configurations, 20,000 histories each over two and three
  files with the design's seeds, its exhaustive part and its laws (`store-search`), and the same
  search with no hand deletion or edit of the authority's entry (`store-search-noauth`), which
  separates the losses of the store key that decision 9 accepts;
- the extended model of the survival critique, where an entry sits, the bin and KeePassDroid's
  unchanged Save, every entry counted wherever it sits, its configurations and seeds, and two
  configurations with KeePassDX's merge (`store-ext`);
- the design's 20 replays, under the store and under the store with each decision undone
  (`store-scenarios`);
- each change taken by decision undone in turn, over the same histories as the store, configurations
  B, C, D, E, F, H, I and J2 with two files and C and I with three, with no hand loss of the
  authority's entry (`store-ablations`);
- the sequences of `EVALUATION.md` section 6, under the store and with each decision undone, each
  held to two oracles: what was delivered to that file, and every decision any gate made
  (`store-section6`);
- histories that end wider without the repair, replayed with it (`store-repair-closes`).

**B. Real files.** Every gate act is the model's write path, written into a `.kdbx` by KeePassLib
2.62 as entries with a check keyed by the store key (SHA-256); every other step is KeePassLib's or
`keepassxc-cli`'s. Each file is read by `read.py` and held to every decision any gate made: as
decided, narrower, refuses (and for what scope), or wider.

- `b-merges` (B.1, B.3, B.4): 13 histories over two copies, each ending in KeePassLib's five merge
  methods and four `keepassxc-cli` releases, both directions, 234 cells; and five histories of a
  user node under a rule (moved, duplicated, deleted to the bin, restored, deleted for good), 90
  cells, read on real files only.
- `b-slow`: the KeePassXC cells of `b-merges` for the histories H3, H6, H13 and the copy of a user
  node, 32 cells, both copies saved under the slow derivation of `ground-keepassxc` (Argon2d, 200
  iterations, 64 MiB, 2 lanes) just before the merge, so that the two loads fall in different
  seconds.
- `b-dedupe` (B.2): Create new IDs, then Delete Duplicate Entries, both orders, then a third copy
  synchronized with the result.
- `b-deletions` (B.5): nine kinds of entry deleted at a copy in four ways (to the bin, for good with
  a record, for good with none, to the bin with the bin emptied), the read, Seal again where the
  store is incomplete, then a stale copy merged both ways by Synchronize and by KeePassXC 2.8.0.
- `b-clear`, **added from the desktop measurement**: the same deletions and six prunes, then every
  deletion record removed, the read, and a stale copy merged.
- `b-dupes`, **added from the desktop measurement**: Delete Empty Groups and Delete Duplicate
  Entries on the store as it sits, after two gates revoke the same client, after Duplicate Group of
  the plugin's group with and without " - Copy", and after Duplicate Entry of each kind.
- `b-repair` (B.6): eight histories ending in a Synchronize at gate 0, with the repair written
  inside the save and the merged database then written to the other file (as KeePass writes both),
  with the other file written before the repair, and with no repair; and, **added from the desktop
  measurement**, the same merge as File, Import with each of KeePass's methods, with no repair and
  with the repair at the next save.
- `b-growth` (B.7): one gate, 10 clients, 5 names, 20 ruled nodes, 1,000 writes; the head, the store
  and the read at 10, 100 and 1,000.

**C. The bridge.** At every step of B the model's prediction for the file is compared with the
file, entry by entry and record by record, and the model's read of what the file holds with
`read.py`'s read of the file. `b-random` adds 300 random histories over two and three copies.

## The command

From the branch root, in Windows PowerShell 5.1:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File spikes\storage\probes\store-as-a-whole\run.ps1
uv run --no-project python -I -X utf8 spikes\storage\probes\store-as-a-whole\compare.py
```

`run.ps1 -Parts b-merges,b-slow` runs some parts; `-Parallel n` sets how many run at once, 6 by
default and 8 in both runs here. What a run needs: Windows PowerShell 5.1; `uv`, which provides
Python with the standard library alone; KeePass 2.62 and KeePassXC 2.4.2, 2.6.6, 2.7.12 and 2.8.0,
which `run.ps1` provides and checks through `tools\KeePass.ps1` and `tools\KeePassXC.ps1`. No .NET
SDK: `host.ps1` compiles `Store.cs` with the .NET Framework's own compiler. Nothing shows a window.
Each part writes `out\<part>.txt`; the databases go to `work\`, and none is kept.

**How long**, in seconds, on a machine other measurements were sharing, eight parts at once:

| Part | Run 1 | Run 2 |
| --- | --- | --- |
| `design-full` | 1,446 | 1,569 |
| `store-search` | 1,000 | 1,153 |
| `store-search-noauth` | 889 | 1,042 |
| `store-ablations` | 2,554 | 2,818 |
| `store-ext` | 297 | 322 |
| `store-scenarios`, `store-section6` | 5, 5 | 20, 267 |
| `store-repair-closes` | 171 | 181 |
| `b-growth` | 10 | 25 |
| `b-merges` (alone) | 814 | 797 |
| `b-slow` (alone) | 3,751 | 2,369 |
| `b-dedupe`, `b-dupes` | 5, 15 | 70, 40 |
| `b-deletions` | 221 | 544 |
| `b-clear` | 362 | 931 |
| `b-repair` | 106 | 423 |
| `b-random` | 281 | 763 |

A run of `run.ps1` with every part takes about as long as `b-slow`, an hour here, beside which
the others end in 45 to 50 minutes: the slow derivation is paid at every load of every cell, by
KeePassLib and by `keepassxc-cli`.

## Running it

**How the two runs were made.** Run 1 was `run.ps1 -Parallel 8`; its outputs are `recorded\`. Two
parts were run again on their own, with the same command line `run.ps1` gives them: `b-slow`, whose
first form took every history and was stopped after two histories in about 25 minutes, then
narrowed to the four histories it now holds; and `b-merges`, after the listing of a user node's
copies was sorted by what it reads, since a copy's identifier is random and the first listing
followed it. Run 2 was `run.ps1 -Parallel 8` with every part but those two, which ran on their own
again. `run.ps1 -Parts` empties only the outputs of the parts it is given.

`compare.py` masks the running times, the read's milliseconds in `b-growth.txt` and the time
KeePassLib's Delete Duplicate Entries gives its records, which is the moment it runs; it holds
`design-full.txt` to the design's own record but for the last line.

**Compared.** Every output of run 2 is the same as its record, line for line, with the masks above:
17 files, and `design-full.txt` the same as the design's record but its last line.

**A second boundary.** No figure here depends on the two loads of a KeePassXC merge falling in
different seconds: the store keeps nothing in custom data, and the 32 KeePassXC cells run under the
slow derivation in `b-slow` came out as the same cells under the fast derivation in `b-merges` (24
cells as decided, and 8 of the copy of a user node reading N nothing and the copy read, cell for
cell as in `b-merges`). The column "Second boundary" names the figures that would; none does.

| Figure | Quoted in the report | Recorded | Second run | Reproduced | Second boundary |
| --- | --- | --- | --- | --- | --- |
| The copy with every switch at its default prints the design's record but the time | 2 | 187 lines, the same but the last | the same | yes | no |
| `store-search`: `safety` per cell A to K, two files | 2.1 | 0, 3, 2, 1, 1, 5, 2, 2, 2, 2, 2, 2 | the same | yes | no |
| the same, three files | 2.1 | 0, 2, 2, 0, 0, 0, 0, 1, 1, 1, 0, 2 | the same | yes | no |
| `one-loss` | 2.1 | 1, in C over two files | the same | yes | no |
| accepted copy wider, A to K, two files; three files | 2.1, 5 | 17, 16, 7, 11, 7, 6, 8, 9, 10, 13, 12, 17; 6, 6, 0, 6, 7, 3, 5, 3, 2, 6, 6, 5 | the same | yes | no |
| accepted rule lost before a save, two files; three files | 2.1, 5 | 104, 86, 99, 100, 106, 86, 101, 93, 88, 104, 92, 91; 67, 71, 89, 82, 74, 60, 71, 76, 77, 84, 64, 72 | the same | yes | no |
| repair narrower, two files; three files | 2.1, 2.6 | 49, 23, 16, 31, 29, 22, 20, 27, 25, 49, 74, 70; 32, 16, 21, 19, 16, 16, 12, 17, 8, 43, 43, 47 | the same | yes | no |
| rollback by overwrite, H and I, two files; three files | 2.1, 5 | 167, 34; 244, 66 | the same | yes | no |
| merges only converging narrower, two files; three files | 2.1, 7 | 35; 28 | the same | yes | no |
| repair closed a widening | 2.6, 6 | 1, F over two files | the same | yes | no |
| exhaustive histories; failures; repair writes | 2.1 | 11,110, 47,988, 40,494, 27,930; none; 208 and 172 | the same | yes | no |
| laws of the join | 2.1 | 0 violations in 10,000 | the same | yes | no |
| `store-search-noauth`: `safety` | 2.1, 7 | 1 in D and E over two files, 1 in H over three, none elsewhere, no `one-loss` | the same | yes | no |
| the same: rollback by overwrite H and I; repair narrower | 5, 7 | 170, 44; 267, 76; 20 to 85 and 9 to 40 | the same | yes | no |
| `store-ext`: `safety` | 2.2 | P1 2, P2 1, F 1 and 1, F2 1, DX 1 (two files unless the second F, three) | the same | yes | no |
| `store-scenarios`: fail under the store; hold with a part kept | 2.3 | 3, 9, 10, 15, 16, 18; 10 and 15 with the mark, 18 with the witness; 5 and 6 fail with one gate | the same | yes | no |
| `store-section6`: every outcome of the report's table | 2.4, 5 | as the report's table | the same | yes | no |
| `store-ablations`: every cell of the report's table | 2.5, 6 | as the report's table | the same | yes | no |
| `store-repair-closes`: wider without the repair, C, D, E, F, I, J2; closed | 2.6 | 2, 1, 3, 1, 0, 0; 0 | the same | yes | no |
| `b-merges`: as decided, narrower, wider; cells with a disagreement | 3.1, 4 | 220, 4, 10; 0 | the same | yes | no |
| `b-merges`: N under its own rule in every cell of a user node | 3.2 | gives nothing, 90 cells | the same | yes | no |
| `b-slow`: the KeePassXC cells under the slow derivation | 3.1 | 32 cells, the same as under the fast derivation | the same | yes | the figure itself, and none differs |
| `b-dedupe`: both orders, and the third copy | 3.3 | refuses, nothing served | the same | yes | no |
| `b-deletions`: merges as decided, narrower, refusing, wider | 3.4 | 126, 12, 6, 0 of 144 | the same | yes | no |
| `b-clear`: merges as decided, narrower, wider | 3.5 | 209, 1, 0 of 210 | the same | yes | no |
| `b-dupes`: groups Delete Empty Groups deleted; entries Delete Duplicate Entries deleted per case | 3.6 | 2; 0, 0, 0, 9, 1, 0, 1, 1, 1, 1, 1, 1, 1 | the same | yes | no |
| `b-repair`: every cell of the report's table | 3.7 | as the report's table | the same | yes | no |
| `b-growth`: head bytes, strings, list of replaced heads | 3.8 | 4,280, 24, 33; 5,064, 27, 44; 11,951, 44, 137; 81,551, 272, 1,144 | the same | yes | no |
| `b-growth`: entries, bytes of strings, longest string, longest version list, records | 3.8 | 38, 12,130, 1,165, 0, 33; 39, 13,295, 1,528, 1, 54; 57, 25,838, 4,598, 7, 222; 285, 157,631, 37,830, 36, 2,008 | the same | yes | no |
| `b-growth`: file bytes | 3.8 | 8,055; 8,871; 16,039; 90,167 | 8,055; 8,887; 16,039; 90,183 | differs by some bytes | no |
| `b-growth`: the read, ms | 3.8 | 1.8; 1.0; 1.3; 13.9 | 3.5; 1.1; 1.9; 16.3 | differs, a time | no |
| `b-random`: steps; entry disagreements; read differences; `safety` | 4 | 1,416; 3; 16; 0 | the same | yes | no |
| `b-random`: files at the end against every decision | 4 | 397, 91, 73, 163 | the same | yes | no |
| the bridge's disagreements per part (`b-dedupe`, `b-deletions`, `b-clear`, `b-dupes`, `b-repair`) | 4 | 2 and 6, 0 and 18, 0 and 15, 9 and 2, 0 and 0 | the same | yes | no |

## What was added to the copied model

Each line added or changed carries "ADDED (store-as-a-whole)". With every new switch at its default
the copy prints the design's record (`design-full.txt` against
`spikes\storage\model\recorded\results-full.txt`, every line but the time).

`crdt_model.py`:

1. **Switches** in `Flags`, each defaulting to the design: `witness` (the gate writes the witnesses;
   `T` reads them), `mark` (the mark, the pin, Adopt, and the refusal Seal again writes for a marked
   node), `revkey` (a revocation refuses the client's key), `keyretire` (a retirement with no
   authority after it carries the store key), `pending` (a rule from a node's dialog waits in memory
   for the next save), `repair` (change 7), `gates` (how many files write; 0 is every file),
   `newacts` (the store's acts in the alphabet), `idealkeys` (the oracle reads under every key of
   the lineage). `Flags.but` copies a preset with changes. Presets: `IDEAL`, the oracle, which under
   the design's alphabet reads exactly as `FULL`; `STORE`, the store as decided.
2. **Clients and keys.** A client is a key and its certificates are `c0`, `c0.1`, `c0.2`;
   `rtuple` gives what a revocation refuses. Revoke writes a revocation for each certificate of the
   key admitted at that gate, which under the design's alphabet is the single certificate.
3. **Store keys.** An element has a key label; the store keys a file holds are those of its own
   authorities and, with `keyretire`, the key a retirement carries (`El.carry`). An element verifies
   under a key held; a head's or a decision's deletion record is read by its keyed tag, so only
   under a key held. Every element is written under the key the gate holds (`wkey`); under the
   design's alphabet that is always `K`. Recreate carries the served authority's key, as the design
   does.
4. **New acts**: `renewcert` (a renewal, or a pairing again, under a key admitted at that gate,
   unless its renewals are refused forever), `delauth` (Delete of the authority with no Create; with
   `keyretire` the retirement carries the key), `create` (Create when no authority stands: under the
   key held, or under a new key when none is held), `quit` (KeePass ends before a save: what waits
   in memory is gone), `plantk` (a file made by somebody holding the store key: a version granting
   read and write at N that names every version present, and a head), `dedupe` (Delete Duplicate
   Entries after an import with new identifiers: of an element and its copy, the original goes, with
   a record).
5. **Change 4.** With `pending`, a rule is written to the gate's copy in memory and the file on
   disk is kept beside it (`Rep.disk`); another program reads the file on disk; a save, any write of
   the plugin's own, and KeePass's own merges and imports there write it; while a rule waits, no
   other program changes that copy. `quit` restores the file on disk.
6. **Change 7.** `merge_step`: after a Synchronize at a gate, `repair` writes, inside that save, a
   refusal in force before and not after, a removal of a name a removal held off the list before,
   and for a register whose value gives more after than before, a version holding the earlier value
   met with what stands, naming nothing, then a head. Not decisions, so the oracle does not hold
   them. Counted as `info:repair-writes`, `info:repair-closed` (a file wider before the repair and
   not after it), `info:repair-left-wider` and `info:repair-narrower` (a file narrower than the
   oracle after the repair and not before it). A first form wrote the earlier value itself; when
   nothing stood after the merge it granted alone, in the history `rule 2 root inherit; revoke 2 c0;
   del 2 (auth) 1; create 2; merge kp_sync 1 2` of the extended model with KeePassDX, where file 1
   gave read at the root; no output of that form was kept.
7. **Without the mark** a node reads no mark, a rule sets none, a save writes no pin, Adopt does
   not apply, and Seal again writes no refusal for a marked node; a copy of N made while N has a
   rule in the store is counted, and a copy wider than N is `accepted:copy-wider` (decision 16).
8. **The checks.** `narrower_than`, the other direction of `narrower`; a property beginning
   `accepted:` (a residue a decision accepts) or `info:` is counted once a history and ends no
   history; KeePass ending before a save with a narrowing waiting is `accepted:unsaved-rule-lost`
   (decision 13); every copy saves before the convergence check; a convergence that differs from
   the oracle under the store's acts is labeled wider or not wider.
9. **Alphabets and searches** take the flags; `maxclients` (3 unless the growth probe raises it);
   the exhaustive part saves each rule of its divergence under `pending`.

`model_ext.py`: the file on disk carried by its clone, read by its merges and its `over`; no bin,
restore, touch or empty while a rule waits in that copy; its alphabet and search take the flags. Its
`run` ignores `accepted:` and `info:`, which it never produces.

## What was changed in the copied probe

- `Store.cs`, from `Crdt.cs`: an element carries any `KPG.` strings it is given, `KPG.Data`
  protected for an authority and for a retirement that carries the store key; the check and the
  identifier are made by `store.py`, with a key, where `Crdt.cs` used a SHA-256 with no key; the
  dump carries every `KPG.` string, each entry's parent, and every group; the user tree has fixed
  identifiers and an entry N and a group Other; added commands: `kdf` (the slow derivation), `move`,
  `dup`, `restore`, `dupgroup`, `deg`; `bin` and `delrec` take a group too, and `empty` empties
  groups in the bin.
- `host.ps1`: compiles `Store.cs`, into `bin\` under a name made from the source's hash, so that a
  host still running keeps its build.
- `kp.py`: this family's paths; the host started without `PSModulePath`, so that a Windows
  PowerShell started from PowerShell 7 loads its own modules; the dump read for `Store.cs`; `uid`
  removed; the merge's timeout 600 s for the slow derivation.

## Defects and limits

Reported, not fixed.

- **The design's model holds no place.** Change 1 is run only in the extended model, where an entry
  sits in the store group or the bin, and on real files; an entry moved to another group is run on
  real files alone.
- **The oracle reads under every store key of the lineage.** After the authority's entry is deleted
  or edited by hand and Create starts a new key, the store passes over what was written under the
  lost key, as decision 9 and `EVALUATION.md` 4.3 accept, while the oracle still holds it: a rule
  set again after that reads as wider than the old rule. `store-search-noauth` and the ablations
  leave these losses out; `store-search` and `store-ext` keep them.
- **The model's renewal check** counts a renewal asked of a client whose certificate chains to an
  authority no longer served, which no client can reach.
- **Change 4 in the model**: while a rule waits in a copy, no other program changes that copy, and a
  copy of N is not made there; so the counts of `accepted:copy-wider` differ between the store and
  the store with change 4 undone for that reason.
- **The repair in `b-merges`, `b-deletions` and `b-clear`** runs after KeePassLib's Synchronize into
  one file; only `b-repair` writes the merged file to both files, as KeePass does. That KeePass's
  save events fall where the repair needs them is the desktop measurement's, not run here.
- **The probe's imitations**: the bin, the unchanged save, Duplicate Entry and Duplicate Group, the
  restore from the bin and the move are done through KeePassLib's object model, not by the commands
  in KeePass's window; Delete Duplicate Entries, Delete Empty Groups and the merges are KeePassLib's
  own methods. The restore puts N into the root group rather than the group it left: the store needs
  nothing above KDBX 4.0, and a previous parent with no other 4.1 feature is dropped when the file
  is written (`RESULTS.md` 2.1), so the probe finds none. N's rule names N and follows it wherever
  it is.
- **`read.py` and the model differ in two readings, by construction**: with no store key held,
  `read.py` cannot tell a head's deletion record from any other and answers `nostore`, where the
  model reads the tag without the key and answers `incomplete`; both serve nothing. A foreign
  authority verifies in `read.py` under the key its own document holds, so its key is held; in the
  model nothing foreign verifies. Either way two authorities stand and nothing is served.
- **Delete Duplicate Entries dates its records at the moment it runs**, where the files' times are
  invented from 2026-01-01; the bridge's record times disagree there, and a later merge meets
  records dated after every entry.
- **`read.py` lists a renewal answer only for a client the file still names**, where the model
  lists every client it paired; seven steps of `b-random` differ in that listing alone.
- **The repair in the model writes under the key it last held** even where the merge left the file
  holding none; a plugin would hold the key in memory from before the merge. Such a file serves
  nothing either way.
- **The read is timed in Python**, in a console, not in the plugin's C# on KeePass's thread.
- **Every file is under the fast derivation** (AES-KDF, one round) but in the cells of `b-slow`.

## Not run

- Nothing in a window, nothing on a phone, no second KeePass instance with the plugin: several gates
  are files that each write through the model's write path.
- The plugin's API (`EVALUATION.md` section 9, run 1).
- Rows 5, 12, 13 and 22 of `EVALUATION.md` section 6: a node's place decided by a merge, a former
  bin becoming a group, a rule narrowed while a save runs, and two files with the same entries
  answering differently, which the formal critique's model measures; that model was not run on the
  store.
- A renewed store key at Recreate; kdbxweb, pykeepass, Keepass2Android and KeePassDX as programs
  (KeePassDX's merge is run only as the extended model's reading of it); XML Replace.
- A clock behind on real files beyond a deletion record dated at the start of the times.
- The limit of 64 as a switch: the design's model holds none, so dropping it is what the model
  already runs; the formal critique's CE5 is where the limit was measured.

## The store as decided

Added on 2026-11-16 for `papers\ground\measured-decided-store.md`, after two decisions changed what
the store is: no repair after a Synchronize (the plugin puts nothing back after a merge), and the
history rule (a record counts in its current version when that version passes its check, or else in
the newest item of the entry's history that passes; only an entry of the store with no passing
version, or a missing summary entry, stops the whole database). Everything else is the store of the
first record: no witness, no mark, several gates, a revocation naming the client's key, the store
key carried over a Recreate and kept in the retirement after a Delete, no memory on the gate's
machine.

### What it runs

`run.ps1 -Decided` runs these parts, each into `out\decided\<part>.txt`, held to
`recorded-decided\` by `compare.py --decided`:

| Part | What it is |
| --- | --- |
| `store-search`, `store-search-noauth`, `store-ext` | the model's searches of the first record, the repair switched off. The model holds no history of an entry, so a hand edit is still damage there; the history rule is run on files |
| `b-merges`, `b-dedupe`, `b-deletions`, `b-clear`, `b-dupes`, `b-random` | the same cells as the first record, with no repair after any Synchronize and every file read under the history rule |
| `b-repair` | the same histories, in the modes with no repair only: the Synchronize at gate 0 with both files written, and each File, Import method with no repair |
| `b-growth` | B.7 again, read under the history rule |
| `b-history` | new: each kind of store entry edited at copy 0 by an operation of KeePass's own, then copy 0 read, each copy merged with the other by Synchronize and by KeePassXC 2.8.0, and copy 0 after the gate writes again; each read under the history rule and under the plain stop of the first record |

**`b-history` in full.** The base is `revoke 0 c0; recreate 0; pair 0; padd 0 pg; prem 0 pf; rule 0
N none; renew 0 c1 forever; Synchronize 1 from 0`, so that both copies hold an authority, a
retirement, an admission record (c1), a revocation (c0), a profile addition (pg), a removal (pf), a
rule version (N, nothing), a renewal answer (c1, refused forever) and a summary entry. A tenth kind,
the retirement that holds the store key, has `delauth 0` before the Synchronize; no authority is
served there, so each of its reads is followed by Create at that copy and read again. The
operations, each made by KeePassLib in copy 0 as KeePass's own commands make them
(`CreateBackup` with the database, which trims the history to the database's limits):

| Operation | What `Store.cs` does |
| --- | --- |
| `dialog` | the entry dialog: the first character of the record's subject in `KPG.Data` changed |
| `field` | the entry dialog: `KPG.Data` deleted |
| `quick` | a quick edit, Expires: Now, which the check does not cover |
| `move`, `bin`, `delete` | moved to the group General; deleted to the recycle bin; deleted for good with a deletion record |
| `edits10`, `edits11` | the dialog edit and then 9 or 10 dialog edits of the title: 10 or 11 edits under KeePass's default limit of 10 history items |
| `quick10` | the dialog edit and then 10 quick edits |
| `off` | the database's limit of history items set to 0 in both copies, then the dialog edit |

Ten kinds by ten operations by six columns, less the gate's own write for the tenth kind, are 590
cells.

**Left out, to keep both runs within the time set for them**: `b-slow`, whose 32 cells came out the
same as the fast cells in the first record and whose question, the seconds of two loads, touches
nothing this store keeps; `store-ablations`, `store-scenarios` and `store-section6`, whose records
already hold a column with the repair undone; `store-repair-closes`, which is about the repair; and
`design-full`, which checks the copy of the design's model and is unchanged.

### The command

From the branch root, in Windows PowerShell 5.1:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File spikes\storage\probes\store-as-a-whole\run.ps1 -Decided -Parallel 8
uv run --no-project python -I -X utf8 spikes\storage\probes\store-as-a-whole\compare.py --decided
```

A run of every part empties `out\decided\` and the databases of this configuration, `work\d-*`,
and nothing of the first record's. Both runs here were made under an ordinary user token, eight
parts at once.

**How long**, in seconds:

| Part | Run 1 | Run 2 |
| --- | --- | --- |
| `store-search` | 456 | 426 |
| `store-search-noauth` | 401 | 381 |
| `store-ext` | 136 | 131 |
| `b-merges` | 91 | 96 |
| `b-random` | 95 | 100 |
| `b-clear` | 90 | 95 |
| `b-history` | 75 | 95 |
| `b-deletions` | 60 | 65 |
| `b-repair`, `b-dupes`, `b-growth`, `b-dedupe` | 20, 10, 10, 5 | 20, 10, 5, 5 |

**Compared.** Every output of run 2 is the same as `recorded-decided\` line for line, with the masks
of "Running it": 12 files.

| Figure | Recorded | Second run | Reproduced |
| --- | --- | --- | --- |
| `store-search`: `safety` per cell A to K, two files; three files | 0, 3, 2, 1, 1, 6, 2, 2, 2, 2, 2, 2; 0, 2, 2, 0, 0, 0, 0, 1, 1, 1, 0, 2 | the same | yes |
| `store-search`: accepted rule lost before a save, two files; three files | 86 to 106; 60 to 89, each cell as in `recorded\` | the same | yes |
| `store-search`: exhaustive histories; failures | 11,110, 47,988, 40,494, 27,930; none | the same | yes |
| `store-search-noauth`: `safety` | 1 in D and E over two files, 1 in H over three, as in `recorded\` | the same | yes |
| `store-ext`: every line | as in `recorded\` but the first line | the same | yes |
| `b-merges`: as decided, narrower, wider | 221, 3, 10 | the same | yes |
| `b-merges`: N under its own rule in every cell of a user node | gives nothing, 90 cells | the same | yes |
| `b-deletions`: as decided, narrower, refusing, wider | 126, 12, 6, 0 of 144 | the same | yes |
| `b-clear`: as decided, narrower, wider | 210, 0, 0 of 210 | the same | yes |
| `b-dedupe`, `b-dupes` | every outcome as in `recorded\` | the same | yes |
| `b-repair`: the 96 cells of the modes with no repair | as in `recorded\`, cell for cell; R1 and R8 wider at gate 0 and in file 1 | the same | yes |
| `b-random`: steps; `safety`; files at the end against every decision | 1,419; 0; 171, 406, 93, 54 | the same | yes |
| `b-growth`: every size | as in `recorded\` | the same | yes |
| `b-history`: under the history rule, as decided, narrower, refusing, wider | 390, 28, 172, 0 of 590 | the same | yes |
| `b-history`: the 500 reads before any write, under the plain stop | as decided 214, narrower 8, refusing 278, wider 0 | the same | yes |

### What was added for it

Each line added or changed carries "ADDED (decided store)". With the switch off, every part prints
what it printed before: `b-dedupe`, `b-dupes`, `b-repair`, `b-merges`, `b-growth` and
`store-scenarios` were run again after the addition and came out the same as `recorded\` line for
line, with the masks of "Running it".

- `Store.cs`: `dump <path> h`, the dump with a line for each history item of each entry;
  `history-edit`, the four edits of the table above; `limits`, the database's limit of history
  items.
- `kp.py`: `dump(path, history=True)` reads those lines.
- `read.py`: `read(dump, history=True)`, the history rule: an entry is the store's when any of its
  versions carries a `KPG.` string; a store key is found in any version of an authority or a
  retirement; an entry counts in its current version when that version passes, or else in its
  newest history item that passes; only an entry with no passing version is damage. With `history`
  off it reads as before and counts nothing new.
- `bridge.py`: `decide()`: no repair unless a mode asks for it, dumps with history, every read under
  the history rule, and the model adopting an entry as intact when any of its versions passes. Its
  databases go to `work\d-<tag>`.
- `cases.py`: `--decided`, which calls `decide()`; the part `history`; and in `repair`, with the
  switch on, only the modes with no repair.
- `growth.py`: `--decided`. `store_runs.py`: `--decided` for `search`, `search-noauth` and `ext`,
  with the repair off.
- `run.ps1`: `-Decided`. `compare.py`: `--decided`.

### Defects and limits of this configuration

Reported, not fixed.

- **The model holds no history of an entry.** In the model's searches an edit is damage, as in the
  first record; the history rule is run on files only (`b-history`, `b-random`).
- **The plugin writes nothing again for a record that counts by its history** in this
  configuration: the next write of the plugin leaves the edited entry as it is, and the summary
  entry it writes restates what is in force as before. Writing such a record again at the plugin's
  next own write is the configuration of "The two readings" below.
- **A store entry is recognized as damaged only under a key the file holds.** An authority, or a
  retirement that holds the store key, with no passing version leaves no key in the file, so the
  read answers `nostore` and the model `incomplete`, as in the first record's defect of the same
  kind; both serve nothing.
- **`read.py` lists a renewal answer only for a client the file still names** (the first record's
  defect): 93 of the 121 read differences of `b-history` are this, each in a copy where c1's record
  is gone or names a retired authority; the other 28 are `nostore` against `incomplete`.
- **KeePassLib stands for KeePass's window**: the entry dialog and the quick edit are `CreateBackup`
  with the database, then the change, then the modification time, as `edited-refusals` stands for
  them.
- **The first run after `Store.cs` changes compiles it in every part at once**, and parts that
  start together can fail to write the same `bin\Store-<hash>.dll` (CS0016, the file in use). Such a
  part ends at once with that error in its `.err`; running it again uses the file the others wrote.
  It happened once here: after the record, local names of the probe were renamed for the spelling
  check, and of the five parts run again to confirm the record, three failed so; run again, all
  five printed `recorded-decided\` line for line.
- **Only Synchronize and KeePassXC 2.8.0** merge the edited copy in `b-history`; the other methods
  of KeePassLib and releases of KeePassXC were run on edited records in `edited-refusals`, on a
  store without summary entries.

### Not run in this configuration

- Seal again after a stop of `b-history`; an edit in both copies; an edit by pykeepass or by a phone
  program; Database Maintenance's history page; a history item edited by script. Each was run on a
  store without summary entries in `edited-refusals`.
- Everything the first record does not run.

## The two readings

Added on 2026-11-16 for `papers\ground\measured-two-readings.md`. The run of the store as decided
left two readings open. **Reading 1**, since decided: whenever the plugin writes to the store
anyway, it also writes again every record that counts only by its history, so that the written
version is current again; never after a merge and never on a read. **Reading 2**, to be decided from
this run: a record that can only take access away counts from any entry whose content passes the
check, whatever the entry's identifier; a record that gives access never counts from a copy. Each
reading is a configuration of its own on top of the store as decided: `run.ps1 -Rewrite` and
`run.ps1 -Copies`.

### What they run

**`-Rewrite`**, into `out\rewrite\`, held to `recorded-rewrite\` by `compare.py --rewrite`. After
every gate act (never after a merge, an import or a read), `bridge.py` reads the file under the
history rule and writes again every record that counts by a history item, from that item, through
`Store.cs rewrite`. Two forms, each a set of parts; the parts ending in `-cleared` are the second:

| Form | What `Store.cs rewrite` does to the entry |
| --- | --- |
| `backup` | the edited version put into the history first, as an edit through KeePass's own path does (`CreateBackup` with the database, which trims the history to the database's limits); then every `KPG.` string of the history item that passes, with its protection, becomes current, and every other `KPG.` string of the current version goes |
| `cleared` | the same, with the entry's history emptied instead of the edited version put into it |

Both keep the entry's identifier, place, title and every string the check does not cover, and set
the modification time to the time of the gate's act.

| Part | What it is |
| --- | --- |
| `one` | each kind of store entry of `b-history` and each of its ten operations at copy 0, then one write of the gate's own (a profile name added; Create for the retirement that holds the store key); the read, the entry's versions, further edits until the store refuses (a dialog edit of the payload, then of the title, at most 12), and the write's file merged with the unedited copy 1 by Synchronize and by KeePassXC 2.8.0 both ways. 100 cells, each with a write and four merges |
| `alternate` | for each of the ten kinds, edits and the gate's writes alternating: 1 edit then a write for 22 cycles, 3 for 8, 10 for 3, 11 for 2; and 1 edit then 12 writes alone |
| `two` | two gates, for the nine kinds with an authority: the record edited at copy 0 and synchronized into copy 1, then both gates writing (`same`), gate 0 writing and then copy 1 editing again (`later`), and the reverse (`earlier`); each followed by Synchronize, Import with Overwrite if newer, Overwrite existing, Keep existing and Create new IDs, and KeePassXC 2.8.0, each into 0 and into 1 (12 merges), and the gate at the target writing again; 324 merge cells. Then five rounds of: an edit at 0, Synchronize into 1, both gates write, Synchronize into 0 and into 1 |
| `prune` | two gates: the record edited at copy 0; gate 1 makes a decision that takes the record out of its copy with a deletion record (revokes c1, recreates the authority, removes pg, sets N to read and write, allows renewals of c1); gate 0's write writes the record again, after gate 1's decision and before it; then the 12 merges; 120 merge cells |
| `b-random` | `cases.py random 300 7`, which holds the model's edit among its faults, with the rewrite after every gate act |
| `two-none`, `prune-none` | the control: `two` and `prune` with nothing written again (`--rewrite none`) |

**`-Copies`**, into `out\copies\`, held to `recorded-copies\` by `compare.py --copies`. Every read
by `read.py` with `copies`: an entry whose identifier fails but whose content passes the check under
a store key the file holds is read as the record under the identifier its content gives, when the
record is a revocation, a retirement (its refusal; a store key is never taken from a copy), a
profile removal, or a version whose value refuses everything (a rule of nothing, renewals refused
forever). An admission, a profile addition, an authority, a version of any other value and a summary
entry never count from a copy. Two variants: `held`, where such a record is held to the completeness
check like any record, so that a record no summary entry restates stops the store; and `exempt`, in
the parts ending in `-exempt`, where it is not. A gate act is refused where the reading stops the
store and the model, which holds no reading of copies, would write.

| Part | What it is |
| --- | --- |
| `b-merges`, `b-dedupe`, `b-deletions`, `b-clear`, `b-dupes`, `b-repair`, `b-random` | the parts of the store as decided, the same cells, read with copies |
| `copies` | copies that are not an import, for five kinds that count from a copy and four that never do: Duplicate Entry; the duplicate moved to another group (KeePass's copy and paste stood in for); in the recycle bin; then Delete Duplicate Entries; the original deleted for good with and with no record; the original deleted with a record, the copy carried into copy 1 and deleted at copy 0, then KeePassXC 2.8.0 and Synchronize into copy 0; for the rule and the renewal answer, the original replaced by a widening version and then every merge both ways. Then the combination with writing again: the ten histories whose Create new IDs cell into copy 1 is wider in the store as decided, each import followed by the gate's write, the records counted from copies written under the identifiers their content gives (`Store.cs recanon`), a summary entry restating them, and Synchronize both ways |

### The command

From the branch root, in Windows PowerShell 5.1:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File spikes\storage\probes\store-as-a-whole\run.ps1 -Rewrite -Parallel 6
uv run --no-project python -I -X utf8 spikes\storage\probes\store-as-a-whole\compare.py --rewrite
powershell.exe -NoProfile -ExecutionPolicy Bypass -File spikes\storage\probes\store-as-a-whole\run.ps1 -Copies -Parallel 6
uv run --no-project python -I -X utf8 spikes\storage\probes\store-as-a-whole\compare.py --copies
```

A run of every part of a configuration empties its own output and databases (`work\wb-*`,
`work\wc-*` and `work\wn-*`, or `work\ch-*` and `work\ce-*`) and nothing of the other
configurations'. Both runs here were made under an ordinary user token, the two configurations at
once, six parts each.

**How long**, in seconds:

| Part | Run 1 | Run 2 |
| --- | --- | --- |
| `one`, `one-cleared` | 131, 130 | 136, 136 |
| `alternate`, `alternate-cleared` | 55, 55 | 70, 75 |
| `two`, `two-cleared`, `two-none` | 90, 80, 50 | 95, 90, 55 |
| `prune`, `prune-cleared`, `prune-none` | 25, 25, 20 | 30, 30, 25 |
| `b-random`, `b-random-cleared` (rewrite) | 115, 85 | 131, 100 |
| `b-merges`, `b-merges-exempt` | 156, 146 | 156, 141 |
| `b-clear`, `b-clear-exempt` | 141, 110 | 136, 100 |
| `b-random`, `b-random-exempt` (copies) | 141, 90 | 130, 80 |
| `b-deletions`, `b-deletions-exempt` | 85, 85 | 85, 85 |
| `copies`, `copies-exempt` | 55, 55 | 50, 30 |
| `b-repair`, `b-dupes`, `b-dedupe`, each variant | 25 and 20, 10, 5 | 25 and 20, 10, 5 |

**How the two runs were made.** Run 1 of `-Rewrite` was made twice: the first run picked the entry
to edit afresh at each cycle of `alternate` and each round of `two`, which for a profile addition
picked the newest addition, the addition the gate's own write had just made; the pick was fixed to
the same entry (the newest summary entry for the summary entry, since every write replaces it), the
control parts were added, and the whole configuration ran again as run 1. In run 1 of `-Copies`, the
part `copies` printed the identifier an import drew for each copy and was run again on its own with
the identifier left out. Run 2 was every part of both configurations.

**Compared.** Every output of run 2 is the same as its record line for line, with the masks of
"Running it": 12 files of `recorded-rewrite\` and 16 of `recorded-copies\`.

| Figure | Recorded | Second run | Reproduced |
| --- | --- | --- | --- |
| `one`, both forms: the reads after the write and after each merge | A 337, K 18, R 124, n 20, x 1; none wider | the same | yes |
| `one`: dialog, field, edits10, each kind with an authority and the key carrier | written again 1, as decided after the write and in all 4 merges; then 10 further edits as decided, the 11th refuses | the same | yes |
| `alternate`, both forms: every kind, 1, 3 or 10 edits between writes | as decided through every cycle (22, 8, 3), never a stop | the same | yes |
| `alternate`: 11 edits between writes | the store refuses at the 11th edit; nothing is written again | the same | yes |
| `alternate`, `backup`: history after each write | grows by 2 a cycle to the limit of 10, the passing version current | the same | yes |
| `alternate`, `cleared`: history after each write | 0 | the same | yes |
| `two`, both forms and the control: 324 merge cells | as decided in all 324 | the same | yes |
| `two`, five rounds: history of the record after each round, `backup`; `cleared`; the control | 3, 6, 9, 10, 10; 1 in every round; 1, 2, 3, 4, 5 with the current version failing | the same | yes |
| `prune`, both forms and the control: 120 merge cells | as decided 110, narrower 4, wider 6, each the same cell in the control; every wider cell Create new IDs into copy 0 | the same | yes |
| `b-random` (rewrite), both forms | as in `recorded-decided\`: 1,419 steps, 0 failures of `safety`, files 171 wider, 406, 93, 54; no record written again (the random edits fall on summary entries, revocations and retirements, and none was followed by a write at that file while it counted by its history) | the same | yes |
| `b-merges` held; exempt | as decided 220, narrower 3, refuses 10, wider 1; as decided 226, narrower 3, refuses 2, wider 3 | the same | yes |
| `b-deletions`, `b-clear`, `b-repair`, both variants | every cell as in `recorded-decided\` | the same | yes |
| `b-dedupe`, `b-dupes`, both variants | every outcome as in `recorded-decided\` | the same | yes |
| `b-random` (copies), held; exempt | 1,418 steps, files 169 wider, 406, 93, 56, 1 gate act refused; 1,419 steps, 169, 407, 93, 55, none refused | the same | yes |
| `copies`: the combination, held; exempt | as in the report's section 3.5 | the same | yes |

### What was added for them

Each line added or changed carries "ADDED (two readings)". With the new switches off, every part
prints what it printed before: `b-dedupe`, `b-dupes`, `b-repair`, `b-merges`, `b-growth` and
`store-scenarios` of the first record and `b-history`, `b-merges`, `b-dedupe`, `b-dupes`,
`b-repair`, `b-random` and `b-growth` of the store as decided were run again after the addition and
came out the same as their records line for line, with the masks of "Running it".

- `Store.cs`: `rewrite <path> <uuid> <t> <form> <index>`, the record written again from the history
  item `index`, in the form `backup` or `cleared`; `recanon <path> <copy> <uuid> <t>`, a record
  counted from a copy written as a new entry under the identifier its content gives.
- `read.py`: `read(dump, history, copies)`; the answer also names each record that counts by a
  history item (`byhist`), the store keys held (`held`) and each record counted from a copy
  (`fromcopy`); with `copies`, the count `fromcopy`.
- `bridge.py`: `rewrite(form)` and `copies(variant)`, each the store as decided as well; `rd`, the
  read of the configuration; `rewrite_again`, run after every gate act under `rewrite`; `recanon`;
  a gate act refused under `copies` where the reading stops the store; `outcome` reads a dump
  already made when given a dump; the databases of a configuration under `work\<prefix><tag>`, the
  prefix of the store as decided still `d-`.
- `cases.py`: `--rewrite FORM` and `--copies VARIANT`; `random` counts the records written again
  or the gate acts refused.
- `readings.py`: new, the parts `one`, `alternate`, `two`, `prune` and `copies`.
- `run.ps1`: `-Rewrite` and `-Copies`. `compare.py`: `--rewrite` and `--copies`.

### Defects and limits of these configurations

Reported, not fixed.

- **The model holds neither reading.** Under `-Rewrite` it holds the written version and its time,
  and KeePassLib keeps the target's time where both current versions are the written version, so
  `two` lists entry disagreements of the modification time alone. Under `-Copies` its read differs
  from `read.py`'s wherever a copy counts; those differences are listed in the parts of the store
  as decided and not in `copies`.
- **The model's write path does not prune by the reading of copies.** A plugin whose next write
  takes out what its read finds retired or revoked would, after a retirement counted from a copy,
  take out the authority that retirement names. The combination in `copies` shows it once the
  record is written under its own identifier (H13 then holds no store key); without that, the probe
  writes as the model does and does not show it.
- **Seal again** stands for the summary entry a write would carry in the combination; the plugin's
  own Seal again after a stop by a copy was not run.
- **A retirement that settles which authority is served**, where two stand, gives access; the
  reading counts it as a refusal. No cell here holds two standing authorities at the import.
- **The rule model holds one value per node**, so a version that narrows for one profile and widens
  for another cannot be written here.
- **KeePass's copy and paste** is stood in for by Duplicate Entry and a move; the window's own paste
  was not run.
- **KeePassLib stands for KeePass's window** in every edit, as in the store as decided.

### Not run in these configurations

- Writing again as a new entry beside the edited entry, its old entry replaced through the summary
  entry: the identifiers of this store are made from the content, so such a record is a new record
  under a new identifier, and every later record that names the old record would have to name the
  new record too.
- KeePassXC releases other than 2.8.0, the slow derivation, and a history limit other than 10 and 0
  under the rewrite; a merge of copies under KeePassDX's reading.
- The reading of copies in the model's searches.
- Everything the store as decided does not run.

## The wider readings of a copy

Added on 2026-11-17 for `papers\ground\measured-copies-extended.md`. The reading of a copy that
`-Copies` runs counts a rule version only where it refuses everything, and left open what a copy of
any other version, of a removed rule, of a retirement where several authorities stand, of the key
carrier and of a summary entry may do. These configurations define that for every kind of record
and measure each definition: `run.ps1 -Reading <name>`, each the store as decided as well.

### What they run

**What every reading here has in common.** A copy is an entry whose content passes the check under a
store key the file holds through its own records, under an identifier its content does not give. A
revocation, a retirement and a profile removal count from a copy as under `-Copies`, with a
difference: a retirement read from a copy refuses the authority it names and never leaves another
authority served; which authority is served is decided by the file's own records. A copied rule
version or renewal answer never joins its object's versions: it replaces no version of the file's
own and grants nothing. It is applied as a limit, a document combined with the file's own rule of
the object word by word, each word given only where both give it. It limits unless a version the
file reads names it as replaced, or another passing copy does, or the file holds the version itself.
A rule version or renewal answer the gate writes names, as replaced, the copies of that object's
versions the file reads. A store key is never taken from a copy, and an admission, a profile
addition, an authority and a summary entry's presence never count from a copy. Held to the
completeness check, a copy that takes away what no summary entry in force restates stops the store;
exempt, it does not.

| `-Reading` | How far a copied rule version or renewal answer limits |
| --- | --- |
| `nothing` | only a copy that refuses everything: the reading `-Copies` runs, with the retirement as above |
| `profile` | per profile the copy names: where the file's own rule of the node names the profile and the copy grants within what that rule grants, the profile gets what the copy grants; where the file's own rule does not name the profile, or the file holds no rule of the node, only a copy that grants the profile nothing limits |
| `verb` | per profile the copy names: every word the copy does not grant is taken away. A profile the copy does not name is left alone |
| `cap` | the same, and a profile the copy does not name gets at most what arrives from above: the copy combined with the file's own rule as two versions made apart are |
| `cap-items` | `cap`, and a copy of a summary entry gives its items: a restated revocation, retirement or removal as that refusal, a restated version as a copy of that version; never its presence |

Each reading writes into `out\reading-<name>\` and is held to `recorded-reading-<name>\` by
`compare.py --reading-<name>`. The parts ending in `-exempt` are the variant exempt from the
completeness check; the others are held to it.

| Part | What it is |
| --- | --- |
| `b-merges` | the 13 histories of the store as decided and nine further histories, each ending in KeePassLib's five merge methods and four `keepassxc-cli` releases, both directions: 396 cells, and the 90 cells of a user node. The further histories: H14 a version that narrows a profile and widens the other; H15 a rule that grants nothing, then widened for a profile; H16 a narrowing on a node below a wider rule, where the stale copy holds no rule of the node; H17 a rule removed where the node above gives less; H18 a rule removed where the node above gives more; H19 a rule changed to other words, neither within the other; H20 a rule narrowed for a profile at a gate and widened for the other profile at the other gate; H21 a rule that names a profile less, which inherits again below a narrower rule; H22 two authorities standing after both gates recreate apart, and gate 0 keeping its own |
| `b-dedupe`, `b-deletions`, `b-clear`, `b-dupes`, `b-repair` | the parts of the store as decided, the same cells |
| `b-random` | `cases.py random 300 7`, its alphabet with five rules per profile for the root and for N and the act `keep` added |
| `copies` | the part of `-Copies`, with a rule per profile among its kinds and the gate's own write beside a copy; a replaced narrowing and what clears a limit a copy sets (a second import, a Synchronize, the rule set again with and without the gate naming the copies it read, Seal again, the copies deleted by hand); the ten histories whose import ends wider in the store as decided and six of the further histories, each import followed by Seal again where the reading stops the store, an edit of the authority's entry, the gate's write with the decided rewrite (`backup`) and nothing written from a copy, then Synchronize both ways and every copy deleted by hand; and, as the control, the combination of `-Copies` that writes a copied record under its own identifier |
| `kinds` | three kinds read from a copy or not over the same file: a retirement that settles which authority is served (three files: copy 2 taken after gate 0 keeps its authority, then imported into the copy that holds two standing); a summary entry's items, after a refusal's entry was deleted by hand with no record, and an older summary entry copied before a later widening; a store key taken from a copy of the authority's entry after the entry was deleted and the store started again |

**How a rule per profile is written.** A rule act takes `pf=rw,pg=r`: each profile it names with its
words, a profile left out inheriting. Two profiles, `pf` and `pg`, and two words, read and write.
The entry's `doc` string is `pp:pf=rw,pg=r`; the documents of the recorded configurations
(`const:rw`, `cap:rw`) are written as before and read, where rules per profile are on, as naming
every profile alike. Words print as before where every profile holds the same (`rw`), and
otherwise per profile (`pf:rw pg:r`, `-` for none).

**What every part prints at its end.** Each file's answer is also read as the store as decided
reads the same file; the part counts the answers of the same class and each change of class (`WIDER
-> as decided` and so on), and marks in the cell an answer that differs with the other answer in
braces. It also holds each answer to the test of the report's section 1.1: an answer that gives
more than the file's own records give is marked in the cell and counted. `kinds` reads the same
file with a switch off and on and prints no such tally.

**Seal again after a stop that a copy caused** (`bridge.seal_copies`): a summary entry over the
file's own records, as any write of the plugin's own writes, with an item of kind `copy` for each
counted copy, holding the identifier the copy's content gives. A copy named so in a summary entry
in force is not held to the completeness check, and later summary entries carry the items on.
Nothing is written from the copy.

### The command

From the branch root, in Windows PowerShell 5.1, for each of `nothing`, `profile`, `verb`, `cap`
and `cap-items`:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File spikes\storage\probes\store-as-a-whole\run.ps1 -Reading cap -Parallel 8
uv run --no-project python -I -X utf8 spikes\storage\probes\store-as-a-whole\compare.py --reading-cap
```

A run of every part of a reading empties its own output and databases (`work\x<letter>h-*` and
`work\x<letter>e-*`, the letter the first of the reading's name, `i` for `cap-items`) and nothing of
the other configurations'. Both runs here were made under an ordinary user token, eight parts at
once, the five readings in turn.

**How long**, in seconds; each cell is run 1, held and exempt, then run 2, held and exempt:

| Part, held and exempt | `nothing` | `profile` | `verb` | `cap` | `cap-items` |
| --- | --- | --- | --- | --- | --- |
| `b-merges` | 136 and 131; 182 and 181 | 146 and 140; 187 and 181 | 176 and 176; 181 and 181 | 196 and 196; 182 and 181 | 181 and 176; 191 and 176 |
| `b-clear` | 101 and 90; 126 and 121 | 101 and 100; 131 and 120 | 116 and 120; 126 and 116 | 126 and 125; 126 and 121 | 121 and 116; 131 and 126 |
| `b-random` | 106 and 80; 131 and 105 | 106 and 90; 131 and 105 | 116 and 115; 126 and 110 | 131 and 125; 126 and 105 | 126 and 105; 136 and 100 |
| `b-deletions` | 65 and 65; 81 and 85 | 60 and 65; 91 and 85 | 76 and 75; 86 and 80 | 86 and 80; 81 and 80 | 81 and 80; 90 and 85 |
| `copies` | 65 and 50; 85 and 70 | 60 and 55; 91 and 70 | 75 and 75; 86 and 70 | 91 and 85; 86 and 70 | 85 and 70; 90 and 70 |
| `b-repair` | 25 and 15; 30 and 30 | 15 and 25; 30 and 30 | 25 and 30; 30 and 30 | 35 and 30; 30 and 30 | 30 and 25; 35 and 30 |
| `b-dupes` | 10 and 10; 10 and 15 | 10 and 10; 10 and 10 | 10 and 10; 15 and 10 | 15 and 10; 10 and 10 | 10 and 10; 20 and 10 |
| `b-dedupe` | 5 and 5; 6 and 5 | 5 and 5; 6 and 5 | 5 and 5; 10 and 5 | 5 and 5; 6 and 5 | 5 and 5; 5 and 5 |
| `kinds` | 5 and 5; 10 and 10 | 5 and 10; 10 and 10 | 5 and 10; 10 and 10 | 10 and 10; 10 and 10 | 10 and 10; 15 and 10 |

**How the two runs were made.** Each reading ran once with every part before the record: the first
form of `kinds` paired a client after the store was started again under a new key, and the copied
model writes such an admission under the first key's name, so the cell was changed to read the
rules and the names instead; the row "then the rule of N set again" after Seal again was added to
`copies`; and the control of `copies` was changed to leave a copy of a summary entry out, so that it
writes the same records under every reading. Then run 1 of every reading, kept as the record, and
run 2 of every reading. After run 2 the description of H22 that `b-merges` prints and some comments
were reworded, and `b-merges` of every reading, both variants, ran twice more, the five readings
at once: the first of those runs is the record of `b-merges`, and the second printed it line for
line. The times of `b-merges` in the table are those of the two whole runs.

**Compared.** Every output of run 2 is the same as its record line for line, with the masks of
"Running it": 18 files in each of the five records.

| Figure | Recorded | Second run | Reproduced |
| --- | --- | --- | --- |
| `b-merges`, the 396 cells, exempt: as decided, narrower, nothing served, wider | `nothing` 379, 5, 3, 9; `profile` 382, 6, 3, 5; `verb` 383, 7, 3, 3; `cap` and `cap-items` 386, 7, 3, 0 | the same | yes |
| the same cells as the store as decided reads the same files | 374, 5, 1, 16 | the same | yes |
| `b-merges`, held: as decided, narrower, the whole database refusing, wider | `nothing` 373, 5, 11, 7; `profile` 373, 5, 15, 3; `verb` 373, 5, 17, 1; `cap` and `cap-items` 373, 4, 19, 0 | the same | yes |
| the ten wider cells, exempt: closed as decided and as nothing served; still wider | `nothing` 5 and 2; H7, H8, H9. `profile` and `verb` 7 and 2; H8. `cap` and `cap-items` 8 and 2; none | the same | yes |
| the ten wider cells, held | each a refusal of the whole database, but H9 under `nothing`, wider; H4 refuses in every reading | the same | yes |
| H14 to H21, exempt: wider | `nothing` H14, H16, H17, H19, H20, H21; `profile` H16, H17, H19, H21; `verb` H17, H21; `cap` and `cap-items` none | the same | yes |
| cells other than Create new IDs into copy 1 that differ from the store as decided | none, in every reading and variant | the same | yes |
| `b-deletions`, `b-clear`, `b-repair`, `b-dedupe`, `b-dupes`: answers of the same class as the store as decided | 300 of 300, 252 of 252, 96 of 96, 4 of 4, 15 of 15, in every reading and variant | the same | yes |
| `b-random`, exempt; held | 1,436 steps, 0 failures of `safety`, 720 of 721 answers of the same class, 1 wider file as decided; 1,435 steps, 719 of 721, 1 as decided, 1 refusing, 1 gate act refused; the same in every reading | the same | yes |
| `copies`: the rows of copies that are not an import | 131, each as in the store as decided, in every reading and variant | the same | yes |
| `copies`: a limit that outlasts its replacement | as the report's section 4.2 | the same | yes |
| `copies`: combined with the decided rewrite, nothing written from a copy | 16 histories in every reading and variant: the authority's entry written again, the key held, the entry present; as decided after 32 of 32 Synchronizes; wider after the copies are deleted by hand in 16 | the same | yes |
| `copies`: the control | H13 holds no store key under every reading and variant; under `cap`, the other 15 as decided or, H6, nothing served | the same | yes |
| `kinds`: a retirement that settles | not counted, nothing served; counted, wider (client c1 admitted) and more than the file's own records give | the same | yes |
| `kinds`: a summary entry's items, four records | not counted, wider in 4; counted, as decided in 4 (exempt), the whole database refusing in 4 (held); an older summary entry copied, as decided in 3 either way | the same | yes |
| `kinds`: a store key from a copy, after the store is started again | not taken: 1 key, the name pf, the root and N give nothing; taken: 2 keys, pf and pg, the root read, N read and write | the same | yes |
| the test of the report's section 1.1 | 21,399 answers over the five readings and two variants, none giving more than the file's own records | the same | yes |

### What was added for them

Each line added or changed carries "ADDED (copies extended)". With the new switches off, every part
prints what it printed before: after the addition, `-Copies` and `-Rewrite` were run again whole,
`-Decided` in the parts `b-history`, `b-merges`, `b-dedupe`, `b-dupes`, `b-repair`, `b-random`,
`b-growth`, `b-deletions` and `b-clear`, and the first record in the parts `design-full`,
`b-dedupe`, `b-dupes`, `b-repair`, `b-merges`, `b-growth`, `store-scenarios` and `store-section6`;
each came out the same as its record line for line, with the masks of "Running it".

- `crdt_model.py`: `PP`, rules per profile on; `PROFS`; a document `('pp', C, P)`, the letters it
  grants and the letters it passes on from above, each letter a profile, a dot and a word; `lift`
  and `gen`, a document of the two older forms as naming every profile alike; `meet`, `limit` and
  `app` letter by letter where a document of the new form takes part, and as before otherwise;
  `doc_of`, a rule act's document; `words_text`, the words as text; with `PP`, `fold` gives every
  word as a profile's letter; the act `keep`, which no alphabet of the model holds: where several
  authorities stand and none is served, a retirement for each but the first created; `write_head`
  carries the acknowledged copies of earlier summary entries into the next, and adds nothing where
  there is none.
- `store.py`: `doc` and `undoc` for `pp:` documents; a summary entry's items of kind `copy`.
- `read.py`: `read(dump, history, copies, ext)`: with `ext`, the wider reading (`rules`, `settle`,
  `heads`, `key`, `among`); `limit_of`, what a copied document may take away at each level;
  `wider_than`, the test of an answer against the file's own records; the answer also names the
  objects a copy limits (`limited`) and the copies that pass and are not replaced (`live_copies`);
  with `PP`, every document read in the form with profiles. With `ext` unset it reads as before.
- `bridge.py`: `extended(level, variant)`; `rd` passes `ext`; `outcome` reads the same file as the
  store as decided does and counts the pair in `TRANS` and the failures of the test in `MONO`;
  `judge`, the oracle's verdict taken out of `outcome` unchanged; `cat` and `moved`; a gate act
  refused where the reading serves no authority and the act needs an authority; a version the gate
  writes names the copies read, with a deletion record for each identifier named; `seal_copies`;
  `recanon` leaves a copy of a summary entry out.
- `cases.py`: `--reading LEVEL VARIANT`; `PROFILE_HISTORIES` and `PP_SPECS`; the tallies at the
  end of a part. `readings.py`: `--reading LEVEL VARIANT`; `replaced`, `combine_never` and the part
  `kinds`; the kind with a rule per profile and the row of the gate's own write in `copies`.
- `run.ps1`: `-Reading`. `compare.py`: `--reading-<name>`.

### Defects and limits of these configurations

Reported, not fixed.

- **The model holds no reading of copies**, as under `-Copies`: its read differs from `read.py`'s
  wherever a copy counts, and those differences are listed in the parts of the store as decided.
- **Two profiles and two words.** The switches of a rule (attachments, protected values) are not
  written; in this form each would be a further word of its profile. A document's `default` is not
  written either: a sealed document reads here as naming every other profile with nothing.
- **The oracle compares what a node gives each profile**, not what a client reaches through the
  profiles it holds: a word more for a profile no admitted client holds is counted as wider.
- **A document of the older forms names every profile alike** where rules per profile are on, so
  the 13 histories of the store as decided keep their meaning, and their cells print as before.
- **The copied model writes an admission under the first key's name** (`El('rec:...')` takes the
  default key), also after Create has started a new key. Found while building `kinds`; no part of
  the recorded configurations pairs after a new key, and `kinds` does not either.
- **`kinds` holds its third cell to the two listings it prints**: the oracle reads under every key
  of the lineage and holds two authorities there, so it serves nothing and the class of the answer
  is empty; the marked line and the listings are the measurement.
- **Held to the check, a gate act is refused where the reading stops the store**, so a file's
  history can differ from the history the store as decided would have written; the comparison with
  the store as decided is of the same file read both ways, not of two runs.
- **Seal again acknowledges every counted copy at once**, and stands for the plugin's own press; no
  window was run.
- **KeePass's copy and paste** is stood in for by Duplicate Entry and a move, and **KeePassLib
  stands for KeePass's window** in every edit, as in the configurations before.

### Not run in these configurations

- Candidate d of the report on its own (a removal counted only where the removed rule granted more
  than the nearest rule above it): `cap` applies it word by word.
- A copy of an authority counted as standing without being served, which could only take away: the
  retirement beside it does that in every cell here.
- The readings in the model's searches; KeePassXC releases other than 2.8.0 outside `b-merges`; the
  slow derivation; a merge under KeePassDX's reading.
- A copy under a store key the file does not hold, which every reading passes over.
- Create at a file where a copied retirement leaves nothing served; two KeePass instances.
- Everything the store as decided and the two readings do not run.

## Rules per profile

Added on 2026-11-17 for `papers\ground\measured-rules-per-profile.md`. Every configuration before
this section stored an access rule as a version of a node's whole rule, for every profile at once,
and the configurations of "The wider readings of a copy" wrote such a version so that it names each
profile with its words. The project has since decided that a rule is a record for each node and
profile, a **row** of the grant editor, with versions of its own, and that the node's switch "Refuse
any profile not named here" is a record of its own. `run.ps1 -Rows` runs the store as decided in
that form. A row's version holds the letters it grants, no letter (an **empty rule**, which grants
nothing from there down), or the rule taken off (the profile is then not named at the node). With
the switch refusing, a removed row is written as an empty rule (the latest decision); the parts that
name `off` write the rule taken off instead, as the control. Its record is `recorded-rows\`.

### What it runs

`run.ps1 -Rows` runs these parts, each into `out\rows\<part>.txt`, held to `recorded-rows\` by
`compare.py --rows`; after them `compare.py --rows-against-decided` writes
`against-decided.txt`, every cell of `b-deletions`, `b-clear` and `b-history` against the same
cell of `recorded-decided\`.

| Part | What it is |
| --- | --- |
| `store-search` | the model's search of the store as decided (`store_runs.py search`, the same alphabet and seeds), a rule act writing a version for each row it changes |
| `store-search-acts`, `store-search-noauth` | the same with the acts on a single row and on the switch in the alphabet; and that alphabet with no hand deletion or edit of the authority's entry |
| `beyond`, `beyond-again`, `beyond-off`, `beyond-whole` | 200,000 random histories in the model over two copies, acts on rules and merges only: how often a merge gives at a node a letter that neither copy gave just before it. The removed row written as decided, in the form `again` (below), taken off, and the whole-rule form. Its header names the whole-rule form "written as None" |
| `b-merges` | the 13 histories of the store as decided and the eight of `PROFILE_HISTORIES` with H22, every merge both ways; each cell also played in the whole-rule form, and a class that differs printed in braces: 396 cells, and the 90 cells of a user node |
| `b-deletions`, `b-clear`, `b-history` | the parts of the store as decided, per profile; `b-history` adds the switch as an eleventh kind of record |
| `b-random` | `random 300 7`, the histories of the store as decided's record, each also played in the whole-rule form; at each merge, the merged file held to both copies just before it |
| `b-random-rows`, `b-random-rows-off` | `random-rows 300 11`: histories of acts on a single row and on the switch at the root and at N, with Synchronize, Overwrite if newer and KeePassXC 2.8.0, each merge held to both copies; the removal written as decided and taken off |
| `apart` | item 2 of the report: seven cases of two copies that change different profiles at a node, every merge both ways, in both forms |
| `same` | item 3: the same profile's row changed apart in two and three copies, and the removal of a single version in three forms, with every merge both ways |
| `states` | item 4: an empty rule, a rule taken off and a row never made, through every merge and six operations by hand |
| `switch` | item 5: nine sequences about the switch, sequence S34 of `STORE.md` among them, under three ways of writing a removed row; each merge held to both copies just before it |
| `dels` | item 6: what a deletion record of a row's version tells, in the identifier's form run and in the form `split`, and what the reading computes to tell it |
| `growth` | item 7: the store's strings for the same rules in both forms, from `store.py`'s format, at 20, 200 and 2,000 nodes with one, four and ten rows |

**How a row is written.** The object of a row's version is `rule:<node>/<profile>`, the switch's
`switch:<node>`. A row's text is `row:<letters>`, `row:` for an empty rule, `off:` for the rule
taken off; the switch's is `sw:deny` or `sw:inherit`. A rule act names a table of rows (the
whole-rule acts of the earlier configurations read as a table that names every profile alike, and
`inherit` as every row taken off) and writes a version for each row whose standing value it
changes, naming every version of that row it read; a row the act leaves as it reads writes
nothing. Removing a row whose switch the gate reads as refusing writes an empty rule; where the row
is an empty rule already, nothing is written (`empty`, the form run). `again` writes the rule taken
off in that last case, and `off` takes the rule off always. Seal again writes, for a row whose
version was lost, an empty rule, and for a switch, `sw:deny`.

**How a node's rule is read.** For each profile the standing versions of its row are put together:
the letters all granting versions hold; with a version that takes the rule off beside them, what
arrives from above cut to those letters where the switch inherits and nothing where it refuses; a
profile with no row, or with every version taking the rule off, gets what arrives where the switch
inherits and nothing where it refuses; a row a deletion record shows lost gives nothing. Versions
of the switch that differ refuse.

**Removing a single version of a row that stands in several** (`drop` in the model). `again`, the
form proposed: each version left is written again, naming the removed version and itself. `void`:
a single version that names the removed version and holds nothing of its own. `limit`: a single
version that names the removed version and holds what the versions left allow together.

**The identifier of a row's version.** `pair`, the form run: the subject hash over
`rule:<node>/<profile>`, so that the reading tries each node of the tree with each profile name the
file knows. `split`, run in `dels` only: the subject hash over `rule:<node>`, and the two bytes of
the height, 0 for every version until now, a keyed tag of the profile's name.

### The command

From the branch root, in Windows PowerShell 5.1:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File spikes\storage\probes\store-as-a-whole\run.ps1 -Rows -Parallel 8
uv run --no-project python -I -X utf8 spikes\storage\probes\store-as-a-whole\compare.py --rows
```

A run of every part empties `out\rows\` and the databases `work\pe-*` and `work\po-*` and nothing of
the other configurations'. Both runs here were made under an ordinary user token.

**How long**, in seconds:

| Part | Run 1 | Run 2 |
| --- | --- | --- |
| `store-search` | 747 | 747 |
| `store-search-acts` | 752 | 742 |
| `store-search-noauth` | 586 | 667 |
| `beyond` | 115 | 130 |
| `beyond-again` | 115 | 130 |
| `beyond-off` | 115 | 130 |
| `beyond-whole` | 95 | 105 |
| `b-merges` | 281 | 211 |
| `b-random` | 236 | 221 |
| `b-clear` | 116 | 100 |
| `b-history` | 120 | 105 |
| `b-random-rows` | 126 | 115 |
| `b-random-rows-off` | 130 | 115 |
| `b-deletions` | 65 | 65 |
| `apart` | 85 | 80 |
| `same` | 156 | 150 |
| `switch` | 155 | 135 |
| `states` | 40 | 35 |
| `dels` | 20 | 20 |
| `growth` | 5 | 5 |

**How the two runs were made.** Run 1 was `run.ps1 -Rows -Parallel 8` with every part but the four
parts `beyond` and `store-search-noauth`, which were added while it ran and ran next with `-Parts`,
the four first. During run 1, local names in the code were renamed for the spelling check; the parts
that had started printed what they would have printed, since a name changes no output, and the part
`states` started after the rename and prints its label `unrecorded` from it. Run 2 was
`run.ps1 -Rows -Parallel 8` with every part.

**Compared.** Every output of run 2 is the same as `recorded-rows\` line for line, with the masks of
"Running it": 21 files.

| Figure | Recorded | Second run | Reproduced |
| --- | --- | --- | --- |
| `b-merges`, 396 cells: as decided, narrower, refusing, wider; cells whose class differs from the whole-rule form | 373, 6, 1, 16; 1, H20 Create new IDs into 0 | the same | yes |
| `b-merges`: N under its own rule in every cell of a user node | gives nothing, 90 cells | the same | yes |
| `against-decided.txt`: cells of `b-deletions`, `b-clear`, `b-history` of the same class as `recorded-decided\` | 216 of 216, 252 of 252, 600 of 600; the switch in `b-history` 42 as decided and 18 refusing | the same | yes |
| `b-random`: files of the same class in both forms; merges beyond both copies, whole-rule and per profile | 718 of 724; 1 and 1 | the same | yes |
| `b-random-rows`, `-off`: steps; files at the end; merges beyond both copies | 1,724 and 1,725; WIDER 234, as decided 383, narrower 95 in each; 0 and 0 | the same | yes |
| `store-search`: `safety` per cell A to K, two files; three files | 0, 3, 3, 1, 2, 5, 3, 2, 2, 2, 2, 2; 0, 2, 2, 0, 0, 0, 0, 1, 1, 1, 0, 2 | the same | yes |
| `store-search-acts`; `store-search-noauth`: `safety`, two files; three files | 0, 1, 0, 4, 1, 0, 1, 3, 1, 0, 3, 3; 0, 0, 0, 1, 0, 1, 0, 1, 0, 0, 0, 0. B 1, C 2, E 1; C 1 | the same | yes |
| `store-search`, `-acts`: exhaustive histories; failures | 11,110, 47,988, 40,494, 27,930; none | the same | yes |
| `beyond`, `-again`, `-off`, `-whole`: histories with a merge beyond both copies, of 200,000 | 67, 68, 69, 298 | the same | yes |
| `apart`: per profile; whole-rule | 112 as decided with nothing to settle, imports 6 wider and 8 narrower; 16 as decided and 80 narrower with two versions, imports 5 wider and 7 narrower | the same | yes |
| `same`: cells beyond both copies | 16, all D3 in the form `void` | the same | yes |
| `states`: the state read after each operation | as the report's section 6 | the same | yes |
| `switch`: cells beyond both copies | W3 `off` 16, W6 `again` 16, W8 16 in each way, W9 16 | the same | yes |
| `dels`: the same lines in both forms; keyed hashes at 20, 200, 2,000 nodes, `pair` and `split` | 4 of 4; 228, 1,308, 12,108 and 88, 448, 4,048 | the same | yes |
| `dels`: the read, ms | 1.1, 8.4, 48.1 and 0.6, 2.7, 23.0 | 1.8, 3.7, 40.0 and 0.6, 1.9, 21.5 | differs, a time |
| `growth`: every size | as the report's section 9 | the same | yes |

### What was added for it

Each line added or changed carries "ADDED (rules per profile)". With the new switches off, every
part prints what it printed before: after the addition, `-Decided` was run again in the parts
`b-merges`, `b-deletions`, `b-history`, `b-random` and `b-clear`, `-Reading cap` in `b-merges`,
`b-random-exempt` and `kinds`, and the first record in `b-merges`, `b-dedupe` and
`store-scenarios`; each came out the same as its record line for line, with the masks of "Running
it".

- `crdt_model.py`: `ROWS` and `ROW_ACTS`; a row's value `('rows', letters, off)` and the switch's
  `('sws', values)`, met in `meet`; `table_of`, `rows_node`, `switch_refuses`, `refusal_of`,
  `obj_match`, `row_text`; `World.rows_act`, the acts `row`, `switch` and `drop`; the root's rule of
  the start as a row for each profile; `pick`, `copy`, `plant` and `plantk` by row; with `ROW_ACTS`
  the alphabet holds the acts on a row and on the switch.
- `store.py`: the texts of a row's and a switch's version; the objects `rule:<node>/<profile>` and
  `switch:<node>`; `ID_FORM` and `profile_tag`, the form `split`.
- `read.py`: `ROWS` and `SHOW`; a node's rule from its rows and its switch; a deletion record of a
  row's version or a switch's told by the names the file knows, or in the form `split` by the
  profile's tag; with either switch the answer names each row's standing versions (`standing`),
  the rows lost (`lost`), and the count of keyed hashes computed (`subject_hashes`).
- `bridge.py`: `rows(variant)`, the configuration, and `use(form)`, a part's history played in the
  whole-rule form beside it.
- `cases.py`: `--rows VARIANT`; `merges` with the profile histories and each cell in both forms;
  `random` in both forms, and each merge held to both copies; the part `random-rows`; the switch as
  a kind of `history`.
- `rows.py`: new, the parts `apart`, `same`, `states`, `switch`, `dels` and `growth`.
- `store_runs.py`: `--rows VARIANT [acts]` for `search` and `search-noauth`, and the part `beyond`.
- `run.ps1`: `-Rows`. `compare.py`: `--rows`, and `--rows-against-decided`.

### Defects and limits of this configuration

Reported, not fixed.

- **Two profiles and two letters**, `pf` and `pg`, read and write, as in the configurations before.
  The switches of a rule (attachments, protected values) are not written; a profile name that is
  not on the list can have a row here, since the whole-rule acts name both profiles.
- **The oracle is every decision any gate made, read in the same form.** It answers for the form's
  own combination and so does not tell a merge that adds up rows to more than either copy gave:
  `switch`, `same`, `beyond` and the two random parts hold each merge to both copies just before it
  instead. A cell "into" a copy by Create new IDs is a copy that stays stale, since the store reads
  no copy of its own records.
- **The same random history differs between the forms** where a rule act changes no row, which
  writes nothing per profile and a version of the node's rule in the whole-rule form, and where a
  hand deletion picks a single row's version (the newest row by identifier, `pg`'s at N) rather
  than the node's rule. `b-history` names its rule version the same way.
- **The cost of a deletion record is timed in Python**, over a dump with groups added as nodes of
  the tree and a deletion record of a switch for each, not in the plugin's C#.
- **`growth` writes no file**: its sizes are of the strings `store.py` would write, the whole-rule
  document a stand-in of the same length.
- **The repair after a Synchronize does not read rows** (`World.repair`); it is off in every part
  here, as in the store as decided.
- **KeePassLib stands for KeePass's window** in every edit, as in the configurations before.

### Not run in this configuration

- The grant editor, a window, a phone, a second KeePass with the plugin.
- A row of a name off the list whose records are all gone; more than two profiles in a file; a
  rule on a group between the root and N.
- The forms `void` and `limit` and the form `split` beyond the parts that name them; the slow key
  derivation; KeePassXC releases other than 2.8.0 outside `b-merges`, `apart`, `same`, `states`
  and `switch`.
- Everything the store as decided does not run.

## The forms rules per profile left owed

Added on 2026-11-20 for the report `measured-rules-owed-forms.md`. The run of rules per profile
left owed, in `STORE.md` §644 item 24: more than two profiles and two letters, and the switches of
a rule; a rule on a group between the root and the node; a row of a name off the list whose records
and items are gone; two profiles whose tags meet in the form `split`; and how the `after` lists
grow. `run.ps1 -Owed` runs them on rules per profile with a removed row written as decided. Its
record is `recorded-owed\`.

### What it runs

| Part | What it is |
| --- | --- |
| `combine` | `store_runs.py --owed combine 200000`: every pair of versions of a row (each set of the eight letters, and the rule taken off), every set of letters arriving from above, the switch refusing and inheriting, held to what both versions allow by capabilities; 200,000 random triples; and how many triples of letter sets a check by letters would pass while a capability is in neither copy |
| `beyond-2-rw`, `beyond-4-rw`, `beyond-2-mask`, `beyond-4-mask`, `beyond-4-mask-3` | `store_runs.py --owed P L V beyond 200000 34`: `beyond` of rules per profile with two or four profiles, the letters read and write or the full mask, at the root and N or at the root, a group and N; each merge held to both copies by letters and by capabilities; each history that gives more shrunk to its shortest form and named by the nodes its acts touch. `beyond-2-rw` draws exactly what `beyond` drew |
| `merges4` | `owed.py merges4`: eight histories with four profiles and the full mask, every merge both ways by KeePassLib's five methods and four `keepassxc-cli` releases, each merged file held to the oracle and to both copies just before the merge |
| `random4` | `owed.py random4 300 13`: random histories of acts on rows and switches with four profiles and the full mask, at the root and N, with Synchronize, Overwrite if newer and KeePassXC 2.8.0 |
| `levels` | `owed.py levels`: ten sequences at the root, the group General (the model's `G`) and N under it, every merge both ways |
| `random3` | `owed.py random3 300 17`: `random4` at the root, the group and N |
| `offlist` | `owed.py offlist`: a row of a name off the list, its records and summary items lost in four ways, Seal again, the name added again in two forms, a further write, and each merge with a copy that holds the row |
| `tags` | `owed.py tags`: two names whose keyed tags meet, found by search, in the form `split` under three readings, and a name whose tag is 0000 |
| `afters` | `owed.py afters`: a row edited 400 times in a copy, 200 times alternately in two copies with Synchronize between, and 200 times apart in two copies with Synchronize both ways; what a version, its summary item and the summary entry hold, at checkpoints; and the counts at which `store.py`'s strings pass the ceilings of `STORE.md` |

**How a row is written with the full mask.** As in "Rules per profile", with any of the eight
letters of `CRUSDLAP` in `row:`, in alphabetical order. A rule act names a table, `pf=crusdlap,pg=rl`.
**How a merge is held to both copies.** By letters, as before, and by capabilities
(`crdt_model.caps`): each verb alone, each verb that reads or writes with each switch of the same
rule, and strip and delete with both switches; a switch without a verb grants nothing. A merge that
gives a capability neither copy gave while each of its letters came from a copy is counted as
"capabilities only".

### The command

From the branch root, in Windows PowerShell 5.1, under an ordinary user token:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File spikes\storage\probes\store-as-a-whole\run.ps1 -Owed -Parallel 4
uv run --no-project python -I -X utf8 spikes\storage\probes\store-as-a-whole\compare.py --owed
```

A run of every part empties `out\owed\` and the databases `work\qo-*` and nothing of the other
configurations'. Started through a PowerShell 7 session, Windows PowerShell inherits PowerShell 7's
module path and `tools\KeePass.ps1` fails to load `Get-AuthenticodeSignature`; the runs here removed
`PSModulePath` before starting `run.ps1`, as `kp.py` does for the host.

**How long**, in seconds, four parts at once, on a machine another measurement was sharing:

| Part | Run 1 | Run 2 |
| --- | --- | --- |
| `beyond-4-mask-3` | 338 | 331 |
| `beyond-4-mask` | 252 | 251 |
| `beyond-2-mask` | 227 | 211 |
| `beyond-4-rw` | 197 | 211 |
| `beyond-2-rw` | 166 | 171 |
| `afters` | 162 | 226 |
| `levels` | 171 | 171 |
| `merges4` | 121 | 131 |
| `offlist` | 121 | 90 |
| `tags` | 101 | 65 |
| `combine` | 30 | 30 |
| `random4`, runs 1 to 4 | 368, 286, 150, 105 | |
| `random3`, runs 1 to 4 | 312, 276, 150, 105 | |

**How the runs were made.** Run 1 was `run.ps1 -Owed -Parallel 4` with every part; its outputs
were copied aside and are `recorded-owed\`, but `random4` and `random3`. Run 2 was the same
command. Then `random4` and `random3` were given the count of merges they hold to both copies,
which run 1 did not print, and ran twice more with `-Parts random4,random3 -Parallel 2`: run 3 is
their record and run 4 printed it line for line; every other line of theirs is the same in all
four runs. Before run 1, with the new switches off, `-Rows` was run again in `beyond`,
`beyond-whole`, `beyond-again`, `b-merges`, `switch`, `same`, `b-random-rows`, `apart`, `states`,
`dels` and `growth`, `-Decided` in `b-merges` and `b-random`, and the first record in
`store-scenarios` and `store-section6`; each printed its record line for line, with the masks of
"Running it": 15 files.

**Compared.** Every output of run 2, and of run 4 for the two random parts, is the same as
`recorded-owed\` line for line, with the masks of "Running it": 13 files.

| Figure | Recorded | Second run | Reproduced |
| --- | --- | --- | --- |
| `combine`: pairs held to what both versions allow; more, less; random triples more, less | 16,974,336; 0, 0; 200,000: 0, 0 | the same | yes |
| `combine`: triples of letter sets within both copies' letters and beyond their capabilities | 1,365,238 of 16,777,216 | the same | yes |
| `beyond-2-rw`, `-4-rw`, `-2-mask`, `-4-mask`, `-4-mask-3`: histories beyond both copies; of them by capabilities only | 67, 33, 129, 44, 44; 0, 0, 8, 1, 1 | the same | yes |
| the same: histories at a single node | 0 in every configuration | the same | yes |
| `merges4`, 144 cells: as decided against the oracle but imports; against both copies, within, by letters, by capabilities only | 128 of 128; 112 (16 imports), 16 (O7), 16 (O6) | the same | yes |
| `random4`: steps; merges held; beyond both copies; files wider, as decided, narrower | 1,967; 781; 0; 328, 227, 167 | the same | yes |
| `levels`, 180 cells: as decided but imports; within, by letters | 160 of 160; 132 (20 imports), 48 (L8, L9, L10) | the same | yes |
| `random3`: steps; merges held; beyond both copies; files wider, as decided, narrower | 1,973; 866; 0; 312, 248, 150 | the same | yes |
| `offlist`: reads wider than the last decision | 26 of 300, each a loss with no deletion record of a row whose profile the root names | the same | yes |
| `offlist`: the name kept off the list by its first addition in the form `text` | 6 of 20, back at the second addition | the same | yes |
| `tags`: the names whose tags meet; the name whose tag is 0000; the name the set keeps over 40 hash seeds | `q00331`, `q00534`, `c699`; `q184933`; 20 and 20 | the same | yes |
| `tags`: reads wider, `first`, `last`, `each` | G3 4 of 6; G2 4 of 6; 0 of 22, and G6 1 of 2 | the same | yes |
| `afters`: at 400 edits in a copy, identifiers in `after`, KPG.Data, item, deletion records | 399, 13,295, 13,301, 799 | the same | yes |
| `afters`: identifiers at which a version and its item pass 262,144 and 1,048,576 characters | 7,940 and 7,940; 31,772 and 31,771 | the same | yes |
| `afters`: the file's bytes and the read's milliseconds | 3,047 to 19,575 bytes; 0.4 to 1.5 ms | differ by some bytes, and by time | masked |

**`tags` was recorded anew on 2026-11-20**, when the tag of a profile's name took the label
`name` (`store.py`, `PROFILE_TAG_LABEL`): it was keyed over `profile`, which is also the label of
the check of a record of kind `profile`. The labels keyed under a store key are now the name of
each kind for the check, `tag` for a kind's tag, `subject` for a subject's hash, `key` for a key's
name and `name` for a profile's tag. `tags` is the only record that depends on the label: it
found `q00067`, `q00401` and `6b11`, `q00238`, and 17 and 23 before, and its tallies are
unchanged. It was run twice with `-Owed -Parts tags` and printed the same lines but its time.
`dels` of rules per profile, the only other part that reads a tag, was run twice with `-Rows
-Parts dels` and printed its record with the masks of "Running it".

### What was added for it

Each line added or changed carries "ADDED (owed forms)". With the new switches off, every part
printed what it printed before, in the 15 files named under "How the runs were made".

- `crdt_model.py`: `configure`, the profiles, the letters and three levels (`PARENT`, a node `G`
  under the root and N under it, what arrives at a node being what its parent gives); `caps` and
  `caps_text`, a profile's letters as capabilities; `ROOT_ROWS`, the profiles the root names at
  the start; `KNOWN`, a deletion record of a removal or of a row's version told only for a name
  the file knows, as `read.py` tells it, and `ADD_FORM`, how an addition names the removals of its
  name under it; `TAG_OF` and `TAG_READ`, the form `split`'s tags and the readings `first`, `last`
  and `each`.
- `store_runs.py`: `--owed combine` and `--owed PROFILES LETTERS LEVELS beyond COUNT SEED`
  (`part_combine`, `part_beyond_owed`, `node_value`, `mask_text`).
- `store.py`: `LETTERS`, the letters a row's version may hold.
- `read.py`: `LETTERS`; in the form `split` the names of a tag kept sorted in a list, with
  `TAG_READ` `first`, `last` or `each`, the last telling a deletion record of every name of its tag
  only where no version present or restated carries its identifier; the answer names the tags that
  meet (`tag_meets`), the names known for a row (`row_names`) and from the list (`known_names`).
- `bridge.py`: `owed`, the configuration; `NODES` and `JUDGE`, the nodes compared and judged, the
  group General as `G` with three levels.
- `owed.py`: new, the parts on files.
- `run.ps1`: `-Owed`. `compare.py`: `--owed`.

### Defects and limits of this configuration

Reported, not fixed.

- **The reading of `split` as it was run was not stable**: its dictionary from a tag to a name
  kept the name a set of strings yielded last, an order the process's hash seed decides. No earlier
  output depends on it, since no earlier run held two names whose tags meet. Here the names are
  sorted, and `first` and `last` stand for its two answers.
- **`read.py`'s form `split` reads a tag of 0000 as a version of a node's whole rule**, so the
  deletion record of a row of a name whose tag is 0000 tells of no row (`tags`, G6). The model
  tells it, so Seal again in G6 wrote what the model read.
- **The model's row act does not name a lost version**, so a row that refuses for a lost version
  stays refusing when it is set again; nothing here sets such a row again.
- **The oracle compares what a node gives each profile**, letters and not capabilities; each merge
  is held to both copies by capabilities as well, but a file is held to the oracle by letters.
- **`afters` writes no file past 400 edits**; the ceilings are computed from `store.py`'s strings.
- **The probe's texts**: letters in alphabetical order, the measured forms of every record (`v`,
  nonces derived from the elements), as in the configurations before.
- **KeePassLib stands for KeePass's window** in every edit, as in the configurations before.

### Not run in this configuration

- The model's searches with four profiles, the full mask or three levels; the forms `void` and
  `limit`, and the removal written `again` or `off`, with four profiles.
- KeePassXC releases other than 2.8.0 in `random4`, `random3`, `offlist` and `tags`; the slow key
  derivation.
- A row set again after it refuses; more than four profiles; the product's texts.
- Everything rules per profile does not run.

## The two forms of S34

Added on 2026-11-20 for the report `measured-rules-across-levels.md`. The design
`S34-DESIGN.md` (in the session's scratchpad, not in a repository) proposes two forms that close
rules changed apart at two levels (`STORE.md` §639, S34), and its section 8 specifies this run.
**Form B, by what arrived** (`seen`): a version that takes a rule off records the letters that
arrived for the profile, `off:deny` where the node's own switch refused, and a version of the
switch that inherits records them for each profile; the reading cuts what arrives to those
letters; an act above writes anew the versions below that let through everything that arrived
before it. **Form A, by identity** (`above`): the same versions name the versions the walk read
above the node and the node's own switch, and the reading refuses the profile where what stands
is not what was named. Both are switches beside the store as decided (`DEP`, none by default),
and every part plays the store as decided beside the form on the same steps. `run.ps1 -S34` runs
them; its record is `recorded-s34\`.

### What it runs

| Part | What it is |
| --- | --- |
| `beyond-2-rw-off-`, `beyond-4-rw-`, `beyond-2-mask-`, `beyond-4-mask-`, `beyond-4-mask-3-` and the form | `store_runs.py --dep FORM off P L V 200000 34`: the draws of `beyond` in each configuration of `recorded-owed\`, a removed row taken off for real; for the store as decided and for the form, the histories with a merge beyond both copies, by letters and by capabilities only; each history beyond both under the form shrunk, printed and named by what the walk from its node holds; the cost |
| `beyond-2-rw-again-`, `beyond-2-rw-empty-` and the form; `beyond-2-rw-again-none`, `beyond-2-rw-off-none` | the same, two profiles, read and write, a removed row written as `again` and as decided, under each form; and with no form, the controls of `recorded-rows\` (68 and 69) |
| `long-2-` and the form | the same with 8 to 14 steps, the search that draws H4 |
| `moves-3-` and the form | three levels, with N moved between G and the root in the alphabet |
| `combine` | `store_runs.py --dep combine 200000`: `combine` with a version that takes the rule off holding each recorded set, and `off:deny` |
| `subtree-` and the form | a write above 20, 200 and 2,000 nodes that let through |
| `search-acts-` and the form | `store_runs.py --depform FORM --rows off acts search`: the model's search with the acts on a row and on the switch, under the form |
| `hand-`, `cells4-`, `cells3-`, `switch-`, `moves-`, `afters-` and the form | `s34.py PART FORM` on files: the design's hand histories; O1 to O8 and L1 to L10, every merge both ways; W1 to W8 with a removed row written as decided, as `again` and taken off; the moves and H16; the `after` lists under renewals |

**What the cost counts.** For each history, a copy giving a profile less at a node than the
store as decided gives on the same steps, by capabilities, counted only where the store as decided
has no merge beyond both copies in that history, at any step and at the end; of them, a profile
given nothing where the store as decided gives it something; and the form giving more.

### The command

From the branch root, in Windows PowerShell 5.1, under an ordinary user token, with
`PSModulePath` removed when started from PowerShell 7:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File spikes\storage\probes\store-as-a-whole\run.ps1 -S34 -Parallel 4
uv run --no-project python -I -X utf8 spikes\storage\probes\store-as-a-whole\compare.py --s34
```

A run of every part empties `out\s34\` and the databases `work\qss-*` and `work\qsa-*` and nothing
of the other configurations'.

**How long**, in seconds, four parts at once, on a machine other measurements were sharing; each
cell is run 1 and run 2:

| Part | Form B (`seen`) | Form A (`above`) |
| --- | --- | --- |
| `beyond-4-mask-3` | 1,012; 972 | 992; 987 |
| `search-acts` | 857; 822 | 842; 837 |
| `beyond-4-mask` | 736; 722 | 752; 737 |
| `long-2` | 711; 686 | 702; 702 |
| `beyond-4-rw` | 596; 591 | 606; 596 |
| `moves-3` | 581; 566 | 576; 567 |
| `beyond-2-mask` | 536; 536 | 546; 536 |
| `beyond-2-rw-off`, `-again`, `-empty` | 441, 441, 436; 446, 446, 436 | 456, 476, 486; 456, 456, 456 |
| `subtree` | 115; 115 | 140; 135 |
| `switch`, `cells3`, `cells4` | 140, 95, 75; 186, 115, 90 | 185, 125, 85; 186, 135, 95 |
| `afters`, `hand`, `moves` | 25, 10, 5; 30, 10, 5 | 45, 10, 5; 30, 10, 5 |
| `beyond-2-rw-again-none`, `-off-none`, `combine` | 421, 421, 100; 406, 396, 95 | |

**How the runs were made.** A first run 1 was stopped after its first part: its listing of a
form's failures printed the first 40 by length, which the search with moves filled with a single
class, and the time of `subtree` was not where the comparison masks it. Both were changed, and run
1 and run 2 were then `run.ps1 -S34 -Parallel 4` with every part, run 1's outputs copied aside and
kept as `recorded-s34\`. Before them, with both forms off, the 28 outputs named under "What was
added for it" printed their records.

**Compared.** Every output of run 2 is the same as `recorded-s34\` line for line, with the masks of
"Running it": 37 files.

| Figure | Recorded | Second run | Reproduced |
| --- | --- | --- | --- |
| the store as decided beside each form, beyond both copies: 2 profiles rw, 4 rw, 2 the mask, 4 the mask, 4 the mask at 3 levels | 67, 33, 129 (8 by capabilities only), 44 (1), 44 (1) | the same | yes |
| no form, the removal as `again` and taken off | 68, 69 | the same | yes |
| form B and form A, beyond both copies, in each of the 7 configurations of 4 to 10 steps | 0 in each | the same | yes |
| form B cost, less (at the end), nothing (at the end), more, in the order of the first row | 181 (161), 23 (21), 19; 108 (96), 7 (7), 9; 327 (288), 71 (61), 3; 129 (124), 28 (28), 0; 115 (107), 25 (23), 0 | the same | yes |
| form A cost, the same | 263 (241), 263 (241), 19; 128 (117), 128 (117), 9; 424 (377), 424 (377), 3; 143 (135), 142 (135), 0; 131 (123), 131 (122), 0 | the same | yes |
| form B and form A, the removal written as decided; as `again` | 177 (157) and 259 (237); 182 (162) and 264 (242) | the same | yes |
| `long-2`: the store as decided; form B (each of the shape H4); form A | 294; 5; 0 | the same | yes |
| `moves-3`: the store as decided; form B; form A | 134; 80 (79 with no version on the walk, 1 of the shape H4); 79, the same 79 | the same | yes |
| `combine`: pairs; more, less; the recorded sets cut | 67,502,592; 0, 0; 18,275,970 | the same | yes |
| `subtree`, 20, 200, 2,000 nodes: versions, deletion records | k + 1, k + 2 under each form | the same | yes |
| `search-acts` under each form | `recorded-rows\store-search-acts.txt` line for line but the header | the same | yes |
| `cells4`, `cells3`: beyond both copies, as decided; under each form | 32 (O6, O7) and 48 (L8, L9, L10); 0 | the same | yes |
| `cells4`, `cells3`: narrower than the store as decided, form B; form A | 32 and 48; 32 and 64 (L3 as well) | the same | yes |
| `switch`: beyond both copies under each form, each way of writing a removal; wider than the store as decided | 0; W6 taken off, 16 cells and its import cell | the same | yes |
| `afters`: identifiers in the version below after 400 edits above; after 200 edits apart | 401; 101 | the same | yes |

### What was added for it

Each line added or changed carries "ADDED (S34 forms)". With both forms off, every part printed
what it printed before: after the addition, the 15 parts named under "The forms rules per profile
left owed" ("How the runs were made") and the 13 parts of `recorded-owed\` were run again and each
printed its record line for line, with the masks of "Running it": 28 files.

- `crdt_model.py`: `DEP` and `MOVES`; `is_off` and `deps_of`; `meet` keeps the records of every
  version; `dep_cut` and `rows_node`'s walk; the fold's `parent_of`, `standing_ids` and
  `walk_above`, given to the acts under a form; `dep_act`, the acts of a form with the write
  above; the act `lift`; `nmove`, a move of N; `row_text` and `rec_text` print a record.
- `store_runs.py`: `--dep` (`part_dep`, the store as decided beside a form), `--dep combine`
  (`part_combine_dep`), `--dep subtree` (`part_subtree`) and `--depform`, the model's search
  under a form.
- `store.py`: `DEP`, the texts of both forms in `doc` and `undoc`, the encoder handing `doc` the
  identifiers on the file.
- `read.py`: `deps_of`; `meet` keeps the records; `standing_ids`, `walk_above` and `dep_cut` over
  the file's tree.
- `bridge.py`: `dep`, the form and the way a removed row is written; the file side of `nmove`,
  KeePassLib moving N between the groups General and the root.
- `s34.py`: new, the parts on files.
- `run.ps1`: `-S34`. `compare.py`: `--s34`.

### Defects and limits of this configuration

Reported, not fixed.

- **The probe keeps form A's identifiers in `doc`**, where the design puts them in a member
  `above`; the summary items restate `doc` whole, so the reading has the same identifiers.
- **A dialog is not modeled**: every act composes at its write, so the design's condition that a
  write above renews only versions the tab read at the press (H6), and the dialog's own state at
  an X (H8), are not run.
- **The tree is the root, G and N**, and the subtree of `subtree` is k nodes under the root in the
  model alone; no file holds more than three levels.
- **Seal again is no act above** here: it writes an empty rule or the switch refusing, and the
  design does not state whether that renews the nodes below.
- **The oracle compares by letters**; every merge is held to both copies by letters and by
  capabilities, and every cell on files to the store as decided by capabilities.
- **KeePassLib stands for KeePass's window** in every edit and every move, as in the
  configurations before.

### Not run in this configuration

- `lift` in the alphabet of the searches, three copies, and the longer search over three levels;
  the forms in `b-merges`, `apart`, `same`, `states`, `b-deletions`, `b-clear`, `b-history`,
  `b-random` and `b-random-rows`.
- Merges other than Synchronize in `afters` and `moves`; the slow key derivation.
- The tab, a second KeePass with the plugin, a phone.

## The parts cut from rules per profile

Added on 2026-11-20 for `papers\ground\measured-rules-cut-parts.md`. The run of "Rules per
profile" cut parts of the earlier runs to keep within its time, and `STORE.md` §644 item 24 holds
them as owed: `b-slow`, `b-dedupe`, `b-dupes`, `b-repair` and `b-growth` per profile; `store-ext`
and the replays; and the KeePassXC releases other than 2.8.0 in `b-history`, `b-deletions`,
`b-clear` and the random parts. It also left untraced the histories behind the four
configurations whose counts of `safety` differ from the store as decided's record, and every
failure of `safety` beyond the shortest that `search` prints. `run-cut.ps1` runs all of them, in
the configuration of `run.ps1 -Rows` and, where no record holds it, in the whole-rule form beside
it. Its record is `recorded-cut\`.

### What it runs

`run-cut.ps1 -Run N` runs these parts, each into `out\cut-N\<part>.txt`. `compare_cut.py check N`
holds the run to the earlier records it can be held to, `compare_cut.py analyze N` writes the
comparisons the report quotes into `out\cut-N\analysis.txt`, with the single histories it plays
in `out\cut-N\replays\`, and `compare_cut.py second` holds run 2 to `recorded-cut\`.

| Part | What it is |
| --- | --- |
| `b-deletions-<release>`, `b-clear-<release>`, `b-history-<release>` | `probe\cut.py --rows empty`: the part of `run.ps1 -Rows` with `keepassxc-cli` of that release in every merge of KeePassXC, for 2.4.2, 2.6.6, 2.7.12 and 2.8.0. With 2.8.0 each prints `recorded-rows\` line for line |
| the same names ending in `-whole` | `probe\cut.py --decided`: the same in the whole-rule form, for the three releases `recorded-decided\` does not hold |
| `b-random-rows-<release>`, `b-random-rows-off-<release>` | `probe\cut.py --rows empty` or `--rows off` `random-rows <release> 300 11`: the same 300 histories with that release in every merge of KeePassXC, then the class of each file at the end of each history |
| `b-random-draws` | `probe\cut.py draws 300 7`: the merges the 300 histories of `b-random` draw, by program; no file is made |
| `b-slow`, `b-dedupe`, `b-dupes`, `b-repair`, `b-growth` | `probe\cut.py --rows empty`: the parts of `cases.py` and `growth.py`, unchanged, per profile. `b-slow` plays each cell in the whole-rule form as well, as `b-merges` does |
| `store-ext`, `store-scenarios`, `store-section6` | `model\cut_runs.py rows`: the extended model, the design's 20 replays and the sequences of `EVALUATION.md` section 6, on the store as decided per profile |
| the same names ending in `-whole` | `model\cut_runs.py whole`: the same in the whole-rule form |
| `trace-<form>-<search>-<files>` | `model\search_trace.py`: the searches of `store_runs.py`, the same histories from the same seeds, every history in which a property is counted written to `<part>.jsonl` (not recorded), every history that fails `safety` printed with the history shrunk as `search` shrinks its shortest. `rows` with `search`, `acts` and `noauth` as `run.ps1 -Rows` runs them, `whole` with `search` and `noauth` as `run.ps1 -Decided` runs them, each for 2 and 3 files |

**`b-random` has no part here.** Its alphabet draws every merge of KeePassXC from the four
releases (`cases.alphabet`, `bridge.RELEASES`), in the record of the store as decided and in that
of rules per profile alike: of the 578 merges its 300 histories draw, 79 are by 2.4.2, 59 by 2.6.6,
74 by 2.7.12 and 74 by 2.8.0 (`b-random-draws`).

**The replays run in the column of the store as decided alone.** The first record's columns with
a decision undone hold the repair after a Synchronize, which reads no row (`World.repair`). A
replay's predicate reads a node's words as letters; per profile, `cut_runs.py` gives it the words
of a node that grants every profile the same letters as those letters, and the words of any other
node as they are. The view of section 6 prints words as `words_text` does, which in the
whole-rule form is the text the first record printed. In the whole-rule form both parts print
the first record's column with the repair undone (`check`).

**What `analyze` adds for item 2.** For each history that fails `safety` in a form alone, both
forms played step by step by `model\search_replay.py`, beside the oracle of `safety` (what was
delivered to that file) and the oracle of every decision any gate made; the first step at which
an act applies in a form alone; and, where that act is a rule act, both forms played again with
it taken out. For each history in which another property is counted in a form alone, the first
such step. For item 3, each failing history shrunk is named by what it deletes (`kind_of`), and
a failing history per profile that holds an act on a row, of a kind other than a store key lost,
is played again in the whole-rule form with each act on a row made the act on the node's whole
rule with the same letters.

### The command

From the branch root, in Windows PowerShell 5.1:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File spikes\storage\probes\store-as-a-whole\run-cut.ps1 -Run 1 -Parallel 4
uv run --no-project python -I -X utf8 spikes\storage\probes\store-as-a-whole\compare_cut.py check 1
uv run --no-project python -I -X utf8 spikes\storage\probes\store-as-a-whole\compare_cut.py analyze 1
```

and the same with `-Run 2`, `check 2` and `analyze 2`, then `compare_cut.py second`. A run writes
its outputs and its databases under names of its own (`out\cut-N\`, `work\pe-rN-*`,
`work\po-rN-*`, `work\d-rN-*` and `work\rN\`), so that two runs can go at once; `-Parts` runs
some parts, and replaces only their outputs. **Nothing may hold `out\cut-N\times.txt` open** while
a run writes it: a reader that keeps it open, as `tail -F` does, makes the runner's write fail,
and the runner waits a minute for it and then ends, leaving the parts it started to end on their
own. Both runs here were made under an ordinary user token, four parts at once, half of what the
runs before used, on a machine another measurement was sharing.

**How long**, in seconds, each part's own time; for a part with a release, the releases in the
order 2.4.2, 2.6.6, 2.7.12, 2.8.0. The parts of run 1 that ran first shared the machine with a
search of another worktree and took longer.

| Part | Run 1 | Run 2 |
| --- | --- | --- |
| `b-slow` | 1,524 | 1,798 |
| `trace-rows-search-2`, `-3` | 259, 358 | 278, 376 |
| `trace-rows-acts-2`, `-3` | 259, 371 | 277, 402 |
| `trace-rows-noauth-2`, `-3` | 288, 414 | 277, 412 |
| `trace-whole-search-2`, `-3` | 194, 270 | 198, 247 |
| `trace-whole-noauth-2`, `-3` | 198, 312 | 181, 243 |
| `b-deletions-<release>` | 216, 151, 144, 51 | 52, 61, 73, 48 |
| `b-deletions-<release>-whole` | 214, 149, 136 | 51, 58, 53 |
| `b-clear-<release>` | 259, 199, 151, 79 | 80, 88, 77, 78 |
| `b-clear-<release>-whole` | 270, 192, 91 | 79, 85, 72 |
| `b-history-<release>` | 289, 228, 101, 87 | 115, 119, 88, 88 |
| `b-history-<release>-whole` | 250, 227, 89 | 105, 112, 79 |
| `b-random-rows-<release>` | 321, 319, 103, 91 | 143, 171, 95, 93 |
| `b-random-rows-off-<release>` | 283, 306, 96, 115 | 138, 170, 94, 86 |
| `store-ext`, `store-ext-whole` | 232, 157 | 191, 126 |
| `store-scenarios`, `-whole`, `store-section6`, `-whole` | 1, 1, 6, 6 | 1, 1, 5, 3 |
| `b-repair`, `b-dupes`, `b-growth`, `b-dedupe`, `b-random-draws` | 13, 5, 6, 1, 5 | 14, 5, 5, 1, 5 |

**How the two runs were made.** Run 1 was started with every part and its runner ended after
starting six, when a reader of this session held `times.txt` open; the four parts still running,
`b-slow` among them, ran to their end on their own. The runner was given its retry, and the parts
not yet started ran with `-Parts` in two further starts. The first of them ended the same way after
starting four parts, which ran to their end, because the reader had outlived the first start; once
that reader was stopped, the second ran the other 41.
Every part of run 1 ran once and to its end, and `check 1` held each to its record. Run 2 was
`run-cut.ps1 -Run 2` with every part.

**Compared.** Every output of run 2 is the same as `recorded-cut\` line for line, with the masks of
"Running it": 52 files, `analysis.txt` among them; the 10 traces of run 2 are the same as run 1's
byte for byte, and so are the 70 files of the replays. Both runs were held to the earlier records
by `check`, and both held.

| Figure | Recorded | Second run | Reproduced |
| --- | --- | --- | --- |
| `check`: with KeePassXC 2.8.0, `b-deletions`, `b-clear`, `b-history` per profile against `recorded-rows\`; `b-random-rows`, `-off` the lines the record holds | 274, 316, 924 lines the same; 3 and 3 | the same | yes |
| `check`: `store-ext-whole` against `recorded-decided\`; the replays in the whole-rule form against the first record's column with the repair undone | 53 lines the same; 20 of 20 replays, 43 of 43 sequences | the same | yes |
| `check`: each trace against its search's record, counts and the shortest failing history | 10 traces, 12 configurations each, every shortest `safety` history the same | the same | yes |
| `b-deletions`, `b-clear`, `b-history`: cells whose class differs between the four releases; between the forms | 0 of 216, 252, 660 per profile and 216, 252, 600 whole-rule; 0 in every release | the same | yes |
| the same, cells merged by KeePassXC in every release | 72: 66, 4, 2; 84: 84; 220: 156, 2, 62 per profile and 200: 142, 2, 56 whole-rule (as decided, narrower, refuses) | the same | yes |
| `b-random-rows`, `-off`, every release: steps; files at the end; merges beyond both copies; histories differing between releases | 1,724 and 1,725; WIDER 234, as decided 383, narrower 95; 0; 0 of 300 | the same | yes |
| `b-random-draws`: merges by KeePassXC 2.4.2, 2.6.6, 2.7.12, 2.8.0 | 79, 59, 74, 74 of 578 | the same | yes |
| `b-slow`: the 24 cells of H3, H6, H13 per profile and whole-rule; cells as under the fast derivation | as decided 24 in both; 32 of 32 | the same | yes |
| `b-dedupe`, `b-dupes`, `b-repair`: outcomes of the same class as `recorded-decided\`; the others | 4 of 4, 15 of 15, 85 of 96; 11 WIDER to refusing (R1 6, R2 5) | the same | yes |
| `b-growth` after 1,000 writes: summary entry bytes; entries; deletion records | 103,745; 352; 2,527 | the same | yes |
| `store-ext`: lines that differ from the whole-rule form | the header alone | the same | yes |
| replays and sequences of section 6 whose answer differs between the forms | 2 of 20 (9, 10); 6 of 43 | the same | yes |
| the search: histories failing `safety` in a form alone; histories differing in another property | 4 (C, E, G per profile, F whole-rule); 14; each parting at a rule act, the control the same in 4 of 4 | the same | yes |
| failures of `safety`, per profile `search`, `acts`, `noauth`; whole-rule `search`, `noauth` | 36, 20, 5; 34, 3 | the same | yes |

### What was added for it

Every file is new; no file of the family was changed. Each part prints what the part it calls
prints, and the parts with a release of KeePassXC print, with 2.8.0, what `run.ps1 -Rows` printed
(`check`).

- `probe\cut.py`: the configuration (`--rows VARIANT` or `--decided`) and `--run TAG`, which puts
  the databases under `work\<prefix>r<TAG>-`; `deletions`, `clear` and `random-rows`, copies of
  the functions of `cases.py` with the release of KeePassXC a parameter, `random-rows` printing at
  its end the class of each file of each history; `history`, `cases.part_history` with its table
  of merges replaced; `draws`; and `slow`, `dedupe`, `dupes`, `repair` and `growth`, which call
  `cases.py` and `growth.py` unchanged.
- `model\cut_runs.py`: `store_runs.part_ext`, `part_scenarios` and `part_section6` in either form,
  on the store as decided, with the predicate and the view described above.
- `model\search_trace.py`: the loop of `crdt_model.search` drawing the same histories, keeping each
  history in which a property is counted and shrinking each that fails `safety`.
- `model\search_replay.py`: a single history step by step in either form.
- `run-cut.ps1`, `compare_cut.py`: the command, and the checks and comparisons.

### Defects and limits of this configuration

Reported, not fixed.

- **A hand deletion of "the newest rule version" takes a single row's version per profile** (the
  newest row by identifier, `pg`'s at N), where the whole-rule form takes the node's whole rule.
  So in `b-repair`, the replays and the sequences of section 6, a loss per profile is the loss of a
  single row, and pf's row stays: the store stops where the whole-rule form ends wider, or gives
  pg alone what the whole-rule form gives both. The loss of every row of a node was not run.
- **A rule act that changes no row writes nothing per profile and a version in the whole-rule
  form.** Under change 4 that version waits in memory for a save, and while it waits the model
  lets no other program change that copy, so the same drawn history plays differently from that
  act on: this is every history the two forms of the search count differently (item 2).
- **The kinds of item 3 are named by rule** from the history as `search` shrinks it: a store key
  lost where the authority's entry is deleted or edited and Create follows, a refusal deleted with
  a summary entry where the history deletes both. The shrunk history is not unique: `shrink` keeps
  the first history it reaches whose removal of any further step stops the failure.
- **The model holds the defects of the configurations before**: two profiles and two letters, no
  history of an entry, the oracle that reads under every store key of the lineage, and the repair
  that reads no row.
- **KeePassLib stands for KeePass's window** in every edit, as in the configurations before.

### Not run in this configuration

- The replays with a decision undone, per profile: those columns hold the repair.
- `store-ablations`, `store-repair-closes` and `design-full`, which the store as decided did not
  run either; the forms `void`, `limit` and `split` beyond the parts that name them, and more than
  300 random histories on files, which `measured-rules-per-profile.md` lists as cut beside the
  parts run here.
- The loss of every row of a node at once, by hand.
- Everything rules per profile does not run.

## Vectors for the product

Added on 2026-11-18. `vectors.py`, beside `run.ps1`, prints values the product's tests hold its
reading of the store to: the tags, subject hashes and key names of the kinds, summary entries at
several heights, a record of each kind the family never wrote (`withdrawn`, `kept`, `format`), and
small stores with what `probe\read.py` answers for each with its history rule on. It imports
`probe\store.py` and `probe\read.py`, calls their functions over inputs written out in the script,
and starts no program and writes no file, so it runs without KeePass:

```powershell
uv run --no-project python -I -X utf8 spikes\storage\probes\store-as-a-whole\vectors.py
uv run --no-project python -I -X utf8 spikes\storage\probes\store-as-a-whole\vectors.py --readings
uv run --no-project python -I -X utf8 spikes\storage\probes\store-as-a-whole\vectors.py --records
uv run --no-project python -I -X utf8 spikes\storage\probes\store-as-a-whole\vectors.py --meanings
uv run --no-project python -I -X utf8 spikes\storage\probes\store-as-a-whole\vectors.py --writes
```

The first prints every vector, those of the last three modes among them. The second prints the
small stores in the shape of the product's `tests\Shared\StoreReadingVectors.json`, byte for byte,
with the three words of the read's status written as the names the product gives those states;
the script's `STATES` is that table. Each of the last three prints a file the product keeps under
`tests\Shared`, opening with an `about` that names what made it and what is invented, with its
keys sorted:

- **`--records`**, `StoreRecordVectors.json`: records in the forms `STORE.md` §614, §615 and §648
  fix, composed by `store.py`'s `dumps`, `mac` and `ident` as `rec` composes them. An authority
  with `ca`, `host`, `id`, `sniKey` and `storeKey`; a retirement with and without `storeKey`; an
  admission with the members of S4, with and without `from`; a revocation holding `client` alone;
  a `withdrawn` record with `from` and `renewed`, and with an empty `renewed`; two summary entries
  of height 1; and two of height 2, each naming both of height 1 in `after`. The first of height
  2 holds the items `format`, `retired`, `revoked` and `withdrawn`, the second `format` and an
  item `withdrawn` for each `withdrawn` record of the file. Each with its inputs, its content
  text, its check, its subject and number, its identifier and every string of its entry. An item
  `withdrawn` is in the form S29 settled on 2026-11-17 for §611, §648 and §658: it holds the
  identifier of the record it restates as `id`, and that record's `certificate`, `renewed` and
  `from` text for text, with no `from` where the record holds none. Added on 2026-11-19, in the
  forms of §616 and §611: an addition of a profile name with an empty `after`, an addition whose
  `after` names a removal, the removal, and a summary entry of height 1 holding the item
  `removed` that restates it by its `name` and its identifier as `id`. Added on 2026-11-20, the
  records of a rule in the form of "The rules" below, and `profileTags`.
- **`--meanings`**, `StoreMeaningVectors.json`: small stores of those records, with what
  `read.py` answers for each with its history rule on, as `status`, `served`, `auths`, `adm`,
  `valid`, `refusals` and `names`: an authority alone, two authorities, a retirement by record,
  by item and by deletion record, an authority beside a deletion record naming it, an admission,
  a revocation by record, by item and by deletion record, an admission beside a deletion record
  naming it, under a retired issuer, and under an authority that is not served. The seven added
  on 2026-11-19 are about profile names, each the store of an admission with further records or
  deletion records: a name removed by record, by item and by deletion record, a name added again
  naming its removal, an addition naming a single removal of two, an addition beside a deletion
  record naming it, and a name added twice. `read.py` answers the name on the list for the
  addition that names its removal and for the name added twice, and off it for the other five.
  Added on 2026-11-20, the stores whose names begin `rules:`, about a profile's rule at a node
  ("The rules" below).
- **`--writes`**, `StoreWriteVectors.json`: the file after each act of sequences that
  `crdt_model.py`'s `World.step` plays under `bridge.py`'s `FLAGS`, written out by `store.py`'s
  `Encoder`, each step with its records, its deletion records, its summary entries and `read.py`'s
  answer. From the store the model's World starts with: Pair, Pair, Revoke, Recreate, Pair,
  Delete and Create on a single copy; Recreate in each of two copies, Synchronize of the
  second into the first, and keeping an authority; and in two copies, Revoke of the client `c0`
  in the first, Renew of its certificate in the second, the model's `renewcert`, Synchronize of
  the second into the first and then of the first into the second. The third sequence, added on
  2026-11-18, ends with the renewed certificate refused in both copies, since the revocation
  names the client's key. The fourth, added on 2026-11-19, plays the model's `padd` and `prem` as
  Add and Remove of a profile name on two copies: `pf` removed in the first and added again
  there, removed in the second, `pg` added in each, Synchronize of the second into the first and
  of the first into the second, `pf` added again in the first, and the two Synchronize again.
  Once the copies meet `pf` is off the list in both and `pg` on it by two additions, and at the
  end `pf` is on it in both, with both copies holding the same file. The model's pairing writes
  no addition for a name it approves, which `STORE.md` §627 has a pairing write. Added on
  2026-11-20, every sequence plays with the store's rows switched on, and the sequences whose
  names begin `rules,` play rows, switches and removed versions ("The rules" below).

Added on 2026-11-28, as the product keeps the writes from then on: `vectors.py --writes --split DIR`
(with `--restates`, `--compaction` or any other mode before it) writes the sequences `--writes`
prints as one file per family into DIR, `StoreWrite<Family>Vectors.json`, and prints nothing; a
family is the sequences whose names begin as the `about` names them (`rules,`, `form,`, `lost,`,
`answers,`, `seal,`, `starts,`, `restates,`, `compaction,`), and `Acts` the fixed sequences before
them, and each file's `about` is the text every family shares followed by the family's own part.
`compare_families.py DIR SINGLE` holds the files to the single file: every sequence in exactly one
file, its lines the same bytes, and the `about` texts joined in their order the single file's. The
record is `recorded-families\`: the files `--compaction --writes --split` writes, and
`compare-restates.txt` and `compare-compaction.txt`, the comparison of the files `--restates` and
`--compaction` split with `recorded-restates\vectors\StoreWriteVectors.json` and
`recorded-compaction\vectors\StoreWriteVectors.json`, nothing differing; the eight families
`--restates` splits are the same bytes as those `--compaction` splits.

Added on 2026-11-28, as the product's seal writes the ledger: `vectors.py --seal-ledger` is
`--compaction` with Seal again writing its ledger in every sequence of the writes that holds it, R1
to R21 and R3s under the names of the seal's family, the sequences of what the seal restates and
T13, T14 and T15, and the compaction's family without the 22 sequences it printed of the seal under
`compaction, the seal's ledger,`; every other sequence, the records and the meanings print as
`--compaction` prints them. `recorded-seal-ledger\vectors\` holds the four files that differ from
`recorded-families\vectors\`, the families Seal, Restates, Starts and Compaction; the other five are
the bytes of `recorded-families\vectors\` (section "The seal's ledger in the configurations before
it" below).

Added on 2026-12-12, as the product records the recycle bin and moves the store to format 2:
`vectors.py --bins` is `--keep-stops` played and read for a plugin of format 2, with the records
and the stores of a bin added (section "The vectors, at format 2" below). The files the product
keeps under `tests\Shared` are printed with it, each argument after `--bins`:
`StoreReadingVectors.json`, `StoreRecordVectors.json`, `StoreMeaningVectors.json`,
`StoreCarryVectors.json` and `StoreTrimVectors.json` by `--readings`, `--records`, `--meanings`,
`--carried` and `--trimmed`; `StoreWriteSealVectors.json` by `--trim-writes --writes --split DIR`;
and every other `StoreWrite<Family>Vectors.json` by `--writes --split DIR`.

### The rules

Added on 2026-11-20 for the rules kept in the store, `STORE.md` §617, and printed anew the same
day in the form by what arrived, the form `seen` of "The two forms of S34" with a removed row
taken off for real. Before any mode prints, the script switches the store's rows on in that form,
as `bridge.rows` and then `bridge.dep('seen', 'off')` switch them for the runs of "The two forms
of S34": `crdt_model.ROWS` is `off` and its `PP` on, `crdt_model.DEP` and `store.DEP` are `seen`,
`read.ROWS` and `read.PP` are on, and `store.ID_FORM` is `split`. A row's version is then
identified by the subject hash over `rule:` and the node, and in bytes 9 and 10 by its profile's
tag, the first two bytes of HMAC-SHA256 under the store key over `name`, a line feed and the
name; a switch's version by the subject hash over `switch:` and the node, and zero.

**The form.** A version that takes a rule off records the letters that arrived for its profile
when it was written, or `deny` where the node's own switch refused; a version of the switch that
inherits records them for each profile. The reading cuts what arrives at a node that lets a
profile through to the letters of each such record, `deny` holding none. A write at a node with
nodes below writes anew each version below that let everything through, the nearer node first,
with what arrives after it; a version that was cutting already, or `off:deny`, is left.

**What the script chooses, and the model does not.**

- **The texts.** In the script alone, `store.py`'s `doc` and `undoc` are replaced by the same
  functions with the model's letters written as the product writes them. A row's text is `row:`
  and its letters, `row:` alone an empty rule; a rule taken off is `off:` and the letters that
  arrived, `off:` alone where nothing arrived, or `off:deny`; a switch's text is `sw:deny`, or
  `sw:inherit` followed, for each profile at least a letter arrived for, by a space, the name, `=`
  and its letters, the names in ascending ordinal order. The model writes every mask in lower case
  and in alphabetical order (`off:alr`); the product writes it in capitals in the order of
  CRUSDLAP, each letter at most once (`off:RLA`), and each vector's `about` names the difference.
  With the model's two letters, read and write are `R` and `U`: `U` for write is the script's
  choice, since the model's write has no letter in CRUSDLAP.
- **The reader.** The script reads a product's text strictly before `store.py`'s `undoc`: a mask
  of capitals of the letters the model is configured with, in the order of CRUSDLAP and each at
  most once; `off:deny` and `sw:deny` exactly; `sw:inherit` and items, each a single space, a
  name of 1 to 64 ASCII letters, digits, `-` and `_` other than `default`, `=` and a mask of at
  least a letter, the names ascending and so each once, nothing after the last. A text it refuses
  is out of form; `store.py`'s `undoc` alone takes some of them.
- **The configurations.** `configure` sets the model, `store.py` and `read.py` to a set of
  profiles, a set of letters and two or three levels, as `bridge.owed` does. The records of
  `--records` and the stores of `--meanings` are composed with the full mask and the profiles `pf`
  and `pg`, so that a mask shows the order of CRUSDLAP; read and write are then the model's `r`
  and `u`, written `R` and `U` as before. `--writes` plays two profiles, read and write and two
  levels, but O6, O7, L8, L9 and L10, which play the profiles `pf`, `pg`, `ph` and `pi` with the
  full mask as they were measured, and R1a and the writes above, which play three levels.
- **The nodes.** The root is `aa` repeated 16 times and the model's node N `bb` repeated 16
  times; `--meanings` adds a group `cc` repeated 16 times directly under N. In `--writes` N is
  directly under the root, or, with three levels, under the model's group G, `dd` repeated 16
  times, directly under the root; each sequence gives its own under `nodes` and `tree`.
- **The keys and the tags.** The rule records of `--records` and the stores of `--meanings` are
  under `keybytes('one')`, `849b00c169130b902e318a8e483f0a4c4f1ad84821891f7f6d836b863bb9c6a8`,
  as every record of those files is; the sequences of `--writes` under the model's label `K`.
  The profile tags under the first are `pf` `bf7f`, `pg` `c5f4` and `px` `e708`, under the
  second `pf` `5348` and `pg` `cfd6`.
- **The profiles** are the model's `pf` and `pg`, `px` in two stores of `--meanings`, `Zeta`,
  `p-b` and `pa` beside `pf` and `pg` in the versions of the switch of `--records`, so that the
  ordinal order of the names shows, and `ph` and `pi` in O6, O7 and L8 to L10.
- **The nonces.** Every rule record of `--records` holds the nonce of the file's other records;
  versions made apart in `--meanings` differ in their nonce, the third derived as the invented
  values are.

**What each mode prints for the rules.**

- **`--records`**: versions of `pf` at N granting `row:RU`, taken off with `off:RLA`, with `off:`
  and with `off:deny`; an empty rule of `pg`; the switch refusing, inheriting with a mask for each
  of five profiles, and inheriting with none; a rule taken off and the switch, each renewed by a
  write above, naming the version it renews; a version of `pf` granting `row:R` that names the
  grant and the first rule taken off; a summary entry of height 1 holding the item `format` and an
  item `version` for each of those, by its identifier as `id` and its `object`, `after` and
  `doc`. For a row, the `subject` and `number` printed are those its identifier holds: `rule:`
  and the node, and the profile's tag read as a big-endian number. `profileTags` holds the tag of
  `pf`, `pg` and `px`. `texts` holds 47 texts of a row or a switch, each with the model's own
  text where the reader takes it, and null where it refuses it.
- **`--meanings`**: stores of the first authority, the root's rows of `pf` and `pg` granting
  `RU` (or the root's versions a store names), the versions the store's name gives, and a summary
  entry restating what stands. Every store of the earlier file, in the form: a rule taken off
  holds what arrived when it was taken off, `RU` at N, `R` at the group under N where N gives `R`,
  nothing at the root, and `off:deny` under N's switch refusing; each answers in letters as the
  earlier store did. Beside them, 17 stores of the form itself: a cut of what arrives now; a rule
  taken off at the group under N below a version at N made apart, which it did not see; a record
  holding more than arrives; two records made apart; `off:deny` under a switch with no version,
  beside the switch turned to inherit made apart, and renewed by that switch, each renewal naming
  the version it replaces, under a deletion record; a rule taken off before the switch was turned
  to refuse; the switch inheriting with masks beside a widening above, and naming a single
  profile; a rule and the switch both recording; a switch and no verb left at N, as O6 and O7
  end; cuts at N and at the group under N along a single walk, by a rule and by the group's
  switch; and a rule taken off and the switch inheriting, each lost by a deletion record. Each
  answer adds `rules`: what each node gives `pf` and `pg` as letters and as capabilities,
  `crdt_model.caps` of the letters, the standing texts of each row and switch, what a deletion
  record shows lost, and `read.py`'s value of each, whether it refuses, the letters all granting
  versions hold, whether a version takes the rule off, and what the standing versions record; and
  `tree`. Every store reads as `ok`.
- **`--writes`**: every answer adds `rules` for each node, capabilities among it, a version present
  or deleted adds its `object`, with its `subject` and `number` as `--records` gives them, and
  every Synchronize adds `beyond`, what the copy merged into gives beyond both copies just before
  the merge, by letters and by capabilities, as `store_runs.py`'s `part_dep` holds a merge. The
  sequences whose names begin `rules,` are those of `measured-rules-per-profile` sections 4, 5 and
  7 that run over two copies, A1 to A7, the two copies of section 5, D1 to D3 in the form `again`,
  and W1 to W8, each a base in copy 0, a Synchronize into copy 1, the acts of each copy apart, and
  a Synchronize of copy 1 into copy 0 and of copy 0 into copy 1; a rule act of the report that
  sets several rows is an act for each row, in the order of the profiles' names, and an act that
  changes no row is left out. They answer as the earlier file did, but W6 and W8, as
  `measured-rules-across-levels` section 4 has them: W8 ends with N giving `pf` `R`, what the
  first copy gave, and W6 with `RU`, by design (H9). The sequences whose names begin `form,`: O6
  and O7 from `owed.py`'s `merges4`, L8, L9 and L10 from its `levels`, played the same way, ending
  with `pf` given `A` alone at N in O6 and O7, a switch with no verb and so no capability, `RL` at
  G and N in L8, `RL` at N in L9 and nothing for `pf` at N in L10; H1, then the press that settles
  (the model's `lift`), H3, H4, H9 and H10 as `s34.py` plays them, H10 with the root's row of
  `pf` first set to no letter, so that nothing arrives for `pf`, as the design states it; R1a; and
  a sequence of writes above at three levels, which renews G and N, leaves N while it cuts, and
  renews it once it no longer cuts. Every step reads as `ok` under a single key. No Synchronize
  gives anything beyond both copies but the last of H4, which gives `pf` `R` at N, within what N's
  version recorded; R1a ends with N giving `pf` `RU` after a widening of the root made after the
  merge. The commands are Set row, Remove row, Set switch, Set rows (the model's `rule` act with a
  table, a version for each row it names in a single write), Settle limit, Remove version and
  Synchronize.

### Defects and limits

- A record of a kind the family never wrote is composed by the family's functions and read by
  nothing here: its vector holds the check and the identifier, and no reading of that kind.
- The small stores are dumps composed in the script, not files a program saved.
- It has no record of its own under `recorded\`: the product's file is its record, and a change of
  `store.py` or `read.py` that changes a value shows as a difference from that file.
- **The values of a record are invented.** An authority's `ca` and `host` are invented bytes and
  no PKCS#12, and its `id` is the digest of nothing in `ca`, so the reading of §614 finds every
  authority here not whole, and `read.py`, which judges no authority whole, serves it all the
  same. An admission's `der` is a certificate made in the script that decodes, with the base point
  of P-256 as its key and a signature nobody checks, and its `certificate` is the SHA-256 of it.
- **`read.py` reads less than `STORE.md` fixes**: it asks a summary entry for no item `format`, it
  holds no `der` to its certificate, and it applies none of §648 and none of S24. The stores of
  `--meanings` keep within that, and their `about` names it.
- **The model cannot play a Create on a database with no store and then a pairing.** Its Create
  on a file with no store writes the authority under a new key label, while its pairing writes
  every admission under the label `K`; played from emptied files, every admission after that
  Create was under a key the file does not hold and passed over, and the revocation did not
  apply. So `--writes` starts each sequence from the store the model's World starts with and
  leaves that first Create out; it raises the model's `maxclients` to 4, as `growth.py` raises it.
- **The model writes the measured forms**: `v`, short names, nonces derived from its elements, no
  version record and no item `format`, an authority and an admission without the members of S3
  and S4, a revocation that also holds `certificate`, and a retirement for keeping an authority
  without the store key. So the product holds `--writes` by shape and by answer, and the first
  two modes byte for byte.
- **The model holds a switch under an object of its own name**, `sw:` and the node, which
  `store.py` writes as `switch:` and the node's identifier, and **its acts compose a version at
  the write, with no buffer**: an act reads the copy's file as it stands when played and writes
  at once, where `STORE.md` §629 has a rule set in a node's dialog written at the dialog's OK,
  naming the versions the tab showed at the press. So no vector holds a write at a dialog's OK
  that names only what the tab showed, nor a version that reached the database under an open
  dialog and that the write above leaves (H6), nor the dialog's own order of an X and the switch
  (H8). The only write of several rows is the model's `rule` act, a table of rows at a single
  node: no write sets rows at several nodes, or a row and the switch together. The `about` of
  each of the three files names this.
- **`--writes` is about 4.3 MB**, since every step holds the whole file.

### Not printed

- **A store holding a text out of form.** `read.py` reads a version's text with `undoc`, which
  raises on a text the script's reader refuses, so the reading has no answer where the product
  refuses that profile's row or reads the switch as refusing. `--records` lists such texts in
  `texts`; no store holds such a text, and none holds an object out of form either.
- **Two names whose tags meet.** `read.py` keeps a single name for each tag, the last of a set
  whose order changes from run to run, so its answer is neither both rows refused, as the
  product reads such a deletion record, nor the same in two runs. Added on 2026-11-21: with
  `--lost` they are printed, read with every name of the tag, in the section below.
- **The sequences over three copies** of `measured-rules-per-profile` section 5 and D4 and D5,
  and the residual history over three copies, outside the two copies the write vectors play;
  **the removal forms `void` and `limit`**, and **W9**, which writes a node's rule whole.
- **The form by identity**, and the store as decided beside the form: each vector holds the form
  by what arrived alone.
- **H5, H7 and H13**, which move a node with the model's `nmove`, and **H16**, a name put back on
  the list apart from a row widened, which the reading of rules does not see.

## The lost versions a version settles

Added on 2026-11-21 for `papers\ground\measured-lost-settled.md`. A refinement of the records of
rules, measured before anything of it is built in the product: a version names in `after` the
versions of its own object it replaces, and in a new member `lost` the lost versions at its place
it settles for its own object. It is played beside two other ways of answering a deletion record of
a rule's version: the measured reading of `read.py`, which answers a deletion record for every
object once any version names it, and the product's reading as built, which answers it for an
object only where a version of that object names it. No program but Python runs: every file is
the model's, written by `store.py`'s Encoder and read by `read.py`. Its record is
`recorded-lost\`.

### What it runs

`model\lost_runs.py all OUT WORKERS` runs these parts, each into `OUT\<part>.txt`:

| Part | What it is |
| --- | --- |
| `tags` | the names: two whose tags meet under the store key of the model's label `K`, `pf`, a name whose tag is 0, and the names a write that touches no rule adds |
| `hand` | 14 sequences, each step under each of the three behaviors (`crdt_model.JUDGE` and `read.JUDGE` `union`, `object` and `lost`), held to the exact reading of the same file, with each merge held to both copies, a write that touches no rule made on a clone after each merge, and `read.py` over the file the Encoder writes held to the model's fold |
| `search-two`, `-three`, `-zero`, `-hand`, `-long` | `lost_runs.py search CONFIG 200000 SEED LO HI`: random histories over two copies, played under each behavior; `two` the root and N with `pf` and the two names, `three` with a group G between them, `zero` with `pf` and the name whose tag is 0 and the object of N's rule with no slash, `hand` `two` with a person's deletions and Seal again, each of 4 to 12 steps, and `long` `two` with 8 to 16 |
| `bridge-two`, `-three`, `-zero`, `-hand` | `lost_runs.py`'s `part_bridge`: 2,000 random histories of each search's alphabet under each behavior, every file read by `read.py` and held to the model's fold after every step |

`compare_lost.py check OUT RECORD` holds a run to the record, `compare_lost.py print VECTORS` prints
the three files of vectors into `VECTORS` and holds every file `vectors.py` prints to the same file
printed under each behavior, and `compare_lost.py vectors VECTORS SHARED` compares those files with
the files the product keeps.

**What a history is held to.** After every step that applied, the copy it changed, under the
behavior, beside the exact reading of the same file (`World.fold(exact=True)`: every deletion record
told of by the object of the element it names, which the model knows and a file does not, answered
where a version in force of that object names it in `after` or in `lost`): a capability the
behavior gives that the exact reading does not, and a row that refuses under the behavior and not
under the exact reading where no deletion record it refuses for is of a loss (an identifier the act
`lose` made, a version the act `del` deleted, or a version replaced only by versions `del`
deleted). After every merge, every `lose` and every `del`, a write that touches no rule, a profile
name of `KEPT` added or removed, on a clone: any answer it changes. Every merge is held to both
copies by capabilities, and a merge beyond both copies is classed as wider than the exact reading,
beyond both copies read exactly as well, or within what the copies give read exactly.

### The command

From the branch root, in any shell:

```powershell
uv run --no-project python -I -X utf8 spikes\storage\probes\store-as-a-whole\model\lost_runs.py all spikes\storage\probes\store-as-a-whole\out\lost-1 10
uv run --no-project python -I -X utf8 spikes\storage\probes\store-as-a-whole\model\lost_runs.py all spikes\storage\probes\store-as-a-whole\out\lost-2 10
uv run --no-project python -I -X utf8 spikes\storage\probes\store-as-a-whole\compare_lost.py check spikes\storage\probes\store-as-a-whole\out\lost-2 spikes\storage\probes\store-as-a-whole\recorded-lost
uv run --no-project python -I -X utf8 spikes\storage\probes\store-as-a-whole\compare_lost.py print spikes\storage\probes\store-as-a-whole\recorded-lost\vectors
uv run --no-project python -I -X utf8 spikes\storage\probes\store-as-a-whole\compare_lost.py vectors spikes\storage\probes\store-as-a-whole\recorded-lost\vectors <the product's tests\Shared>
```

The last argument of `all` is the number of processes the searches use. A run writes only into
its `OUT`; the searches are seeded, each chunk of 500 histories with a seed of its own, and the
processes' results are gathered in the order of the chunks.

**How long**, in seconds, ten processes; during the first of the searches of run 1 the vectors
were printed beside it:

| Part | Run 1 | Run 2 |
| --- | --- | --- |
| `search-long` | 337 | 323 |
| `search-three` | 263 | 246 |
| `search-two`, `search-hand`, `search-zero` | 204, 204, 179 | 207, 192, 211 |
| `bridge-two`, `-three`, `-zero`, `-hand` | 4, 5, 4, 4 | 4, 5, 4, 4 |
| `tags`, `hand` | under 1 each | under 1 each |
| `compare_lost.py print` (12 prints of `vectors.py`) | 14 | 14 |

**How the runs were made.** Run 1 and run 2 were `lost_runs.py all` with ten processes, in turn.
Run 1's outputs were copied to `recorded-lost\`; `recorded-lost\vectors\` and its two listings,
`vectors-print.txt` and `vectors-compare.txt`, are what `compare_lost.py print` and `vectors`
wrote after run 2, into `recorded-lost\` and again into `out\lost-2\`.

**Compared.** Every output of run 2 is the same as `recorded-lost\` line for line, with the
running times masked: 13 files, the two listings of the vectors among them; and the three files
of vectors printed into `out\lost-2\vectors\` are the same bytes as those of
`recorded-lost\vectors\`, and so are those of a third print. During run 1 the files were printed
twice with the same bytes, before the wording of an `about` text changed.

| Figure | Recorded | Second run | Reproduced |
| --- | --- | --- | --- |
| `hand`: steps flagged wider, refused, beyond, changed, file differs, union; object; lost | 11, 0, 0, 0, 0; 0, 50, 3, 5, 0; 0, 0, 0, 0, 0 | the same | yes |
| searches, histories failing under union, object, lost: `two`, `three`, `zero`, `hand`, `long` | 9,847, 104,015, 0; 7,236, 80,472, 0; 336, 9,956, 0; 5,748, 77,420, 0; 19,436, 137,012, 0 | the same | yes |
| searches under lost, histories with a merge beyond both copies, the exact reading beyond as well; within the exact readings | 1,316, 1,506, 1,186, 874, 2,745; 577, 610, 277, 409, 1,243 | the same | yes |
| the same, Synchronize merges | 0, 1, 0, 0, 0; 0, 0, 0, 2, 0 | the same | yes |
| `bridge-*`: steps compared, steps that differ, each behavior | 12,444 to 13,453 a part; 0 | the same | yes |
| vectors: each file under `--judge union`, `object`, `lost` | the same bytes as without it, 9 of 9 | the same | yes |
| vectors: records, stores, sequences added; members changed or removed | 8, 14, 14; 0 | the same | yes |

### What was added for it

Each line added or changed carries "ADDED (lost settled)". With the new switches off, every output
prints as before: `vectors.py` prints its three files byte for byte as the product keeps them but
the line ends, and the same under `--judge union`, `--judge object` and `--judge lost`.

- `crdt_model.py`: an element's `lost`; `JUDGE` and `place_of`; `fold(exact=True)` and
  `judge_dels`, what each deletion record of a version is lost to under each behavior and in the
  exact reading; `names_lost`, what an act names, used by `rows_act`, `dep_act` and its renewals,
  the removal of a single version and Seal again; the acts `settle`, `plain` and `lose`; and
  `loses`, the identifiers `lose` made and the versions `del` deleted, carried by `World.clone`.
- `store.py`: the Encoder writes `lost` in a version's content and in its summary item, absent
  where empty.
- `read.py`: `JUDGE`; a version's and an item's `lost`; `judged`, the same reading as the model's
  over the file's tags, with a tag of 0 telling of the object with no slash as well.
- `vectors.py`: `--judge J` and `--lost`; `rule_record` and `restating_version` with `lost`; the
  records, the stores (`lost_stores`) and the sequences (`lost_command`) of the refinement.
- `model\lost_runs.py`, `compare_lost.py`: new.

### Defects and limits of this configuration

Reported, not fixed.

- **The model composes every act at its write**, so the lost versions an act names are those of
  the write's own reading; the product names those the tab showed at the press. A deletion record
  that lands under an open dialog is not run.
- **A loss is a deletion record whose content no file holds** (`lose`), or a person's deletion
  (`del`); a loss by a merge that drops an entry with no deletion record is not in the alphabet.
- **The exact reading reads the model's elements**, which a file does not carry; it is the oracle
  of the runs and no reading a gate could make.
- **The searches hold two copies**, two letters, three profiles at most and three levels at most,
  and KeePass's Synchronize, Overwrite if newer and KeePassXC as the model has them.
- **The files are the model's**, written by the Encoder; no file was made or merged by KeePassLib
  or `keepassxc-cli`, and the product's reading was not run.

### Not run in this configuration

- Real files and every program of the earlier configurations; three copies; the full mask and four
  profiles in a search; the product.

## The standing answers to a renewal

Added on 2026-11-22 for `papers\ground\measured-renewal-answers.md`. A standing answer to a renewal
is a version, as a rule's is, of an object of its own, and `STORE.md` §618 and S7 leave its object,
its texts and an answer until a date open. This configuration measures the design proposed for
them before anything of it is built in the product: the object `renew:` and the client key; the
texts `refuse:forever`, `refuse:until:` and a moment, RFC 3339 in UTC to the second, and `ask`, the
lift; the answer the strictest standing version, a lost version and a text out of form refusing
forever; a deletion record of an answer told only for a client key the file knows; a version naming
in `after` what its writer was shown that still stands and, for a lift, in `lost` what it settles;
a clock read only where a renewal is answered and where a dialog shows; and an answer written into
the open database and kept by the next save, as a rule set on a node's dialog is. `run.ps1
-Answers` runs it; its record is `recorded-answers\`.

### What it runs

`run.ps1 -Answers` runs these parts, each into `out\answers\<part>.txt`, held to
`recorded-answers\` by `compare.py --answers`; after them `compare_answers.py print` writes the three
files of vectors `vectors.py --answers` prints into `out\answers\vectors\`, with
`vectors-print.txt`, and `compare_answers.py vectors` holds them to `recorded-lost\vectors\`, the
files as they stand, in `vectors-compare.txt`.

| Part | What it is |
| --- | --- |
| `cells` | `probe\answers.py cells`: A1 to A14, each a base, the acts of each copy and every merge both ways by KeePassLib's five methods and four `keepassxc-cli` releases on real files, the merged file read at each position of the clock, held to both copies just before the merge, to the copy's own ideal and to every decision any gate made; then the acts that follow in the copy merged into |
| `losses` | `probe\answers.py losses`: an answer until a moment, forever and a lift, synchronized into copy 1, its newest version deleted at copy 0 with a deletion record or with none and the newest summary entry kept, deleted with a deletion record or deleted with none; Seal again where the store stops, the dialog and a lift where the answer refuses; then six merges both ways with copy 1 |
| `random` | `probe\answers.py random 300 51`: random histories of answers, lifts, dialogs, clocks, renewals, a pairing and a revocation over two copies on real files, with Synchronize, Overwrite if newer and KeePassXC 2.8.0, each merge held to both copies and each step's copy to its own ideal |
| `model-hand`, `model-losses` | `model\answer_runs.py hand` and `losses`: the same sequences in the model, the merged copy beside its own ideal under both oracles and every decision any gate made; A2, A3 and A11 also with their two writes in the other order; every merged copy read again with every time set to 0 |
| `laws` | `model\answer_runs.py laws 20000 7`: the meet over every sequence of one to three of eight texts in every order, refusing against the chain at each position of the clock, and 20,000 random pairs of files under a perfect transport |
| `exhaustive-4`, `exhaustive-5` | `model\answer_runs.py exhaustive`: every sequence of 4 steps of the answers' alphabet over two copies with the deletions by hand and Seal again, and of 5 steps without, the convergence checked at the end |
| `answers-two`, `-three`, `-hand`, `-long` | `model\answer_runs.py answers`: 200,000 random histories of the answers' acts alone each, two copies, three copies, two with the deletions by hand, Seal again, every deletion record cleared, a lost answer and a text out of form, and two with 8 to 16 steps; each history under both oracles |
| `search-2`, `search-3` | `model\answer_runs.py search`: the design's twelve configurations over two and three files, 20,000 histories each with the design's seeds, the answers' acts in the alphabet; every history that fails a property that ends it shrunk and classed |
| `bridge-two`, `bridge-hand` | `model\answer_runs.py bridge`: 2,000 random histories of the answers' alphabet each, the file of the copy each step changed written by `store.py`'s Encoder and read by `read.py`, held to the model's fold |

**The store.** The store as decided (`crdt_model.STORE` with no repair), a rule as a version of a
node's whole rule, the reading of lost versions of "The lost versions a version settles" (`JUDGE`
`lost`), and, in the model's searches, a rule, an answer and a lift each written into the open
database and waiting there for the next save (`pending`, with the acts `save` and `quit`). The
sequences and the parts on files write each act at once, as every part on files has. On files every
certificate and client key is 64 lowercase hexadecimal characters (`store.HEX`).

**The two oracles.** A copy's ideal is the same file had every record it received arrived by a
perfect transport (`World.ideal`); on files the oracle is every decision any gate made, as before.
With `IDEAL_LOST` on, the oracle the property is asked under, a version that a version of the same
answer names in `lost` counts as seen and replaced: a lift that settled a lost version was shown it
lost. With it off the oracle replaces by `after` alone, as for every other object, and the parts
that run both print each.

**The clock is watched.** `answer_runs.py` replaces each gate's clock with a list that counts every
read by the act or the operation it is read in; a read inside a fold, a merge, a write of a summary
entry or an act other than a dialog, an answer, a renewal or the clock's own act is printed as a
failure. The oracle's own read, where a renewal issued is held to the gate's ideal at its clock, is
counted apart.

**What a history is held to.** `crdt_model.run` with the answers on: after every step, every copy
whose store is whole and serves is held to its ideal on the chain, which, the chain being total and
refusing monotone in it, is every position of the clock at once; a renewal issued is held to the
gate's ideal just before it at the gate's clock; KeePass ending before a save that discards an answer
is counted as `accepted:unsaved-answer-lost`, and a quit that discards a lift as
`info:unsaved-lift-lost`, the stricter way; a renewal issued at a gate whose ideal still refuses at
another copy's clock as `info:renewal-at-a-clock-ahead`; at the end the copies are synchronized both
ways and held to converge. A history that fails a property that ends it is shrunk by that property
and classed by what it holds: a store key lost (decision 9), `STORE.md` §639 rows 1 to 5, or
`OTHER`, which is printed with every step as a counterexample.

### The command

From the branch root, in Windows PowerShell 5.1, under an ordinary user token, with
`PSModulePath` removed when started from PowerShell 7:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File spikes\storage\probes\store-as-a-whole\run.ps1 -Answers -Parallel 4
uv run --no-project python -I -X utf8 spikes\storage\probes\store-as-a-whole\compare.py --answers
```

A run of every part empties `out\answers\` and the databases `work\an-*` and nothing of the other
configurations'. Each model part draws on four processes of its own; the parts on files start the
KeePassLib host and `keepassxc-cli` as the earlier parts on files do. Nothing shows a window.

**How long**, in seconds, four parts at once on twelve logical processors, each model part on four
processes of its own:

| Part | Run 1 | Run 2 |
| --- | --- | --- |
| `exhaustive-5` | 3,282 | 3,262 |
| `exhaustive-4` | 446 | 461 |
| `answers-long`, `answers-three` | 291, 271 | 291, 276 |
| `answers-hand`, `answers-two` | 151, 151 | 151, 151 |
| `search-3`, `search-2` | 130, 90 | 120, 110 |
| `random`, `cells`, `losses` | 105, 60, 25 | 110, 65, 25 |
| `laws`, `model-hand`, `model-losses`, `bridge-two`, `bridge-hand` | 10, 5, 5, 5, 5 | 10, 5, 5, 5, 5 |

**How the runs were made.** Two starts of run 1 were stopped and none of their outputs kept: the
first once its parts on files had run, so that each file there is held to its own ideal as well as
to every decision any gate made; the second once its model parts had run, so that the detail of
`one-loss` and of KeePass ending before a save names the copy the answer is compared with rather
than an ideal. Run 1 and run 2 were then `run.ps1 -Answers -Parallel 4`, in turn; run 1's outputs
are `recorded-answers\`. `compare_answers.py` compared the vectors with `recorded-lost\vectors\` byte
for byte in run 1 and found every file different by its line ends alone, the working tree holding
CRLF; it compares them but the line ends since, and `recorded-answers\vectors\` and its two
listings, `vectors-print.txt` and `vectors-compare.txt`, are what `compare_answers.py print` and
`vectors` wrote after run 1, into `recorded-answers\`, the vectors the same bytes as run 1 printed,
and again in run 2 into `out\answers\`. With the new switches off, the 12 outputs named under "What
was added for it" printed their records before run 1.

**Compared.** Every output of run 2 is the same as `recorded-answers\` line for line, with the
masks of "Running it": 18 files, the two listings of the vectors among them; and the three files of
vectors printed into `out\answers\vectors\` are the same bytes as those of
`recorded-answers\vectors\` but the line ends.

| Figure | Recorded | Second run | Reproduced |
| --- | --- | --- | --- |
| `cells`, 252 cells: below the copy's own ideal; beyond both copies; steps where file and model disagree | 0; 0; 0 | the same | yes |
| `cells`: against every decision any gate made, as decided, narrower, refusing, wider | 218, 17, 10, 7 (each wider cell an import) | the same | yes |
| `losses`, 108 cells: below the copy's own ideal; beyond both copies; as decided, narrower, refusing | 0; 0; 83, 16, 9 | the same | yes |
| `random`: steps; disagreements; merges held and below both copies; files at the end below their own ideal; against every decision, wider, as decided, narrower | 1,686; 0; 960 and 0; 0 of 600; 102, 454, 44 | the same | yes |
| `model-hand`: cells; below the ideal with `lost` seen; below by `after` alone; cells differing between the orders of the writes; merged copies read with every time at 0 that differ | 136; 0; 5; 0 of 24; 0 of 136 | the same | yes |
| `model-losses`: cells; below the copy's own ideal; below by `after` alone; read with every time at 0 that differ | 144; 4 (§639 row 5 through an import); 12; 0 of 144 | the same | yes |
| `laws`: sequences and violations; pairs of texts and violations; pairs of files, versions checked, joined files below | 584, 0; 64, 0; 20,000, 21,824, 0 | the same | yes |
| `exhaustive-4`, `exhaustive-5`: histories; failures | 1,679,616, 11,881,376; none, none | the same | yes |
| `answers-two`, `-three`, `-long`: failures; discarded answers; discarded lifts; renewals at a clock ahead | none; 4,750, 3,873, 8,334; 61, 14, 187; 228, 131, 650 | the same | yes |
| `answers-hand`: `safety`, `one-loss`, `sealed-after-a-loss`, each of §639 rows 2 to 5; discarded answers, lifts; renewals at a clock ahead | 21, 27, 1; 1,965, 54; 61 | the same | yes |
| `search-2`, `search-3`: `safety` (renewal answers of them, each a store key lost); `rollback-by-overwrite`; discarded answers; renewals at a clock ahead | 4 (3) and 1 (0); 104 and 163; 684 and 466; 3 and 6 | the same | yes |
| every part: reads of the clock by the dialog, the answer, the renewal and the clock's act; by the oracle; anywhere else | 50,919,549; 5,847,908; none | the same | yes |
| `bridge-two`, `bridge-hand`: steps compared; differing | 10,641, 10,674; 0, 0 | the same | yes |
| vectors: records, stores, sequences added; members changed or removed; `--lost` against `recorded-lost\vectors\` | 11 and `renewalTexts`, 28, 14; 0; the same but the line ends | the same | yes |

### What was added for it

Each line added or changed carries "ADDED (renewal answers)". With the new switches off, every part
prints what it printed before: after the addition, `-Decided` was run again in `store-search`,
`b-merges` and `b-random`, `-Rows` in `beyond` and `switch`, `-Owed` in `merges4`, the first
record in `store-scenarios` and `store-section6`, and `model\lost_runs.py` in `tags`, `hand`,
`search-two` and `bridge-two`; each printed its record line for line, with the masks of "Running
it": 12 files. `vectors.py --lost` prints the three files of `recorded-lost\vectors\` byte for byte.

- `crdt_model.py`: `ANSWERS`, `MOMENTS`, `CLOCK`, `ANSWER_TEXTS`, `OUT_OF_FORM` and `IDEAL_LOST`;
  `answer_read`, the strict reader, `answer_key`, `answer_token`, `answer_rank`, `answer_refuses`,
  `answer_label` and `refusing_at`; `meet` of two answers, the stricter by text; `refusal_of` an
  answer, `refuse:forever`; each gate's `clock` and what a dialog showed, `seen`, carried by
  `World.clone`; in `fold`, the client keys the file knows, a deletion record of an answer told only
  for those, the oracle's `lost` under `IDEAL_LOST`, and the answer read from the chain with its
  cause, `renew_why`; `judge_dels` and its `known_keys`; the acts `clock` and `see`, the answer act
  `answer_act` with `shown`, `renewcert` refused where the gate's reading refuses at its clock, an
  answer and a lift under `pending`, `lose` of an answer and `unreadable`, a text out of form written
  by a key holder; `narrower_renewals`, `narrower` and `narrower_than` on the chain; in `run`, a
  renewal issued held to the gate's ideal, the discarded answer and lift of a `quit`, and a renewal
  at a clock ahead; the alphabet's answers, dialogs and clocks. **A defect of the model is closed
  under the switch**: its completeness check held a revocation by its certificate where the summary
  entry restates the client's key, so revoking a client whose certificate had been renewed stopped
  the store in the model alone, `read.py` and the product reading it whole; with `ANSWERS` it holds
  the revocation by what it refuses. No earlier output depends on it with the switch off, and the
  bridge of `bridge-hand` found it.
- `store.py`: `HEX`, `NAMES` and `cert_hex`, every certificate and client key in hexadecimal, and
  an answer's text in `doc`.
- `read.py`: `ANSWERS`; `answer_text`, its own strict reader, `answer_order` and `answer_key_form`;
  `value_of`, an answer's text kept as it stands; `meet` of two answers; the client keys of the
  answers the file holds, `renewing`, an object that holds no client key read as the object of
  nothing; the answer of each with `renew_detail`.
- `bridge.py`: `answers()`, the configuration; `as_model` maps the hexadecimal names back;
  `readcheck` compares every answer that is not `ask`, with its cause; `lose` and `unreadable` on
  files.
- `vectors.py`: `--answers`; `answer_record`, `answer_reading` and `ANSWER_TEXTS`; the records,
  `renewalTexts`, the stores (`answer_stores`, `renewals`) and the sequences (`answer_command`) of
  the answers; `state` and `play` add each step's answers, its clock and `renewalsBeyond`.
- `model\answer_runs.py`, `probe\answers.py`, `compare_answers.py`: new.
- `run.ps1`: `-Answers`. `compare.py`: `--answers`, and the vectors of a record byte for byte.

### Defects and limits of this configuration

Reported, not fixed.

- **The clock is the model's alone.** A gate's clock is a position of three, before both moments,
  between them and after both, set by an act of its own in either direction; a file holds no
  clock, and every answer is read at each position. A clock set wrong is a gate whose position
  differs from another gate's.
- **A dialog is an act, `see`, and the answer the next act.** What a merge brings between them is
  what lands under an open dialog; a press on the settings dialog and its write at OK are the same
  act here, and the buffer of the settings dialog, a lift held and composed again at OK, is the
  `see` before it.
- **An answer held in the plugin's memory, and an answer that could not be written, have no
  record** and are not in the model, which holds files.
- **A loss is a person's deletion, `del`, or a deletion record whose content no file holds,
  `lose`.** A refusal lost so is a refusal forever whose content nobody can read, which is why the
  oracle does not hold it.
- **Two clients and two moments**, a single profile set, rules as a version of a node's whole rule;
  every certificate and client key is in hexadecimal on files and in the vectors, and the model's
  names (`c0`, `c0.1`) everywhere else.
- **Both oracles in four parts and the sequences only**: the design's search and the exhaustive
  parts run with a lift's `lost` counted as seen alone.
- **KeePassLib stands for KeePass's window** in every edit and every merge on files, as in the
  configurations before; the product's reading was not run.

### Not run in this configuration

- Rules per profile beside the answers; a deletion of every summary entry at once.
- A pairing again apart from a renewal: the model's `renewcert` stands for both, and an answer
  refuses both alike.
- The slow key derivation; KeePassXC releases other than 2.8.0 in `random`.
- The product, a window, a phone.

## Seal again

Added on 2026-11-26 for `papers\ground\measured-seal.md`. Seal again lifts a stopped store
(`STORE.md` §624 and §625); the pull request that builds it designs it in its plan, section 3.1,
and its section 4.1 names what is measured here first: a seal after a stop by an edited entry, a
damaged version whose text no summary entry holds, a seal on a store stopped with no authority
standing and then Create, a seal beside another act in a single write, a seal composed over a store
that changed since its dialog showed it, what the dialog lists after each kind of loss, and the
accepted class of §639 row 5 pinned. `run.ps1 -Seal` runs it; its record is `recorded-seal\`, with
the vectors it prints in `recorded-seal\vectors\`.

### What it runs

`run.ps1 -Seal` runs these parts, each into `out\seal\<part>.txt`, held to `recorded-seal\` by
`compare.py --seal` and by `compare_seal.py check`; after them `compare_seal.py print` writes the
three files of vectors `vectors.py --seal` prints into `out\seal\vectors\`, with
`vectors-print.txt`, and `compare_seal.py vectors` holds them to `recorded-answers\vectors\`, the
files as they stand, which are the product's `tests\Shared` on `origin/master` (`133a08b4`) byte for
byte, in `vectors-compare.txt`.

| Part | What it is |
| --- | --- |
| `edits` | `probe\seal.py edits`: each kind of store entry of `cases.py history` edited at copy 0 past KeePass's history limit (the dialog edit and ten more; the dialog edit and ten quick edits) and with no history kept, and a rule version granting read, alone and with the summary entry; the read and read.py's listing; Seal again where the store stops with its key held; then each merge of KeePassLib's five methods and KeePassXC 2.8.0 both ways with the unedited copy |
| `cells` | `probe\seal.py cells`: R1 to R21 on real files: the read and read.py's listing before the seal, the copy after it, then every merge both ways by KeePassLib's five methods and four `keepassxc-cli` releases, each held to every decision any gate made, to the copy's own ideal and to both copies just before the merge, then the acts that follow |
| `hand` | `model\seal_runs.py hand`: R1 to R21 in the model, every merge both ways; R15 with the switch off and on; R11 and R12 with the damaged summary entry named and left unnamed; R16 to R18 as a single write beside the seal and the act written apart; every sequence with the seal composed over what its dialog showed, the control |
| `seal-two`, `seal-three`, `seal-long` | `model\seal_runs.py seal`: random histories of the seal's alphabet, 200,000 over two copies, 100,000 over three and 100,000 over two of 8 to 16 steps |
| `damage` | `model\seal_runs.py damage`: configurations F, I and K over two files, 20,000 histories each with the design's seeds: the histories with an edit and a seal, and those after which an object refuses by the deletion record of a damaged version the seal deleted |
| `exhaustive-4` | `model\seal_runs.py exhaustive 4`: every sequence of 4 steps of a narrow alphabet of 40 steps over two copies after a fixed divergence, the convergence checked at the end |
| `search-2`, `search-3` | `model\seal_runs.py search`: the design's twelve configurations over two and three files, 20,000 histories each with the design's seeds, the seal's dialog and the seal beside an act in the alphabet wherever Seal again is |
| `bridge` | `model\seal_runs.py bridge`: 2,000 random histories of the seal's alphabet, every file the Encoder writes, a damaged entry with its check failing, read by read.py with its listing and held to the model's fold, and at every stopped copy the seal read.py's listing plans held to the seal the model writes |

**The store.** The configuration of the standing answers to a renewal (`crdt_model.STORE` with no
repair, a rule, an answer, a lift and the seal waiting in the open database for the next save, a
rule as a version of a node's whole rule, the answers on and the reading of lost versions, `JUDGE`
`lost`), with `crdt_model.SEAL` on. The parts on files write every act at once, as every part on
files has. The vectors play the sequences with rows per profile in the form `seen`, as every
sequence of `--writes` plays.

**What a history is held to.** `crdt_model.run`, as for the answers, and with the seal on, after
every seal that applied: `seal-left-stopped`, the copy not whole after the seal, or after the seal
of a single write played alone; `seal-granted-a-lost-object`, an object that refused for a lost
version before the seal granting after it; `seal-with-reads-otherwise`, a single write whose reading
differs from the seal and the act written apart; counted as `info:`, a single write that keeps other
records than the two writes apart (`info:seal-with-keeps-other-records`), an object refusing after
the seal by the deletion record of a damaged version the seal deleted
(`info:seal-damaged-version-refuses`), and a seal refused for leaving no entry holding the store key
(`info:seal-refused-for-the-store-key`). A history that fails a property that ends it is shrunk by
that property and classed by what it holds: a store key lost (decision 9), `STORE.md` §639 rows 1 to
5, a client's admission deleted so that a deletion record of its answer tells of nothing, or
`OTHER`, printed with every step as a counterexample. A history beyond its ideal after a seal
(`sealed-after-a-loss`) is row 5 where it holds a loss that left no deletion record, and is played
again with every seal left out: where it fails `safety` the same, the seal was not what made it
fail, and it is classed by what it holds then.

### The command

From the branch root, in Windows PowerShell 5.1, under an ordinary user token, with
`PSModulePath` removed when started from PowerShell 7:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File spikes\storage\probes\store-as-a-whole\run.ps1 -Seal -Parallel 4
uv run --no-project python -I -X utf8 spikes\storage\probes\store-as-a-whole\compare.py --seal
```

A run of every part empties `out\seal\` and the databases `work\se-*` and nothing of the other
configurations'. Each model part draws on four processes of its own; the parts on files start the
KeePassLib host and `keepassxc-cli` as the earlier parts on files do. Nothing shows a window.

**How long**, in seconds, four parts at once on twelve logical processors, each model part on four
processes of its own:

| Part | Run 1 | Run 2 |
| --- | --- | --- |
| `exhaustive-4` | 993 | 952 |
| `cells` | 412 | 592 |
| `search-3`, `search-2` | 161, 105 | 216, 155 |
| `edits` | 131 | 165 |
| `seal-two`, `seal-three`, `seal-long` | 110, 75, 80 | 206, 125, 90 |
| `damage`, `bridge`, `hand` | 5, 5, 5 | 5, 10, 5 |

**How the runs were made.** A first start of run 1 was not kept: it held a seal beside an act to
the seal and the act written apart by the whole file rather than by the reading first, classed a
history beyond its ideal after a seal as row 5 without playing it again with the seal left out,
classed the loss of the retirement that holds the store key followed by Create as a counterexample
rather than as decision 9, and had no rule version granting read among the kinds of `edits`. The
code was changed for each, and run 1 and run 2 were then `run.ps1 -Seal -Parallel 4`, in turn,
under an ordinary user token; run 1's outputs are `recorded-seal\`, but the empty `.err` files and
`times.txt`. With the new switches off, the parts `cells`, `losses`, `model-hand`, `model-losses`,
`laws`, `bridge-two` and `bridge-hand` of `-Answers` were run again after the last change, in the
same session, and printed their records line for line with the masks of "Running it"; before it,
`model\store_runs.py scenarios` and `section6` printed `recorded\` line for line, and
`model\lost_runs.py` its `tags`, `hand` and `bridge-two`. `vectors.py --answers` prints the three
files of `recorded-answers\vectors\` byte for byte but the line ends, in both runs.

**Compared.** Every output of run 2 is the same as `recorded-seal\` line for line, with the running
times masked: 13 files, the two listings of the vectors among them; and the three files of vectors
printed into `out\seal\vectors\` are the same bytes as those of `recorded-seal\vectors\` but the
line ends.

| Figure | Recorded | Second run | Reproduced |
| --- | --- | --- | --- |
| `edits`: kinds and edits; seals applied, store whole after; seals that do not apply, no store key | 12 by 3; 30, 30; 6 | the same | yes |
| `edits`: 360 merge cells after a seal: as decided, narrower, wider than every decision (each an import into the unedited copy, within its own ideal); steps where file and model disagree | 315, 42, 3; 0 | the same | yes |
| `cells`, 378 cells: as decided, narrower, refusing, wider (accepted: R21 row 5, and imports into a copy that stays stale); beyond both copies; beyond the own ideal outside the accepted classes | 337, 29, 1, 11; 0; 0 | the same | yes |
| `cells`: steps where file and model disagree | 1, an entry of R19 after Create new IDs, the read the same | the same | yes |
| `hand`, 168 cells: beyond the own ideal outside the accepted classes; by `after` alone; imports that stay stale; row 5 | 0; 5, all of R18; 4; 2 and 2 | the same | yes |
| `hand`: R15 Create with the switch off and on; R11 and R12 with the damaged summary entry left unnamed; R16 to R18 the same as apart but for the summary entries; sequences differing composed as shown | writes on the stopped store, refused; stopped again; 3 of 3; R19, R20 | the same | yes |
| `seal-two`, `-three`, `-long`: histories in which a seal was drawn | 131,304, 65,965, 80,509 | the same | yes |
| the same: `safety` (rows 2 and 3, row 3, decision 9); `sealed-after-a-loss` (row 5, rows 2 and 3 with the seal not involved); counterexamples | 27 (14, 0, 13), 2 (1, 0, 1), 47 (14, 1, 32); 0, 0, 11 (10, 1); none | the same | yes |
| the same: `one-loss` (an admission deleted so that an answer's deletion record tells of nothing; rows 2 and 3; row 3) | 168 (164, 4, 0), 70 (70, 0, 0), 131 (124, 6, 1) | the same | yes |
| the same: a damaged version refusing after the seal; a seal refused for the store key; a single write keeping other records; seal left stopped, a lost object granting, a single write reading otherwise | 239, 66, 278; 28, 2, 43; 0, 0, 2; none | the same | yes |
| `exhaustive-4`: histories; failing a property that ends a history, `sealed-after-a-loss` aside; a damaged version refusing after the seal; `sealed-after-a-loss`, each holding a loss that left no deletion record (row 5) | 2,560,000; none; 6,720; 1,938 | the same | yes |
| `damage`, F, I and K: histories with an edit and a seal; a seal applied; an object refusing by a damaged version's deletion record | 1,223, 473, 489; 172, 57, 56; 1, 0, 0 | the same | yes |
| `search-2`: `safety` (E rows 2 and 3, K decision 9); `sealed-after-a-loss` (C, rows 2 and 3, the seal not involved); `rollback-by-overwrite` H and I; seal infos | 2; 1; 73, 19; F 1 damaged version, 1 refused for the key | the same | yes |
| `search-3`: `safety` (H decision 9); `rollback-by-overwrite` H and I | 1; 103, 31 | the same | yes |
| `bridge`: steps compared, differing; seals compared, differing | 9,700, 0; 1,305, 0 | the same | yes |
| vectors: records, stores, sequences added; members changed or removed; `--answers` against `recorded-answers\vectors\` | 4, 18, 22; 0; the same but the line ends | the same | yes |

### What was added for it

Each line added or changed carries "ADDED (seal again)".

- `crdt_model.py`: `SEAL`, `SEAL_COMPOSE` and `SEAL_NAME_DAMAGED`; `grants_nothing`; Create refused
  on a stopped store while a store key stands; in `write_head`, a damaged summary entry the write
  deletes named in the new summary entry's `after`; the press's write moved unchanged into
  `seal_write`, and the rest of `act` into `act_rest`, so that the seal is played first and put back
  where it would leave no entry holding the store key (counted as `seal-refused-for-the-store-key`);
  the seal waiting for a save under `pending`; the acts `sealsee` and `reseal+` (`seal_with`), and
  the seal's two acts in the design's alphabet where `reseal` is; a whole rule set at a node naming
  in `lost` what it settles (`names_lost`), as a row's version does; in the oracle, a version a
  version of the same object names in `lost` counted as seen, for every object; in `run`, the
  properties of the seal and `seal_with_differs`.
- `read.py`: `SEAL`, and the answer's `losses`.
- `bridge.py`: `seal()`.
- `vectors.py`: `--seal`; a damaged entry in a step's file and `damaged` and `losses` in each step
  under `SEAL`; `seal_stores`, `seal_command` and the sequences of the seal.
- `model\seal_runs.py`, `probe\seal.py`, `compare_seal.py`: new.
- `run.ps1`: `-Seal`. `compare.py`: `--seal`.

### Defects and limits of this configuration

Reported, not fixed.

- **The model holds no history**, so an edit is damage at once there; on files an edit is eleven
  dialog edits of KeePass's own paths (`Store.cs history-edit`), past the limit, and the bridge
  adopts what the file holds. A single edit within the limit counts by its history and stops
  nothing (`measured-decided-store` 3.3).
- **The model tells every deletion record of a revocation by the element it names**, where read.py
  tells it only for a client key the file knows; a revocation whose entry is damaged and whose
  summary entry is lost is, in read.py, known again only once a record names its client key.
- **The single write is played as the seal and the act each written alone, then fused** into one
  write over the elements those two made: what each is composed over is what it is composed over in
  the product's single write, and the fusing is what the comparison holds.
- **A seal held in the open database is the seal**: `sealed-after-a-loss` counts every failure after
  a seal was drawn, saved or not; the histories where a merge read the file from before an unsaved
  seal are told apart by playing them again with the seal left out.
- **The ideal counts `lost` as seen for every object**, which makes the seal's version a decision:
  after the seal, a merged copy is held to the refusal the seal wrote. The parts on files print
  both copies and the oracle, and `hand` prints the ideal by `after` alone beside it.
- **The listing is read.py's**, over the model's files and real files; the product's reading gives
  the first reason alone (`StoreReading.Judgment`); certificates taken away are in no part, since
  neither the model nor read.py holds them.
- **No room and no ceiling**: the model holds neither, so a seal refused for the store's room is not
  run; the refusal for the store key is the product's guard of `StoreWrite.Plan`, played here.
- **The cells of `edits` label an import into the unedited copy that stays stale as wider** than
  every decision, within its own ideal, where `cells` labels it accepted (§640).
- **Development trials** of every part were run under an elevated token before the recorded runs;
  every figure here is of the two runs under an ordinary user token.

### Not run in this configuration

- Start again (`PLAN.md` 4.2), a later configuration; the page, the dialog and the press in a
  window (4.3); a store with no room or at a ceiling; a certificate taken away; three copies on
  files; the slow key derivation; the product.

## A store started again

Added on 2026-11-26 and 2026-11-27 for `papers\ground\measured-started-again.md`. Start store again
(`STORE.md` §632 and §641) makes a store under a new key and sets every other key the reading finds
aside by the keep records of §649; it also stops the store it sets aside, by a keep record under the
earlier key naming the new key that no summary entry restates, so that the earlier store, should the
new key be lost, serves nothing until Seal again keeps it. `run.ps1 -Starts` runs it; its record is
`recorded-starts\`, with the vectors it prints in `recorded-starts\vectors\`.

### What it runs

`run.ps1 -Starts` runs these parts, each into `out\starts\<part>.txt`, held to `recorded-starts\` by
`compare.py --starts`; after them `compare_starts.py print` writes the three files of vectors
`vectors.py --starts` prints into `out\starts\vectors\`, with `vectors-print.txt`, and
`compare_starts.py vectors` holds them to `recorded-seal\vectors\`, the files as they stand, in
`vectors-compare.txt`.

| Part | What it is |
| --- | --- |
| `cells` | `probe\restart.py cells`: T1 to T16 on real files, every merge both ways by KeePassLib's five methods and four `keepassxc-cli` releases, the merged file held to both copies just before the merge, to its own ideal, to the keys its ideal sets aside and to every decision any gate made, then the acts that follow |
| `dialog` | `probe\restart.py dialog`: what read.py's listing of a stopped store holds of a store a start stopped once the new key is lost, by deletion, by eleven edits, over a store already stopped and over a split store, and Seal again pressed over it, its keep record held to the listing's plan |
| `room` | `probe\restart.py room`: a store at the ceiling of a summary entry's items and a store at the ceiling of its content, read, started again and read again |
| `random` | `probe\restart.py random 300 81`: random histories of the acts of a store started again, deletions by hand and Seal again on files, by Synchronize, Overwrite if newer and KeePassXC 2.8.0 |
| `model-hand` | `model\restart_runs.py hand`: T1 to T16 in the model, Create new IDs among the merges |
| `laws` | `model\restart_runs.py laws 20000 7`: the marking of §649 step 4 over hand-made and random sets of relations, held to its laws and to read.py's marking |
| `exhaustive-4`, `exhaustive-4-noauth`, `exhaustive-5` | `model\restart_runs.py exhaustive`: every sequence of a small alphabet over two copies, to 4 steps with the first and the newest authority deleted, Seal again and a keep record deleted, to 4 with a keep record's deletions alone, to 5 with none |
| `starts-two`, `-three`, `-hand`, `-hand-noauth`, `-long` | `model\restart_runs.py starts`: 200,000 random histories of the acts of a store started again each |
| `search-2`, `search-3`, `search-noauth-2`, `search-noauth-3` | `model\restart_runs.py search` and `search-noauth`: the design's twelve configurations over two and three files, 20,000 histories each with the design's seeds, restart and a later format in the alphabet; again with no entry that can carry a store key deleted or edited by hand |
| `bridge-two`, `bridge-hand` | `model\restart_runs.py bridge`: 2,000 random histories each, every file the Encoder writes, an edited entry with its content changed, read by read.py and held to the model's state, authority served, key that stands, keys set aside and clients admitted |

**The store.** The configuration of Seal again (`crdt_model.STORE` with no repair, the answers on,
the reading of lost versions, `SEAL` on), with `crdt_model.STARTS` and `START_STOPS` on, and on
files `read.STARTS` and `read.ROOM`. The parts on files write every act at once. The vectors play
the sequences with rows per profile in the form `seen`, as every sequence of `--writes` plays.

**What a history is held to.** `crdt_model.run`, with `aside-counts` beside its properties: a copy
that serves under a key its own ideal sets aside ends a history. A failing history is shrunk and
classed by what it holds: the classes of answer_runs.py, a store key lost before a start or a Create
(decision 9), a store raised to a later format or split by starts made apart (configuration A's
convergence on the ideal, neither wider), Seal again keeping the earlier store, the start's keep
record and its summary entry deleted beside the stop (§639 rows 2 and 3), and `NEW`: the stop and
the new authority's entry both deleted or edited by hand, which no class accepts, and the loss of
the new authority's entry alone, which the first form of the start fell into and the stop closes.

### The command

From the branch root, in Windows PowerShell 5.1, under an ordinary user token, with `PSModulePath`
removed when started from PowerShell 7:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File spikes\storage\probes\store-as-a-whole\run.ps1 -Starts -Parallel 4
uv run --no-project python -I -X utf8 spikes\storage\probes\store-as-a-whole\compare.py --starts
```

A run of every part empties `out\starts\` and the databases `work\sa-*` and nothing of the other
configurations'. Each model part draws on four processes of its own. Nothing shows a window.

**How long**, in seconds, four parts at once on twelve logical processors, each model part on four
processes of its own; for the five parts run again in run 1, the time of that run:

| Part | Run 1 | Run 2 |
| --- | --- | --- |
| `exhaustive-5` | 1,704 | 1,705 |
| `exhaustive-4`, `exhaustive-4-noauth` | 306, 175 | 336, 186 |
| `search-3`, `search-2`, `search-noauth-3`, `search-noauth-2` | 221, 175, 241, 180 | 256, 150, 211, 165 |
| `starts-three`, `starts-long`, `starts-hand`, `starts-two`, `starts-hand-noauth` | 246, 261, 185, 146, 100 | 276, 271, 216, 151, 146 |
| `random`, `cells`, `room`, `dialog` | 126, 116, 15, 5 | 131, 121, 15, 5 |
| `bridge-two`, `bridge-hand`, `model-hand`, `laws` | 5 each | 5 each |

**How the runs were made.** Two runs of an earlier form of the command, with no stop under the
earlier key, were not kept: they found that the loss of the new authority's entry serves the earlier
store whole (`measured-started-again` section 9). The stop was added, the branch put over the
commits of Seal again, and run 1 and run 2 were then `run.ps1 -Starts -Parallel 4`, in turn. In run
1, once every part had run, the classes of a shrunk history were told apart further (Seal again
keeping the earlier store, and the start's keep record deleted with its summary entry beside the
stop, both of which had read as a keep record deleted by hand), and the five parts that class
histories with a deletion of a keep record, `exhaustive-4`, `search-2`, `search-3`, `starts-hand`
and `starts-hand-noauth`, were run again with `-Parts`; their outputs replace those of the first
pass. Run 1's outputs are `recorded-starts\`, but the empty `.err` files and `times.txt`. With
`STARTS` off, `model\store_runs.py scenarios` and `section6`, `answer_runs.py` `hand`, `losses`,
`laws` and `bridge two`, `answers.py cells`, and `seal_runs.py` `hand`, `bridge` and `search 2`, and
`seal.py cells` printed their records line for line, and `vectors.py --seal` the three files of
`recorded-seal\vectors\` byte for byte but the line ends.

**Compared.** Every output of run 2 is the same as `recorded-starts\` line for line, with the masks
of "Running it": 22 files, the two listings of the vectors among them; and the three files of
vectors printed into `out\starts\vectors\` are the same bytes as those of `recorded-starts\vectors\`
but the line ends.

| Figure | Recorded | Second run | Reproduced |
| --- | --- | --- | --- |
| `cells`, 288 cells: wider than the own ideal and serving under a key it sets aside, each of T16; beyond both copies; steps where file and model disagree | 17; 0; 2, entries of T10 by Overwrite existing and Keep existing, the read the same | the same | yes |
| `cells`: T11 and T12 served nothing in every cell; T13 and T15 `a0` under `K` in every cell; T14 split by every merge that carries no deletion record into copy 1, and by every KeePassXC release into copy 0 | as stated | the same | yes |
| `dialog`: stores; the seal's keep record the listing's plan; a split store not sealed | 4; 3 of 3; 1 | the same | yes |
| `room`: stores stopped for no room, started again with room | 2 of 2 | the same | yes |
| `random`: histories, steps; disagreements; steps wider than the own ideal; merges held, giving what neither copy gave (none with a start) | 300, 1,767; 0; 0; 970, 5 | the same | yes |
| `model-hand`: cells; flagged, each of T16 | 128; 7 | the same | yes |
| `laws`: hand cases as stated; random sets, laws violated, read.py differing, order changing; sets with circles marked in a single round | 15 of 15; 20,000, 0, 0, 0; 255 | the same | yes |
| `exhaustive-4`: histories; the stop deleted beside the new key's carrier, `aside-counts`, `safety`, `one-loss`; with a Create as well (decision 9) | 810,000; 812, 804, 404; 64, 64, 32 | the same | yes |
| `exhaustive-4-noauth`, `exhaustive-5`: histories; failures | 331,776, 3,200,000; none | the same | yes |
| `starts-two`, `-three`, `-long`: failing a property that ends a history | none | the same | yes |
| `starts-hand`: the stop deleted beside the new key's carrier (`safety`, `aside-counts`, `one-loss`, `sealed-after-a-loss`); Seal again keeping the earlier store; the start's keep record and its summary entry deleted beside the stop; decision 9; §639 rows 2 and 3; row 4 | 218, 223, 89, 1; 1; 1; 76 and 3; 16 and 6; 3 and 3 | the same | yes |
| `starts-hand-noauth`: the start's keep record and its summary entry deleted beside the stop | 3 | the same | yes |
| `search-2`, `search-3`: the stop deleted beside the new key's carrier, `safety`; decision 9; row 1; outdated; split by starts made apart | 7 and 7; 6 and 3; 85 and 151; 1,323 and 1,277; 12 and 30 | the same | yes |
| `search-noauth-2`, `search-noauth-3`: rows 2 and 3; row 1 | 1 and 2; 103 and 162 | the same | yes |
| `bridge-two`, `bridge-hand`: steps compared; differing | 11,196 and 11,021; 0 | the same | yes |
| vectors: records, stores, sequences added; members changed or removed; `--seal` against `recorded-seal\vectors\` | 5, 9, 16; 0; the same but the line ends | the same | yes |

### What was added for it

Each line added or changed carries "ADDED (started again)".

- `crdt_model.py`: `STARTS` and `START_STOPS`; `marked`, the marking of the keys; `keys_of`; the
  fold under the key that stands, the states `split` and `outdated`, a keep record and a version
  record held to a summary entry; `write_head` under the key that stands, carrying the keep records
  and the format; the acts `restart`, with the stop under each key it sets aside, and `newer`; Seal
  again's keep record over a stop; a pairing and a renewal under the key that stands; Create refused
  on a split or an outdated store; `pick` of an authority by name; `restart` and `newer` in the
  alphabet, a keep record and the first authority among what a person deletes; the property
  `aside-counts`.
- `store.py`: `KEYLABEL`, `keyname`, `STARTED`, `PLUGIN`; the keep record and the version record in
  the product's form, and their items.
- `read.py`: `STARTS`, `ROOM`, `mark_keys`; the keys found and standing, the store key alone, the
  room, the split and outdated states; the answer's `keys`; in the listing, `setAsideBy` and the
  keep record the seal writes.
- `bridge.py`: `starts()`, and the keys in the comparison of the read.
- `vectors.py`: `--starts`; the keys read.py reads in each step under `STARTS`; `starts_vectors`.
- `model\restart_runs.py`, `probe\restart.py`, `compare_starts.py`: new.
- `run.ps1`: `-Starts`. `compare.py`: `--starts`.

### Defects and limits of this configuration

Reported, not fixed.

- **The model merges Overwrite existing and Keep existing as Overwrite if newer**: where two copies
  hold the same entry with different content (T10), the file keeps the other version in 2 cells; the
  read is the same.
- **The model holds no history**, so an edit is damage at once there; on files an edit past the
  limit is eleven dialog edits, and the bridge adopts what the file holds.
- **The room is read.py's**, measured as `StoreRoom` measures it over the probe's records; the model
  holds no ceiling, so it reads the stores of `room` whole before the start.
- **A merge giving what neither copy gave** counts a copy that served no authority as giving
  nothing, so a rule or a name written there and merged into a copy that serves is counted; none of
  them is wider than its own ideal.
- **Development trials** of every part were run under an elevated token before the recorded runs;
  every figure here is of the two runs under an ordinary user token.

### Not run in this configuration

- The dialog that keeps a store among several (§649), a key past the ceiling on keys, the group of a
  store started again, a second gate over a socket, a window, a phone, the slow key derivation, the
  product.

## What a summary entry restates of a decision told by deletion alone

Added on 2026-11-27 for `papers\ground\measured-seal-restates.md`. Every configuration above
restated a revocation, a retirement and a removal of a name that a deletion record under the store
key tells of by the element the record names, whatever the file still named; the product's reading
tells such a deletion record only for a subject a record or an item of the file names, and its seal
restates only what it tells. `crdt_model.SEAL_RESTATES` holds the form, with `SEAL` on: `named`
(the product's form as first built, the switch's default while the runs were made), `all` (the
control: the form every configuration above was run in, which each of their setups keeps unless
the environment names another in `SEAL_RESTATES`), `ids` (the form first proposed: a decision whose
subject nothing names restated by an item holding its deletion record's identifier and the kind)
and `hashes` (as `ids`, a revocation or a retirement held by the identifier's keyed tag and subject
hash alone), **the form adopted after the runs, and the switch's default since**; `named` and `ids`
stay as switches, as measured. `run.ps1 -Restates` runs it; its record is `recorded-restates\`,
with the vectors it prints in `recorded-restates\vectors\`.

### What it runs

`run.ps1 -Restates` runs these parts, each into `out\restates\<part>.txt`, held to
`recorded-restates\` by `compare.py --restates`; after them `compare_restates.py cells` holds each
form's cells on files to the control's in `cells.txt`, `compare_restates.py against` holds each part
run under a form to the record of the configuration it belongs to in `against.txt`,
`compare_restates.py print` writes the three files of vectors `vectors.py --restates` prints into
`out\restates\vectors\`, with `vectors-print.txt`, and `compare_restates.py vectors` holds them to
`recorded-starts\vectors\`, the files as they stand, in `vectors-compare.txt`.

| Part | What it is |
| --- | --- |
| `hand` | `model\restates_runs.py hand`: R1 to R21 of `probe\seal.py` and F5 to F7r of `probe\restates.py` in the model under every form, every merge both ways by Synchronize, Overwrite if newer, KeePassXC and Create new IDs, with nothing before it and with every deletion record of the sealed copy cleared before it; then every cell in which a form differs from the control |
| `cells-all`, `cells-named`, `cells-ids`, `cells-hashes` | `probe\restates.py cells FORM`: the same sequences on real files under the form, every merge both ways by KeePassLib's five methods and four `keepassxc-cli` releases, with and without the deletion records cleared, each merged file held to every decision any gate made, to its own ideal and to both copies just before |
| `seal-two`, `seal-three`, `seal-long` | `model\restates_runs.py random seal`: the histories of `seal_runs.py`'s parts of those names, the same counts and seeds, each played under every form beside the control |
| `search-2`, `search-3` | `model\restates_runs.py random design`: the histories of `seal_runs.py`'s search, the design's twelve configurations with their seeds, each under every form beside the control |
| `exhaustive-seal-4` | `model\restates_runs.py exhaustive 4 seal`: every sequence of 4 steps of `seal_runs.py`'s exhaustive alphabet after its divergence, under every form beside the control |
| `exhaustive-told-4` | `model\restates_runs.py exhaustive 4 told`: after each of a revocation, a retirement and a removal at copy 0 whose record and summary entry are deleted with a deletion record each, copy 1 the copy from before, every sequence of 4 steps of 25: the seal's dialog, the seal, every deletion record cleared, the newest summary entry deleted with a deletion record or with none, a save and a pairing at either copy, the same decision made apart at copy 1, and every merge both ways by Synchronize, Overwrite if newer, KeePassXC and Create new IDs |
| `bridge`, `bridge-hand` | `model\restates_runs.py bridge`: 2,000 random histories of the seal's alphabet, and every cell of `hand` as a single sequence, under every form, every file the Encoder writes read by read.py and held to the model's fold: whole or not, the objects a lost version makes refuse, every revocation and retirement either reads; and the versions read.py plans for a seal held to those the model writes |
| `edits-named`, `-ids`, `-hashes`; `hand-`, `damage-`, `seal-bridge-` the same | the parts `edits`, `hand`, `damage` and `bridge` of `-Seal` under the form, held to `recorded-seal\` by `against` |
| `starts-<part>-ids`, `starts-<part>-hashes` | every part of `-Starts` under the form, held to `recorded-starts\` by `against` |

**What a history is held to.** The parts named after a form are the configurations' own parts with
`SEAL_RESTATES` set for their process, and print what those parts print; `against` holds each to
the record of the control, line for line with `compare.py`'s masks, so that a part printing the same
is a part in which the form changes nothing. The parts of `restates_runs.py` play each history under
the control and under each form, and count, for each form, the histories that fail a property of
`crdt_model.run` that ends a history, end with a copy stopped, end with a copy wider than its own
ideal, or end with a copy granting less than the same copy under the control, where the control does
not; and each of those the other way round. The first of each such kind are shrunk while they still
differ that way, and printed with the class `seal_runs.py`'s classes would give them. Beside it, the
histories in which a summary entry holding an item with no subject was written. On files, every cell
is held to the oracle, to its own ideal and to both copies just before, as `seal.py cells` holds it,
and `cells` holds the classes cell by cell to the control's.

### The command

From the branch root, in Windows PowerShell 5.1, under an ordinary user token, with `PSModulePath`
removed when started from PowerShell 7:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File spikes\storage\probes\store-as-a-whole\run.ps1 -Restates -Parallel 4
uv run --no-project python -I -X utf8 spikes\storage\probes\store-as-a-whole\compare.py --restates
```

A run of every part empties `out\restates\` and the databases `work\rs-*`, `work\se-named-*`,
`work\se-ids-*`, `work\se-hashes-*`, `work\sa-ids-*` and `work\sa-hashes-*`, and nothing of the
other configurations'. Each model part draws on four processes of its own. Nothing shows a window.

**How long**, in seconds, four parts at once on twelve logical processors, each model part on four
processes of its own; the parts under `hashes` ran on their own, after run 2:

| Part | Run 1 | Run 2 |
| --- | --- | --- |
| `exhaustive-seal-4`, `exhaustive-told-4` | 5,956, 2,028 | 5,730, 1,986 |
| `search-3`, `search-2`, `seal-two`, `seal-three`, `seal-long` | 827, 637, 667, 436, 507 | 987, 747, 772, 516, 506 |
| `cells-all`, `cells-named`, `cells-ids`, `cells-hashes` | 251, 251, 271, 271 | 296, 296, 281, 276 |
| `hand`, `bridge`, `bridge-hand` | 201, 134, 132 | 5, 15, 15 |
| `starts-exhaustive-5-ids`, `starts-exhaustive-5-hashes` | 2,539, 2,173 | 2,753, 1,704 |
| every other part under `named` or `ids` | 5 to 509 | 5 to 456 |
| every other part under `hashes` | 5 to 1,119 | 5 to 297 |

**How the runs were made.** Run 1 and run 2 were `run.ps1 -Restates -Parallel 4`, in turn; a first
start of run 1 stopped before any part ran, the table of forms in `run.ps1` bearing the name of the
switch `-Restates`, which PowerShell reads as the same variable, and ran once that was renamed.
Run 1's outputs are `recorded-restates\`, but the empty `.err` files and `times.txt`. Once run 2
had ended, the parts under `hashes` were added to the configuration and ran twice with `-Parts`,
the first time's outputs added to `recorded-restates\` and `against.txt` written again over all of
them. With `SEAL_RESTATES` unset, `model\store_runs.py scenarios` and `section6`, `answer_runs.py`
`hand`, `losses`, `laws` and `bridge two`, `answers.py cells`, `seal_runs.py` `hand`, `bridge` and
`search 2`, `seal.py cells`, `restart_runs.py` `hand` and `bridge hand`, and `restart.py cells`
printed their records line for line, and `vectors.py --starts` the three files of
`recorded-starts\vectors\` byte for byte but the line ends.

**Compared.** Every output of run 2, and of the second run of the parts under `hashes`, is the same
as `recorded-restates\` line for line, with the masks of "Running it": 70 files, the listings of the
cells, of the parts held to their records and of the vectors among them; and the three files of
vectors printed into `out\restates\vectors\` were the same bytes as those of run 1 but the line
ends.

**The vectors printed again under `hashes`.** Both runs printed the sequences of `--restates` under
`ids`. Once `hashes` was adopted and made the default, `vectors.py --restates` printed them again
under `hashes`, twice, the same bytes, with nothing else run beside it;
`recorded-restates\vectors\`, `vectors-print.txt` and `vectors-compare.txt` are that print, and
replace the print of run 1, so that a run of the configuration now differs from the record in those
three files and in `vectors-compare.txt` alone. Against `recorded-starts\vectors\`, the files as they stand,
it adds the same 45 sequences and changes, removes or adds nothing else: every record and store
held, and every sequence held, the same, and `about` the text held today with 1,683 characters added
after it. Against run 1's print under `ids`, every record, store and other sequence is the same, the
15 sequences of R7, F7 and F7r (a removal, held by its identifier in both forms) the same, and the
30 of R5, R6, F5, F5r, F6 and F6r differ only in their summary entries: the items of a revocation
and a retirement hold `hash` in place of `id`, and the summary entries' identifiers, wherever a step
lists them as present or deleted, follow; no answer of any step differs. With the default changed,
`restates_runs.py hand` and `seal_runs.py hand` printed their records line for line.

| Figure | Recorded | Second run | Reproduced |
| --- | --- | --- | --- |
| `cells-<form>`, 972 cells each: differing from the control under `named`, of them wider than the own ideal and the oracle (F5 and F7), and serving nothing (F6); under `ids` and `hashes` | 69, 46, 23; 0 and 0 | the same | yes |
| `cells-<form>`: beyond both copies; steps where file and model disagree | 0 in every form; 1, an entry of R19 after Create new IDs, the read the same | the same | yes |
| `hand`, 432 cells each: differing under `named`, wider, of them with the deletion records cleared, granting less; under `ids` and `hashes` | 24, 16, 12, 8; 0 and 0 | the same | yes |
| `seal-two`, `seal-three`, `seal-long`, `search-2`, `search-3`, `exhaustive-seal-4`: histories differing under any form; holding an item with no subject | none; 19, 1, 35, 2, 1, 6,888 | the same | yes |
| `exhaustive-told-4`, 390,625 histories after each decision, under `named`: after a revocation failing, wider, stopped; after a retirement granting less, stopped; after a removal failing, wider | 815, 765, 9; 815, 9; 791, 733 | the same | yes |
| `exhaustive-told-4` under `ids`: stopped after a revocation and after a retirement; under `hashes`; holding an item | 9 and 9; none; 55,312, 55,227, 55,227 | the same | yes |
| `bridge`, `bridge-hand`: steps; differing under `all`; under the other forms; seals differing | 9,700 and 5,732; 1 and 212; 0; 0 | the same | yes |
| `against`: the parts of Seal again under `named`, `ids` and `hashes`, of a store started again under `ids` and `hashes`, the same as their records | 52 of 52 | the same | yes |
| vectors, printed under `ids` by the runs: sequences added; records and stores added; members changed or removed; `--starts` against `recorded-starts\vectors\` | 45; none; none; the same but the line ends | the same | yes |
| vectors printed again under `hashes`: sequences added; records and stores added; members held changed or removed; sequences differing from the print under `ids`, answers among them | 45; none; none; 30, no answer | the same bytes | yes |

### What was added for it

Each line added or changed carries "ADDED (seal restates)".

- `crdt_model.py`: `SEAL_RESTATES`, `restates_by_subject` and `seal_names`; under a form other than
  `all`, the subjects the file names, a deletion record of a revocation, a retirement or a removal
  told only for a subject among them, an item with no subject read and held to the completeness
  check, and an addition of a name naming a removal of it that a deletion record or such an item
  tells of; `seal_carried`, and the items `refid` and `refsub` of a summary entry, written only
  where a decision needs them.
- `store.py`: the items with no subject, `{"id", "kind"}` and `{"hash", "kind"}`.
- `read.py`: `subject_item`; an item with no subject telling its decision of a subject named by its
  hash, restating the record of its identifier, or with `hash` every record of its kind whose
  identifier begins with it, in the completeness check and in the listing's records no summary
  entry restates.
- `bridge.py`: `restates_dir`, and `seal()` reading the form from the environment; `seal_runs.py`
  and `restart_runs.py` the same in `setup`; `vectors.py`: the control kept in `--seal` and
  `--starts`, and `--restates` with `restates_vectors`.
- `model\restates_runs.py`, `probe\restates.py`, `compare_restates.py`: new.
- `run.ps1`: `-Restates`. `compare.py`: `--restates`.

### Defects and limits of this configuration

Reported, not fixed.

- **The control is the model's earlier reading**, which tells a deletion record by the element it
  names: a reading the product cannot make, so that the control is an ideal of what a seal could
  restate rather than a form to build. `bridge-hand` counts the steps where it reads a refusal
  read.py does not.
- **The seal's own classes accept what the product's form leaves**: a history the form `named`
  widens holds a merge that carries no deletion record or records cleared, which `seal_runs.py`
  classes as §639 row 5. The differences are counted against the control for that reason.
- **The search parts and the random parts of the seal never reach the class**, and print the same
  under every form; `exhaustive-told-4` and the sequences F5 to F7r are made for it.
- **One disagreement of file and model on files**, an entry of R19 after Create new IDs in every
  form, the read the same, as in `recorded-seal\cells.txt`.

### Not run in this configuration

- The product's dialog over a store that holds such an item, a key past the ceiling on keys, a
  second gate over a socket, a window, a phone, the slow key derivation, the product.

## The ledger of replaced entries

Added on 2026-11-28 for `papers\ground\measured-compaction.md`. The compaction gives the store its
room back without starting it again; its first step is the **ledger**, a record of kind `replaced`
that names every summary entry a write of the plugin's own replaced, written once, so that every
later summary entry names only what came after it (the compaction's plan, sections 2.1, 3, 4.1 and
4.2). `run.ps1 -Compaction` runs it; its record is `recorded-compaction\`, with the vectors it prints
in `recorded-compaction\vectors\`.

### What it runs

`run.ps1 -Compaction` runs these parts, each into `out\compaction\<part>.txt`, held to
`recorded-compaction\` by `compare.py --compaction`; after them `compare_compaction.py earlier` holds
each part named `earlier-` to the record of the configuration it belongs to in `earlier.txt`,
`compare_compaction.py print` writes the three files of vectors `vectors.py --compaction` prints into
`out\compaction\vectors\`, with `vectors-print.txt`, and `compare_compaction.py vectors` holds them to
`recorded-restates\vectors\`, the files as they stand, in `vectors-compare.txt`.

| Part | What it is |
| --- | --- |
| `warning` | `model\compact_runs.py warning`: C3, the measured warning, and three variants of it (the revocation deleted with no deletion record; N's rule emptied apart, its version deleted with a record and with none), each under the ledger, under the design paper's cut of 64 (`FENCE`, the control) and with neither, every copy held to its own ideal and every decision |
| `hand` | `model\compact_runs.py hand`: C1 to C16 in the model but C11, every merge both ways by Synchronize, Overwrite if newer, KeePassXC and Create new IDs, each cell held to its own ideal, every decision, both copies just before and, where the history touches no ledger by hand, the same cell of the same history with no compaction; C13 beside the acts written apart; C14 composed over what the press showed, the control |
| `cells` | `probe\compact.py cells`: C1 to C16 but C11 on real files, every merge both ways by KeePassLib's five methods and four `keepassxc-cli` releases, held as `hand` holds them |
| `ceiling` | `probe\compact.py ceiling`: C11, a whole store whose summary entry names as many summary entries as still leaves room for a write, compacted, then compacted again past a string of the ledger; and a store the last write that fits left with no room, which Compact store does not lift and Seal again's ledger does |
| `growth` | `probe\compact.py growth 10000 500`: the growth run of `measured-store-as-a-whole` 3.8, one gate, with a compaction every 500 writes, to 10,000 writes |
| `big` | `probe\compact.py big 30000`: read.py over a store whose ledger names 30,000 summary entries, and the same deletion records with no compaction |
| `search-2`, `search-3` | `model\compact_runs.py search`: the design's twelve configurations over two and three files, 20,000 histories each with the design's seeds, compact and every deletion record cleared in the alphabet and a ledger among what a person deletes and edits, from the design's start and from the seeded compacted store |
| `compact-two`, `-three`, `-long`, `-seeded`, `-seeded-three` | `model\compact_runs.py compact`: random histories of the compaction's alphabet, 200,000 over two copies, 100,000 over three, 100,000 of 8 to 16 steps, and from the seeded start 200,000 over two and 100,000 over three |
| `exhaustive-4` | `model\compact_runs.py exhaustive 4`: every sequence of 4 steps of a narrow alphabet of 38 over two copies from the seeded compacted store |
| `bridge` | `model\compact_runs.py bridge`: 2,000 random histories of the compaction's alphabet, every file the Encoder writes read by read.py and held to the model's fold |
| `earlier-<part>` | parts of earlier configurations run again with the ledger's switches off: `crdt_model.py full`, `store_runs.py scenarios` and `section6`, `answer_runs.py hand`, `seal_runs.py hand` and `bridge`, `seal.py cells`, `restart_runs.py hand` and `bridge hand`, `restart.py cells`, `restates_runs.py hand` |

**The store.** The configuration of a store started again (`crdt_model.STORE` with no repair, the
answers on, the reading of lost versions, `SEAL` and `STARTS` on), with `crdt_model.LEDGER` on and
what a summary entry restates in the form the product reads, `hashes`; on files `read.STARTS`,
`read.ROOM` and `read.LEDGER`, and the kind `replaced` among the kinds the file holds
(`bridge.compaction()`). The parts on files write every act at once. **The seeded start**: copy 0
after the warning's 70 writes (a renewal of c0, then a name added and removed in turn) and a
compaction, every other copy from before them.

**What a history is held to.** `crdt_model.run`, with the compaction's properties beside its own:
`compact-left-stopped`, a copy not whole after its own compaction or with a summary entry in force
naming anything; `compact-changed-an-answer`, a copy whose reading differs before and after its own
compaction; `ledger-unanswered-and-served`, a copy that serves while it holds a deletion record of a
summary entry or a ledger that nothing in force answers, read apart from `fold`; and counted, a seal
over a store whose ledger was lost (`info:ledger-lost-sealed`). A history holding a compaction and
every deletion record cleared is played again with every compaction left out, and a copy wider than
its own ideal with the ledger and not without is counted. A failing history is shrunk and classed:
the ledger lost and sealed over (accepted, the maintainer's answer 4), else the classes of
`restart_runs.py` and `seal_runs.py`, or `OTHER`, printed with every step as a counterexample.

### The command

From the branch root, in Windows PowerShell 5.1, under an ordinary user token, with `PSModulePath`
removed when started from PowerShell 7:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File spikes\storage\probes\store-as-a-whole\run.ps1 -Compaction -Parallel 4
uv run --no-project python -I -X utf8 spikes\storage\probes\store-as-a-whole\compare.py --compaction
```

A run of every part empties `out\compaction\` and the databases `work\cp-*` and nothing of the other
configurations' but the databases of the parts named `earlier-`, which those parts empty
themselves as they always have. Each model part draws on four processes of its own. Nothing shows a
window.

**How long**, in seconds, four parts at once on twelve logical processors, each model part on four
processes of its own. Runs 3 and 4 were made after the mend of the ledger naming nothing (section
"The seal's ledger in the configurations before it"), each whole in 3,556 and 3,365 seconds:

| Part | Run 1 | Run 2 | Run 3 | Run 4 |
| --- | --- | --- | --- | --- |
| `exhaustive-4` | 2,533 | 2,512 | 2,703 | 2,547 |
| `growth` | 1,263 | 1,258 | 1,494 | 1,253 |
| `search-2` | 872 | 898 | 893 | 858 |
| `earlier-design-full` | 893 | 897 | 1,008 | 892 |
| `search-3` | 807 | 812 | 908 | 807 |
| `compact-seeded` | 633 | 642 | 677 | 632 |
| `compact-seeded-three` | 411 | 406 | 391 | 381 |
| `cells` | 316 | 321 | 351 | 326 |
| `earlier-seal-cells` | 212 | 216 | 246 | 226 |
| `compact-two` | 160 | 161 | 170 | 171 |
| `compact-long` | 150 | 146 | 156 | 145 |
| `compact-three` | 130 | 125 | 110 | 135 |
| `earlier-starts-cells` | run apart | 110 | 100 | 100 |
| `big` | 10 | 10 | 10 | 10 |
| `bridge` | 5 | 5 | 5 | 5 |
| `ceiling` | 5 | 5 | 10 | 5 |
| `warning` | 5 | 5 | 5 | 5 |
| `hand` | 5 | 5 | 5 | 5 |
| `earlier-store-scenarios` | 5 | 5 | 5 | 5 |
| `earlier-store-section6` | 5 | 5 | 5 | 5 |
| `earlier-answers-hand` | 5 | 5 | 5 | 5 |
| `earlier-seal-hand` | 5 | 5 | 5 | 5 |
| `earlier-seal-bridge` | 5 | 5 | 5 | 5 |
| `earlier-starts-hand` | run apart | 5 | 5 | 5 |
| `earlier-starts-bridge-hand` | run apart | 5 | 5 | 5 |
| `earlier-restates-hand` | run apart | 5 | 5 | 5 |

**How the runs were made.** Two starts of run 1 were not kept. The first found, in its search, a
compaction that changed an answer: its summary entry was composed over the reading with its own
ledger in it, which took the replaced summary entries out of force and with them every version only
they restated; the compaction, Seal again's ledger and both single writes then composed over the
reading before the ledger. The second found a compaction that left a store of no key, the prune
taking the last authority that held it; the compaction was then refused there, as every write of the
product is. Both starts were stopped once found, and their outputs were not kept. In run 1 as
recorded, four parts named `earlier-` could not start, a path of the table of parts having lost its
backslash; the table was mended and the four parts run once more into `out\compaction\` with the same
command lines before the comparisons at the end of the run read them. Run 1's outputs are
`recorded-compaction\`, but the empty `.err` files and `times.txt`. Run 2 was `run.ps1 -Compaction
-Parallel 4` with every part. Runs 3 and 4 were `run.ps1 -Compaction -Parallel 4` with every part on
2026-11-29, after the mend of the ledger naming nothing, each after a run of `-SealLedger` and none
beside another.

**Compared.** Every output of run 2 is the same as `recorded-compaction\` line for line, with the
masks of "Running it": 29 files, `earlier.txt` and the two listings of the vectors among them; and
the three files of vectors printed into `out\compaction\vectors\` are the same bytes as those of
`recorded-compaction\vectors\` but the line ends.

**Runs 3 and 4** are each the same as `recorded-compaction\` in the same way, 29 files and the
three files of vectors. The mend moved nothing these parts print: no count, no verdict, no name of
an authority, and no step of `bridge`, which read every step alike before the mend as well. The
record stands as runs 1 and 2 made it, and the column "Second run" below holds for runs 3 and 4.

| Figure | Recorded | Second run | Reproduced |
| --- | --- | --- | --- |
| `warning`: C3 and its three variants, under the ledger; under the cut of 64; with neither | every copy stopped; every copy served, C3s and C3rs beyond their own ideal and every decision; every copy stopped | the same | yes |
| `cells`, 342 cells: beyond both copies; beyond the own ideal, of them outside the accepted classes; held to the store with no compaction, wider with the ledger, served where it stops; steps where file and model disagree | 0; 14, 0; 252, 0, 0; 2, entries of C15 after Overwrite existing and Keep existing, the read the same | the same | yes |
| `hand`, 152 cells: beyond the own ideal outside the accepted classes; held to the store with no compaction, wider with the ledger; C13 against the acts apart; C14 composed as shown | 0; 112, 0; the same but for the summary entries; `compact-left-stopped` | the same | yes |
| `ceiling`: the whole store's ledger; after a second compaction; the store with no room | 1 string, 7,941 names; 2 strings, 8,944 names; Compact store refused, Seal again's ledger 7,942 names | the same | yes |
| `growth`: after 1,000 and 10,000 writes, the summary entry's bytes, `after`, items; the ledger | 53,730, 0, 248; 505,569, 0, 2,257; 1 string of 37,223 characters and 1,128 names; 2 strings, 365,539 characters, 11,077 names | the same | yes |
| `big`: the store whole, the ledger in force naming | 30,008 | the same | yes |
| `search-2`, `search-3`: counterexamples; histories with a compaction; with every deletion record cleared too, wider with the ledger | none; 31,522 and 31,072; 3,150 and 3,140, none | the same | yes |
| `compact-two`, `-three`, `-long`, `-seeded`, `-seeded-three`: counterexamples; `safety`; a compaction refused for the store key; a seal over a lost ledger | none; 33, 6, 49, 32, 6; 15, 3, 16, 12, 2; 3, 1, 6, 303, 83 | the same | yes |
| `exhaustive-4`: histories; failing a property, by class; a seal over a lost ledger | 2,085,136; `safety` 32 and `one-loss` 8, rows 2 and 3 and row 3; 16,970 | the same | yes |
| `bridge`: steps compared; differing | 9,901; 0 | the same | yes |
| `earlier`: the parts of earlier configurations, the same as their records | 11 of 11 | the same | yes |
| vectors: records, stores, sequences added; members changed or removed; `--restates` against `recorded-restates\vectors\` | 4, 10, 41; 0; the same but the line ends | the same | yes |

### What was added for it

Each line added or changed carries "ADDED (compaction)".

- `crdt_model.py`: `LEDGER`, `FENCE`, `FENCE_CUT`, `COMPACT_COMPOSE` and `head_height`; in `fold`, the
  ledgers in force and `replaced`, a summary entry they name out of force, a deletion record they
  name passing, a ledger's deletion record nothing answers stopping the store, the cut of `FENCE`;
  in `write_head`, `after` less what a ledger names, an entry a ledger names deleted, the cut of
  `FENCE`, and `pre`, the reading the summary entry restates; `ledger_names`, `compact_gives`,
  `key_guard`, `compact_write` and `compact_with`; the acts `compact`, `compactsee` and `compact+`,
  the seal's ledger, Duplicate Entry (`dupel`); in the design's alphabet, Compact store, a ledger
  among what a person deletes and edits, and every deletion record cleared; in `run`,
  `compact-left-stopped`, `compact-changed-an-answer`, `ledger-unanswered-and-served` (with
  `unanswered`), and the counts of a seal over a lost ledger and a compaction refused for the key.
- `store.py`: the kind `replaced` (`LEDGER_KIND`, `LEDGER_STRING`, `LEDGER_PER`, `ledger_strings`),
  subject `store`, written by the Encoder.
- `read.py`: `LEDGER` and `ledger_names`; the ledgers, those in force and their names; a summary
  entry they name out of force; a deletion record under the tag of `replaced` nothing answers
  stopping the store; a ledger that does not read a single way damage; the room less the names; the
  answer's `ledger`, and `losses.ledger`.
- `bridge.py`: `compaction()`, and the ledgers in the comparison of the read. `growth.py`:
  `compacted_growth`.
- `vectors.py`: `--compaction` and `compaction_vectors`; every step's `ledgerRead` under `LEDGER`.
- `model\compact_runs.py`, `probe\compact.py`, `compare_compaction.py`: new.
- `run.ps1`: `-Compaction`. `compare.py`: `--compaction`.

### Defects and limits of this configuration

Reported, not fixed.

- **The model holds no ceiling**: the room is read.py's, so the store with no room of `ceiling` reads
  whole in the model and stopped in read.py (C names the read), and its seal is played as the seal's
  write, since the model's seal applies only where the model stops the store.
- **The model merges Overwrite existing and Keep existing as Overwrite if newer**: where the two
  copies hold the ledger with different content (C15), the file keeps the other version in 2 cells;
  the read is the same.
- **Duplicate Entry in the vectors**: the Encoder writes each record under its own identifier alone,
  so the copy C16 makes is not in the file of a step; on real files it is, and is passed over.
- **The reading of a clock**: the ledger's reading reads none, so no part moves a clock under it.
- **The ledger lost and sealed over widened nothing in any part**: the class is counted, not
  measured as widening; a history reaching it needs a summary entry and its decision deleted by hand
  in a stale copy after the ledger went, with the decision's own record lost too.
- **The read is timed in Python**, in a console, not in the plugin's C# on KeePass's thread.

### Not run in this configuration

- The drop and the versions' lists (the compaction's plan, 4.3 and 4.4); the frozen store; the page,
  the dialog and the press in a window; three copies on files; the slow key derivation; the product.

## The seal's ledger in the configurations before it

Added on 2026-11-28 for `papers\ground\measured-compaction.md` section 13. Seal again writes a
ledger of replaced entries (section "The ledger of replaced entries" above); the configurations of
Seal again, of a store started again and of what the seal restates were run before the ledger, and
their sequences printed with a seal that names in its summary entry's `after` what it replaces.
`run.ps1 -SealLedger` runs them again with the seal writing its ledger, over the histories they ran
before, and `vectors.py --seal-ledger` prints their families of the writes the same way. Its record
is `recorded-seal-ledger\`, with the files of vectors that change in
`recorded-seal-ledger\vectors\`.

### What it runs

Every part with `SEAL_LEDGER` set, which `crdt_model.seal_ledger`, called by the setups of
`seal_runs.py`, `restart_runs.py` and `bridge.seal()`, reads: `crdt_model.LEDGER` on for every act
and every reading, and `LEDGER_ALPHABET` off, so that every alphabet stays as it stood before the
ledger, with no Compact store, no ledger among what a person deletes or edits and no deletion
records cleared beyond what a configuration clears of its own; `read.LEDGER` on and the kind
`replaced` among the kinds the file holds wherever read.py reads; the databases in `work\sl-*`.
Seal again then writes a ledger naming everything its summary entry would have named, and that
summary entry names nothing in `after`.

| Part | What it is | Held to |
| --- | --- | --- |
| every part of `-Restates`, under its name | the hand sequences, the cells on files under every form, the random histories, the searches, both exhaustive alphabets and both bridges of what the seal restates; Seal again's `edits`, `hand`, `damage` and `bridge` under `named`, `ids` and `hashes`; every part of a store started again under `ids` and `hashes` | `recorded-restates\` |
| `seal-<part>` | every part of `-Seal` under the control | `recorded-seal\` |
| `starts-cells`, `starts-random`, `starts-dialog`, `starts-model-hand` | T1 to T16 on files and in the model, T13, T14 and T15 holding Seal again; the random histories on files, Seal again among their acts; the seal's dialog over a store a start stopped | `recorded-starts\` |
| `empty-ledger` | `model\seal_ledger_runs.py empty`: the histories of the bridges of Seal again (`two`, seed 71) and of a store started again (`hand`, seed 72), each through its own bridge, with the files as written and with every ledger that names nothing left out of the file read.py reads | its own record |
| `shrunk` | `model\seal_ledger_runs.py shrunk`: `del 0 (head new) 0 ; reseal 0` in the configuration of the bridge of Seal again, every write saved at once, each step's file read by read.py beside the model's fold; exits 1 where the two read otherwise | its own record, `shrunk.txt`, not a part of `run.ps1` |

After the parts, `compare_seal_ledger.py against` holds each part to the record it was run for
before the ledger, line for line with `compare.py`'s masks, and tells apart a line that differs only
in the names of authorities where a name stands for a single name across the part, both ways: the
ledger is an element of the model, and an authority made after a seal takes a later number
(`against.txt`). `compare_seal_ledger.py print` writes the files `vectors.py --seal-ledger --writes
--split` writes into `out\seal-ledger\vectors\` and holds the records, the meanings and the earlier
families to their files (`vectors-print.txt`); `compare_seal_ledger.py families` holds the new
files to `recorded-families\vectors\` sequence by sequence (`vectors-compare.txt`); and
`compare_families.py` holds them to the single file `--seal-ledger --writes` prints
(`families-compare.txt`).

### The command

From the branch root, in Windows PowerShell 5.1, under an ordinary user token, with `PSModulePath`
removed when started from PowerShell 7:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File spikes\storage\probes\store-as-a-whole\run.ps1 -SealLedger -Parallel 4
uv run --no-project python -I -X utf8 spikes\storage\probes\store-as-a-whole\compare.py --seal-ledger
```

A run of every part empties `out\seal-ledger\` and the databases `work\sl-*`, and nothing of the
other configurations'. Each model part draws on four processes of its own. Nothing shows a window.

**How long**, in seconds, four parts at once on twelve logical processors, each model part on four
processes of its own; for the two parts run again in run 1, the time of that run. Runs 3 and 4 were
made after the mend of the ledger naming nothing (below), each whole in 6,556 and 6,278 seconds:

| Part | Run 1 | Run 2 | Run 3 | Run 4 |
| --- | --- | --- | --- | --- |
| `exhaustive-seal-4`, `exhaustive-told-4` | 6,335, 2,175 | 6,419, 2,269 | 6,515, 2,124 | 6,236, 2,267 |
| `starts-exhaustive-5-ids`, `starts-exhaustive-5-hashes` | 2,551, 2,602 | 2,665, 2,685 | 2,576, 2,561 | 2,618, 2,653 |
| `seal-exhaustive-4`, `seal-cells`, `seal-edits` | 978, 241, 35 | 993, 256, 40 | 989, 226, 50 | 918, 216, 35 |
| `search-3`, `search-2`, `seal-two`, `seal-three`, `seal-long` | 757, 607, 627, 366, 406 | 747, 602, 672, 382, 417 | 779, 632, 705, 350, 389 | 772, 577, 642, 356, 391 |
| `seal-search-3`, `seal-search-2`, `seal-seal-two`, `seal-seal-three`, `seal-seal-long` | 120, 90, 100, 65, 80 | 125, 95, 100, 70, 80 | 140, 100, 106, 80, 90 | 115, 90, 95, 65, 80 |
| `cells-all`, `cells-named`, `cells-ids`, `cells-hashes` | 191, 221, 155, 155 | 191, 206, 206, 216 | 181, 191, 191, 191 | 181, 201, 201, 191 |
| `starts-cells`, `starts-random`, `starts-dialog`, `starts-model-hand` | 75, 75, 5, 5 | 90, 95, 5, 5 | 85, 90, 5, 5 | 75, 75, 5, 5 |
| `empty-ledger` | 20, run apart | 20, run apart | 25 | 25 |
| every other part under `named`, `ids` or `hashes` | 5 to 376 | 5 to 391 | 5 to 432 | 5 to 381 |
| every other part | 5 to 10 | 5 to 15 | 5 to 10 | 5 to 15 |

**How the runs were made.** Run 1 was `run.ps1 -SealLedger -Parallel 4`. Two of its parts were
not kept: the table of `-Restates` wrote the twin of `cells-ids` over `cells-hashes`, so that a full
run ran `restates.py cells ids` twice at once in the same databases; `cells-ids` stopped on a file
the other held, and `cells-hashes` printed the form `ids`. The table was mended (a twin is added
only where the table holds no part of its name), and both parts ran once more into
`out\seal-ledger\` with `-Parts`, after which the comparisons at the end of a run were made again
over the whole output with the same command lines. Run 1's outputs are `recorded-seal-ledger\`, but
the empty `.err` files and `times.txt`; of its vectors, the four files that differ from
`recorded-families\vectors\`. Run 2 was `run.ps1 -SealLedger -Parallel 4` with every part, the
table mended. The part `empty-ledger` was added once run 2 had ended, to tell the bridges'
differences apart, and ran twice with `-Parts`, the first time's output added to
`recorded-seal-ledger\`. Runs 3 and 4 were `run.ps1 -SealLedger -Parallel 4` with every part on
2026-11-29, after the mend of the ledger naming nothing, each followed by a run of `-Compaction` and
none beside another. Run 3's outputs replaced the nine files of `recorded-seal-ledger\` it differs
from, `against.txt`, `bridge.txt`, `empty-ledger.txt`, the four `seal-bridge` files and the two
`starts-bridge-hand` files; the earlier record is in the history.

**Compared.** Every output of run 2, and of the second run of `empty-ledger`, is the same as
`recorded-seal-ledger\` as runs 1 and 2 left it, line for line, with the masks of "Running it": 86
files, `against.txt`, the listings of the vectors and `empty-ledger.txt` among them; and the four
files of vectors printed into `out\seal-ledger\vectors\` are the same bytes as those of
`recorded-seal-ledger\vectors\` but the line ends. **Run 3** differs from that record in the nine
files it replaced and nowhere else: every other output the same line for line, and the four files of
vectors the same bytes but the line ends. **Run 4** is the same as `recorded-seal-ledger\` as run 3
left it, line for line, 86 files, and the same bytes in its vectors but the line ends.

**What the mend moved** (run 3 against runs 1 and 2), each the mend's expected effect:

| File | Runs 1 and 2 | Runs 3 and 4 |
| --- | --- | --- |
| `bridge.txt` | form `all` 19 steps of 9,700 differing, `named`, `ids` and `hashes` 18 each | form `all` 1, the step recorded before the ledger (a reference of the retired authority deleted by hand, the model reading a0's retirement and read.py none, both stopped), the other forms 0 |
| `seal-bridge.txt` and the three `seal-bridge` files of the forms | 18 steps of 9,700 differing | 0 |
| `starts-bridge-hand-ids.txt`, `-hashes.txt` | 4 steps of 11,021 differing | 0; the steps by state the same |
| `empty-ledger.txt` | 18 and 4 steps differing as written, 0 with every ledger naming nothing left out, in 26 readings | 0 and 0 as written, and 0 and 0 in 0 readings, since no ledger names nothing |
| `against.txt` | 62 parts the same, 13 otherwise | 69 the same, 6 otherwise: the seven bridges the same as their records before the ledger |

Every step that differed held a ledger naming nothing, which the mended model does not write; no
figure moved in any other part, the names of authorities included.

**Against the records before the ledger** (`against.txt`), 81 parts, in runs 3 and 4:

| What | Parts |
| --- | --- |
| the same line for line | 69: every search, random part and exhaustive alphabet of Seal again, of what the seal restates and of a store started again, every part on files but the cells, `edits` and `damage` under every form, the bridges of Seal again's alphabet under the control and every form, every part of a store started again but `room` |
| the same but for the names of authorities, a later number for an authority made after a seal (a22 for a21, a10 for a9) | 6: `cells-all`, `cells-named`, `cells-ids`, `cells-hashes`, `seal-cells`, `hand` |
| `hand` of Seal again under the control and under `named`, `ids` and `hashes`: the same but for the names of authorities and two lines | 4: R11 and R12 with the damaged summary entry left unnamed (`SEAL_NAME_DAMAGED` off, the control) serve where they stopped, since the seal's ledger names every damaged summary entry it deletes whatever the switch |
| `room` of a store started again under `ids` and `hashes` | 2: the two lines of the recorded disagreement (the model holds no ceiling) carry the ledger's two counts, 0 and 0, in each reading |

In runs 1 and 2 the seven bridges, of Seal again's alphabet under the control and every form and of
a store started again (`hand`) under `ids` and `hashes`, differed besides: 18 steps of 9,700 more
than recorded, and 4 of 11,021, at which read.py read the store as stopped and the model as whole,
each such step holding a ledger naming nothing, and no step differing once it was left out.

**No verdict moved**, in any of the four runs: every count of every search, random part, exhaustive
alphabet and part on files is its record's, and so no history is beyond its ideal outside the
accepted classes, as before the ledger. The tallies of the cells on files, 972 a form and 378 of
Seal again, are their records' but for the names.

**The vectors** (`vectors-compare.txt`): every sequence with no seal in it is the same bytes as in
`recorded-families\vectors\`, in Acts, Rules, Form, Lost, Answers and Compaction; A7 of the answers,
which holds a seal played with Seal again off, is the same bytes, and played with the seal and the
ledger on gives every step and every answer as printed (`vectors-print.txt`). Every sequence that
changed holds Seal again: the 22 of the seal's family, the 45 of what the seal restates and T13,
T14 and T15. Each gains `ledgerRead` and `losses.ledger` in every step, and changes otherwise from
the step of Seal again, in `file`, `heads` and `present`; the answer is the same in every step but
for the names of authorities in R15, R17 and the five sequences of F6r. The 22 of the seal's family
are the same bytes as the sequences the compaction's family printed under
`compaction, the seal's ledger,`, which it holds no more. Records and meanings are the bytes of
`recorded-compaction\vectors\`, and `--compaction --writes --split` prints
`recorded-families\vectors\` byte for byte.

| File | Sequences | Bytes, as it stands | Bytes, with the seal's ledger |
| --- | --- | --- | --- |
| `StoreWriteSealVectors.json` | 22, all changed | 6,043,107 | 6,201,786 |
| `StoreWriteRestatesVectors.json` | 45, all changed | 6,308,603 | 6,523,361 |
| `StoreWriteStartsVectors.json` | 16, 3 changed | 2,333,719 | 2,352,475 |
| `StoreWriteCompactionVectors.json` | 19, the 22 of the seal taken out | 16,966,204 | 10,771,666 |

**Held to the product's files on 2026-11-29**, before the mend of the ledger naming nothing and
after it: `vectors.py --seal-ledger --writes --split`, `--seal-ledger --records`, `--meanings` and
`--readings`, and `--readings` with no switch, each printed again and compared byte for byte but the
line ends with `tests\Shared` of `feature/store-compaction` at `9c8e8495`: each of the twelve files
the product holds there is the same, the nine families of the writes, the records, the meanings and
the readings, in both prints. Printed a third time after run 3 of `-SealLedger` and of
`-Compaction`, the same; and the vectors those runs printed, the nine families of the writes of
`-SealLedger` and the records and meanings of `-Compaction`, are the same bytes as the product's
files but the line ends.

### What was added for it

Each line added or changed carries "ADDED (seal's ledger)".

- `crdt_model.py`: `LEDGER_ALPHABET` and `seal_ledger`; the alphabet's Compact store, ledger and
  deletion records cleared only with `LEDGER_ALPHABET`.
- `seal_runs.py`, `restart_runs.py`: `seal_ledger` in `setup`; read.py reading the ledger in the
  bridges (`ledger_read`), as in `restates_runs.py`'s.
- `bridge.py`: `seal_ledger` in `seal()`, `ledger_dir`; `restates.py`: `ledger_dir`.
- `vectors.py`: `--seal-ledger`, `ledger_on`, `ledger_back`, `SEAL_LEDGER_ABOUT`, the seal's
  sequences, T13 to T15 and the sequences of what the seal restates played with the ledger, the
  about texts, A7 played with the ledger, and the compaction's family without the seal's sequences.
- `model\seal_ledger_runs.py`, `compare_seal_ledger.py`: new. `run.ps1`: `-SealLedger`, and the
  twin of a part ending in `-ids` added only where the table holds no part of its name.
  `compare.py`: `--seal-ledger`.

Added on 2026-11-29, each line carrying "ADDED (empty ledger)":

- `crdt_model.py`: `write_ledger`, which writes no ledger where it would name nothing, called by
  the seal's write and the compaction's; `probe\compact.py`'s seal of the store with no room
  writes its ledger through it too.
- `model\seal_runs.py`: `file_of`, the file a copy's view holds, moved out of `bridge_chunk`
  unchanged. `model\seal_ledger_runs.py`: the part `shrunk`.

### Defects and limits of this configuration

Reported, not fixed.

- **The model's seal writes a ledger naming nothing** where there is nothing to name, a store whose
  only summary entry was deleted with no deletion record among them, and holds it in force naming
  nothing; read.py takes a ledger with no strings for damage and stops the store; the product's
  seal writes no ledger where it names nothing (`SealActs`). The shortest: `del 0 (head new) 0 ;
  reseal 0`, the model whole, read.py stopped with "entries of the store have no version that
  passes". Every step at which a bridge differs holds such a ledger: `empty-ledger` plays both
  bridges again with every ledger naming nothing left out of the file read.py reads, as the product
  would have written the file, and no step differs then. The ledger naming nothing
  is inert in the model: nothing deletes or edits a ledger in these alphabets, and it names nothing
  a write would delete. No vector holds one.

  **Mended on 2026-11-29**: a write whose ledger would name nothing writes no ledger in the model,
  the seal's and the compaction's alike (`write_ledger`), with `crdt_model.LEDGER` on; with it
  off every act is as before. `seal_ledger_runs.py shrunk` plays the shortest history and holds
  read.py to the model at each step: before the mend, step 1 read whole in the model and stopped
  in read.py, with "entries of the store have no version that passes", and the part exited 1;
  after it, both read the store whole at step 1 and the part exits 0 (`shrunk.txt`). Run after the
  mend and held to their records line for line, the same: `seal_runs.py hand` with `SEAL_LEDGER`
  unset (`recorded-seal\hand.txt`) and set (`seal-hand.txt`), `restates_runs.py hand` unset
  (`recorded-restates\hand.txt`) and set (`hand.txt`), `compact_runs.py hand` and `warning`
  (`recorded-compaction\`). Every part of `-SealLedger` and of `-Compaction` was then run again
  twice after the mend (runs 3 and 4 here and in "The ledger of replaced entries"): the bridges and
  `empty-ledger` read as the mend has them read, and every other output is its record's.
- **No ledger is deleted, edited or duplicated by hand here**, and nothing compacts: the alphabets
  are those before the ledger, by design; those acts are the compaction's own configuration's.
- **The names of authorities** in an output move with every element the model makes, the ledger
  among them; `against` tells such a line apart only where each name stands for a single name, both
  ways, across the whole part.

### Not run in this configuration

- The parts of Seal again under `named`, `ids` and `hashes` beyond `edits`, `hand`, `damage` and
  `bridge`, as `-Restates` runs them; the parts of a store started again under the control but
  those named above; the product.

## The drop

Added on 2026-11-29 for `papers\ground\measured-drop.md`. The compaction's third step, the **drop**,
deletes at Compact store, at the clock read once at the press, the statements and admissions of
certificates that have expired, and writes every admission whose renewal chain ran through one again
as a root (the compaction's plan, sections 2.3, 4.1 item 4 and 4.3). `run.ps1 -Drop` runs it in
the model; its record is `recorded-drop\`. D3, the attacker's renewal from a dropped certificate,
is run first, and it is not refused in every cell, so the configuration holds D3 and nothing of
the drop after it.

### What it runs

`run.ps1 -Drop` runs these parts, each into `out\drop\<part>.txt`, held to `recorded-drop\` by
`compare.py --drop`; after them `compare_drop.py earlier` holds each part named `earlier-` to the
record of the configuration it belongs to, in `earlier.txt`.

| Part | What it is |
| --- | --- |
| `product` | `model\chain_runs.py product`: every test of the product's `StoreAdmissionChainTests` and every sequence of its `StoreAdmissionMergeTests` (`origin/master` `b9320be1`) replayed in the model with `crdt_model.CHAIN` on, each answer the test asserts beside the model's |
| `d3` | `model\drop_runs.py d3`: D3 and its variants D3t, D3g, D3n and D3ng, every merge both ways by Synchronize, Overwrite if newer, KeePassXC and Create new IDs, each merged copy read at its own clock beside its own ideal, every decision, both copies just before and the same history with no compaction, then a pairing in the copy merged into |
| `d3-shrunk` | `model\drop_shrink.py`: each cell of `d3` that ends beyond its ideal, run by `crdt_model.run`, shrunk while the same copy fails for the same certificate, replayed step by step, and played again with the amended rule 4 off and with no compaction |
| `earlier-<part>` | parts of earlier configurations run again with the drop's switches off: `crdt_model.py full`; `compact_runs.py` `warning`, `hand`, `bridge 2000 71` and `compact` two, three and long as `-Compaction` runs them; `store_runs.py scenarios` and `section6`; `answer_runs.py hand`; `seal_runs.py hand` and `bridge two 2000 71`; `restart_runs.py hand` and `bridge hand 2000 72`; `restates_runs.py hand` |

**The store.** The configuration of the ledger (`compact_runs.py`: a store started again, the
standing answers to a renewal, Seal again, the ledger, what a summary entry restates in the form
`hashes`), with `crdt_model.CHAIN` and `DROP` on and `ROOTS` on but where a part plays the control;
every write saved at once. `product` runs with `DROP` off, which changes no answer there, since
nothing in it compacts. **The clock**: the three positions of the renewal answers; a certificate
issued at position 0 ends between positions 1 and 2, one issued later after position 2, and the
first certificate of the start, `c0`, between positions 0 and 1.

**What a history is held to.** `crdt_model.run`, every copy at its own clock, a certificate past its
notAfter refused by the copy and its ideal alike; the ideal keeps every statement the drop deleted
and lets a root stand for the admission it was written from. `dropped-came-back` is a summary entry
a step writes that restates a statement a ledger in force names. In `d3`, a cell is marked beyond its
own ideal, beyond every decision (or, under Create new IDs, as a copy that stays stale), beyond both
copies just before, and wider than the same cell with no compaction.

### The command

From the branch root, in Windows PowerShell 5.1, under an ordinary user token, with `PSModulePath`
removed when started from PowerShell 7:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File spikes\storage\probes\store-as-a-whole\run.ps1 -Drop -Parallel 4
uv run --no-project python -I -X utf8 spikes\storage\probes\store-as-a-whole\compare.py --drop
```

A run of every part empties `out\drop\` and nothing of the other configurations'; no part writes a
database. Each part named `earlier-compact-` and both bridges draw on four processes of their own.
Nothing shows a window.

**How long**, in seconds, four parts at once on twelve logical processors:

| Part | Run 1 | Run 2 |
| --- | --- | --- |
| `earlier-design-full` | 867 | 827 |
| `earlier-compact-two`, `-three`, `-long` | 141, 105, 120 | 141, 110, 115 |
| every other part | 5 | 5 |

**How the runs were made.** Run 1 was `run.ps1 -Drop -Parallel 4`; its outputs, but the empty `.err`
files and `times.txt`, are `recorded-drop\`. Run 2 was the same command, compared with
`recorded-drop\` by `compare.py --drop` at its end: every part the same line for line but the
running times.

### What it reproduced

| What | Run 1 | Run 2 | Reproduced |
| --- | --- | --- | --- |
| `product`: answers compared; differing | 706; 0 | the same | yes |
| `d3`: cells; the attacker's renewal admitted outside Create new IDs, in D3, D3t, D3g, D3n, D3ng | 40; 2, 2, 6, 0, 0 | the same | yes |
| `d3-shrunk`: cells shrunk; histories once shrunk, steps each | 6; 2, 6 | the same | yes |
| `earlier`: the parts of earlier configurations, the same as their records | 15 of 15 | the same | yes |

### What was added for it

Each line added or changed carries "ADDED (drop)".

- `crdt_model.py`: `CHAIN`, `DROP`, `ROOTS`, `NOT_AFTER` and `FIRST_NOT_AFTER`; the element's `frm`,
  `ren`, `na` and `root`; `World.notafter`; `statements` and `chain_of` in `fold`, a record of kind
  `withdrawn` no summary entry restates stopping the store; `expired`, `statements_for` and
  `drop_plan`; the acts `giveup` and `takeaway`, and a renewal naming the certificate it renews and
  the certificate it issues; in `write_head`, the items of kind `withdrawn` and the admission of a
  certificate taken away deleted; the drop in `compact_write` and `compact_gives`; a statement or an
  admission picked by its certificate; `at_clock`, and in `run` every copy read at its clock and
  `dropped-came-back`.
- `model\chain_runs.py`, `model\drop_runs.py`, `model\drop_shrink.py`, `compare_drop.py`: new.
- `run.ps1`: `-Drop`. `compare.py`: `--drop`.

### Defects and limits of this configuration

Reported, not fixed.

- **Nothing on files**: `store.py` and `read.py` hold no record of kind `withdrawn` and no `from`.
- **Not replayed of the product's tests**: a renewal onward from a certificate whose record does not
  read, since the model holds no record that does not read; the edits within the second a record
  was written; Overwrite existing and Keep existing apart from Overwrite if newer.
- **The clock has three positions**, so a chain's certificates end at one of two moments.

### Not run in this configuration

- D1, D2 and D4 to D9; anything of the drop on files; the searches of the plan's 4.3; the vectors
  of its 4.5; the product.

## The compaction at the plugin's own write

Added on 2026-11-29 for `papers\ground\measured-auto-compaction.md`. The compaction's fourth step:
every write of the plugin's own first compacts, in the same write, where the store is whole and the
summary entry the write would write names the line or more summary entries in its `after`, and the
compaction has something to do; the press stays. `run.ps1 -Auto` runs it; its record is
`recorded-auto\`, with the file of vectors it adds in `recorded-auto\vectors\`.

### What it runs

`run.ps1 -Auto` runs these parts, each into `out\auto\<part>.txt`, held to `recorded-auto\` by
`compare.py --auto`; after them `compare_auto.py earlier` holds each part named `earlier-` to the
record of the configuration it belongs to, in `earlier.txt`, `compare_auto.py print` writes the
files `vectors.py --auto` prints into `out\auto\vectors\`, with `vectors-print.txt`, and
`compare_auto.py vectors` holds each to the branch's records and to the product's `tests\Shared` at
`b976899a`, in `vectors-compare.txt`.

| Part | What it is |
| --- | --- |
| `hand-3`, `hand-6` | `model\auto_runs.py hand 3` and `hand 6`: C1 to C16 but C11 in the model at the line of 3 and of 6 names, the writes that compacted first marked, every merge both ways by Synchronize, Overwrite if newer, KeePassXC and Create new IDs, each cell held to its own ideal, every decision, both copies just before and the same cell with no compaction at all; C13 beside the acts written apart |
| `merge` | `model\auto_runs.py merge`: copies from a common compaction that each write apart up to just below the line and meet, two and three copies at lines of 2, 3, 5, 8 and 13 names, the first write after the merge; and copies that compacted apart once first |
| `merge-files` | `probe\auto.py merge`: the same at the plugin's ceilings on real files, writes synthesized as `compact.py ceiling` synthesizes them, the line at 50% and 90% under three measures of the room, two copies from a common compaction, two that compacted apart once, three; then pairs of writes apart at the edge of the room |
| `cells-3` | `probe\auto.py cells 3`: C1 to C16 but C11 on real files at the line of 3 names, every merge both ways by KeePassLib's five methods and four `keepassxc-cli` releases, held as `hand` holds them |
| `search-2`, `search-3` | `model\auto_runs.py search`: the design's twelve configurations over two and three files, 20,000 histories each with the design's seeds, from the design's start and from the seeded compacted store, the line at 2 |
| `compact-two`, `-three`, `-long`, `-seeded`, `-seeded-three` | `model\auto_runs.py compact`: `-Compaction`'s random histories with its seeds, the line at 2 |
| `lines-3`, `lines-5`, `lines-3-seeded-three` | `model\auto_runs.py compact`: the same alphabet at the lines of 3 and 5 names over two copies, 100,000 histories each, and of 3 over three copies from the seeded start, 50,000 |
| `exhaustive-4` | `model\auto_runs.py exhaustive 4 2`: every sequence of 4 steps of `-Compaction`'s narrow alphabet of 38 from the seeded compacted store, the line at 2 |
| `bridge` | `model\auto_runs.py bridge 2000 71 2`: the Encoder's files of 2,000 histories read by read.py and held to the model's fold, the line at 2 |
| `earlier-<part>` | parts of earlier configurations run again with the line off: `crdt_model.py full`; `compact_runs.py` `warning`, `hand`, `bridge 2000 71` and `compact` two, three, long and seeded; `compact.py cells` and `ceiling`; `chain_runs.py product`, `drop_runs.py d3` and `drop_shrink.py`; `store_runs.py scenarios` and `section6`; `answer_runs.py hand`; `seal_runs.py hand` and `bridge two 2000 71`; `restart_runs.py hand` and `bridge hand 2000 72`; `restates_runs.py hand` |

**The store.** The configuration of the ledger (`compact_runs.py`: a store started again, the
standing answers to a renewal, Seal again, the ledger, what a summary entry restates in the form
`hashes`), with `crdt_model.AUTO` on at the line each part names; on files `bridge.compaction()`
with the databases under `work\au-*`. **The line** is `crdt_model.AUTO_LINE`, the summary entries
the next summary entry would name in its `after`; at 2 a write compacts wherever the compaction has
something to do. **The seeded start** is built with the line off, as `-Compaction` built it.

**What a history is held to.** `crdt_model.run` with `auto_check` at every write that compacted
first: `compact-left-stopped` and `compact-changed-an-answer` as for the press, the compaction
written alone over the world before the write, and `auto-reads-otherwise`, the single write held to
the compaction and the act written apart (`seal_with_differs`). A history that clears every deletion
record and compacts, by a press or at a write, is held to the same history with every press left
out, every press held beside acts written as its acts, and the line off (`auto_runs.clear_check`).
A failing history is shrunk and classed as `compact_runs.py` classes it, `auto-reads-otherwise`
among the properties of the compaction.

### The command

From the branch root, in Windows PowerShell 5.1, under an ordinary user token, with `PSModulePath`
removed when started from PowerShell 7:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File spikes\storage\probes\store-as-a-whole\run.ps1 -Auto -Parallel 4
uv run --no-project python -I -X utf8 spikes\storage\probes\store-as-a-whole\compare.py --auto
```

A run of every part empties `out\auto\` and the databases `work\au-*`; the parts named `earlier-`
on files empty their own, as they always have. Each part whose command line in `run.ps1` ends in
`'4'` draws on four processes of its own. Nothing shows a window.

**How long**, in seconds, four parts at once on twelve logical processors:

| Part | Run 1 | Run 2 |
| --- | --- | --- |
| `exhaustive-4` | 2,873 | 2,829 |
| `earlier-design-full` | 1,058 | 1,068 |
| `search-3` | 952 | 942 |
| `search-2` | 867 | 877 |
| `compact-seeded` | 787 | 792 |
| `earlier-compact-seeded` | 717 | 727 |
| `compact-seeded-three` | 481 | 496 |
| `earlier-cells` | 412 | 417 |
| `cells-3` | 386 | 387 |
| `lines-3-seeded-three` | 241 | 226 |
| `earlier-compact-two` | 201 | 191 |
| `compact-two` | 165 | 166 |
| `compact-long` | 146 | 151 |
| `earlier-compact-three` | 135 | 130 |
| `compact-three` | 116 | 110 |
| `earlier-compact-long` | 101 | 116 |
| `lines-3`, `lines-5` | 90, 90 | 85, 80 |
| `merge-files` | 80 | 81 |
| every other part | 5 | 5 |

**How the runs were made.** A first start of run 1 was not kept: its random parts counted two
histories wider with the ledger than without, under `compact_runs.py`'s check of a history with
every deletion record cleared, which leaves a press held beside acts out together with its acts.
With the line on such a press writes its acts where it has nothing left to compact, so the check
compared two different histories; both, replayed with every press written as its acts and the line off, were
beyond their own ideal alike (`measured-auto-compaction` section 7). The check was mended to that
control and every part run again. Run 1 was `run.ps1 -Auto -Parallel 4` with every part; its
outputs, but the empty `.err` files and `times.txt`, are `recorded-auto\`, with the added file of
vectors, `StoreWriteAutoVectors.json`, in `recorded-auto\vectors\`. Run 2 was the same command.

**Compared.** Every output of run 2 is the same as `recorded-auto\` line for line, with the masks of
"Running it": 41 files, `earlier.txt` and the two listings of the vectors among them; and the file
of vectors is the same bytes but the line ends.

| Figure | Run 1 | Run 2 | Reproduced |
| --- | --- | --- | --- |
| `hand-3`, `hand-6`: cells; writes that compacted first; beyond the own ideal outside the accepted classes; held to the store with no compaction, wider; C13 | 152 and 152; 82 and 39; 0; 112, 0; the same but for the summary entries | the same | yes |
| `cells-3`, 342 cells: beyond both copies; beyond the own ideal, of them outside the accepted classes; held to the store with no compaction, wider, served where it stops, stopped where it serves; writes that compacted first | 0; 14, 0; 252, 0, 0, 0; 82 | the same | yes |
| `merge`: what two and three copies meet naming | 2L - 1 and 3L - 2 from a common compaction, 6 and 9 at the line of 3 when each compacted apart; the first write after the merge compacts | the same | yes |
| `merge-files`: the merged next summary entry at 50%, the `after`, content and names measures, two copies; two that compacted apart; three | 7,943, 7,939, 7,941; 7,944, 7,940, 7,942; 11,914, 11,908, 11,911 | the same | yes |
| `merge-files`: at 90%, two copies; writes apart at the edge | 14,299, 14,295, 14,293; room at 3,970 and 3,970 and at 7,149 and 791, none a write more | the same | yes |
| random parts and lines: counterexamples; histories with a write that compacted first; wider with the ledger than without | none; 60,740, 25,890, 45,405, 57,193, 24,996, 8,070, 237, 2,385; 0 | the same | yes |
| `search-2`, `search-3`: counterexamples; histories with a write that compacted first | none; 168,637 | the same | yes |
| `exhaustive-4`: histories; with a write that compacted first; failing, by class; wider with the ledger than without | 2,085,136; 96,271; `safety` 32 and `one-loss` 8, rows 2 and 3 and row 3; 0 of 72,765 | the same | yes |
| `bridge`: steps compared; differing | 10,262; 0 | the same | yes |
| `earlier`: the parts of earlier configurations, the same as their records | 21 of 21 | the same | yes |
| vectors: files held today the same bytes; added | 11 of 11, against the records and `tests\Shared` at `b976899a`; `StoreWriteAutoVectors.json`, 6 sequences | the same | yes |

### What was added for it

Each line added or changed carries "ADDED (auto compaction)".

- `crdt_model.py`: `AUTO`, `AUTO_LINE`, `AUTO_ACTS`; in `World.act` the trigger, and a press held
  beside acts with nothing to compact writing its acts under `AUTO`; `auto_named`, `auto_due`,
  `whole_clone`, `put_back`, `auto_key_refused` and `auto_write`; `auto_check`, called in `run`.
- `model\auto_runs.py`, `probe\auto.py`, `compare_auto.py`: new.
- `vectors.py`: `--auto`, `auto_vectors`, and the family `Auto` among `WRITE_FAMILIES`.
- `run.ps1`: `-Auto`. `compare.py`: `--auto`.

### Defects and limits of this configuration

Reported, not fixed.

- **The model holds no ceiling**: its line is a count of names, and its merged stores never lack
  room; the room is read.py's on files, where read.py stops a store with no room that the model
  reads whole, and C names those reads.
- **Writes at the ceilings are synthesized**: summary entries replaced, each with its deletion
  record, and a summary entry over them, as `compact.py ceiling` writes them; they add no item.
- **A compaction beside Create over a store whose key Create alone would keep** is left out in the
  model, which plays the compaction first; the product's plan holds the key over the whole write.
- **The model's write that leaves no entry holding the store key** is written where the product
  refuses it (decision 9), so a compaction left out for the key is followed by such a write in the
  model in most of the histories that count one.

### Not run in this configuration

- The drop and the versions' lists; the items' measure of the line; three copies on files beyond the
  merge; a merge other than Synchronize at the ceilings; the page and the line's text in a window;
  the slow key derivation; the product.

## The statements carried in the ledger

Added on 2026-11-29 for `papers\ground\measured-carry.md`. The compaction's third step as redesigned
(`drop-plan\PLAN-DROP.md` of the compaction's work, with the maintainer's answers 10 to 13): nothing
is dropped; at every compaction and every seal's ledger, every statement of a certificate taken away
in force moves into the ledger, which carries it member for member in strings `KPG.W.nnnn`, and the
record of kind `withdrawn` is deleted with a deletion record and named in the ledger (answer 11).
`run.ps1 -Carry` runs it; its record is `recorded-carry\`, with the family file of vectors it adds
in `recorded-carry\vectors\`.

### What it runs

`run.ps1 -Carry` runs `d3s` and then `d3` first and alone, and stops where either exits with a
failure; then every other part, each into `out\carry\<part>.txt`, held to `recorded-carry\` by
`compare.py --carry`; after them `compare_carry.py earlier` holds each part named `earlier-` to the
record of the configuration it belongs to, in `earlier.txt`, `compare_carry.py print` writes the
files `vectors.py --carry` prints into `out\carry\vectors\`, with `vectors-print.txt`, and
`compare_carry.py vectors` holds each file held today to the branch's records and to the product's
`tests\Shared` at `b976899a` and checks the family file, in `vectors-compare.txt`.

| Part | What it is |
| --- | --- |
| `d3s` | `model\carry_runs.py d3s`: the six cells of `recorded-drop\d3-shrunk.txt`, replayed step by step, each copy beside the same history with no compaction, held by `crdt_model.run` |
| `d3` | `model\carry_runs.py d3`: D3, D3t, D3g, D3n and D3ng as `drop_runs.py` has them, every merge both ways by Synchronize, Overwrite if newer, KeePassXC and Create new IDs, each merged copy held to its own ideal, every decision, both copies just before and the same cell with no compaction, then a pairing |
| `hand` | `model\carry_runs.py hand`: D1 to D15 of the plan's 5.2, the same cells, and what each names checked; D10 and D11 with the record moving and with it staying, sealed and not |
| `product` | `model\carry_runs.py product`: `chain_runs.py product` with CARRY on; `StoreAdmissionChainTests` with each statement an item restates carried by a ledger alone; `StoreAdmissionMergeTests` with copy 0 compacting before the merge, each answer beside the product's and beside the same sequence with no compaction |
| `breaks` | `model\carry_runs.py breaks`: the model broken a rule of the move at a time, in the process alone, and the cells of `d3s`, `d3`, D9 and of a statement an item alone carries that each break makes fail |
| `clock` | `model\carry_runs.py clock`: every read of a gate's clock while histories with compactions, seals and the compaction at the plugin's own write are played, by the operation it is read in; each history's fold at every position of the clock |
| `search-2`, `search-3` | `model\carry_runs.py search`: the design's twelve configurations over two and three files, 20,000 histories each with the design's seeds, a give-up and a take-away of the oldest and newest certificate of each client in the alphabet beside Compact store and the clock, a record of kind withdrawn among what a person deletes |
| `chain-two`, `chain-three` | `model\carry_runs.py chain`: the chain's alphabet (pair, renew, give up, take away, revoke, Compact store, its press and beside an act, Seal again and its dialog, the clock, a deletion by hand of each kind with and without a deletion record, an edit of each kind, every deletion record cleared, a ledger duplicated, four merges), 200,000 histories over two copies of 4 to 12 steps and 100,000 over three |
| `chain-two-stays` | the same 200,000 histories with the record staying where it is, the control (the plan's question 2) |
| `exhaustive-chain`, `exhaustive-carried` | `model\carry_runs.py exhaustive 4`: every sequence of 4 steps of an alphabet of 34 (renewals, give-ups, certificates taken away by the operator, Compact store, hand deletions of a record of kind withdrawn, of a ledger and of an admission, of the newest summary entry, every deletion record cleared, four merges) from a seeded chain of four certificates, and from the same with copy 0 compacted |
| `bridge` | `model\carry_runs.py bridge 2000 91`: the Encoder's files of 2,000 histories of the chain's alphabet read by read.py and held to the model's fold, the statements by carrier among it |
| `cells` | `probe\carry.py cells`: D3s, D3, D3g, D3ng, D1, D2, D4, D5, D9, D10 and D11 on two real databases, every merge both ways by KeePassLib's five methods and four `keepassxc-cli` releases, each cell beside the same cell with no compaction played on files as well, then a pairing |
| `growth` | `probe\carry.py growth 10000 500`: ten clients each renewing and giving the certificate before up, in turn, a compaction every 500 writes |
| `big` | `probe\carry.py big 30000`: read.py over a ledger carrying 30,000 statements, beside the same statements as records each restated by an item |
| `earlier-<part>` | parts of earlier configurations run again with the carry's switches off: `crdt_model.py full`; `compact_runs.py` `warning`, `hand`, `bridge 2000 71` and `compact` two, three and long; `compact.py cells` and `ceiling`; `chain_runs.py product`, `drop_runs.py d3` and `drop_shrink.py`; `auto_runs.py hand 3`, `merge` and `bridge 2000 71 2`; `auto.py cells 3`; `store_runs.py scenarios` and `section6`; `answer_runs.py hand`; `seal_runs.py hand` and `bridge two 2000 71`; `restart_runs.py hand` and `bridge hand 2000 72`; `restates_runs.py hand` |

**The store.** The configuration of the ledger (`compact_runs.py`: a store started again, the
standing answers to a renewal, Seal again, the ledger, what a summary entry restates in the form
`hashes`), with `crdt_model.CHAIN` and `CARRY` on, `DROP` off and `CARRY_RECORD` `moves` but where a
part names the control; on files `bridge.carry()` with the databases under `work\ca-*`.

**What a history is held to.** `crdt_model.run`, every copy at its own clock, with, under CARRY,
`carried-item-written`, a summary entry a step writes that restates a statement a ledger in force
carries; `carried-lost`, a statement a ledger the copy received carried that is no statement there;
and every copy after every step beside the same history with every compaction left out, played
alongside (`plain_step`): `wider-than-no-compaction` where the copy grants more,
`info:served-where-no-compaction-stops` where the other copy is stopped and this copy is within its
own ideal, `info:narrower-than-no-compaction` where it differs otherwise. In that history a press
held beside acts that is not written writes its acts nowhere, and a compaction written at OK leaves
the copy waiting for a save there as well, as it waits beside the compaction.

### The command

From the branch root, in Windows PowerShell 5.1, under an ordinary user token, with `PSModulePath`
removed when started from PowerShell 7:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File spikes\storage\probes\store-as-a-whole\run.ps1 -Carry -Parallel 4
uv run --no-project python -I -X utf8 spikes\storage\probes\store-as-a-whole\compare.py --carry
```

A run of every part empties `out\carry\` and the databases `work\ca-*`; the parts named `earlier-`
on files empty their own, as they always have. Each part whose command line in `run.ps1` ends in
`'4'` draws on four processes of its own. Nothing shows a window.

**How long**, in seconds, four parts at once on twelve logical processors:

| Part | Run 1 | Run 2 |
| --- | --- | --- |
| `exhaustive-chain`, `exhaustive-carried` | 1,434, 1,228 | 1,760, 1,489 |
| `earlier-design-full` | 1,033 | 1,028 |
| `growth` | 752 | 727 |
| `search-2`, `search-3` | 421, 446 | 331, 426 |
| `earlier-cells`, `earlier-auto-cells-3` | 371, 366 | 423, 418 |
| `chain-two`, `chain-two-stays`, `chain-three` | 396, 366, 276 | 321, 361, 266 |
| `cells` | 161 | 140 |
| `earlier-compact-two`, `-three`, `-long` | 141, 100, 105 | 140, 100, 106 |
| `big` | 50 | 50 |
| every other part | 5 to 10 | 5 to 21 |

Run 1's times of the parts run again are those of their last run.

**How the runs were made.** Run 1 was `run.ps1 -Carry -Parallel 4` with every part. Two defects of
the run's own showed in it and were mended before anything was recorded: the part `hand` stopped at
D9, whose check named its list of stale summary entries as the function that tells a copy that stays
stale; and a failing history with the ledger lost by hand was classed by the hand fault alone, where
the class that matters is whether the same history fails with the record staying, and an exhaustive
history from the compacted start was classed from a fresh start rather than its own. The parts whose
output those touch, `hand`, `chain-two`, `chain-two-stays`, `chain-three`, `search-2`, `search-3`,
`exhaustive-chain` and `exhaustive-carried`, were run again with `-Parts`, and the two exhaustive
parts once more after the second mend; every other part of run 1 prints the same with either. Those
outputs, but the empty `.err` files and `times.txt`, are `recorded-carry\`, with the added file of
vectors, `StoreCarryVectors.json`, in `recorded-carry\vectors\`. Run 2 was the same command with
every part, after the mends.

**Compared.** Every output of run 2 is the same as `recorded-carry\` line for line, with the masks
of "Running it": 45 files, `earlier.txt` and the two listings of the vectors among them; and the
family file of vectors is the same bytes but the line ends.

| Figure | Run 1 | Run 2 | Reproduced |
| --- | --- | --- | --- |
| `d3s`: cells; failing | 6; 0 | the same | yes |
| `d3`: cells; beyond their own ideal, unequal to no compaction or failing a property | 40; 0 | the same | yes |
| `product`: answers as they stand, carried by a ledger alone, with copy 0 compacting; differing | 706, 48, 240; 0 | the same | yes |
| `hand`: D1 to D9 cells equal to no compaction; D10 and D11 with the record moving, wider and beyond the own ideal of 8 cells each | 72 of 72; 2 of 8 in each of the four | the same | yes |
| `breaks`: cells failing as built, and under each break | 0; 62, 48, 62, 0 | the same | yes |
| `clock`: reads outside the gate's own checks | 0 | the same | yes |
| `chain-two`, `chain-three`, `chain-two-stays`: wider than no compaction; of answer 11's class | 2, 0, 1; 1, 0, 0 | the same | yes |
| `exhaustive-chain`, `exhaustive-carried`: histories; wider than no compaction, each of answer 11's class | 1,336,336 each; 14 and 10 | the same | yes |
| `search-2`, `search-3`: wider than no compaction | 0 | the same | yes |
| `bridge`: steps compared; differing | 9,522; 0 | the same | yes |
| `cells`: cells; beyond the own ideal, all D10 and D11; C | 234; 14; 0 | the same | yes |
| `growth`: after 10,000 writes, the ledger's statements and strings; the summary entry's items | 4,997 in 5 strings; 1 | the same | yes |
| `big`: 30,000 statements carried, read whole; as records with items, stopped for room | yes; yes | the same | yes |
| `earlier`: the parts of earlier configurations, the same as their records | 24 of 24 | the same | yes |
| vectors: files held today the same bytes; added | 12 of 12; `StoreCarryVectors.json`, 24 sequences | the same | yes |

### What was added for it

Each line added or changed carries "ADDED (carry)".

- `crdt_model.py`: `CARRY`, `CARRY_RECORD`; `statements` reading what every ledger present carries,
  with `carried` and `carried_inforce`; the stop counting a record a ledger carries as restated;
  `write_head` writing no item a ledger in force carries; `ledger_names` naming the records,
  `carried_of`, `write_ledger` carrying statements, `compact_gives`; the compaction and the seal
  carrying; a give-up, a take-away and a renewal by the oldest or newest certificate of a client; in
  `run`, the store with no compaction beside every history (`plain_ops`, `plain_step`,
  `wider_copy`, `plain_summary`, `carry_check`); the alphabets' acts and a record of kind withdrawn
  among what a person deletes.
- `probe\store.py`: the kind `withdrawn`, an admission's `from`, the item, the ledger's `KPG.W`
  strings (`statement_fields`, `statement_members`, `carried_strings`). `probe\read.py`: `CHAIN`,
  `ledger_carried`, `chain_of`, the statements and the rules, the stop, the room. `probe\bridge.py`:
  `carry()`, the check over `KPG.W` strings, the statements in `readcheck`.
- `model\carry_runs.py`, `probe\carry.py`, `compare_carry.py`: new.
- `vectors.py`: `--carry`, `--carried`, `carry_vectors` and `chainRead`.
- `run.ps1`: `-Carry`, with `d3s` and `d3` run first and alone. `compare.py`: `--carry`.

### Defects and limits of this configuration

Reported, not fixed.

- **The model holds no ceiling**: D12 is measured as items counted, and on files by `big`'s composed
  dump rather than a store frozen by writes.
- **A press held beside acts that has nothing to compact writes nothing in the model** with the
  compaction at the plugin's own write off, where the product writes the acts; the store with no
  compaction is held to the same.
- **A hand fault picks its entry by description** (the newest summary entry, the ledger), so in the
  two plays of a history it can land on different entries; the differences it makes are counted as
  narrower or as served where the store with no compaction stops, and none is wider.
- **The model merges Overwrite if newer, Overwrite existing and Keep existing as a single method**;
  on files each ran apart.

### Not run in this configuration

- The product; the page, the dialog and the press in a window; three copies on files; a phone; the
  cost of a hold beside the ledger in C#.

## The record staying

Added on 2026-11-30 for `papers\ground\measured-carry.md`, section 15. The maintainer's answer 15
reverses answer 11: the record of kind `withdrawn` stays where it is at every compaction and every
seal, and the ledger carries its statement as a second carrier, the control of "The statements
carried in the ledger". Two things are measured in that form: the family file of vectors as the
product builds it, and the compaction at the plugin's own write where the summary entry's items,
rather than its names, are past the line. Nothing here changes what the earlier configurations
print.

### The vectors with the record staying

`vectors.py --carry --stays` prints the family file `StoreCarryVectors.json` with
`crdt_model.CARRY_RECORD` `stays`, its `about` naming that form ("leave every record of kind
withdrawn present where it is and name none of them in that ledger") where the print of `--carry`
alone names the record moving, and with the ledger a compaction writes in that form among its
`records`: the record "replaced, the ledger a compaction writes, naming the summary entry it
replaces and carrying the statements of both withdrawn records, which stay where they are" takes the
place of answer 11's, which names both withdrawn records beside the summary entry and which no
compaction writes with the record staying. Every other file prints as `--carry` prints it. The
record is `recorded-carry-stays\`: `vectors\StoreCarryVectors.json`, the file; `vectors-print.txt`,
what `compare_carry.py print` listed; `vectors-compare.txt`, every other file held to the records
and to the product's `tests\Shared` at `b976899a` and the family file checked as `-Carry` checks it;
`stays.txt`, the family file held to the form the product builds; and `stays-moving.txt`, the same
check over the print with the record moving (`recorded-carry\vectors\`), which has to fail it.

**The check** (`compare_carry.py stays`): beside the print with the record moving, the stores the
same member for member, every record but the compaction's ledger the same, that ledger answer 11's
less the withdrawn records it names and carrying the same statements, and every sequence the same
steps; at every step of every sequence no ledger names a record of kind withdrawn, no Compact
store, compaction beside acts or Seal again takes such a record away from its copy, and no step but
a deletion by hand or a merge writes a deletion record of such a record that its copy held; the
stores of the family `carried:` whose ledger names a record whose statement it carries, listed; then
the file beside the product's print, `tests\Shared\StoreCarryVectors.json` at `9147217c` on
`feature/store-carried-statements`, byte for byte but the line ends, and where it differs, which
records and sequences.

From the branch root, in Windows PowerShell 5.1, under an ordinary user token:

```powershell
$family = 'spikes\storage\probes\store-as-a-whole'
uv run --no-project python -I -X utf8 $family\compare_carry.py print $family\out\carry-stays\vectors --stays
uv run --no-project python -I -X utf8 $family\compare_carry.py vectors $family\out\carry-stays\vectors
uv run --no-project python -I -X utf8 $family\compare_carry.py stays $family\out\carry-stays\vectors 9147217c
```

and for `stays-moving.txt` the last command over a directory holding a copy of
`recorded-carry\vectors\StoreCarryVectors.json`. The print takes 31 seconds in run 1 and 26 in run
2.

**How the runs were made.** A first print kept answer 11's ledger among the records under its
own name, and was the same bytes as the product's print at `9147217c`; it was not kept, since that
record names a ledger no compaction writes with the record staying. Run 1 was the commands into
`out\carry-stays\`; its outputs are `recorded-carry-stays\`. Run 2 was the same commands into
`out\carry-stays-2\`, and every file it printed is the same bytes as run 1's, the thirteen files of
vectors and the four listings.

| Figure | Run 1 | Run 2 | Reproduced |
| --- | --- | --- | --- |
| files held today printed with `--stays`, the same bytes as the records and as `tests\Shared` | 12 of 12 (`StoreWriteAutoVectors.json` held to `recorded-auto\vectors\` alone) | the same | yes |
| the family file: records, stores, sequences, bytes | 3, 7, 24, 3,734,971 | the same | yes |
| beside the print with the record moving: stores, the other records and steps; the compaction's ledger; sequences differing in what they write | the same; answer 11's less the 2 withdrawn records it names, the same statements; 23 of 24, D14 alone the same (its compaction is beside the take-away and leaves the record with its item either way) | the same | yes |
| ledgers naming a record of kind withdrawn, records taken away by a compaction or a seal, deletion records of one written by the plugin | 0 | the same | yes |
| stores of the family `carried:` whose ledger names a record whose statement it carries, answer 11's form, kept as reading vectors | 5 of 7 | the same | yes |
| the same check over the print with the record moving | 108 | the same | yes |
| beside the product's print at `9147217c` | differs in the compaction's ledger among the records alone: answer 11's there, the record staying here | the same | yes |

### The items trigger

The product compacts first at a write of its own also where the summary entry's items are past
their line and a compaction moves statements out of them (`StoreRoom.ItemsDue`). Its rule is
`Movable > 0 && (Items >= MaxItems || (ItemsFull >= 50% && Items - Movable below 50%))`: a
statement to move, and the items either at their ceiling or past half of it with the items a
compaction keeps below half, so that the compaction brings the items back under the line and the
trigger fires again only once new statements cross it. `run.ps1 -Items` runs it in the model,
with the statements carried in the ledger and the record of kind `withdrawn` staying where it is;
its record is `recorded-items\`.

**In the model** (`crdt_model.py`, each addition marked "ADDED (items trigger)"; with the switch
unset every output prints as before, the ten parts named `earlier-`): `AUTO_ITEMS`, the items'
line, a count of items since the model holds no ceiling; `AUTO_ITEMS_MAX`, the ceiling, twice the
line unless set; `AUTO_ITEMS_FORM`, `full` the product's rule, `kept` the second clause alone (a
statement to move, the items at the line and the items a compaction keeps below it) and `any`
the first form measured (a statement to move and the items at the line), both kept as controls.
`World.auto_items` counts the next summary entry's items as read.py's room counts them (its
format, every refusal, every profile name, every standing version, every keep record, and an
item for each statement no ledger in force carries) and how many of them a compaction moves;
`auto_items_due` is the form; `auto_due` is due at the names' line or by the form; a write that
compacted for its items alone is counted apart (`info:auto-compacted-for-items`).

**In the runner** (`model\auto_runs.py`): `AUTO_ITEMS` in the environment, the line and its form
after a colon (`3`, `3:kept`, `3:any`), turns on `CHAIN` and `CARRY` with `CARRY_RECORD` `stays`
for every part and every worker; the compaction's alphabet and the narrow alphabet of
`exhaustive` then hold the acts of a certificate taken away (a give-up and a take-away of the
oldest and the newest certificate of each client, each beside Compact store as well, a record of
kind withdrawn deleted and edited by hand; in `exhaustive` the take-away of the newest
certificate of `c0` at each copy), and a failing history is classed as `carry_runs.py` classes
it, replayed from the start it was drawn from. Three parts are new: `fires`, `carried` and
`chain`.

**Two defects of the model's own**, met on the way and mended before anything was recorded: with
`AUTO` and `CARRY` both on, the store with no compaction wrote the acts of a press with nothing
left to compact as waiting beside a compaction, where `World.act` writes them as each alone, so a
first smoke run counted four histories wider than the store with no compaction that were the
same acts saved at different moments (`run` plays them alone there as well); and `wider_copy`
compared an answer to a renewal with the value `FOREVER` where it meant the token `forever`,
which `answer_rank` does not read, and the compaction's alphabet, whose renewal answers the
chain's alphabet lacks, crashed on it. Neither touches an earlier output.

| Part | What it is |
| --- | --- |
| `fires` | `auto_runs.py fires`: the names' line off, twenty rounds at copy 0 of a renewal, the give-up of the certificate before it and a profile name added or removed, in each form: at the items' line of 3 and its ceiling of 6 from the design's start, whose kept items are below the line, and from the seeded start, whose kept items are past the ceiling; at the line of 30 and the ceiling of 60 from the seeded start, whose kept items are past the line and below the ceiling |
| `hand-3`, `hand-6` | `auto_runs.py hand`: C1 to C16 as `-Auto` plays them, at the names' line of 3 and 6 |
| `carried-2`, `carried-off`, `carried-off-kept`, `carried-off-any` | `auto_runs.py carried`: the sequences of `measured-carry` (D3s 1 to 6, D3, D3g, D3t, D3n, D3ng, D1 with and without its press, D2, D4, D5, D6 with a deletion record and with none, D8, D9, D9 cleared, D10 and D11 sealed and not) with the writes that compacted first counted, then every merge both ways as `carry_runs.py` cells hold them, beside the same cell with no compaction; at the names' line of 2 and off |
| `search-2`, `search-3` | `auto_runs.py search`: the design's twelve configurations over two and three files, 20,000 histories each from the design's start and from the seeded start, the names' line at 2 |
| `compact-two`, `-three`, `-long`, `-seeded`, `-seeded-three`, `lines-3`, `lines-5`, `lines-3-seeded-three` | `auto_runs.py compact`: `-Auto`'s random parts with their seeds, counts and names' lines, the acts of a certificate taken away in the alphabet |
| `items-two`, `items-seeded`, each also `-kept` and `-any` | the same as `compact-two` and `compact-seeded` with the names' line off, the items trigger alone, in each form |
| `chain-two`, `chain-two-kept`, `chain-two-any`, `chain-three`, `chain-two-lines` | `auto_runs.py chain`: `carry_runs.py chain`'s alphabet, seeds and draws, 200,000 histories over two copies and 100,000 over three, the names' line off, and at 2 for `chain-two-lines` |
| `exhaustive-4`, `items-exhaustive-4` | `auto_runs.py exhaustive 4`: every sequence of 4 steps of the narrow alphabet of 40 steps from the seeded compacted store, the names' line at 2 and off |
| `earlier-<part>` | with `AUTO_ITEMS` unset: `-Auto`'s `hand-3`, `hand-6`, `merge`, `compact-two` and `bridge`, and `-Carry`'s `d3s`, `d3`, `hand`, `clock` and `chain-two-stays`, held to their records by `compare_items.py earlier` (`earlier.txt`) |

Every part but `earlier-` runs at the items' line of 3, in the form `full` unless its name ends
in `-kept` or `-any`. A history is held by `crdt_model.run` as `-Auto` and `-Carry` hold it: the
properties of the compaction at every write that compacted first (`compact-left-stopped`,
`compact-changed-an-answer`, `auto-reads-otherwise`), `ledger-unanswered-and-served`, and under
`CARRY` `carried-item-written`, `carried-lost` and every copy after every step beside the same
history with every compaction left out (`wider-than-no-compaction`).

From the branch root, in Windows PowerShell 5.1, under an ordinary user token, with
`PSModulePath` removed when started from PowerShell 7:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File spikes\storage\probes\store-as-a-whole\run.ps1 -Items -Parallel 4
uv run --no-project python -I -X utf8 spikes\storage\probes\store-as-a-whole\compare.py --items
```

A run of every part empties `out\items\`. Each part whose command line in `run.ps1` ends in `'4'`
draws on four processes of its own. Nothing shows a window.

**How long**, in seconds, four parts at once on twelve logical processors:

| Part | Run 1 | Run 2 |
| --- | --- | --- |
| `exhaustive-4`, `items-exhaustive-4` | 6,419, 6,339 | 6,418, 6,283 |
| `search-3`, `search-2` | 1,910, 1,644 | 1,915, 1,725 |
| `compact-seeded`, `items-seeded`, `-kept`, `-any` | 1,279, 1,254, 1,259, 1,244 | 1,268, 1,233, 1,233, 1,213 |
| `compact-seeded-three` | 708 | 662 |
| `chain-two`, `-kept`, `-any`, `-lines`, `chain-three` | 406, 376, 381, 376, 286 | 406, 386, 396, 381, 266 |
| `compact-two`, `items-two`, `-kept`, `-any` | 371, 336, 281, 281 | 356, 341, 276, 281 |
| `lines-3-seeded-three`, `earlier-carry-chain-two-stays` | 297, 282 | 286, 276 |
| `compact-long`, `compact-three` | 246, 206 | 251, 211 |
| `earlier-auto-compact-two`, `lines-5`, `lines-3` | 191, 181, 176 | 206, 181, 156 |
| every other part | 5 to 10 | 5 to 10 |

The whole run took 1 hour 52 minutes, both times.

**How the runs were made.** A first start of run 1 measured the form `kept` as the trigger and
was stopped after a few minutes, when the product's rule gained its first clause; nothing of it
was kept. Run 1 was `run.ps1 -Items -Parallel 4` with every part, from 04:08 to 06:01; its
outputs, but the empty `.err` files and `times.txt`, are `recorded-items\`. Run 2 was the same
command.

**Compared.** Every output of run 2 is the same as `recorded-items\` line for line, with the masks
of "Running it": 41 files, `earlier.txt` among them (`compare.py --items`).

| Figure | Run 1 | Run 2 | Reproduced |
| --- | --- | --- | --- |
| properties of the compaction, `ledger-unanswered-and-served`, `carried-item-written`, in every part | none | the same | yes |
| `carried-lost`: histories, and of them with the ledger lost by hand | 305 and 305, in nineteen parts | the same | yes |
| beyond their own ideal, by class | only §639 rows 1 to 4, decision 9 and the start's accepted class (`measured-started-again` 9) | the same | yes |
| wider than the store with no compaction outside the ledger's loss (answer 4) | 3: `chain-two-lines` #197613, `compact-two` #72855, `compact-long` #7831 | the same | yes |
| `carried-*`: cells; beyond their own ideal or wider than the store with no compaction | 200 each; 0 | the same | yes |
| `hand-3`, `hand-6`: cells; writes that compacted first; held to the store with no compaction | 152 and 152; 82 and 39; 112 | the same | yes |
| histories with a write that compacted for its items alone: `items-two` full, kept, any | 13,598, 13,585, 15,331 of 200,000 | the same | yes |
| the same: `items-seeded` full, kept, any | 18,892, 3,908, 19,223 of 200,000 | the same | yes |
| the same: `chain-two` full, kept, any | 6,159, 6,159, 6,191 of 200,000 | the same | yes |
| the same with the names' line at 2: `compact-two`, `compact-seeded`, `exhaustive-4` | 1,264, 2,854, 1,422 of 2,560,000 | the same | yes |
| `items-exhaustive-4`: histories with a write that compacted, all for their items | 47,840 of 2,560,000 | the same | yes |
| every deletion record cleared beside a compaction, wider with the ledger than without | 0 in every part | the same | yes |
| `fires`, the writes that compacted for their items in 60, full, kept, any: kept items below the line | 18, 2, 20 | the same | yes |
| the same: kept items past the ceiling (line 3, ceiling 6) | 20, 0, 20 | the same | yes |
| the same: kept items past the line, below the ceiling (line 30, ceiling 60) | 1 (moving 16 statements), 0, 20 | the same | yes |
| `earlier`: the parts with the switch unset, the same as their records | 10 of 10 | the same | yes |

### Not run in this configuration

- The items trigger on files (`probe\auto.py cells` and `merge`, the bridge), at the plugin's real
  ceilings, and in a window; the product.

## The versions' lists trimmed

Added on 2026-11-30 for `papers\ground\measured-trimmed-lists.md`. The compaction's plan, 2.4 and
4.4: the ledger names every version a write of the plugin's own replaced, a write composes a
version's `after` less what a ledger in force names, a deletion record under the tag of `version`
that a ledger names is answered, and a version present that a ledger names is out of force; nothing
is rewritten at a compaction. Measured on the model as the product on `master` builds it: the
ledger, the statements carried with the record staying, and the compaction at the plugin's own
write. `run.ps1 -Trim` runs it; its record is `recorded-trim\`, with the family file of the vectors
in `recorded-trim\vectors\`.

### What it runs

`run.ps1 -Trim` runs these parts, each into `out\trim\<part>.txt`, held to `recorded-trim\` by
`compare.py --trim`; after them `compare_trim.py earlier` holds each part named `earlier-` to its
record in `earlier.txt`, `compare_trim.py print` writes the files `vectors.py --trim` prints into
`out\trim\vectors\`, with `vectors-print.txt`, and `compare_trim.py vectors` holds every file held
today to its record and to `tests\Shared` at `20429a1d`, and checks the family file, in
`vectors-compare.txt`.

| Part | What it is |
| --- | --- |
| `hand` | `model\trim_runs.py hand 400`: L1, L2, L2s, L2e, L2d, L3, L4, L4l and L4h over two copies, each step in the three worlds (trim, untrimmed, plain), with what the step flags, then every merge both ways by Synchronize, Overwrite if newer, KeePassXC and Create new IDs and a pairing |
| `search-<c>-<n>` | `model\trim_runs.py search`: `measured-lost-settled`'s alphabets `two`, `three`, `zero`, `hand` and `long` over two and three copies, with the compaction's acts and the compaction at the plugin's own write at the line of 2 names, 20,000 histories each |
| `control-<c>-<n>` | the same for `hand` and `long`, with `crdt_model.TRIM_SEAL refuse` |
| `bridge-hand`, `bridge-three` | `model\trim_runs.py bridge`: 2,000 histories each, trimmed and untrimmed, every file the Encoder writes read by read.py and held to the model's fold |
| `design-2`, `design-3` | `model\auto_runs.py search` with `TRIM` and `AUTO_ITEMS` 3 set: the design's twelve configurations over two and three files, the names' line at 2 |
| `cells` | `probe\trim.py cells`: L1 to L4 on real files, L1 with 20 edits and renewals, in each world, every merge both ways by KeePassLib's five methods and four `keepassxc-cli` releases, then a pairing |
| `growth-trim`, `growth-untrimmed` | `probe\trim.py growth`: the growth run of `b-growth` with a compaction every 500 writes to 10,000 writes |
| `big` | `probe\trim.py big`: 2,000 and 9,000 versions naming 400,000 and 360,000 renewals, before and after a compaction and after the renewal that trims them, and the same renewal untrimmed |
| `earlier-<part>` | with `TRIM` unset: `lost_runs.py hand`, `compact_runs.py hand`, `auto_runs.py hand 3` and `bridge`, `carry_runs.py hand` and `d3` |

**What a step is held to** (`trim_runs.py`): every copy, by what it serves, to the store with no
compaction (`wider-than-no-compaction` where the widening is the trimmed lists' own, the untrimmed
world not serving the same beyond it; `info:wider-than-no-compaction-as-untrimmed` otherwise), to
the untrimmed world, to the exact reading of its own file, to an unanswered deletion record of a
summary entry or a ledger while it serves; a press of Compact store to the reading before it; a
widening of its own to its own ideal (`beyond-own-ideal`); and a seal over a lost ledger counted
with the deletion records it took and the objects that refused before and after it. A history is
counted by whether it deletes or edits a ledger by hand and whether it seals over it.

### The command

From the branch root, in Windows PowerShell 5.1, under an ordinary user token, with `PSModulePath`
removed when started from PowerShell 7:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File spikes\storage\probes\store-as-a-whole\run.ps1 -Trim -Parallel 4
uv run --no-project python -I -X utf8 spikes\storage\probes\store-as-a-whole\compare.py --trim
```

A run of every part empties `out\trim\` and the databases `work\tr-*`. The model parts draw on four
processes of their own. Nothing shows a window.

**How long**, in seconds, four parts at once on twelve logical processors:

| Part | Run 1 | Run 2 |
| --- | --- | --- |
| `design-3`, `design-2` | 1,192, 1,097 | 1,570, 1,395 |
| `growth-untrimmed`, `growth-trim` | 1,263, 1,108 | 1,253, 1,108 |
| `hand` | 571 | 576 |
| `big` | 220 | 220 |
| `search-long-3`, `-long-2`, `-three-3`, `-three-2` | 211, 166, 141, 120 | 176, 140, 135, 105 |
| `search-hand-3`, `-two-3`, `-zero-3`, `-two-2`, `-zero-2`, `-hand-2` | 100, 95, 90, 80, 80, 75 | 100, 100, 91, 85, 70, 80 |
| `control-long-3`, `-long-2`, `-hand-3`, `-hand-2` | 171, 155, 105, 90 | 196, 145, 105, 85 |
| `cells` | 95 | 100 |
| `bridge-hand`, `bridge-three` | 10, 15 | 15, 15 |
| every part named `earlier-` | 5 to 10 | 5 to 10 |

The whole of run 2 took 2,184 seconds.

**How the runs were made.** A first start of every model part, before the record, classed every
widened history with the ledger lost by hand as a single class; the classing was split into the
trimmed lists' own widening and the compaction as built, the seal's control was added, and its
outputs were not kept. Run 1 was `run.ps1 -Trim -Parallel 4` with every part; L2d was added to the
hand sequences before its parts `hand`, `cells` and the vectors started. Its `design-2` and
`design-3` classed a failed convergence as the trimmed lists' own, the replay with the lists
untrimmed having taken neither the mode that holds that property nor every copy of the seeded start;
both were mended and the two parts run again with `-Parts`, `design-3` twice, and those outputs are
the record's. Run 1's outputs, but the empty `.err` files and `times.txt`, are `recorded-trim\`. Run
2 was the same command with every part.

**Compared.** Every output of run 2 is the same as `recorded-trim\` line for line, with the masks of
"Running it": 32 files, `earlier.txt` and the two listings of the vectors among them, and the 14
files of vectors printed into `out\trim\vectors\` the same bytes as run 1's but the line ends
(`compare.py --trim`). The record keeps `StoreTrimVectors.json` alone, every other file being the
same bytes as the records named in `vectors-compare.txt` and as `tests\Shared` at `20429a1d`.

| Figure | Run 1 | Run 2 | Reproduced |
| --- | --- | --- | --- |
| searches, 280,000 histories: wider than the store with no compaction by the trimmed lists' own widening with no ledger by hand; wider than the exact reading; an unanswered deletion record served; a compaction changing an answer; beyond its own ideal | 0; 0; 0; 0; 0 | the same | yes |
| the same, with a ledger by hand: unsealed; sealed over (`two`, `three`, `zero`, `hand`, `long`, two and three copies) | 7; 19 | the same | yes |
| seals over a lost ledger taking versions | 27 | the same | yes |
| the control: histories widened after a seal in `hand` and `long` | 0 | the same | yes |
| `hand`: L1's newest versions name, trimmed and untrimmed | 1; 401 and 402 | the same | yes |
| `hand`: L2's seal, deletion records taken, objects refusing before and after; every object as before | 2,402; 4 and 0; yes | the same | yes |
| `hand`: cells flagged, L2d; narrower, L2s; equal, the others | 8; 8; 56 | the same | yes |
| `cells` on files: L2d wider; L2s narrower; every other cell equal; file and model disagree | 17; 17; 128; 1 step | the same | yes |
| `design-2`, `design-3`: classes, each also failing with the lists untrimmed | as `recorded-items\search-2.txt` and `search-3.txt` | the same | yes |
| bridges: steps compared trimmed and untrimmed; differing | 24,662 and 24,648; 0 | the same | yes |
| `growth`: after 10,000 writes the longest version, trimmed and untrimmed | 23 and 332 | the same | yes |
| `big`: versions' and items' strings after the renewal that trims them, 2,000 and 9,000 versions | 864,565 and 3,888,565 bytes | the same | yes |
| vectors: files held today the same as the records and `tests\Shared` at `20429a1d`; added | 13 of 13; `StoreTrimVectors.json`, 9 sequences | the same | yes |
| `earlier`: the parts with `TRIM` unset, the same as their records | 6 of 6 | the same | yes |

### What was added for it

Each line added or changed carries "ADDED (trimmed lists)".

- `crdt_model.py`: `TRIM` and `TRIM_SEAL`; in `fold`, the ledgers' names read for versions and the
  versions they name out of force; `act` split into `act` and `act_one`, `trim_names`, and `mk`
  composing a version's `after` less them; `judge_dels` taking those names; `version_names`,
  `taken_of`, `write_ledger`'s `taken`; `ledger_names`, `compact_gives`, `seal_write` and `pick`
  under `TRIM`; in `run`, the seal over a lost ledger counted (`info:trim-seal-took`).
- `read.py`: `TRIM`; the ledgers' names in `deadall` and in `judged`, a version a ledger names out
  of force, the seal's row counts and `versionAfter`.
- `model\trim_runs.py`, `probe\trim.py`, `compare_trim.py`: new.
- `auto_runs.py`: `TRIM` from the environment and `trim_kind`. `vectors.py`: `--trim`, `--trimmed`
  and `trim_vectors`. `run.ps1`: `-Trim`. `compare.py`: `--trim`.

### Defects and limits of this configuration

Reported, not fixed.

- **The model holds no ceiling and no clock of the product's**: the gain is measured in sizes, and
  read.py's times are Python's under the parts that run beside it.
- **The oracle's `taken`** is the model's own bookkeeping, written to no file, so the bridge holds
  read.py to the model's reading of a copy and never to its ideal.
- **The seal's control** ran on `hand` and `long` alone, in the model alone.
- **On files** L1 holds 20 edits and renewals where the model holds 400, and KeePassXC within a
  sequence is 2.8.0.

### Not run in this configuration

- The product, a window, three copies on files, a phone and the slow key derivation.

## The seal writing the refusals

Added on 2026-11-30 for `papers\ground\measured-trimmed-lists.md`, section 14. The versions'
lists trimmed as in "The versions' lists trimmed", with Seal again over a lost ledger writing a
refusal for every object refusing for a lost version (`crdt_model.TRIM_SEAL` and `read.TRIM_SEAL`
`refuse`, the control of that configuration) in every part. `run.ps1 -TrimRefuse` runs it; its
record is `recorded-trim-refuse\`. Nothing here changes what the earlier configurations print: with
the form unset every addition is off, which the parts named `earlier-trim-` hold.

### What it runs

`run.ps1 -TrimRefuse` runs these parts, each into `out\trim-refuse\<part>.txt`, held to
`recorded-trim-refuse\` by `compare.py --trim-refuse`; after them `compare_trim_refuse.py earlier`
holds each part named `earlier-trim-` to its record in `recorded-trim\` (`earlier.txt`), `control`
holds the searches of `hand` and `long` to the control parts of the same seeds (`control.txt`), and
`take` sets every search beside the search of the same seed with the seal taking the records
(`against-take.txt`). ADDED (refusing seal's vectors): then `print` writes the files `vectors.py
--trim --refuse` prints into `out\trim-refuse\vectors\` (`vectors-print.txt`), `vectors` holds every
file but `StoreTrimVectors.json` to its record and to `tests\Shared` at `20429a1d`, and
`StoreTrimVectors.json` to the same file in `recorded-trim\vectors\` (`vectors-compare.txt`); and
`print-trimmed-writes` writes the files `vectors.py --trim --refuse --trim-writes` prints, every
vector with the lists trimmed and the seal writing the refusals, into `out\trim-refuse\trimmed-writes\`
(`trimmed-writes-print.txt`), which `trimmed-writes` holds to `tests\Shared` at `20429a1d` sequence
for sequence (`trimmed-writes-compare.txt`).

| Part | What it is |
| --- | --- |
| `hand` | `model\trim_runs.py hand 400 refuse`: the sequences of `-Trim`'s `hand`, and L2, L2s, L2e and L2d once more with a plus, every object the seal left granting nothing set again by one act each to its value just before the ledger went; each seal counted beside the untrimmed world and the seal taking the records |
| `search-<c>-<n>` | `model\trim_runs.py search ... refuse`: `-Trim`'s searches with their seeds, and `handw` (`hand`'s alphabet with Compact store, the ledger lost by hand and Seal again placed in every history at a copy) with seeds 826 and 836, 20,000 histories each; every seal over a lost ledger counted and set again on clones, every history failing a property shrunk and classed, the ledger by hand included |
| `bridge-hand`, `bridge-three` | `model\trim_runs.py bridge ... refuse`: `-Trim`'s bridges, read.py with the seal's row in this form |
| `design-2`, `design-3` | `model\auto_runs.py search` with `TRIM`, `TRIM_SEAL` `refuse` and `AUTO_ITEMS` 3 |
| `cells` | `probe\trim.py cells 20 - refuse`: every sequence of `hand` on real files, the four set again among them, with read.py's read of each file before its seal |
| `earlier-trim-<part>` | `-Trim`'s `search-long-2`, `search-zero-2`, `cells` and `bridge-hand` with the seal taking the records |

**What a step is held to** is `-Trim`'s, and besides: a seal over a lost ledger counted with the
objects that refused before it and grant nothing after it, the untrimmed world's at the same seal,
and the same seal taking the records played on a clone; every object it left granting nothing that
granted in the copy's reading just before its ledger was first told lost set again on clones of the
three worlds, then held to the store with no compaction and the untrimmed world; and a history
failing a property with the ledger by hand classed by `stopped_class`: every act on rules that the
trim world refused and the store with no compaction made left out of every world, the history
holding then or not.

### The command

From the branch root, in Windows PowerShell 5.1, under an ordinary user token, with `PSModulePath`
removed when started from PowerShell 7:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File spikes\storage\probes\store-as-a-whole\run.ps1 -TrimRefuse -Parallel 2
uv run --no-project python -I -X utf8 spikes\storage\probes\store-as-a-whole\compare.py --trim-refuse
```

A run of every part empties `out\trim-refuse\` and the databases `work\trr-*`; the parts named
`earlier-trim-` write `work\tr-*` as `-Trim` does. The model parts draw on four processes of their
own. Nothing shows a window.

**How long**, in seconds, two parts at once on twelve logical processors, beside another
measurement's runs:

| Part | Run 1 | Run 2 |
| --- | --- | --- |
| `design-3`, `design-2` | 1,328, 1,163 | 1,258, 1,097 |
| `hand` | 1,168 | 1,147 |
| `cells`, `earlier-trim-cells` | 125, 85 | 125, 85 |
| `search-long-3`, `-long-2`, `-handw-3`, `-handw-2` | 115, 90, 90, 70 | 110, 90, 90, 70 |
| `search-three-3`, `-three-2`, `-hand-3`, `-hand-2`, `-two-3`, `-two-2`, `-zero-3`, `-zero-2` | 85, 70, 70, 55, 70, 60, 65, 50 | 85, 65, 65, 50, 70, 60, 60, 50 |
| `earlier-trim-search-long-2`, `-search-zero-2` | 90, 50 | 90, 55 |
| `bridge-hand`, `bridge-three`, `earlier-trim-bridge-hand` | 15, 15, 10 | 10, 15, 10 |

Run 1 took from 17:33 to 18:15; run 2 from 18:16 to 18:56.

**How the runs were made.** A first start of run 1 stopped at once: started from PowerShell 7 with
`PSModulePath` kept, KeePass's signature check found no `Get-AuthenticodeSignature`; nothing of it
was kept. Run 1 was `run.ps1 -TrimRefuse -Parallel 2` with every part; its outputs, but the empty
`.err` files and `times.txt`, are `recorded-trim-refuse\`. Run 2 was the same command with every
part.

**Compared.** Every output of run 2 is the same as `recorded-trim-refuse\` line for line, with the
masks of "Running it": 25 files, `earlier.txt`, `control.txt` and `against-take.txt` among them
(`compare.py --trim-refuse`).

| Figure | Run 1 | Run 2 | Reproduced |
| --- | --- | --- | --- |
| searches, 240,000 histories: sealed over a lost ledger and wider than the store with no compaction, the seal taking the records against refusing (`against-take.txt`) | 19 against 0 in the searches both forms ran | the same | yes |
| every history wider than the store with no compaction, classed: a write the stopped store refused; `measured-carry` 8's exception with no ledger by hand; other | 20; 1; 0 | the same | yes |
| beyond its own ideal, wider than the exact reading, an unanswered deletion record served, a compaction changing an answer | 0 | the same | yes |
| refusing seals; objects granting nothing after them; the untrimmed world at the same seals; the seal taking the records; set again, still granting nothing, wider after | 1,622; 2,688; 2,336; 168; 1,060, 0, 0 | the same | yes |
| `control.txt`: the searches of `hand` and `long` against the control parts of `-Trim` | 4 of 4 the same | the same | yes |
| `hand`: L2, L2s, L2e, L2d objects granting nothing after the seal; set again, the acts; then every object as just before the ledger went, or as untrimmed where a version was lost by hand | 4, 4, 4, 4; 4, 4, 4, 2; yes | the same | yes |
| `cells`: L2, L2s, L2e, L2d narrower; the four set again equal and narrower; wider; file and model disagree | 17 each; 11 and 7 each; 0; 1 step | the same | yes |
| `design-2`, `design-3`: classes and counts against `recorded-trim\` | the same but the header and J's seal | the same | yes |
| bridges: steps compared trimmed and untrimmed; differing | 12,196 and 12,186, 12,466 and 12,462; 0 | the same | yes |
| `earlier.txt`: the parts with the seal taking the records against `recorded-trim\` | 4 of 4 the same | the same | yes |

### What was added for it

Each line added or changed carries "ADDED (refusing seal)".

- `crdt_model.py`: in `run`, a seal over a lost ledger in this form counted
  (`info:trim-seal-refused`). `read.py`: `TRIM_SEAL`, the seal's row taking no deletion record of a
  version in this form. `auto_runs.py`: `TRIM_SEAL` from the environment.
- `model\trim_runs.py`: the seal's form for `hand`, `search` and `bridge`; `Play.refused`,
  `Play.seal_taking`, the reading before a ledger is told lost; `set_again_ops`, `set_again_of` and
  the sequences with a plus; `stopped_class`; the alphabet `handw`. `probe\trim.py`: the seal's form
  for `cells`, the sequences with a plus and read.py's read before each seal (`dialog_line`).
- `run.ps1`: `-TrimRefuse`. `compare.py`: `--trim-refuse`. `compare_trim_refuse.py`: new.

### The vectors in this form

Added on 2026-11-30, after the maintainer's answer 17 took this form for the product. Each line
added or changed carries "ADDED (refusing seal's vectors)".

- `vectors.py`: `--refuse` beside `--trim` makes `StoreTrimVectors.json` with
  `crdt_model.TRIM_SEAL` and `read.TRIM_SEAL` `refuse`, its `about` naming that form, and with L2,
  L2s, L2e and L2d once more with a plus as `hand` plays them (`trim_runs.hand_sequences` with the
  seal's form); `--trim-writes` beside `--trim --refuse` makes every vector with the lists trimmed and
  the seal writing the refusals, the seal family's `about` then naming that form.
- `model\trim_runs.py`: `hand_sequences_of` words what L2d's seal does by the seal's form; the form
  taking the records prints as before.
- `compare_trim_refuse.py`: `print`, `vectors`, `print-trimmed-writes` and `trimmed-writes`, as
  "What it runs" has them. `run.ps1 -TrimRefuse`: those four after the comparisons.

**Run** on 2026-11-30 as the four steps of a whole run, alone, under an ordinary user token, each
twice with the same outputs; `hand` and `cells` were run again with `-Parts hand,cells` for L2d's
words. **Compared**: `hand.txt` and `cells.txt` the same as the record but L2d's line, in each;
`StoreTrimVectors.json` the same bytes in both prints, 13 sequences, 8,867,108 bytes; with the seal
taking the records (`recorded-trim\vectors\`), every sequence with no seal over a lost ledger the
same step for step, L2, L2d and L2e differing before their seal only in the seal's rows of `losses`
and in what the seal would take, and the four sequences with a plus the same as the sequences they
repeat up to those sequences' merges; no deletion record of a version taken as the plugin's own;
every sequence ending whole; every other file of the print the same bytes as its record and as
`tests\Shared` at `20429a1d` but the line ends, 13 of 13 (`vectors-compare.txt`). **Every vector
with the lists trimmed** (`trimmed-writes-compare.txt`): every file the same as `tests\Shared` at
`20429a1d` sequence for sequence, but the members reading with the lists trimmed adds
(`versionAfter`, and in the seal's row `versionsTakenAsOwn` and `objectsRefusing`), except
`StoreWriteSealVectors.json`, where R3, R10, R12, R14, R16, R18, R19 and R20 differ from their
first Seal again on: the seal's ledger names the versions as well. The record keeps
`StoreTrimVectors.json` and that `StoreWriteSealVectors.json` in `recorded-trim-refuse\vectors\`,
the files the product reads in this form.

### Defects and limits of this configuration

Reported, not fixed.

- **L2d's description** in `hand.txt` and `cells.txt` kept the words of `-Trim` ("the seal takes
  the lost narrowing as the plugin's own"), which the refusing seal does not do; fixed with the
  vectors, the two files printed again.
- **The values set again** are those of the copy just before its ledger was first told lost; an
  operator choosing others is not played.
- **`beyond-own-ideal`** is held where a copy is wider than the store with no compaction by the
  trimmed lists' own widening, as in `-Trim`.
- **`handw`** places its three acts at random positions: a history may lose the ledger before any
  version was trimmed, and then counts no refusing seal.

### Not run in this configuration

- The product, a window, three copies on files, a phone and the slow key derivation.

## The deletion records pruned by the ledger

Added on 2026-11-30 for `papers\ground\measured-pruned-deletions.md`. The store of "The seal writing
the refusals" with, at every compaction, once its write stands, every deletion record of a summary
entry or a version that a ledger in force names removed (`crdt_model.PRUNE`), and no deletion
record written for a name a ledger holds, as the product's `StoreWrite` writes. `run.ps1 -Prune`
runs it; its record is `recorded-prune\`. Nothing here changes what the earlier configurations
print: with the switch unset every addition is off, which the parts named `earlier-` hold.

### What it runs

`run.ps1 -Prune` runs these parts, each into `out\prune\<part>.txt`, held to `recorded-prune\` by
`compare.py --prune`; after them `compare_prune.py earlier` holds each part named `earlier-` to its
record (`earlier.txt`) and `compare_prune.py design` sets `design-2` and `design-3` beside
`recorded-trim-refuse\` per start and configuration (`against-unpruned.txt`).

| Part | What it is |
| --- | --- |
| `hand` | `model\prune_runs.py hand 200`: P1 to P7 over two copies in three worlds (prune, trim, plain), each step held, then every merge both ways by Synchronize, Overwrite if newer, KeePassXC and Create new IDs and a pairing |
| `search-<c>-<n>` | `model\prune_runs.py search`: the alphabets `two`, `three`, `zero`, `hand`, `long` and `handw` of `-TrimRefuse` with its seeds, over two and three copies, 20,000 histories each, the line at 2 names |
| `control-<c>-<n>` | the same for `hand` and `long` in the form `held`: the prune world writing no deletion record for a name a ledger holds and removing nothing (`crdt_model.HELD_NO_RECORD`) |
| `bridge-hand`, `bridge-three` | `model\prune_runs.py bridge`: 2,000 histories each in the prune world, every file the Encoder writes read by read.py and held to the model's fold, the deletion records and those a ledger answers among it |
| `design-2`, `design-3` | `model\auto_runs.py search` with `TRIM`, `TRIM_SEAL` `refuse`, `AUTO_ITEMS` 3 and `PRUNE` set |
| `records` | `probe\prune.py records`: what each merge program does with KeePass's deletion records, both ways |
| `cells` | `probe\prune.py cells 20`: P1 to P7 on real files in the three worlds, every merge both ways by KeePassLib's five methods and four `keepassxc-cli` releases, then a pairing |
| `growth-prune`, `growth-trim` | `probe\prune.py growth`: the growth run of `b-growth` with a compaction every 500 writes to 10,000 writes, the store before and after the compaction at each mark |
| `big` | `probe\prune.py big`: the shapes of STORE.md 643 written into real files by KeePassLib, pruned and kept |
| `earlier-<part>` | with `PRUNE` unset: `-TrimRefuse`'s `search-long-2`, `search-handw-2`, `bridge-hand` and `cells`, `-Trim`'s `earlier-compaction-hand` and `earlier-auto-hand-3` |

**What a step is held to** (`prune_runs.py`): every copy, by what it serves, to the store with no
compaction (`wider-than-no-compaction` where the widening is the pruning's own, the trim world not
wider the same way, with whether it is beyond the copy's own ideal;
`info:served-where-no-compaction-stops` where the store with no compaction stops and the copy is
within its own ideal; `info:wider-than-no-compaction-as-unpruned` otherwise), to its own ideal at
every step (`beyond-own-ideal` where the trim world is not beyond it), to the trim world, to the
exact reading of its own file, to an unanswered deletion record of a summary entry or a ledger
while it serves, and a press of Compact store to the reading before it. Every ledger told lost and
every seal over it is counted with the objects refusing in the prune and the trim world. A failing
history is shrunk and classed: played again with the pruning off where the trim world holds the
same property, and with every write the stopped store refused and the store with no compaction made
left out.

### The command

From the branch root, in Windows PowerShell 5.1, under an ordinary user token, with `PSModulePath`
removed when started from PowerShell 7:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File spikes\storage\probes\store-as-a-whole\run.ps1 -Prune -Parallel 2
uv run --no-project python -I -X utf8 spikes\storage\probes\store-as-a-whole\compare.py --prune
```

A run of every part empties `out\prune\` and the databases `work\pr-*` and `work\trr-*`. The model
parts draw on four processes of their own. Nothing shows a window.

**How long**, in seconds, two parts at once on twelve logical processors:

| Part | Run 1 | Run 2 |
| --- | --- | --- |
| `design-3`, `design-2` | 1,248, 1,078 | 1,198, 1,027 |
| `hand` | 1,347 | 1,352 |
| `growth-trim`, `growth-prune` | 1,017, 521 | 1,007, 521 |
| `big` | 290 | 296 |
| `cells`, `earlier-cells` | 160, 125 | 171, 130 |
| `search-long-3`, `-long-2`, `-handw-3`, `-handw-2` | 125, 105, 105, 85 | 125, 105, 105, 85 |
| `search-three-3`, `-three-2`, `-hand-3`, `-hand-2`, `-two-3`, `-two-2`, `-zero-3`, `-zero-2` | 100, 80, 80, 60, 80, 65, 75, 60 | 100, 80, 80, 60, 85, 65, 70, 60 |
| `control-long-3`, `-long-2`, `-hand-3`, `-hand-2` | 125, 105, 75, 60 | 130, 105, 80, 60 |
| `earlier-search-long-2`, `-search-handw-2` | 90, 70 | 95, 75 |
| `bridge-hand`, `bridge-three`, `earlier-bridge-hand`, `records`, `earlier-compaction-hand`, `earlier-auto-hand-3` | 10, 10, 15, 5, 5, 5 | 10, 10, 15, 5, 5, 5 |

Run 1 took from 22:41 to 23:44; run 2 from 23:44 to 00:46.

**How the runs were made.** A first run of every part found the history beyond its own ideal and
classed every widening of the pruning's own alike; `big` failed on an entry KeePassLib writes into a
new file outside the store. The classing was split (served where the store with no compaction
stops, a write the stopped store refused), P7 and P7k were added to `hand` and `cells`, `big`
describes the store's entries alone, and `compare_prune.py design` compares counts per
configuration; that run's outputs were not kept. Run 1 was `run.ps1 -Prune -Parallel 2` with every
part; its outputs, but the empty `.err` files and `times.txt`, are `recorded-prune\`. Run 2 was the
same command with every part.

**Compared.** Every output of run 2 is the same as `recorded-prune` line for line, with the masks
of "Running it" and a file's bytes masked: 34 files, `earlier.txt` and `against-unpruned.txt`
among them (`compare.py --prune`).

| Figure | Run 1 | Run 2 | Reproduced |
| --- | --- | --- | --- |
| searches, 240,000 histories: histories wider by the pruning's own: beyond its own ideal; within it, a loss told by nothing; a write the stopped store refused | 1; 10; 11 | the same | yes |
| served where the store with no compaction stops, the pruning's own, within its own ideal | 3 | the same | yes |
| wider than the exact reading, an unanswered deletion record served, a compaction changing an answer | 0 | the same | yes |
| objects refusing as a ledger is told lost, pruned and unpruned; granting nothing after a seal over a lost ledger | 4,895 and 5,783; 2,412 and 2,688 | the same | yes |
| `control-<c>-<n>`: failing properties; readings that differ from the trim world | 0; 1 history | the same | yes |
| `hand`: P7 beyond its own ideal in cells; other sequences wider than the store with no compaction by the pruning's own | 3 into copy 0, 1 into copy 1; 0 | the same | yes |
| `cells`: P7 wider than no compaction, 8 of them the replaced version back; file and model disagree | 17; 0 steps | the same | yes |
| `records`: KeePassXC carries a deletion record; applies its target's own | no; no | the same | yes |
| `design-2`, `design-3`: classes of the pruning's own | 0 | the same | yes |
| bridges: steps compared; differing | 12,194 and 12,464; 0 | the same | yes |
| `growth`: deletion records after 10,000 writes and a compaction, pruned and kept | 1,621 and 19,848 | the same | yes |
| `big`: deletion records after the renewal that trims them, 2,000 and 9,000 versions, pruned and kept | 2,001 and 402,003; 9,001 and 369,003 | the same | yes |
| `earlier.txt`: the parts with `PRUNE` unset against their records | 6 of 6 the same | the same | yes |

### What was added for it

Each line added or changed carries "ADDED (pruned deletions)".

- `crdt_model.py`: `PRUNE`, `PRUNE_KINDS` and `HELD_NO_RECORD`; `prunable` and `prune_dels`, called
  once the write of `compact_write`, `compact_with` and `auto_write` stands; `write_head` writing no
  deletion record for a name a ledger in force holds under either switch; `key_guard` putting the
  count back with the write.
- `read.py`: `PRUNE`, the ledger row's `deletions` and `answered`. `auto_runs.py`: `PRUNE` from the
  environment and `prune_kind`. `Store.cs`: the patch line `P`, and the deletion records found by
  identifier. `bridge.py`: the line `P` for a deletion record a gate write removed.
- `model\prune_runs.py`, `probe\prune.py`, `compare_prune.py`: new. `run.ps1`: `-Prune`.
  `compare.py`: `--prune`, and a file's bytes with thousands separated masked.

### Defects and limits of this configuration

Reported, not fixed.

- **The model wrote deletion records the product does not**: a deletion record for every name in
  `after` of a version in force that the copy does not hold, a ledger's names among them, at every
  write. The prune world and the control follow the product; the trim world, as recorded before,
  does not, which changes one reading of the control (`measured-pruned-deletions` 7).
- **The file's bytes** vary by some bytes from save to save and are masked in the comparison.
- **Three copies on files**, the hand sequences with values other than those played, and a
  deletion record landing under an open dialog were not run.

### Not run in this configuration

- The product, a window, a phone and the slow key derivation.

## A store kept among several

Added on 2026-12-01 for `papers\ground\measured-kept-store.md`. The choice of `STORE.md` §649 that
ends a split store, as the store chooser's plan (sections 2 and 4) designs it with the maintainer's
answers of 2026-12-01: under the key kept, a keep record naming each other key found, every keep
record read under any key found in `after`, and a summary entry restating them; nothing deleted;
offered for any key found where more than one key is found (answer 1), and kept where the store
under the key read alone is whole and of the plugin's format or stopped by a keep record no summary
entry restates alone (answer 2). `run.ps1 -Keeps` runs it; its record is `recorded-keeps\`. Nothing
here changes what the earlier configurations print: with `crdt_model.KEEPS` off every addition is
off, which the parts named `earlier-` hold.

### What it runs

`run.ps1 -Keeps` runs these parts, each into `out\keeps\<part>.txt`, held to `recorded-keeps\` by
`compare.py --keeps`; after them `compare_keeps.py earlier` holds each part named `earlier-` to its
record (`earlier.txt`), `compare_keeps.py print` writes every file `vectors.py --keeps` prints into
`out\keeps\vectors\` (`vectors-print.txt`), and `compare_keeps.py vectors` holds them to
`tests\Shared` at `d8df076f`, origin/master as this was measured (`vectors-compare.txt`). The record
keeps the three files of vectors that differ from what the product holds.

| Part | What it is |
| --- | --- |
| `cells` | `probe\keep.py cells`: K1 to K15 but K10 and K11, with K3e, K5b, K12c, K1d and K6d, on real files, every merge both ways by KeePassLib's five methods and four `keepassxc-cli` releases, then the acts that follow, each held to its own ideal |
| `together` | `probe\keep.py together`: K11, a keep and an act in a single write against the two apart |
| `room` | `probe\keep.py room`: K10, the kept store at the ceilings of its names and items, in the configuration of the compaction with the compaction at the plugin's own write |
| `dialog` | `probe\keep.py dialog`: what the chooser's list shows of every key found, read.py under each key alone held to the model |
| `random` | `probe\keep.py random 300 87`: random histories of starts, keeps, deletions by hand, files from outside and merges on files |
| `model-hand` | `model\keep_runs.py hand`: the sequences of `cells` in the model, Create new IDs among the merges, and K11 |
| `laws` | `model\keep_runs.py laws 20000 7`: the marking with a sixteenth hand set, and the law of a keep over random sets |
| `exhaustive-4`, `exhaustive-4-noauth`, `exhaustive-5` | `model\keep_runs.py exhaustive`: `-Starts`' alphabets with a keep of the first or the second key |
| `keeps-two`, `-three`, `-hand`, `-hand-noauth`, `-long` | `model\keep_runs.py keeps`: 200,000 random histories each, held as well to the same history with every keep left out |
| `search-2`, `search-3`, `search-noauth-2`, `search-noauth-3` | `model\keep_runs.py search` and `search-noauth`: the design's twelve configurations, `keepstore` in the alphabet |
| `bridge-two`, `bridge-hand` | `model\keep_runs.py bridge`: 2,000 random histories each, every file read by read.py and held to the model, and read.py under each key alone held to the model's fold under it |
| `earlier-<part>` | with `KEEPS` off: `-Starts`' `cells`, `model-hand`, `laws` and `bridge-hand`, `compact_runs.py hand`, `auto_runs.py hand 3` |

**The store.** The configuration of a store started again (`STARTS`, `START_STOPS`, `SEAL`, the
answers, the reading of lost versions), with `crdt_model.KEEPS` and `KEEP_LATER` on; `room` in the
configuration of the compaction (`LEDGER`, `AUTO`, `read.LEDGER`). The parts on files write every
act at once.

**What a history is held to.** `crdt_model.run`, with `keep-settles` beside its properties; in the
`keeps-` parts also `wider-than-no-keep`, the same history with every keep left out, compared until
the two histories part. A failing history is shrunk and classed by `keep_runs.kind_of`, which
replays it to tell a kept key lost from a store kept once a start's new key is lost.

### The command

From the branch root, in Windows PowerShell 5.1, under an ordinary user token, with `PSModulePath`
removed when started from PowerShell 7:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File spikes\storage\probes\store-as-a-whole\run.ps1 -Keeps -Parallel 4
uv run --no-project python -I -X utf8 spikes\storage\probes\store-as-a-whole\compare.py --keeps
```

A run of every part empties `out\keeps\` and the databases `work\kp-*`, `work\kc-*` and `work\sa-*`.
Each model part draws on four processes of its own. Nothing shows a window.

**How long**, in seconds, four parts at once on twelve logical processors:

| Part | Run 1 | Run 2 |
| --- | --- | --- |
| `exhaustive-5` | 3,037 | 2,957 |
| `keeps-long`, `keeps-three`, `keeps-two` | 918, 532, 411 | 938, 531, 406 |
| `exhaustive-4`, `exhaustive-4-noauth` | 471, 226 | 486, 236 |
| `keeps-hand-noauth`, `keeps-hand` | 296, 286 | 301, 281 |
| `search-3`, `search-noauth-3`, `search-noauth-2`, `search-2` | 150, 150 (run again), 130, 126 | 185, 191, 136, 130 |
| `cells`, `random`, `earlier-starts-cells`, `room` | 145, 96, 85, 25 | 151, 96, 80, 25 |
| `together`, `dialog`, `bridge-two`, `bridge-hand`, `model-hand`, `laws`, every other part named `earlier-` | 5 each | 5 each |

Run 1 took from 16:50 to 17:42, and its two parts run again to 17:45; run 2 from 17:45 to 18:35.

**How the runs were made.** A trial run of every part from 15:59 to 16:50, not kept, found a keep
whose summary entry deleted the last entry carrying its own key and the kept key's loss classed with
decision 9; the writer's guard (`keep_snap`, `keep_put_back`) and the replay that classes a history
(`losses_of`) were added. Run 1 was `run.ps1 -Keeps -Parallel 4` with every part; `search-3` and
`search-noauth-3` stopped in that replay, which took a history's copies from its merges alone, and
were run again with `-Parts` once it counted an import's; those outputs are the record's. Run 1's
outputs, but the empty `.err` files and `times.txt`, are `recorded-keeps\`. Run 2 was the same
command with every part.

**Compared.** Every output of run 2 is the same as `recorded-keeps\` line for line, with the masks
of "Running it": 30 files, `earlier.txt` and the two listings of the vectors among them, and the
three files of vectors printed into `out\keeps\vectors\` the same bytes as the record's but the line
ends (`compare.py --keeps`).

| Figure | Run 1 | Run 2 | Reproduced |
| --- | --- | --- | --- |
| `cells`: cells; beyond both copies (K1d); wider than the own ideal at the merge (K1d); flagged after it (K7, K9, K1d, K6d); steps where file and model disagree | 342; 7; 6; 46; 0 | the same | yes |
| `together`: entries but the summary entries and the reading, single write against apart | 4 of 4 the same | the same | yes |
| `room`: names' ceiling kept after a compaction first; items' ceiling stopped after the keep, Start store again applying | yes; yes | the same | yes |
| `dialog`: stores, keys; read.py under each key alone against the model | 9, 19; the same in every row | the same | yes |
| `random`: histories, steps; disagreements; keeps settling on the file; steps wider than the own ideal; merges held, beyond both copies | 300, 1,800; 0; 26 of 26; 2; 989, 9 | the same | yes |
| `model-hand`: cells; K11 the same apart | 152; 4 of 4 | the same | yes |
| `laws`: hand sets as stated; keeps settling, read.py differing; the control unsettled | 16 of 16; 52,661 of 52,661, 0; 31,314 in 9,371 sets | the same | yes |
| `exhaustive-5`, `exhaustive-4-noauth`: histories; failures | 7,962,624, 614,656; none | the same | yes |
| `exhaustive-4`: histories; the kept key lost; a store kept once the new key is lost; the classes of `-Starts` | 1,336,336; 10; 4 and 4; as `-Starts` with a keep in the alphabet | the same | yes |
| `keeps-two`, `-three`, `-long`, `-hand-noauth`: answer 1 | 3,472, 2,392, 5,788, 1,944 | the same | yes |
| `keeps-hand`: 6.2, 6.1, answer 1; `kept-other` in `keeps-hand` and `-hand-noauth` | 517, 58, 1,133; 4,926 and 8,406 | the same | yes |
| `search-2`: the kept key lost | 1 | the same | yes |
| bridges: steps compared; readings under a single key; differing | 20,786; 5,487; 0 | the same | yes |
| vectors: files held today the same; added | 12 of 12; 2 records, 8 stores, `StoreWriteKeepsVectors.json` 25 sequences | the same | yes |
| `earlier.txt`: the parts with `KEEPS` off against their records | 6 of 6 the same | the same | yes |

### What was added for it

Each line added or changed carries "ADDED (kept store)".

- `crdt_model.py`: `KEEPS`, `KEEP_LATER`, `KEEP_FORM`; `fold`'s `only` and `restated_kept`;
  `keys_of` and `fold` reading a key from outside that a keep chose as of the lineage in the oracle;
  the acts `keepstore` and `keepstore+`, `keep_key`, `keep_refusal`, `keepable`, `keep_write`,
  `keep_with`, `keep_snap`, `keep_put_back`; the other act `foreign`; `pick` of the newest
  authority; `keepstore` in the alphabet; `keep-settles` in `run`; `clone` carrying `adopted`,
  `last_kept` and `chosen`.
- `model_ext.py`: `LWorld.fold` passing a reading under a single key on.
- `read.py`: `read`'s `only`, and `keptAlone`. `bridge.py`: `keeps()`, and `foreign` written as a
  merge brings it.
- `vectors.py`: `--keeps`, `keep_vectors`, and the family Keeps.
- `model\keep_runs.py`, `probe\keep.py`, `compare_keeps.py`: new. `run.ps1`: `-Keeps`. `compare.py`:
  `--keeps`.

### Defects and limits of this configuration

Reported, not fixed.

- **A store from outside** is written into a copy of the database and merged from there, so a
  foreign root and store group are not run.
- **The model holds no ceiling**: K10 is played on files alone, and the model keeps where the file
  reads no room; the part reports what the product refuses.
- **The store with no keep** is compared only until the two histories part, an act applying in one
  alone, since the world names what it makes next.
- **The list's clients** are read.py's admitted clients under the key alone, which a stopped store
  serves none of.

### Not run in this configuration

- The product, the dialog and the tab in a window, a key past the ceiling on keys, the stop under a
  key a keep sets aside, a phone and the slow key derivation.

## A store kept among several, with the stop

Added on 2026-12-01 for `papers\ground\measured-kept-store.md` section 15, the maintainer's answer 5:
the keep of the section above writes, under each key it sets aside, a stop, a keep record naming the
key kept with an empty `after` that no summary entry under that key restates, as Start store again
writes under the key it leaves; the keep records under the key kept name every stop of the write in
`after`. `run.ps1 -KeepStops` runs it; its record is `recorded-keeps-stop\`. Nothing here changes
what the earlier configurations print: with `crdt_model.KEEP_STOPS` off every addition is off, which
the parts named `earlier-keeps-` hold and a run of `-Keeps` beside it held in full.

### What it runs

`run.ps1 -KeepStops` runs every part of `-Keeps` but those named `earlier-`, with the environment
variable `KEEP_STOPS` set, into `out\keeps-stop\<part>.txt`, held to `recorded-keeps-stop\` by
`compare.py --keeps-stop`, and three parts of its own:

| Part | What it is |
| --- | --- |
| `k1d` | `model\keep_runs.py k1d 4`: the shrunk history of the kept key lost (`measured-kept-store` 6.1) step by step without and with the stop; every history of the first run's class drawn again with no stop from `keeps-hand`, `exhaustive-4` and `search-2` and replayed with it, drawn and shrunk |
| `cost` | `model\keep_runs.py cost`: 2 to 32 keys kept without and with the stop, on files the Encoder writes and `read.py` reads; the kept key then lost; the second key kept later |
| `earlier-keeps-<part>` | with `KEEP_STOPS` off: the parts `cells`, `search-2`, `room`, `dialog`, `together`, `bridge-hand`, `model-hand` and `laws` of `-Keeps`, held to `recorded-keeps\` |

`cells` and `model-hand` add K1ds, K1dd and K4d; `laws` adds the law of a keep with the stop. After
the parts, `compare_keeps.py earlier-stop` holds each part named `earlier-keeps-` to its record
(`earlier.txt`), `compare_keeps.py print-stop` writes every file `vectors.py --keep-stops` prints
into `out\keeps-stop\vectors\` (`vectors-print.txt`), `compare_keeps.py vectors` holds them to
`tests\Shared` at `d8df076f` (`vectors-compare.txt`), and `compare_keeps.py first` holds the
families `kept,` and `kept:` and the family file of the keeps to `recorded-keeps\vectors\`
(`vectors-first.txt`).

### The command

From the branch root, in Windows PowerShell 5.1, under an ordinary user token, with `PSModulePath`
removed when started from PowerShell 7:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File spikes\storage\probes\store-as-a-whole\run.ps1 -KeepStops -Parallel 4
uv run --no-project python -I -X utf8 spikes\storage\probes\store-as-a-whole\compare.py --keeps-stop
```

A run of every part empties `out\keeps-stop\` and the databases `work\ks-*`, `work\kcs-*`,
`work\kp-*` and `work\kc-*`. Each model part draws on four processes of its own. Nothing shows a
window.

**How long**, in seconds, four parts at once on twelve logical processors:

| Part | Run 1 | Run 2 |
| --- | --- | --- |
| `exhaustive-5` | 3,078 | 3,094 |
| `keeps-long`, `keeps-three`, `keeps-two` | 922, 436, 426 | 933, 436, 416 |
| `k1d` | 837 | 837 |
| `exhaustive-4`, `exhaustive-4-noauth` | 496, 206 | 517, 211 |
| `keeps-hand-noauth`, `keeps-hand` | 336, 321 | 331, 316 |
| `search-noauth-3`, `search-3`, `search-2`, `search-noauth-2` | 211, 201, 156, 135 | 206, 191, 170, 136 |
| `cells`, `earlier-keeps-cells`, `earlier-keeps-search-2`, `random` | 146, 126, 116, 101 | 136, 126, 116, 106 |
| `room`, `earlier-keeps-room` | 25, 25 | 25, 25 |
| `dialog`, `earlier-keeps-dialog`, and each other part | 5 to 10 | 5 to 10 |

Run 1 took from 22:19 to 23:11; run 2 from 23:11 to 00:03 the next day.

**How the runs were made.** Two trial runs of every part, from 19:44 to 21:29, not kept, gave the
same outputs as each other in every part; they led to the law of a keep with the stop in `laws` and
to K1dd, the kept key and its stop both lost by hand, played once a probe found that class, which no
search draws. Between them and the record, `run.ps1 -Keeps` ran once more, from 21:29 to 22:19, and
every output was the same as `recorded-keeps\` line for line, the vectors the same bytes but the
line ends. Run 1 was `run.ps1 -KeepStops -Parallel 4` with every part; its outputs, but the empty
`.err` files and `times.txt`, are `recorded-keeps-stop\`. Run 2 was the same command.

**Compared.** Every output of run 2 is the same as `recorded-keeps-stop\` line for line, with the
masks of "Running it": 35 files, `earlier.txt` and the three listings of the vectors among them, and
the three files of vectors printed into `out\keeps-stop\vectors\` the same bytes as the record's but
the line ends (`compare.py --keeps-stop`).

| Figure | Run 1 | Run 2 | Reproduced |
| --- | --- | --- | --- |
| `k1d`: the first run's class found again with no stop (`keeps-hand`, `exhaustive-4`, `search-2`); replays with the stop failing a property of `crdt_model.run`; from `keeps-hand`, failing only answer 1 | 58 (43 histories), 10, 1; 0 of 128; 76 of 116 | the same | yes |
| `cells`: cells; beyond both copies (K1d, K1dd, K4d); wider than the own ideal at the merge (K1ds, K1dd); flagged after it (K6d, K7, K9, K1ds, K1dd); steps where file and model disagree | 396; 21; 12; 52; 0 | the same | yes |
| `model-hand`: K1d wider or serving under a key set aside; K11 the same apart | none; 4 of 4 | the same | yes |
| `laws`: the keep with the stop settling, read.py differing; the key kept lost, every key left standing holding a stop, one key left, several | 52,661 of 52,661, 0; 52,661, 8,476, 44,185 | the same | yes |
| `exhaustive-5`, `exhaustive-4-noauth`: failures | none | the same | yes |
| `exhaustive-4`: the kept key lost; every other class as `-Keeps` or fewer | none; yes | the same | yes |
| `keeps-hand`: the kept key lost; 6.2; answer 1 | none; 507; 1,179 | the same | yes |
| `keeps-two`, `-three`, `-long`, `-hand-noauth`: answer 1 | 3,472, 2,392, 5,788, 1,944 | the same | yes |
| `search-2`: the kept key lost; `search-3`, `search-noauth-2`, `-3` as `-Keeps` | none; yes | the same | yes |
| bridges: steps compared; readings under a single key; differing | 20,785; 5,487; 0 | the same | yes |
| `random`: steps; disagreements; keeps settling; steps wider than the own ideal; served under a key set aside | 1,801; 0; 26 of 26; 2; 0 | the same | yes |
| `cost`: with 32 keys, keep records, stops and the summary entry in characters without and with the stop; room under the key kept | 7,037, 0, 4,962 and 38,719, 7,037, 36,644; the same | the same | yes |
| vectors: files held today the same; added | 12 of 12; 3 records, 12 stores, `StoreWriteKeepsVectors.json` 28 sequences | the same | yes |
| `earlier.txt`: the parts with `KEEP_STOPS` off against `recorded-keeps\` | 8 of 8 the same | the same | yes |

### What was added for it

Each line added or changed carries "ADDED (kept store, stop)".

- `crdt_model.py`: `KEEP_STOPS`; in `keep_write`, the stops written first and named in the keep
  records' `after`; `keep_stops`, carried by `clone`, `keep_snap` and `keep_put_back`.
- `model\keep_runs.py`: `setup` reading `KEEP_STOPS`; in `kind_of`, the kept key and the stop both
  lost, and Seal again over a stop a keep wrote (`stop_losses`); the parts `k1d` and `cost`; in
  `laws`, the law of a keep with the stop.
- `probe\keep.py`: K1ds, K1dd and K4d, with `KEEP_STOPS` alone. `probe\bridge.py`: `keeps()` reading
  `KEEP_STOPS`, with directories of its own.
- `vectors.py`: `--keep-stops`. `compare_keeps.py`: `earlier-stop`, `print-stop`, `first`.
  `run.ps1`: `-KeepStops`. `compare.py`: `--keeps-stop`.

### Defects and limits of this configuration

Reported, not fixed.

- **The kept key and its stop both lost** is a class no search draws: the model's `('kept',)` takes
  the keep record with the highest identifier, which is the stop only where the key kept sorts after
  the key set aside. K1dd plays it by hand.
- The limits of the section above hold here as well.

### Not run in this configuration

- The product, the dialog and the Store page in a window, a key past the ceiling on keys, a second
  carrier of the stop, a phone and the slow key derivation.

## A retirement under its own key

Added on 2026-12-02 for `papers\ground\measured-kept-store.md` section 16. `STORE.md` §614: a
retirement under another store key retires nothing. `crdt_model.fold` and `read.py` counted a
retirement under any key held, so that in K6a the foreign retirement naming `a0` retired the
database's authority in the split store's reading; both count a retirement under its own key alone,
`crdt_model.RETIRE_POOLED` keeping the reading as first measured as a control. The two
configurations of the keeps were run again, twice each, and are recorded again in
`recorded-keeps\` and `recorded-keeps-stop\`.

### What it runs

`run.ps1 -Keeps` and `run.ps1 -KeepStops` as the two sections above have them, with two changes
to what both print after the parts: `compare_keeps.py vectors` holds the vectors to `tests\Shared`
at `5bf93a23`, origin/master as this was measured, and `compare_keeps.py changed` lists every
member of the families `kept,`, `kept:` and `keeps,` that differs from the record at `370da4f4`,
before the correction, path by path (`vectors-changed.txt`). `-KeepStops` runs eight parts more:

| Part | What it is |
| --- | --- |
| `reach-<setup>-<n>` | `model\retire_runs.py reach <setup> <n> 20000 <seed> 4`: the design's search, its twelve configurations, 20,000 histories each over n files (2 and 3), in the configuration of the store started again (`starts`, seeds 61 and 62), of the compaction (`compaction`, 63 and 64), of the keeps (`keeps`, 65 and 66) and of the keeps with the stop (`keeps-stop`, 67 and 68); after every step every copy and its own oracle read with the correction and as first measured, and every history held to `crdt_model.run` under both |

### The command

As the two sections above have them, from the branch root in Windows PowerShell 5.1 under an
ordinary user token:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File spikes\storage\probes\store-as-a-whole\run.ps1 -Keeps -Parallel 4
uv run --no-project python -I -X utf8 spikes\storage\probes\store-as-a-whole\compare.py --keeps
powershell.exe -NoProfile -ExecutionPolicy Bypass -File spikes\storage\probes\store-as-a-whole\run.ps1 -KeepStops -Parallel 4
uv run --no-project python -I -X utf8 spikes\storage\probes\store-as-a-whole\compare.py --keeps-stop
```

**How long**, in seconds, four parts at once on twelve logical processors:

| Part | `-Keeps` run 1 | `-Keeps` run 2 | `-KeepStops` run 1 | `-KeepStops` run 2 |
| --- | --- | --- | --- | --- |
| `exhaustive-5` | 3,224 | 3,130 | 3,853 | 3,732 |
| `keeps-long`, `keeps-three`, `keeps-two` | 1,003, 582, 461 | 943, 527, 417 | 1,013, 481, 471 | 947, 461, 426 |
| `exhaustive-4`, `exhaustive-4-noauth` | 542, 271 | 486, 251 | 541, 226 | 526, 226 |
| `keeps-hand-noauth`, `keeps-hand` | 321, 296 | 306, 296 | 376, 366 | 351, 306 |
| `k1d` | | | 912 | 857 |
| `reach-starts-2`, `-3`, `reach-compaction-2`, `-3` | | | 522, 672, 561, 787 | 507, 718, 587, 773 |
| `reach-keeps-2`, `-3`, `reach-keeps-stop-2`, `-3` | | | 481, 682, 446, 502 | 502, 682, 441, 547 |
| each other part | 5 to 211 | 5 to 201 | 5 to 206 | 5 to 206 |

`-Keeps` run 1 took from 07:32 to 08:27, run 2 from 08:28 to 09:21; `-KeepStops` run 1 from 09:21
to 10:25, run 2 from 10:28 to 11:31.

**How the runs were made.** `-Keeps` run 1 was compared with `recorded-keeps\` as it stood at
`370da4f4`: every output the same line for line but `vectors-compare.txt`, which names `5bf93a23`
and the family file's size, and `vectors\StoreWriteKeepsVectors.json`, which differs in K6a alone;
those two and the new `vectors-changed.txt` are the record's, and every other file of the record is
kept as it was, its lines the same with the masks. `-KeepStops` run 1 then ran against that record
for its parts named `earlier-keeps-` and its listing `vectors-first.txt`, and was recorded into
`recorded-keeps-stop\` the same way, with the parts `reach-` added. Run 2 of each was the same
command.

**Compared.**

| Figure | Run 1 | Run 2 | Reproduced |
| --- | --- | --- | --- |
| `-Keeps`: outputs differing from the record at `370da4f4`, with the masks | `vectors-compare.txt` (the commit and the size), `StoreWriteKeepsVectors.json` | none from the record after run 1 | yes |
| `-KeepStops`: the same | the same two | none from the record after run 1 | yes |
| `vectors-changed.txt`: sequences changed, of 25 and of 28 | K6a alone, steps 0 to 2, `auths` (`a0`, `f5` against `f5`) and `valid` (`c0`'s certificate added) | the same | yes |
| vectors against `tests\Shared` at `5bf93a23`: files held the same; differing | 12 of 12; 0 | the same | yes |
| `earlier.txt` of both | 6 of 6 and 8 of 8 the same | the same | yes |
| `reach-`: readings in which a member a property reads differs, outside the oracles of the keeps | none | none | yes |
| `reach-`: histories whose failures differ | 1, in `keeps-stop` over three files, failing only as first measured | the same | yes |

### What was added for it

Each line added or changed carries "ADDED (retirement under its own key)".

- `crdt_model.py`: `RETIRE_POOLED`, `retired_in`; in `fold`, `retires` and `retired`, which ask
  which authorities stand and which admissions count; `retired_by_key`; `chain_of`'s `retired`;
  `write_head` asking `retired_in`.
- `read.py`: `retires_by` beside the refusals, and `retired` in `auths`, `valid` and `chain_of`.
- `model\retire_runs.py`: new. `compare_keeps.py`: `changed`. `run.ps1`: the parts `reach-` of
  `-KeepStops`, and both configurations' listings held to `5bf93a23` and to `370da4f4`.

### Defects and limits of this configuration

- **`reach` counts a reading as holding a retirement that names an authority under another key**
  from the retirements present and the items of a summary entry, not from deletion records, so a
  few readings differ that it does not count (`starts` over three files: one).
- The limits of the two sections above hold here as well.

## The recycle bin as a record of the store

Added on 2026-12-12 for `papers\ground\measured-bins.md`. Review 4's T049: a database names a
single recycle bin, `RecycleBinUuid`, so where two copies each made a bin before a merge, the merge
keeps a single bin and the other is an ordinary group from then on, which the gate serves with what
was deleted into it. The design measured records every bin the plugin sees in its store: a version
of the object `bin:<group>` out of reach, written at every write of the plugin's own where the
database keeps a bin and the current bin has no version in force, and with the store at Create,
which makes the bin where the database keeps none (the design's second item). Every group such a
version names is out of the API's reach wherever it sits; a version is kept for good, restated by
the summary entry and read by its history; and the operator alone releases a group, by a later
version `const:rw`, which meets a concurrent version out of reach as out of reach. `run.ps1 -Bins`
runs it; its record is `recorded-bins\`. Nothing here changes what the earlier configurations
print: `read.BINS` is off and `read.TYPES` unset unless a part of `-Bins` sets them, and the
commands added to `Store.cs` are new.

### What it runs

`run.ps1 -Bins` runs these parts, each into `out\bins\<part>.txt`, held to `recorded-bins\` by
`compare.py --bins`.

| Part | What it is |
| --- | --- |
| `stamps` | `probe\bins.py stamps`: whether a program stamps `RecycleBinChanged` when it makes a database's first bin. KeePass 2.62's own `MainForm.EnsureRecycleBin`, the step of the main window's delete that makes the bin, called by reflection with no window (`Store.cs kpensure`), on a database with no bin, again, and once the bin is deleted for good; the imitation of the window's delete that the other parts use (`kpdel`), with and without a stamp; and `keepassxc-cli rm` in 2.4.2, 2.6.6, 2.7.12 and 2.8.0 |
| `programs` | `probe\bins.py programs`: two copies merged by KeePassLib's five methods and by `keepassxc-cli merge -s` in the four releases, in both directions, Synchronize writing the merged database to both files as KeePass's window does; which group `RecycleBinUuid` names in every file the merge wrote, with `RecycleBinChanged`, and where each copy's bin went and what it holds. Four series: each copy making its own first bin, by KeePass or by KeePassXC 2.8.0 (four pairs of makers); a single copy making a first bin; a bin made with the store, both copies deleting into it; that bin deleted for good in a single copy, then a new bin made there |
| `design` | `probe\bins.py design`: the store of `bridge.compaction()` in both copies, read by `read.py` with `BINS`; the sequences of measurements 2 to 4 of the paper, every merge of `programs` in both directions, then a write of the plugin's own in each file; for each file the merge wrote, which group is the bin, what the store holds of each group that was a bin, and which entry deleted into such a group the API reaches. Without the design's second item and with it |
| `parts` | `probe\bins.py parts`: a former bin kept out of reach by its record alone; the record deleted by hand with and without a deletion record, alone and with the summary entry that restates it, and Seal again after each; the record edited and read by its history; Compact store; a release and a version out of reach that neither saw, synchronized; and a reading that knows no type `bin` (`read.TYPES` of `rule`, `switch` and `renew`) |
| `model-hand` | `model\bin_runs.py hand`: the sequences of `design` in the model, KeePassXC a single program for the four releases, each copy held to the design's property after every step, without the second item and with it |
| `search-2`, `search-3` | `model\bin_runs.py search 2 20000 7 4` and `search 3 20000 8 4`: 20,000 random histories of 3 to 12 steps over two and over three copies for each of three forms, with the second item, without it, and the control with no record of the bin as 0.3.0 has it; every history held to the design's property and to every property of `crdt_model.run`; a failing history shrunk and classed, a failure of the store's own held to the same history with every act and record of the bin's taken out |

**The store.** The configuration of the compaction (`compact_runs.py`): the store as decided with
the standing answers to a renewal, the reading of lost versions, Seal again, the keys of `STORE.md`
§649 and the ledger. A version of `bin:<group>` holds `const:` for a group out of reach and
`const:rw` for a group released; concurrent versions meet narrower, and a lost version refuses,
which for a bin is out of reach. The parts on files write every act at once.

**The merges in the model** choose `RecycleBinUuid` as `programs` measured it, and move entries
and apply deletion records as `RESULTS.md` section 2 has it; Create new IDs brings a copy of every
group of the source under a new identifier with copies of what it holds. KeePass's delete makes a
bin with no stamp, KeePassXC's with the moment's stamp, and the API's removal is a write of the
plugin's own.

**What a history is held to.** `bin-wider`: no copy that serves ends a step with an entry
reachable in a group that was a bin while its own ideal holds no release of the group.
`bin-narrower`: none ends with an entry held out of reach in a group that is not the current bin
while its ideal holds a release. A group was a bin where any history that reached the copy made it
the bin, carried by every merge and by a copy under a new identifier.

### The command

From the branch root, in Windows PowerShell 5.1, under an ordinary user token, with `PSModulePath`
set to the machine's value when started from PowerShell 7:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File spikes\storage\probes\store-as-a-whole\run.ps1 -Bins -Parallel 2
uv run --no-project python -I -X utf8 spikes\storage\probes\store-as-a-whole\compare.py --bins
```

A run of every part empties `out\bins\` and the databases `work\bn-*`. Each search draws on four
processes of its own. Nothing shows a window.

**How long**, in seconds, two parts at once on twelve logical processors:

| Part | Run 1 | Run 2 |
| --- | --- | --- |
| `search-3`, `search-2` | 90, 65 | 90, 65 |
| `design`, `programs` | 50, 25 | 50, 30 |
| `parts`, `stamps`, `model-hand` | 5 each | 5 each |

Run 1 took from 11:56 to 11:58, run 2 from 12:00 to 12:02.

**How the runs were made.** Three runs of every part, not kept, came first. In the first, from
11:39 to 11:41, `design` did not space its two KeePassXC deletes a second apart as `programs` does,
and in the pair of KeePassXC makers the bin of Synchronize and Overwrite if newer into copy 0
differed from an earlier run of the part, whose two stamps fell in the same second; `design`
spaces them as `programs` does. The second and the third, from 11:44 to 11:49, were the same as
each other line for line, and `design`'s heading spelled a word the British way, which was
corrected before run 1. Run 1's outputs, but the empty `.err` files and `times.txt`, are
`recorded-bins\`. Run 2 was the same command.

**Compared.** Every output of run 2 is the same as `recorded-bins\` line for line, with the masks
of "Running it": 7 files (`compare.py --bins`).

| Figure | Run 1 | Run 2 | Reproduced |
| --- | --- | --- | --- |
| `stamps`: bins KeePass's `EnsureRecycleBin` made; calls that moved `RecycleBinChanged`; `keepassxc-cli rm` releases that made a bin and stamped the moment | 2; 0 of 3; 4 of 4 | the same | yes |
| `programs`: cells of the four series | 72, 36, 36, 36 | the same | yes |
| `design`: cells of each form; open without the second item and with it; Create new IDs among them | 180; 42 and 25; 18 and 18 | the same | yes |
| `parts`: steps where the model and the files disagree; read.py and the model; the reading with no type `bin` | 0; 0; outdated in 2 of 2, serving nothing | the same | yes |
| `model-hand`: cells of each form; open without the second item and with it | 120; 30 and 22 | the same | yes |
| `search-2`: a bin never recorded, with the second item, without it, the control | 26, 910, 1,467 | the same | yes |
| `search-2`: a copy under a new identifier; a store made again; the store's own failures, the same with no act of the bin's | 1,011, 1,047, 1,046; none, 3, none; 3 in each form | the same | yes |
| `search-3`: a bin never recorded; a copy under a new identifier; the store's own failures | 16, 853, 1,351; 844, 869, 867; 1 in each form | the same | yes |
| both searches: `bin-narrower` | none | none | yes |

### The vectors, at format 2

Added on 2026-12-12 for the product. The new type of object moves the store to format 2, and by
the operator's ruling of that day a plugin of format 2 reads a store of format 1 as outdated, which
the operator starts again, rather than raising it. `vectors.py --bins` is `--keep-stops` with:

- every vector played and read for a plugin of format 2, `crdt_model.FORMAT` and `read.FORMAT`:
  the version record a start writes and every item `format` are of format 2 and the plugin 0.4.0,
  Raise the format writes format 3 and the plugin 0.5.0 (`store.PLUGIN`), and a store of a format
  above the plugin's, or above 0 and below it, is outdated;
- the records of a bin's versions in the product's texts, `bin` and `released`, a summary entry
  restating a bin and a release, and `binTexts`, texts of a bin's version each with whether
  `read.py` reads it as a release;
- the stores whose names begin `bins:`, read with `read.BINS` and `read.BIN_TEXTS`: a bin held, two
  groups held, a bin carried only by an item, alone and beside its deletion record, a bin edited
  by hand and read by its history, a bin whose group the tree no longer holds, a lost version of a
  group the tree holds and of one it does not, a lost version settled by a release, a release
  naming the version it replaces, present and deleted, a bin and a release made apart, a release
  naming one and both of two bins made apart, a bin again naming a release, a text out of form
  alone, beside a release and named by one, a version beside its own deletion record, and an
  object that names no group;
- the stores whose names begin `format:`, read with `read.STARTS`: a store of the plugin's format,
  of the format before it with its version record and by the item alone, and of the format after
  it. A summary entry with no item `format` is not among them: `read.py` reads it as a store that
  states no format, where the product reads a summary entry as its kind only with exactly a single
  item `format` (`STORE.md` §658).

`read.BIN_TEXTS` reads `bin` as the model's `const:` and `released` as `const:rw`; any other text
of a bin's version reads as `const:`, and an object `bin:` that holds anything but 32 lowercase
hexadecimal characters is answered for nothing. The parts of `-Bins` set neither, and with
`FORMAT` 1, as every other mode leaves it, the model and the reading are as before.

**Compared.** Every file `vectors.py --keep-stops` prints, the five single files and the families
`--writes --split` and `--trim-writes --writes --split` write, is the same bytes as before the
change but the line ends, the sixteen files `tests\Shared` held at `293ee38a` among them. Of the
sixteen `--bins` prints in their place, seven differ: `StoreReadingVectors.json`,
`StoreRecordVectors.json`, `StoreMeaningVectors.json`, `StoreCarryVectors.json` and the families
Compaction, Keeps and Starts, each by the format, and the records and the meanings by what was
added as well; the other nine are the same bytes. The product's fixtures over the sixteen pass.
`model\bin_runs.py hand`, `search 2 20000 7 4` and `search 3 20000 8 4`, run again over the changed
model and reading, print `recorded-bins\` line for line but the running times. The parts on files
were not run again: they set neither `FORMAT` nor `BIN_TEXTS`, and with both as they are every line
changed reads as before.

### What was added for it

Each line added or changed carries "ADDED (bins)".

- `Store.cs`: the commands `nobin`, `adduser`, `kpdel`, `kpensure`, `kppurge`, `setbin` and
  `bins`.
- `read.py`: `BINS`, which makes every group an object `bin:` and adds `bins` to the answer, and
  `TYPES`, which stops as `outdated` a store that holds a version of a type the reading does not
  know (`STORE.md` §621 and §658).
- `probe\bins.py`, `model\bin_runs.py`: new. `run.ps1`: `-Bins`. `compare.py`: `--bins`.
- Carrying "ADDED (bins, format 2)": `crdt_model.py` and `read.py`, `FORMAT` and
  `outdated_format`; `store.py`, the plugin of format 3 in `PLUGIN`. Carrying "ADDED (bins, the
  product's texts)": `read.py`, `BIN_TEXTS` and `bin_group_form`. `vectors.py`: `--bins`,
  `PLUGIN_FORMAT` and `bin_vectors`.

For the phone programs, each line marked "ADDED (bins on the phones)": `Store.cs` takes its
password from `KPG_STORE_PASSWORD` where the environment names a password, `"test"` otherwise, and
`bins.py`'s `keepassxc-cli rm` types the same; `probe\bins_phone.py` is new. Its `make <dir>` writes
the bases the Android harness's bins cases open (`spikes\storage\android\scripts\bins_cases.py`)
under the harness's password, and keeps the model's state of each pair of copies in
`work\phone-bins\`, which `run.ps1 -Bins` leaves alone; its `read <run> <dir>` reads what a session
of those cases left. The Android family's `RUN.md` 5.4 has where its output goes. No part of
`-Bins` sets the variable, so its outputs are unchanged.

### Defects and limits of this configuration

Reported, not fixed.

- **KeePass's window was not driven**: the desktop held no session in which a window could show.
  `stamps` calls the window's own step that makes the bin, `EnsureRecycleBin`, on KeePass's own
  assembly with no window, and the other parts imitate the window's delete with KeePassLib
  (`kpdel`), which `stamps` holds to it for the stamp.
- **The tree is flat in the model**: every group under the root, two entries of the operator's,
  none ever edited. A bin inside another group, a group deleted into the bin and a move out of a
  former bin are not modeled.
- **KeePassXC is a single program in the model**, and on files every release chose the bin and
  moved the entries the same.
- **The format number is read, not written**: the older plugin of `parts` is `read.py` with
  `TYPES`, and no part writes or compares a version record of `STORE.md` §650. `vectors.py
  --bins` writes them at format 2 in the model's sequences of a start, for the product's tests.
- **A copy under a new identifier** of a group that was a bin counts for the property as such a
  group, which the design cannot know without recognizing a bin by how it was built; those
  histories are a class of their own, counted beside the others.

### Not run in this configuration

- The product, the Store page's release and the button that raises the format, KeePass's window,
  Keepass2Android, KeePassDX and KeePassDroid, three copies on files, a store started again on
  files and the slow key derivation.
