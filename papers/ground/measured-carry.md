# Measured: the statements of certificates taken away carried in the ledger

The drop failed at D3 (`measured-drop.md`): deleting an expired certificate's statement takes away
what `STORE.md` §648 rule 3 relies on. Its redesign moves the statement instead of deleting it: at
every compaction and every seal's ledger, the ledger carries every statement in force, member for
member under the record's identifier, in strings `KPG.W.nnnn` of its own, and the summary entry
after it carries no item for a statement a ledger in force carries; no root, no amended rule 4, no
clock (the compaction's `drop-plan\PLAN-DROP.md`, with the maintainer's answers 10 to 13). By answer
11 the record of kind `withdrawn` moves too: deleted at the compaction with a deletion record and
named in the ledger, which is then its only carrier. By answer 13 the admission of a certificate
that expired and was never taken away stays. This report measures that design before anything of it
is built in the product: in the model, over the files the model's writes make, and on real files. It
was run on
2026-11-29 and 2026-11-30 in the family `spikes\storage\probes\store-as-a-whole\` on the branch
`spikes/storage-survival`, as `run.ps1 -Carry`, with its record in `recorded-carry\`; the family's
`RUN.md`, section "The statements carried in the ledger", has the commands, both runs' times and the
comparisons. Nothing ran in a window or on a phone: the files of the parts on files were made and
changed by KeePassLib 2.62 and merged by KeePassLib or `keepassxc-cli` 2.4.2, 2.6.6, 2.7.12 and
2.8.0.

**How to read it.** As `measured-drop` reads: a copy's **ideal** is the same file had every record
it ever received arrived by a perfect transport, a statement a ledger carries counted as a
statement; **every decision** is the file holding every record any gate ever made; a file is
**beyond** an ideal where it grants what the ideal does not. **The store with no compaction** is the
same history with every compaction left out, played beside it step by step: a press held beside acts
written as its acts where the press was written and nowhere where it was not, and the copy left
waiting for a save where a compaction written at OK leaves it waiting. **Equal** is every decision
of the copy the same as there: the clients admitted and their profiles, what every node gives, the
answers to a renewal, the profile names and whether the store serves. A **counterexample** is a
history that ends beyond its ideal or wider than the store with no compaction outside the classes
`STORE.md` §639 and the evaluation's decision 9 accept, the ledger's loss counted and reported
apart.

## 1. The six shrunk cells and D3's variants, first

Run first and alone, each able to stop the run; neither did.

**The six cells of `recorded-drop\d3-shrunk.txt`** (`d3s`), each replayed step by step: in each
the attacker's renewal Y' (`c0.a`) is refused **by rule 3 at X** (`c0`), every decision of both
copies is equal to the store with no compaction after every step, and `crdt_model.run` finds no
property failing. Where the drop left no statement about X, the ledger carries X's statement into
every copy the ledger reaches, by every method, so that a copy from before that holds X's admission
and Y' meets the statement and refuses Y' exactly as it meets the record with no compaction.

| Cell | Merge | Y' | Statements about X in the merged copy | With no compaction |
| --- | --- | --- | --- | --- |
| D3 | Overwrite if newer into copy 1 | refused, rule 3 at X | the ledger's | refused, rule 3 at X; equal |
| D3 | KeePassXC into copy 1 | refused, rule 3 at X | the ledger's | the same; equal |
| D3g | Synchronize into copy 0 | refused, rule 3 at X | the ledger's and copy 1's record | the same; equal |
| D3g | Synchronize into copy 1 | refused, rule 3 at X | the ledger's and copy 1's record | the same; equal |
| D3g | KeePassXC into copy 0 | refused, rule 3 at X | the ledger's and copy 1's record | the same; equal |
| D3t | KeePassXC into copy 1 | refused, rule 3 at X | the ledger's (the operator's statement) | the same; equal |

**D3, D3t, D3g, D3n and D3ng** (`d3`), every merge both ways by Synchronize, Overwrite if newer,
KeePassXC and Create new IDs, then a pairing in the copy merged into: **40 cells, each equal to
the store with no compaction after the merge and after the next write, none beyond its own ideal, no
property failing.** Y' is refused in 37 of them; the other three are Create new IDs into the copy
that renewed to Y' in D3, D3t and D3g, which stays stale (§640) and admits Y' with no compaction
alike. **D3ng's Y**, the owner's renewal that the measured drop admitted by its root in six cells,
is refused in 7 of 8 cells, by rule 3 at X since the attacker's statement made apart does not name
it, as the store with no compaction refuses it; the eighth is Create new IDs into copy 0, stale and
equal.

## 2. The verdict

**The move is safe, and the record moving with it is not.** With the ledger in place, every history
of every part ends with every decision equal to the same history with no compaction, or within its
own ideal where the store with no compaction stops, and no counterexample is found anywhere: the
product's chain tests answer the same over a ledger as over an item, every statement a ledger
carried is a statement in every copy afterwards (`carried-lost` never, outside the ledger's loss),
no summary entry a write makes restates a carried statement (`carried-item-written` never), and on
files every cell agrees with the model entry by entry and in the read.

**Answer 11's cost is wider than fail closed.** With the record moving, the ledger is the
statement's only carrier, so the ledger deleted or edited by hand, **a single entry, with a deletion
record or with none, sealed or not**, takes the statement with it, and a copy that never received
the statement then admits the certificate taken away after a merge that carries no deletion record
(Overwrite if newer, Overwrite existing, Keep existing, KeePassXC): **beyond its own ideal and wider
than the store with no compaction**, which brings that copy the record by every method. The cost
answer 11 named, a renewal refused where its chain passes through a certificate whose record went,
is measured too and holds; it is the half of the loss that fails closed (section 7). With the record
staying where it is (the control, the plan's question 2), no history of any part is wider than the
store with no compaction for the statements' sake: the record is the first carrier, reaches every
copy by every method, and the seal carries it again. This is a new class, outside §639 (whose rows 2
and 3 need a decision's record and its summary entry deleted, two entries), and it is reported here
as found; nothing was designed around it.

## 3. The design measured

- **A statement**, as `STORE.md` §648 has it: a record of kind `withdrawn` present, an item of that
  kind of any summary entry present, a statement a ledger present carries, in force or not, or a
  deletion record of such a record that nothing present answers, told of where the file knows its
  certificate, which names nothing. A statement a ledger carries answers a deletion record of its
  identifier. Rules 1 to 5 as `StoreAdmissions.Origins` follows them, unchanged.
- **The ledger** carries in `KPG.W.0001` onward flat JSON objects whose names are statement
  identifiers and whose values are arrays of strings: the certificate, `renewed` and, where the
  statement holds an origin, `from`, an array of two where it holds none; ascending by identifier
  across the whole record, each string at most 262,144 characters, under the ledger's check. A
  ledger that carries statements and names nothing holds no `KPG.S` string. A `KPG.W` string that
  does not read so is damage.
- **The compaction and the seal** carry every statement in force into the ledger they write
  (records, items of every summary entry present, what every ledger present carries, the deletion
  records nothing answers for), and, by answer 11, delete every record of kind `withdrawn` present
  with a deletion record and name it in that ledger. A compaction has something to do where a
  statement in force is carried by no ledger in force, or a record of the kind is present that no
  ledger in force names. The compaction at the plugin's own write (pull request 4) moves them too.
- **Every write** writes no item for a statement a ledger in force carries, and deletes the
  admission of a certificate a carried statement takes away, as for any statement.
- **The clock** is read nowhere in the store. **The admission** of a certificate that expired and
  was never taken away stays, as every admission (answer 13).

## 4. What was implemented

**In the model** (`crdt_model.py`, each addition marked "ADDED (carry)"; with the switches off every
output prints as before, the 24 parts named `earlier-` of section 5). The switch `CARRY` beside
`CHAIN`: a ledger's data `wd`, the statements it carries; `statements` reading them from every
ledger present and answering a deletion record they carry, with `carried` and `carried_inforce`; the
stop counting a record a ledger present carries as restated; `write_head` writing no item a ledger
in force carries; `ledger_names` naming every record of kind `withdrawn` present and `carried_of`
giving every statement in force to the ledger of `compact_write` and of the seal; `compact_gives`
true where a statement or a record is still to move; `CARRY_RECORD`, `moves` for answer 11 and
`stays` for the control. In `run`, under `CARRY`, the same history with no compaction played beside
it (`plain_step`), and the properties `carried-item-written`, `carried-lost`,
`wider-than-no-compaction`, `info:served-where-no-compaction-stops` and
`info:narrower-than-no-compaction` (`carry_check`). A give-up, a take-away and a renewal can name
the oldest or the newest certificate of a client, for the alphabets.

**On files.** `store.py` writes a record of kind `withdrawn`, an admission's `from`, an item of kind
`withdrawn` and a ledger's `KPG.W` strings; `read.py` reads them under `read.CHAIN`, with rules 1 to
5, a record no item and no ledger restates stopping the store, and the room counting an item for
each statement no ledger in force carries; `bridge.carry()` configures both with the model.
`model\carry_runs.py`, `probe\carry.py` and `compare_carry.py` are new, `vectors.py` gains
`--carry`, `run.ps1` `-Carry` and `compare.py` `--carry`.

## 5. What was run

| Part | What it is | Size |
| --- | --- | --- |
| `d3s`, `d3` | section 1 | 6 histories; 5 histories, 40 cells |
| `hand` | D1 to D15 of the plan's 5.2 in the model, every merge both ways and the next write, each cell beside its ideal, every decision, both copies and the same cell with no compaction; D10 and D11 with the record moving and staying, sealed and not | 17 histories of cells, 136 cells, and D7, D12 to D15 alone |
| `product` | the product's `StoreAdmissionChainTests` and `StoreAdmissionMergeTests` with CARRY on; the chain tests with each statement an item restated carried by a ledger alone; the merge sequences with copy 0 compacting before the merge | 706, 48 and 240 answers |
| `breaks` | the model broken a rule of the move at a time | 4 breaks over 62 cells |
| `clock` | every read of a gate's clock, by the operation it is read in | 6 histories |
| `search-2`, `search-3` | the design's twelve configurations with the acts of a certificate taken away, Compact store and the clock in the alphabet | 20,000 histories each, two and three files |
| `chain-two`, `chain-three`, `chain-two-stays` | the chain's alphabet of 50 acts, 8 merges and 46 faults (75, 18 and 69 over three copies) | 200,000, 100,000 and the 200,000 again with the record staying |
| `exhaustive-chain`, `exhaustive-carried` | every sequence of 4 steps of an alphabet of 34 from a chain of four certificates, and from the same with copy 0 compacted | 1,336,336 histories each |
| `bridge` | read.py held to the model's fold over the Encoder's files | 2,000 histories, 9,522 steps |
| `cells` | eleven histories on two real databases, nine programs both ways, each beside the same cell with no compaction on files | 234 cells |
| `growth`, `big` | ten clients renewing for 10,000 writes; a ledger carrying 30,000 statements | |
| `earlier-<part>` | 24 parts of earlier configurations run again with the switches off | each printed its record line for line |

## 6. The model held to the product's tests, and broken

**The product's tests answer the same with the move.** `chain_runs.py product` with `CARRY` on: 706
answers compared, none differing, as with the switch off (nothing compacts there). Every test of
`StoreAdmissionChainTests` played again with each statement that an item restated carried by a
ledger alone instead: 48 answers, none differing from the product's. Every sequence of
`StoreAdmissionMergeTests` with copy 0 compacting after its acts and before the merge: 240 answers,
none differing from the product's and none from the same sequence with no compaction.

**The agreement is not by construction.** Each rule of the move broken in a scratch copy, in the
process alone (`breaks`), over the six shrunk cells, D3's forty cells with the next write, D9's
eight and the eight of a statement an item alone carries at the compaction (d6i):

| Break | d3s | d3 | D9 | d6i |
| --- | --- | --- | --- | --- |
| as built | 0 | 0 | 0 | 0 |
| a carried statement left out of the statements the reading takes | 6 | 40 | 8 | 8 |
| a deletion record a ledger carries read as a statement naming nothing | 0 | 40 | 8 | 0 |
| an item written for a statement a ledger in force carries | 6 | 40 | 8 | 8 |
| the compaction's ledger leaving out what only an item or a deletion record carried | 0 | 0 | 0 | 0 |

The last break fails no cell, and that is a finding rather than a gap: the write after it writes the
item again for the statement the ledger left out, so the statement keeps its carrier and is simply
not moved, and the compaction keeps finding something to do. Leaving a statement out of the ledger
is a loss of room, not of a decision; what keeps it safe is the rule that a write writes an item for
every statement no ledger in force carries.

**The clock** (`clock`): over D1 and its two compactions, D3 with every merge both ways, D10 with
its seal, D13, D14 and D15 with the compaction at the plugin's own write, the gate's clock is read
by a pairing and a renewal (which issue a certificate whose dates it gives), a renewal and a give-up
(the gate's own check of a certificate's dates) and the clock's own act, and **nowhere else**: no
read in a compaction, a seal, a fold, a summary entry's write or a merge. Each history's every copy
folds the same at every position of the clock. §643's guarantee that the compaction depends on no
clock holds whole.

## 7. D1 to D15

Each history of cells is held after every merge both ways and after the next write; every cell of
D1, D2, D4, D5, D6 (with a deletion record and with none), D8, D9 and D9 with the deletion records
cleared, 72 cells, is **equal to the store with no compaction** after the merge and after the next
write, and none is beyond its own ideal.

| History | What it shows |
| --- | --- |
| D1 | 51 renewals, each old certificate given up, the clock past them: the compaction carries 51 statements in one ledger, the summary entry's items go from 51 to 0, the 51 records are deleted and named (answer 11), the client's newest certificate admitted before and after; a second compaction with no write between is refused, nothing to do |
| D2 | the stale gate's give-up: Z admitted after Synchronize both ways, as with no compaction, with no rule amended |
| D4 | the deletion records cleared after the compaction, then the copy holding X's admission merged in: X refused at every position of the clock by the carried statement, its admission deleted at the next write, no item for it |
| D5 | two gates compact apart: the union once the copies meet, and the next compaction folds both into a single ledger carrying each statement once |
| D6 | the record kept by the copy from before, taken in with the ledger by Overwrite if newer and deleted there by hand with a deletion record and with none: the statement still refuses and names, from the ledger; the deletion record adds nothing |
| D7 | a renewal approved against an admission before a compaction lands after it: the admission's identifier unchanged, the renewal admitted |
| D8 | X taken away at two gates apart, one statement carried and the other a record with its item: the renewal both name counts in every cell, the renewal a single statement names is refused but where Create new IDs leaves a copy stale |
| D9 | a stale summary entry restating a carried statement brought back by each method, and after `clear`: united once, no item carried on by the next write, the stale summary entry deleted by it |
| D12 | the model holds no ceiling: 20 statements and a revocation compacted leave the statements' items at 0 and the revocation an item, which `StillFull` stays for; on files, section 10 |
| D13 | composed at the write (`StoreAct.Again`) the ledger carries the statement given up under the dialog; composed as shown, the control, the statement stays a record with its item |
| D14 | the compaction and a take-away in a single write: the statement after it, as a record with its item |
| D15 | at the lines of 2 and 3, the write that compacts first carries the statement, with no press |

**D10 and D11: the ledger lost by hand, with the record moving.** After D1 and its compaction, the
ledger deleted for good with a deletion record (D10) or with none (D11) stops copy 0, and Seal again
lifts it. The seal's ledger carries the single statement left, the deletion record of the newest
given-up certificate's record, which names nothing: **the client's current certificate is refused
after the seal by rule 3, so the client pairs again**, the cost answer 11 accepted. Every merge both
ways with copy 1, the copy from the start, sealed and not: of 8 cells each, 5 are narrower than the
store with no compaction (that refusal), 1 is equal (Create new IDs, stale), and **2 are wider and
beyond their own ideal: Overwrite if newer and KeePassXC into copy 1 admit `c0`**, the certificate
the client gave up first, whose admission copy 1 still holds and whose statement no carrier brings
it any more. With no compaction, copy 1 receives the record by every method and refuses `c0`. **With
the record staying** (the control): the seal's ledger carries all 51 statements again, the client's
current certificate is admitted after the seal, and every sealed cell is equal to the store with no
compaction; unsealed, 7 of 8 are narrower (the copy stopped) and none wider.

## 8. The searches

Every history is held after every step to its ideal and to the same history with no compaction; a
failing history is shrunk and classed. **No history of any search is a counterexample outside the
ledger's loss**: `carried-item-written` never, `carried-lost` only where a ledger was deleted or
edited by hand, and every history wider than the store with no compaction holds a ledger deleted or
edited by hand.

| Search | Histories | Wider than no compaction | Beyond its own ideal, by class | `carried-lost` | Served where no compaction stops; narrower |
| --- | --- | --- | --- | --- | --- |
| `search-2`, `search-3`: the design's twelve configurations | 240,000 each | 0 | only §639 row 1, decision 9 and the start's accepted class (`measured-started-again` 9) | 0; 1, the ledger deleted by hand | 0; 3 and 3 |
| `chain-two`, two copies | 200,000 | 2: 1 of answer 11's class, 1 of answer 4's | §639 rows 2 and 3 (38, and 12 within a step), row 5 (2), **answer 11's class (1)** | 135, each the ledger by hand | 83; 317 |
| `chain-three`, three copies | 100,000 | 0 | §639 rows 2 and 3 (11, and 5 within a step) | 19, each the ledger by hand | 6; 49 |
| `chain-two-stays`, the record staying | the same 200,000 | 1, of answer 4's class | rows 2 and 3 (38 and 12), row 5 (2), **none of answer 11's** | 8, the ledger and the record both by hand | 65; 318 |
| `exhaustive-chain`, from a chain of four certificates | 1,336,336, 287,760 with a compaction | 14, each of answer 11's class | rows 2 and 3 (8), **answer 11's class (14, and 14 within a step)** | 1,766, the ledger by hand | 15; 3,223 |
| `exhaustive-carried`, from the same with copy 0 compacted | 1,336,336 | 10, each of answer 11's class | rows 2 and 3 (5, and 1 within a step), **answer 11's class (1,595, and 1,537 within a step)** | 82,292, the ledger by hand | 43; 1,460 |

"Within a step" is `one-loss`, a copy narrower after its own step than just before it. From the
compacted start every copy's statements are in the ledger alone, which is why answer 11's class is
counted there in the thousands: any history that takes the ledger into the copy from before by a
merge with no deletion record and then loses it there admits `c0` in that copy.

**Answer 11's class, shrunk**: `compact 0 ; renewcert 0 c0 ; merge kp_other 1 0 ; del 1 (led) 0`,
four steps from the chain of four certificates: copy 0 compacts, moving the statements of the three
certificates given up and deleting their records; copy 1, which synchronized after the first renewal
and still holds `c0`'s admission, takes copy 0 in by Overwrite if newer, which brings the ledger and
no deletion record; the ledger is then deleted in copy 1 with no deletion record, and copy 1 admits
`c0`, beyond its ideal and wider than the same history with no compaction, where Overwrite if newer
brings copy 1 the record of `c0` given up. The same with the record staying admits nothing. From the
random histories the shortest is six steps, a Create new IDs and a KeePassXC merge among them, the
ledger deleted with no deletion record before Overwrite if newer carries copy 0 into the copy from
before.

**Answer 4's class**, `renewcert 0 c0 ; compact+ 0 (renewcert 0 c0) ; merge kp_sync 0 1 ; edit 0
(led) ; takeaway 0 c0 old ; reseal 0`, fails the same with the record staying: the ledger edited
stops copy 0, the take-away is refused there and written in the store with no compaction, so the
sealed copy admits `c0`, which no decision of the history took away. It loses no decision; it is the
stop answer 4 accepted.

**Served where the store with no compaction stops**, always within the copy's own ideal: the ledger
names the summary entries and the records it replaced, so a deletion record of any of them deleted
by hand is answered in the compacted copy and unanswered in the other, and a record the compaction
moved and a copy from before edited is deleted by the compaction's deletion record where the other
copy reads it as damage. **Narrower**: the ledger's loss refusing (D10's cost), and a deletion by
hand of "the newest summary entry" or "the ledger" landing on another entry in the two plays.

## 9. On files

**`bridge`**: 2,000 histories of the chain's alphabet, 9,522 steps compared, after each the file the
Encoder writes read by read.py and held to the model's fold, the state, the authority, the
admissions, the ledgers in force and their names and the statements by carrier: none differing.
Broken in a scratch copy, read.py not reading the `KPG.W` strings differs in 4 steps of 300
histories, which is how rarely a random history compacts over a statement.

**`cells`**: eleven histories on two real databases, every merge both ways by KeePassLib's five
methods and four `keepassxc-cli` releases, 234 cells, each played on files beside the same cell with
no compaction played on files as well, then a pairing. **In no cell do the file and the model
disagree**, entry by entry or in the read; no cell is beyond both copies.

| History | Cells | Equal to no compaction | Wider, and beyond its own ideal | Narrower |
| --- | --- | --- | --- | --- |
| the three shrunk prefixes of D3s, D3, D3g, D3ng | 108 | 108 | 0 | 0 |
| D1, D2, D4, D5, D9 | 90 | 90 | 0 | 0 |
| D10 (sealed, deletion record), D11 (sealed, none) | 36 | 2 | **14**: Overwrite if newer, Overwrite existing, Keep existing and the four KeePassXC releases into the copy from before, `c0` admitted | 20: the client's current certificate refused |

The cells marked WIDER by the oracle outside D10 and D11 are Create new IDs into a copy that stays
stale (§640), equal to the store with no compaction in each.

## 10. Growth, and a ledger of 30,000 statements

**The growth run** (`growth`), one gate, ten clients, each write a renewal or the give-up of the
certificate before it, a compaction every 500 writes:

| After | Summary entry | Ledger | Records of kind withdrawn present | File |
| --- | --- | --- | --- | --- |
| 1,000 writes | 314 bytes, 1 item, `after` empty | 1 record: 1 `KPG.S` string of 49,829 characters, 1 `KPG.W` string of 117,855 characters carrying 498 statements | 0 | 95,671 bytes |
| 10,000 writes | 315 bytes, 1 item, `after` empty | 1 record: 2 `KPG.S` strings of 496,483 characters, 5 `KPG.W` strings of 1,188,621 characters carrying 4,997 statements | 0 | 1,061,259 bytes |

A statement takes 238 characters of a `KPG.W` string, as the plan estimated (240); the room after
10,000 writes is a summary entry naming 1 identifier and holding 2 items, where with the items left
in the summary entry it would hold 4,997.

**A ledger carrying 30,000 statements** (`big`), read by read.py from a dump: 28 `KPG.W` strings,
7.1 million characters, read whole in about 0.2 to 0.3 seconds (Python); the same 30,000 statements
as records each restated by an item leave the summary entry 30,002 items, past the ceiling of 9,999,
and read.py stops the store for want of room, in about 1.5 seconds. The model reads both whole,
holding no ceiling.

## 11. The vectors

`vectors.py --carry` prints every file held today the same bytes as the branch's records and as
`tests\Shared` at `b976899a`, line ends aside (12 files; `StoreWriteAutoVectors.json` as
`recorded-auto` holds it), and adds `StoreCarryVectors.json`, a family file of its own, 3.7 MB:
three ledgers (a compaction's naming a summary entry and both withdrawn records of the records file
and carrying their statements, with no `from` and with a `from`; a ledger carrying statements and
naming nothing; a ledger of 1,200 invented statements, its first `KPG.W` string full and the rest in
a second); seven stores of the family `carried:` with read.py's answer (a statement a ledger alone
carries, naming the first of two renewals; the record beside the ledger; a stale summary entry's
item beside it; two ledgers in force; the ledger lost, the deletion record naming nothing; a record
nothing restates, stopped; a `KPG.W` string that does not read, damage); and 24 sequences (D3s 1 to
6, D3, D3t, D3g, D3n, D3ng, D1 with five renewals, D2, D4, D5, D6, D8, D9, D10 into the copy from
before by Overwrite if newer, D11, D12, D13, D14 and D15 at the line of 2), each step with its file,
read.py's answer, `ledgerRead` and `chainRead`. `compare_carry.py vectors` checks the family file:
every ledger's strings in their form, and every store read as the measurement has it.

## 12. Where the model sharpens the plan

1. **The record moving makes the ledger's loss wide, not only refusing** (sections 2 and 7). The
plan's question 2 named the cost of the other choice as every client that ever renewed pairing
again. The model finds a second cost: the ledger's loss in a copy, a single hand deletion, lets
every copy that never received the statement admit the certificate taken away after a merge with no
deletion record. Where the record stays, the loss costs what it cost before the move: a stop, a
seal, and the seal's ledger carrying every statement again. 2. **The plan's section 2.2 has the
record unnamed**; under answer 11 it is named in `KPG.S` and deleted, so a stale copy's record
arriving later is deleted by its next write (D6), and a ledger carrying statements may name nothing
at a seal, which then holds `KPG.W` strings alone. 3. **The ledger must be composed from every
carrier**, items of stale summary entries and deletion records among them, but leaving a statement
out costs room, not a decision (section 6): the write keeps the item. The product's composition
should read `TakeStatements` whole all the same, or the compaction never ends having something to
do. 4. **Equal is the property, with two counted exceptions** (section 8): a copy that serves within
its own ideal where the store with no compaction stops (the ledger answers a deletion record of a
summary entry or of a moved record that the other copy cannot answer, and a moved record edited in a
copy from before is deleted by the compaction's deletion record), and a copy narrower than it (the
ledger's loss refusing, and a fault by hand landing on another entry). Neither grants anything
beyond the copy's ideal. 5. **"The same history with no compaction" needs the save**: a compaction
written at OK leaves the database waiting for its save, and in that history the copy has to wait as
well, or a hand fault that the waiting copy refuses lands in the other alone. And a press held
beside acts that is not written writes its acts nowhere in the model without the automatic
compaction, where the product of pull request 4 writes them. 6. **The admission that expired stays**
(answer 13) costs nothing the model can see: every reading with it equals the store with no
compaction, and the gate's check of the dates refuses it.

## 13. What the product needs

- **`STORE.md` §611, §623, §624, §625, §627, §643, §648 and §658**, as the plan's 6.1 has them, with
  the ledger's `KPG.W` strings in the form of section 3 and the record deleted and named as answer
  11 has it.
- **A decision on section 2's finding before building**: with the record moving, the ledger deleted
  by hand widens a copy from before through a merge with no deletion record. Either the record stays
  (the plan's recommendation, measured here as the control, never wider), or the class is accepted
  in §639 as a row of its own (one entry deleted, the ledger, and a merge that carries no deletion
  record), with the documents stating that the ledger then carries decisions and that its loss can
  admit a certificate taken away in a copy that never received the statement.
- **Reading**: `StoreInForce.TakeStatements` uniting the ledgers' statements with the records', the
  items' and the deletion records', a deletion record a ledger carries answered, a record a ledger
  present carries counted as restated, a `KPG.W` string that does not read being damage;
  `JsonBodyTests` pinning an object of about 1,100 members and 262,144 characters.
- **Writing**: no item for a statement a ledger in force carries; the compaction's and the seal's
  ledger carrying every statement in force; `CompactActs` having something to do while a statement
  or a record of the kind is still to move.
- **Tests from `StoreCarryVectors.json`**, and `StoreCompactionMergeTests` playing D2, D3, D3g,
  D3ng, D4, D9 and D10 by each of KeePass's five methods both ways, each pinned to the same sequence
  with no compaction, D10 pinned as measured.

## 14. What was not run, and why

- **The product**: nothing of it is built. The page, the dialog and the press in a window, and the
  cost of a hold beside a ledger carrying 30,000 and 300,000 statements in C#, are the product's
  (the plan's 5.5).
- **D3s on files** is played as its three prefixes, each through every merge, which holds the six
  cells and more; **D6, D8 and D12 to D15** ran in the model alone; **D12 at the real ceiling** is
  `big`'s comparison, a dump composed in the probe rather than a store frozen by writes.
- **Three copies on files**, a phone, and a merge program outside KeePassLib and `keepassxc-cli`.
- **Overwrite existing and Keep existing apart from Overwrite if newer in the model**, which merges
  the three as a single method; on files each ran apart.

## 15. The record staying, as built

The maintainer's answer 15 reverses answer 11 on section 2's finding: the record of kind
`withdrawn` stays where it is, and the ledger carries its statement as a second carrier. Two
things were measured in that form on 2026-11-30, in the family's configuration `-Items` and the
print `vectors.py --carry --stays`; the family's `RUN.md`, section "The record staying", has the
commands, both runs' times and the comparisons, and the records are `recorded-carry-stays\` and
`recorded-items\`.

**The vectors.** `StoreCarryVectors.json` printed with the record staying: no ledger of any
sequence names a record of kind `withdrawn`, no compaction or seal takes such a record away, and
23 of the 24 sequences write otherwise than the print with the record moving (D14 alone the
same). Among the `records`, the ledger a compaction writes is printed in that form, naming the
summary entry it replaces and carrying both statements, in the place of answer 11's ledger,
which names both withdrawn records as well and which no compaction writes with the record
staying. Five of the seven stores of the family `carried:` hold a ledger naming a record whose
statement it carries, answer 11's form; they are reading vectors of what read.py makes of such a
ledger and are kept. Against the product's print at `9147217c` the file differs in that record
alone. Every other file prints the same bytes as before.

**The items trigger.** The product compacts first at a write of its own also where the summary
entry's items are past their line and a compaction moves statements out of them, in the rule
`Movable > 0 && (Items >= MaxItems || (ItemsFull >= 50% && Items - Movable below 50%))`. Measured
in that form (`full`) and in two controls, `kept` (the second clause alone) and `any` (a
statement to move and the items at the line), at a line of 3 items and a ceiling of 6 in the
model, which holds no ceiling of its own: `-Auto`'s searches, random parts and exhaustive part
with the acts of a certificate taken away in their alphabets, the chain's alphabet of this
report, C1 to C16, and D1 to D15 with D3 and its variants, every history over two or three
copies with the record staying and held to the same history with no compaction.

**The verdict: no counterexample of the items trigger.** In every part and every form no write
that compacted first leaves its store stopped or changes an answer, each reads as the compaction
and the act written apart, no copy serves while a deletion record of a summary entry or a ledger
is unanswered, no summary entry restates a carried statement, `carried-lost` falls only where a
ledger was deleted or edited by hand (305 histories in nineteen parts, each of that class), and no
copy ends beyond its own ideal outside the accepted classes (§639 rows 1 to 4, decision 9 and the
start's accepted class). The sequences hold: 200 cells in each of four configurations, none beyond
its own ideal or wider than the store with no compaction.

**Three histories wider than the store with no compaction outside the ledger's loss**, all at the
names' line of 2, none of the items trigger, and none beyond its copy's own ideal but the third,
which is of an accepted class. They are reported as found; nothing was designed around them.

- `pair 1 ; edit 0 (head new) ; takeaway 1 c1 old ; merge kp_sync 0 1 ; giveup 0 c0 new ;
  reseal 0`, shrunk from `chain-two-lines`: copy 1's take-away compacts first, and its ledger
  names copy 0's summary entry, which copy 0 has edited by hand. With no compaction copy 1's
  write deletes that summary entry again with a deletion record newer than the edit, the merge
  deletes the edit, and copy 0 serves again; with the compaction the deletion record stays as old
  as before the edit, the edit survives the merge, and copy 0 stays stopped. Copy 0's give-up is
  refused there and written in the store with no compaction, so after Seal again copy 0 admits
  `c0`, which no decision took away. Within its own ideal; it fails the same with the items
  trigger off, and with Compact store pressed before the take-away and no compaction at the
  plugin's own write at all, with the record staying and moving alike.
- `padd 0 pg ; renewcert 0 c0 ; merge xc 1 0 ; del 1 (head new) 0 ; recreate 1 ; merge xc 1 0`,
  from `compact-two`: the summary entry deleted by hand stops the copy that compacted, whose only
  summary entry in force it was, where the store with no compaction still holds an older summary
  entry in force; Recreate is refused there and written there, and after the merge the copy that
  compacted serves the old authority and its clients. Within its own ideal; the same with the items
  trigger off.
- `compact+ 1 (padd 1 pg) ; compact+ 0 (giveup 0 c0 old) ; compact 1 ; merge kp_other 1 0 ;
  del 1 (wd) 0 ; del 1 (head old) 0`, from `compact-long`: §639 rows 2 and 3, a decision and its
  summary entry deleted by hand with a merge that carries no deletion record; the history fails
  `safety` as well, and the store with no compaction stops instead because its hand deletion of
  the oldest summary entry lands on another entry.

The first two are a stop that the store with no compaction does not have, refusing an act that
the store with no compaction writes, as answer 4's class does for the ledger; here the stop comes
of a summary entry edited or deleted by hand, and in the first of them of the compaction leaving
the deletion records of the summary entries its ledger names as old as they were.

**How often each form fires.** The writes that compacted for their items alone, the names' line
off, in twenty rounds at copy 0 of a renewal, the give-up of the certificate before it and a
profile name added or removed (sixty writes):

| Start | Line and ceiling | Kept items | `full` | `kept` | `any` |
| --- | --- | --- | --- | --- | --- |
| the design's | 3 and 6 | 2, below the line | 18 | 2 | 20 |
| the seeded store | 3 and 6 | 36, past the ceiling | 20 | 0 | 20 |
| the seeded store | 30 and 60 | 36, past the line and below the ceiling | 1, moving 16 statements | 0 | 20 |

Where the kept items are below the line, the product's rule compacts about once for every
statement, as `any` does, until the kept items pass the line (the removals of a profile name are
items a compaction keeps); `kept` then never fires again and the statements stay items. Where the
kept items are past the line and below the ceiling, the rule lets the statements gather until the
items reach the ceiling and compacts once, moving them all, where `any` compacts at every
statement; `kept` never fires and the items pass the ceiling. Where the kept items are past the
ceiling, every write with a statement compacts, under `full` as under `any`. In the random parts
the histories with a write that compacted for its items alone are, under `full`, `kept` and
`any`: 13,598, 13,585 and 15,331 of 200,000 from the design's start; 18,892, 3,908 and 19,223 from
the seeded start, whose copy 0 keeps 36 items; 6,159, 6,159 and 6,191 of the chain's 200,000.

**What the product needs.** The vectors from `recorded-carry-stays\vectors\`, the record of the
compaction's ledger among them; the rule as measured. The model holds no ceiling, so the clause
`Items >= MaxItems` is measured at a ceiling of twice the line in items counted, not at a store
frozen by its room on files.

**Not run.** The items trigger on files (`cells`, `merge-files`, `bridge`), the page and its line
in a window, and the product.
