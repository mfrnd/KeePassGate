# Measured: the drop, the compaction's third step, stopped at D3

**Superseded by `measured-carry.md`**, which measures the redesign: nothing is dropped, and the
statements of certificates taken away move into the ledger. This report stays as the record of what
failed.

The ledger gives back the room the lists of the store take; what it leaves growing is the items of
the summary entry, one for each certificate taken away (`STORE.md` §648) and each client revoked, so
that 9,999 stays the ceiling on renewals over a store's life (§643). The compaction's plan designs
the **drop** for them: at Compact store, by hand and at the clock read once at the press, the
statements and admissions of certificates that have expired go, and every admission in force whose
renewal chain ran through one is written again as a root (plan, section 2.3; the maintainer's answer
6). Its section 4.3 names what is measured first, D3 before the rest: an attacker's renewal from a
dropped certificate, refused in every cell. This report measures that in the model before anything
of it is built in the product. It was run on 2026-11-29 in the family
`spikes\storage\probes\store-as-a-whole\` on the branch `spikes/storage-survival`, as `run.ps1
-Drop`, with its record in `recorded-drop\`; the family's `RUN.md`, section "The drop", has the
commands, both runs' times and the comparisons. Nothing ran on files, in a window or on a phone.

**How to read it.** A copy's **ideal** is the same file had every record it ever received arrived by
a perfect transport, as in every report of this family; for the drop it keeps every statement the
drop deleted, counts a certificate past its notAfter as refused at the copy's clock, and lets a root
stand for the admission it was written from, so that a rooted admission counts exactly where its
chain passed at the compaction (plan, section 4.3). **Every decision** is the file holding every
record any gate ever made, read the same way. A file is **beyond** an ideal where it admits a
certificate the ideal does not. **The store with no compaction** is the same history with the
compaction left out. A **counterexample** is a history that ends beyond its ideal and is of none of
the classes `STORE.md` §639 and the evaluation's decision 9 accept.

## 1. D3, first: not refused in every cell

**D3 fails, and the measurement stopped there**, D3 being run first so that a failure stops it: the
attacker's renewal from a dropped certificate is admitted, beyond its own ideal and where the store
with no compaction refuses it, in two cells of D3 as planned and in six of eight cells where the
attacker also gives the taken certificate up at the copy it renewed at, Synchronize both ways among
them. D1, D2 and D4 to D9, the searches and the vectors were not run (section 8).

X is the client's certificate; Y the owner's renewal of it; Y' the attacker's, who took X. Each
history starts from two copies of a store whose authority admitted X, and ends with both clocks past
X's notAfter, copy 0 compacting with the drop: X's statement dropped and named in the ledger, Y
rooted. Then each merge both ways; the cell's answer is the merged copy's at its own clock.

| History | What happened apart | Y' admitted after the merge | Refused by |
| --- | --- | --- | --- |
| **D3** as planned | at copy 0, X renewed to Y and given up; at copy 1, the copy from before, X renewed to Y' | **into copy 1 by Overwrite if newer, existing, keep existing and by KeePassXC**, beyond its own ideal, wider than with no compaction; into copy 1 by Create new IDs, as the copy that stays stale (§640) | rule 5 at X in the other five cells; with no compaction, rule 3 at X in every cell |
| **D3t** | D3 with X taken away on the clients page at copy 0 | the same cells as D3 | the same |
| **D3g** | D3, the attacker giving X up at copy 1 as well, after its renewal there | **in every merge but Create new IDs, Synchronize both ways among them**, beyond its own ideal, wider than with no compaction; into copy 1 by Create new IDs (§640) | nothing but Create new IDs into copy 0; with no compaction, rule 3 at X in every cell |
| **D3n** | X a renewal of the first certificate, given up before the copy; X renewed to Y and given up at copy 0, to Y' at copy 1 | in no cell | rule 5 at the dropped origin |
| **D3ng** | D3n, the attacker giving X up at copy 1 as well | in no cell; **Y admitted in six cells where the store with no compaction refuses it**, within the ideal | Y': rule 5 at the dropped origin |

**Shrunk** (section 6), the two counterexamples are six steps each, and neither needs the owner's
renewal:

- `giveup 0 c0 ; renewcert 1 c0 c0 c0.a ; clock 0 1 ; clock 1 1 ; compact 0 ; merge kp_other 1 0`,
  and the same with KeePassXC: X given up at copy 0, renewed to Y' at copy 1, both clocks past X,
  copy 0 compacts, and copy 0 merged into copy 1 by a method that carries no deletion record. Copy 1
  admits Y', beyond its own ideal; with no compaction it refuses it by rule 3.
- `giveup 0 c0 ; renewcert 1 c0 c0 c0.a ; giveup 1 c0 ; clock 0 1 ; compact 0 ; merge kp_sync 0 1`,
  and into copy 1, and by KeePassXC: the attacker gives X up at copy 1 after renewing it there. Both
  copies admit Y' after a Synchronize, beyond their own ideal; with no compaction both refuse it by
  rule 3.

**Why.** Rule 3 refuses Y' only while a statement about X that does not name Y' stands, and rule 5
only where X is neither admitted nor taken away. The drop deletes the first statement in the
compacting copy and names it in the ledger, so that its deletion record tells of nothing. In D3 the
copy from before never held that statement and holds X's admission in force, since it renewed from
it, and nothing tells it otherwise: a merge with no deletion record brings it the ledger and the
root and leaves X admitted there, which is all rule 5 asks; X's dates are asked of a connection
presenting X, never of an origin. In D3g the copy from before holds a statement of its own about X
that names Y', written in good faith as §648 has it, and once the compacting copy's statement is
dropped, it is the only statement about X in any copy, so every merge that carries it lets Y' count.
That is the walk-round §648 rule 3 is written against ("Why every statement has to name a renewal,
and not any of them"), reopened once X has expired and a copy has compacted. **The amended rule 4 is
not involved**: with it off (`ROOTS`, the control), every shrunk history fails the same.

## 2. The design measured

- **A certificate taken away** (§648), as the product holds it: the kind `withdrawn` with
  `certificate`, `renewed` and `from`, restated by an item of its own holding the record's
  identifier, text for text; a statement is a record present, an item of a summary entry present, or
  a deletion record no record or item answers for, told of where the file knows its certificate,
  which names nothing; rules 1 to 5 as `StoreAdmissions.Origins` follows them; the act of the client
  giving its certificate up and the operator's single removal, composed as `AdmissionActs.TakeAway`
  composes them; a write deleting the admission of a certificate taken away.
- **The drop** (plan, 2.3): the statement gains `notAfter`, the certificate's, where an admission of
  it reads. At the compaction, at the clock of the gate that presses it, read once: every statement
  in force whose `notAfter` is before that moment, and every admission present whose certificate's
  is, deleted with a deletion record and named in the ledger; every admission that counts whose
  chain, followed as rule 4 follows it, reaches a certificate of either, written again with no
  `from` and its record deleted and named; and a record, an item or a deletion record whose
  identifier a ledger in force names is out of force.
- **The amended rule 4**: where an admission in force of a certificate taken away holds no `from`,
  the `from` the statements about it hold is not asked.

## 3. What was implemented

**In the model** (`crdt_model.py`, each addition marked "ADDED (drop)"; with the switches at their
defaults every output prints as before, the fifteen parts named `earlier-` in section 4). The switch
`CHAIN`: `from` on an admission a renewal writes, the element `wd` with `ren`, `frm` and `na`, the
items of the summary entry that restate it, the statements and rules 3 to 5 in `fold` by an explicit
stack as the product follows them, a record no summary entry restates stopping the store, the acts
`giveup` and `takeaway`, a renewal naming the certificate it renews, a write deleting the admission
of a certificate taken away, and every certificate's notAfter, set from the clock of the gate that
issued it and asked of a renewal, a give-up and every connection at the gate's clock and nowhere
else; `run` holds every copy to its ideal at the copy's clock. The switch `DROP`: the drop in
Compact store and what the ledger takes out of force, and the property `dropped-came-back`, a
summary entry a step writes that restates a statement a ledger in force names. The switch `ROOTS`,
the amended rule 4. A record's client key can differ from its certificate's (`carry`), so that a
certificate under two clients, which the product's tests compose, can be composed.

**Not on files.** `store.py` and `read.py` hold no record of kind `withdrawn` and no `from` (as
`measured-seal` 11 found), and were left as they are: D3 failed in the model, before anything of the
drop would be written to a file.

`model\chain_runs.py` replays the product's tests, `model\drop_runs.py` plays D3 and its variants,
`model\drop_shrink.py` shrinks what ends beyond its ideal, and `compare_drop.py` holds the earlier
parts to their records.

## 4. What was run

| Part | What it is | Size |
| --- | --- | --- |
| `product` | every test of the product's `StoreAdmissionChainTests` and every sequence of its `StoreAdmissionMergeTests` (`origin/master` `b9320be1`) replayed in the model, each answer each test asserts beside the model's | 706 answers |
| `d3` | D3 and four variants, every merge both ways by Synchronize, Overwrite if newer, KeePassXC and Create new IDs, each merged copy held to its own ideal, every decision, both copies just before and the store with no compaction, then the next write | 5 histories, 40 cells |
| `d3-shrunk` | the six cells of D3, D3g and D3t that end beyond their ideal, each shrunk by `crdt_model.run`, replayed step by step, and played again with the amended rule 4 off and with no compaction | 6 histories |
| `earlier-<part>` | fifteen parts of earlier configurations run again with the drop's switches off: `crdt_model.py full`; `compact_runs.py` `warning`, `hand`, `bridge` and the random histories `compact-two`, `-three` and `-long`; `store_runs.py scenarios` and `section6`; `answer_runs.py hand`; `seal_runs.py hand` and `bridge`; `restart_runs.py hand` and `bridge hand`; `restates_runs.py hand` | each printed its record line for line |

Everything ran twice, under an ordinary user token (`RUN.md` has the times and the comparison).

## 5. The model held to the product's tests

**The model agrees with the product in every answer it was held to: 706 compared, none differing.**
Every test of `StoreAdmissionChainTests` but one: the composed stores built element by element as
the test composes them, a record and its item, an item alone and a deletion record alone, a chain of
29,997 admissions and its first certificate listed twice, a chain through 9,997 statements and one
naming nothing in the middle, records in every order of entries, a revocation, an admission under
another authority, and the product's own acts for certificates taken away in either order. Every
sequence of `StoreAdmissionMergeTests` but the edits within a second, each merged by Synchronize, by
Overwrite if newer, existing and keep existing as the model merges them, and by Create new IDs, both
ways, asked again after the next write, and held stopped where the test holds it stopped.

**The agreement is not by construction**: the replay was run with the model broken in a scratch copy
of its source, a rule at a time, and each break makes it differ. Rule 3 asking any statement in
place of every statement: 25 answers differ; rule 4 asking the statements' `from` alone: 1; rule 5
letting an origin that is nowhere pass: 15; a deletion record of a statement telling of nothing: 1.

**Not replayed**: the test of a renewal onward from a certificate whose record does not read, since
the model holds no record that does not read; and of the merge sequences, the edits within the
second the record was written and the difference between Overwrite existing, Keep existing and
Overwrite if newer, since the model holds no time finer than a step and merges the three as one.

## 6. The counterexamples, shrunk

`d3-shrunk` holds each cell that ended beyond its ideal to `crdt_model.run`, which fails it as
`safety` at the merge, shrinks it while the same copy fails for the same certificate, and replays it
step by step. Six cells, two histories once shrunk, both of six steps (section 1). In each, the copy
is beyond its own ideal after the merge and at no step before it; with the amended rule 4 off the
same step fails the same way; with no compaction no step fails. No deletion by hand, no lost record
and no merge out of order is in either: they are the plugin's own acts, a client's renewal and
give-ups, a clock past a certificate's end, the compaction, and one merge.

## 7. Where the model sharpens the plan

1. **The drop rests on more than the gate's clock.** Plan 2.3 states that a stale copy that brings a
   dropped certificate's admission back is refused by the gate for its dates, "which is the one
   thing the drop rests on", and that a renewal made from it at a stale gate "holds a `from` that
   names a certificate neither admitted nor taken away, and rule 5 refuses it as today". The copy
   that made that renewal holds the admission of the certificate it renewed from, in force, and rule
   5 asks whether an origin is admitted by a record in force, never whether its certificate is
   within its dates; so once the only statement about the certificate is dropped, nothing that
   reaches that copy by a merge with no deletion record tells it the certificate was taken away. A
   statement's record reaches every copy by every method today; after the drop, no carrier does.
2. **The drop reopens rule 3's walk-round once the certificate has expired.** §648's argument for
   asking every statement is the holder who renews at a gate whose copy is from before and then
   gives the old certificate up there. Its statement names its own renewal, and only the statement
   of the copy where the certificate was first taken away refuses it. The drop deletes exactly that
   statement once the certificate's `notAfter` has passed, and the holder's statement is left as the
   only statement in every copy that merges with it, Synchronize included (D3g).
3. **A root vouches against a statement made apart that arrives after it** (D3ng). Where both copies
   took the same certificate away apart, each having read another renewal, the store with no
   compaction refuses both renewals once the copies meet (§648, "the same certificate taken away in
   both copies"). With the drop, the compacting copy roots its own renewal, which then counts in
   every copy the root reaches, the other copy's statement notwithstanding. The plan's oracle admits
   it by definition, and the store with no compaction does not: whichever renewal was made at the
   copy that compacts is the one that keeps working, the attacker's among them where the attacker
   renewed there.
4. **"Every statement present" is read as every statement in force**, a record or an item: a
   statement whose record was deleted by hand and is still restated by an item would otherwise be
   carried by every summary entry for good.
5. **The act is the compaction itself.** The plan's `compact+` names the compaction beside acts in a
   single write in the ledger's measurement; here the drop is part of Compact store under `DROP`, so
   both `compact` and `compact+` drop, at the clock of the gate that presses.

## 8. What was not run, and why

D3 was run first, to stop the measurement where it fails, and it was not refused in every cell.
**Not run**: D1, D2 and D4 to D9 in the model; D1 to D9 on files through `Store.cs` and `read.py`,
which hold no record of kind `withdrawn` (section 3); the searches of plan 4.3; the vectors of 4.5
for the drop, of which nothing is printed; the product. What D3 shows does not turn on the files:
the merges it needs are the measured ones, a deletion record carried by Synchronize alone, and the
reading it fails is the plan's, which the model replays as the product's chain rules with the drop's
ledger beside them.

## 9. What the product has to satisfy

Nothing of the drop is to be built on these runs: the design does not pass D3. What the model
established of the product as it stands is that its chain rules (§648 rules 1 to 5, the statements
and what restates them) are the model's in every answer of its own tests, so the model can measure a
revised drop against them.
