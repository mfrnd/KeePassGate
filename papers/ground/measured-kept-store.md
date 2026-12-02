# Measured: keeping one store among several

Where records of the plugin's store stand under more than one store key, the store is split and the
gate serves nothing (`STORE.md` §649); the operator ends it by keeping a store. The store chooser's
plan (sections 2 and 4) writes the choice as a keep record under the key kept for every other key
found, each naming in `after` every keep record read under any key found, and a summary entry
restating them, deleting nothing. This report measures that write before anything of it is built in
the product, in the model, over the files `store.py` writes of the model, and on real files, with
the maintainer's answers of 2026-12-01 taken as the design: the other store can be kept later from the
Store page (answer 1), and a store stopped for damage under its key alone cannot be kept (answer 2).
It was run on 2026-12-01 in the family `spikes\storage\probes\store-as-a-whole\` on the branch
`spikes/storage-survival`, over `0953bab2`, as `run.ps1 -Keeps`, with its record in
`recorded-keeps\`; the family's `RUN.md`, section "A store kept among several", has the commands,
both runs' times and the comparisons. Nothing ran in a window or on a phone: the files of the parts
on files were made and changed by KeePassLib 2.62 and merged by KeePassLib or `keepassxc-cli` 2.4.2,
2.6.6, 2.7.12 and 2.8.0.

**How to read it.** As in `measured-started-again`: `K` is the key of the store every history starts
with, whose first authority is `a0` and whose client is `c0`; `K4`, `K8` and so on are keys a
Create, a start again or another copy made, each with the authority of the same number; `F3` and so
on are keys of a file from outside, of no lineage of the database. A copy is printed as its state,
the authority it serves, the key that stands, the keys set aside, the clients admitted and what the
node N gives. A copy's **own ideal** is the same file had every record it ever received arrived by a
perfect transport, read under every key of the database's lineage that no keep record it holds sets
aside; once a keep chooses a key from outside, the oracle reads that key as of the lineage from then
on, so that the copy is held to the kept store's own ideal (the plan's 4.4). **The store with no
keep** is the same history with every keep left out and a keep beside an act written as the act
alone: a copy that serves is held there to what the same copy serves, and where it is split there,
to its store under the key the copy serves under, read alone, until the two histories part. A
**counterexample** is a history in which a copy is wider than its own ideal, serves under a key its
own ideal sets aside, or is wider than the store with no keep, outside the classes `STORE.md` §639,
decision 9, the plan and `measured-started-again` accept.

## 1. The verdict

**The keep is safe where no entry that carries a store key is deleted or edited by hand.** There, no
keep leaves a copy wider than its own ideal or serving under a key its ideal sets aside: in the
design's twelve configurations over two and three files with no such deletion (480,000 histories),
in every sequence of five steps over two copies with a keep of either key (7,962,624) and of four
steps with a keep record's deletions (614,656), in 800,000 random histories of the acts of a store
started again and kept over two and three copies, and in K1 to K15 in the model and on files by
every merge. **After every keep exactly the key kept stands** (`keep-settles`, never failed), and
merges alone converge. The only failures there are answer 1's, by design (section 6.3).

**Two classes are new, each shrunk and replayed on files, and no row accepts either today.**

- **The kept key lost** (K1d; section 6.1). A keep writes nothing under the keys it sets aside, so
  once the entry that carries the kept key is deleted or edited by hand, the keep records under it
  are read no more and a store it set aside stands alone again, served with its own clients and
  rules. A single deletion by hand suffices: `del 1 ('auth', 'a0') 0 ; create 1 ; merge kp_sync 0 1
  ; keepstore 0 K ; save 0 ; del 0 ('auth', 'a0') 1` serves `a4` and admits copy 1's client. It is
  the class the first form of the start fell into before the stop (`measured-started-again` 9 and
  10.1), and the keep has no stop.
- **A store from outside served once the database's key is lost** (K6d; section 6.2). The
  database's first authority deleted or edited by hand loses its key (decision 9), and a file from
  outside with a whole store under a key of its own, merged in, is then the only key found: it
  stands and is served with no dialog, its authority pairs, and keeping `K` is refused since `K` is
  found nowhere. This needs no keep: it is the reading of §649 as built, reached once the model is
  given a store from outside that is whole.

**Accepted, and counted.** The operator keeping the store from outside (`kept-other`, §639's
operator who keeps the wrong store, 13,332 keeps, every one held to the kept store's own ideal and
none wider); the holder of the database's key (K7, §639); a store set aside kept later from the
Store page (answer 1), which takes back the start or the keep that set it aside, wider than the store with
no keep in 14,729 histories by design; a store kept once a start's new key is lost (K9), the choice
Seal again makes over a stop (`measured-started-again` 7); and the classes of a store started again,
decision 9 and §639 rows 1 to 3, which every part shows as before.

**With the stop** (the maintainer's answer 5, section 15): the keep writes a stop under each key it
sets aside, and 6.1 is closed; the class left is the kept key and the stop both lost by hand, the
shape `measured-started-again` 9 leaves for the start. 6.2 is unchanged and accepted (answer 6).

**A retirement under its own key alone** (section 16): the model counted a retirement under any key
held, against `STORE.md` §614, and is corrected; K6a's split store is answered under the database's
authority and the foreign authority both, as the product answers it, and nothing else of either
record of the keeps changes. One history of the design's search failed only as first measured.

## 2. The design measured

- **A keep** (`keepstore`, `crdt_model.KEEPS`): under the key kept, a keep record naming each other
  key found, standing or set aside (O1), each naming in `after` every keep record the reading read
  under any key found, as a record, an item or a deletion record (`keptread`); then the summary
  entry under that key, which restates every keep record under it, stops among them; nothing
  deleted under any other key. Written into the open database and kept by the next save (O5).
- **Offered** where more than one key is found: on a split store for a key that stands, and, by
  answer 1, for any key found, a single standing key kept again excepted.
- **Kept** where the store under that key read alone (`fold(only=key)`, the plan's `AsIf`) is whole
  and of the plugin's format, or stopped by a keep record no summary entry restates and by nothing
  else, which the keep's summary entry restates (a start's stop, K9); refused for damage, a summary
  entry lost, a later format or no store under the key (answer 2, K15). On files, a keep whose write
  would leave the summary entry past the items' ceiling is refused, and one past the names' ceiling
  compacts first in the same write (K10).
- **The writer's guard**: a keep whose write deletes the last entry carrying the key kept is refused
  and put back, as every write of the product is (section 11, 3).
- **A keep beside an act** (`keepstore+`, K11): the keep first and the act composed over the kept
  store, in a single write with a single summary entry.
- **The controls**: the keep naming the standing keys alone (O1's failing form, K13) and naming
  nothing in `after` (K3e).

## 3. What was implemented

**In the model** (`crdt_model.py`, each line marked "ADDED (kept store)"; with `KEEPS` at its
default every output prints as before, which the parts named `earlier-` hold): `KEEPS`, `KEEP_LATER` (answer
1) and `KEEP_FORM`; `fold` reading under a single key (`only`) and taking every keep record as
restated (`restated_kept`); the acts `keepstore` and `keepstore+`, `keep_key`, `keep_refusal`,
`keepable` and the writer's guard; `foreign`, a store from outside under a key labelled F: plain (a
retirement holding the key and naming no authority of the database, a version granting rw at N and
a summary entry restating both), with an authority and a retirement naming `a0`, or by the holder of
the database's key with a keep record naming it; the oracle reading a key from outside once a keep
chose it; `keepstore` in the alphabet; the property `keep-settles`; `pick` of the newest authority.
The act is named `keepstore` because `keep` is the model's act of the authority chooser.

**On files.** `read.py` reads the store under a single key found (`only`), with `keptAlone`, whether
what stops it is a keep record no summary entry restates and nothing else, room included;
`bridge.py` gains `keeps()` and writes a store from outside as a merge brings it. `store.py` needed
nothing: the keep record of the choice is the record a start writes, of the same kind and form.
`probe/keep.py` holds the sequences and plays them on files; `model/keep_runs.py` plays them and the
searches in the model; `vectors.py --keeps` prints the vectors and `compare_keeps.py` holds them.

## 4. What was run

| Part | What it is | Size |
| --- | --- | --- |
| `cells` | K1 to K15 but K10 and K11, with K3e, K5b, K12c, K1d and K6d, on real files, every merge both ways by KeePassLib's five methods and four `keepassxc-cli` releases, then the acts that follow, a keep among them, each held to its own ideal | 19 sequences, 342 cells |
| `together` | K11: a keep and a revocation, a name, a rule or a pairing in a single write against the keep and the act apart, on real files | 4 |
| `room` | K10: the kept store at the ceiling of its names and of its items, read under the key alone, kept and read again, in the configuration of the compaction | 2 stores |
| `dialog` | what the chooser's list shows of every key found, from read.py's reading under each key alone held to the model's, and each key that can be kept kept | 9 stores, 19 keys |
| `random` | random histories of starts, keeps, deletions by hand, files from outside and merges on real files, by Synchronize, Overwrite if newer and KeePassXC 2.8.0 | 300 histories, 1,800 steps |
| `model-hand` | the 19 sequences of `cells` in the model, Create new IDs among the merges; K11 in the model | 152 cells |
| `laws` | the marking over the 15 hand-made sets of `measured-started-again` and a sixteenth, and over random sets with the law of a keep | 20,000 sets, 52,661 keeps |
| `exhaustive-4`, `-4-noauth`, `-5` | every sequence over two copies with a keep of either key: to 4 steps with deletions by hand and Seal again; to 4 with a keep record's deletions alone; to 5 with none | 1,336,336, 614,656 and 7,962,624 |
| `keeps-two`, `-three`, `-long`, `-hand`, `-hand-noauth` | random histories of the acts of a store started again and kept, each held to the store with no keep; `hand` with deletions and edits by hand, Seal again, deletion records cleared, Create new IDs and files from outside | 200,000 each |
| `search-2`, `-3`, `search-noauth-2`, `-3` | the design's twelve configurations over two and three files with `keepstore` in the alphabet | 20,000 a configuration, 960,000 |
| `bridge-two`, `bridge-hand` | every file of random histories written by the Encoder, read by read.py and held to the model, and where more than one key is found, read.py's reading under each key alone held to the model's | 2,000 histories each |
| `earlier-` | with `KEEPS` off: `-Starts`' cells, model-hand, laws and bridge-hand, `compact_runs.py hand`, `auto_runs.py hand 3` | 6 parts |

The store is the store of a store started again (`measured-started-again`: the store as decided,
the answers, Seal again, `STARTS` and `START_STOPS`), with `KEEPS` on; `room` runs in the
configuration of the compaction with the compaction at the plugin's own write. **Every part ran
twice** (section 14).

## 5. The sequences

What the copy merged into reads after the merge and after the acts that follow, on real files, by
every merge both ways; the model gives the same in every cell. 342 cells; no step where the file and
the model disagree, entry by entry or in the read.

| Sequence | The merged copy, then the keep | Holds |
| --- | --- | --- |
| **K1** two first authorities made apart, copy 1 pairing `c1` and setting N to rw, synchronized both ways; copy 0 keeps `K`, adds `pg`, pairs `c2`, sets N to r | `a0` under `K`, `K4` aside, `c0 c2` admitted, N r, in every cell but Create new IDs into copy 1 (split) | copy 1's client and rule count for nothing wherever the keep record reaches |
| **K2** the same, copy 0 keeping `K4` | `a4` under `K4`, `c1 c2`, N rw; `c0`'s renewal refused | copy 0's own store set aside, copy 1's in force |
| **K3** each copy keeps a store apart, then the copy merged into keeps `K` and is merged into the other | split, both keys standing, nothing served, in every cell; the keep names both earlier records; after it both copies `a0` under `K` | copies that keep apart are asked again, and the answer settles every copy it reaches |
| **K3e** K3 answered by a keep naming nothing in `after` (control) | split after the keep, in every cell | `after` has to be every keep record read |
| **K4** K1's base kept at `K`, synchronized into copy 1; copy 0 keeps `K4` later from the Store page | `a4` under `K4` in every cell but Create new IDs into copy 1, which stays stale; keeping `K` once more serves `a0` again | answer 1: a later keep takes the earlier back |
| **K5** T14 (a start, the new key lost and Seal again at copy 0); the new key comes back | Synchronize carries the deletion record: a single key found, nothing to keep; every other merge into copy 1, and KeePassXC into copy 0: split, `K` and `K4` standing; the keep of `K` serves `a0` with `c0` | the circle Seal again leaves once the new key comes back is settled by a keep |
| **K5b** K5 keeping the new key | `a4` under `K4` with its client; by KeePassXC into copy 0, whose own deletion record keeps `a4` out of force, the store under `K4` is kept with no authority and serves nothing | a key found from an entry beside its own deletion record is kept with no authority |
| **K6** a file from outside: a retirement holding `F3` and naming no authority, a version granting rw at N, a summary entry | split in every cell but Create new IDs into copy 0; the keep of `K` serves `a0`, N r, the foreign version passed over | the file from outside stops the gate, and the keep ends it |
| **K6a** the same with an authority `f4` and a retirement naming `a0` | as K6; the foreign retirement retires nothing once `F3` is set aside | |
| **K7** the holder of the database's key: `f4` under `F3` and a keep record naming `K` | `f4` under `F3`, `K` aside, with no dialog, in every cell; a pairing admits under `f4`; keeping `K` later serves `a0` again | §639, accepted; answer 1 takes it back |
| **K8** K1's base kept at `K` at copy 0; copy 1, stale and split, starts again | `a8` under `K8`, `K` and `K4` aside, in every cell; copy 0's keep record counts for nothing | a start replaces every keep, made apart or not |
| **K9** T6's merged file started again, the new key lost: `K4` and `K9` standing, each with a stop | split; `K4`, stopped by its stop alone, is kept: whole, `a4` served | 6.3 |
| **K12** three first authorities, merged | split, three keys standing; the keep of `K` names both others | |
| **K12c** copy 1 kept `K4` over copy 2's key first, a chain | `K` and `K4` standing, the third aside; the keep of `K` names both, all settled | O1 |
| **K13** K12c kept at the standing keys alone (control) | split after the keep: the key the chain set aside stands again | O1's failing form |
| **K14** copy 1's store merged in; Create new IDs | split by every merge but Create new IDs, which brings no key | §621 |
| **K15** copy 0's store raised to a later format | split; the keep of `K` refused (`outdated`); Start store again applies | answer 2, §652 |
| **K1d** K1, saved, then `a0`'s entry deleted by hand at copy 0 | **`a4` under `K4`, copy 1's client admitted, N rw**, wider than its own ideal in 6 cells, and given to copy 1 by Synchronize | 6.1 |
| **K6d** `a0` deleted by hand at copy 1, then a file from outside with `f4` | **`f4` under `F3` served alone** wherever Synchronize carries the deletion record; a pairing admits under `f4`; the keep of `K` refused, `K` found nowhere | 6.2 |

**Against every decision**, the import cells into a stale copy are wider where that copy stays
stale (K4, K8, §640), as in `measured-started-again`. **Beyond both copies** just before the merge,
7 cells, each of K1d: Overwrite if newer, Overwrite existing, Keep existing and KeePassXC into copy
1 bring `a0` back beside the keep record, and the copy serves `a0` where copy 0 served `a4` and copy
1 was split, within its own ideal. In the model the 152 cells give the same; the cells flagged are
those of K1d, K6d, K7 and K9, each of a class of section 1.

## 6. The classes

### 6.1 The kept key lost

**Shrunk**: `del 1 ('auth', 'a0') 0 ; create 1 ; merge kp_sync 0 1 ; keepstore 0 K ; save 0 ; del 0
('auth', 'a0') 1`. The keep under `K` sets `K4` aside; the deletion by hand of `a0`'s entry loses
`K`; the keep record under `K` is read no more; `K4` stands alone and is served, its clients
admitted and its rules in force. In the searches: `keeps-hand`, 58 histories (42 `aside-counts`, 6
`safety`, 6 `one-loss`, and 2 of each about a renewal answer); `exhaustive-4`, 10 sequences;
`search-2`, 1. With no deletion or edit by hand of an entry that carries a key (`keeps-hand-noauth`,
`exhaustive-4-noauth`, `search-noauth`), none.

**What it takes**: a single deletion or edit by hand of an entry the guard keeps from being deleted
on the tab (§635), the authority's entry of the kept store, or of each entry that carries its key.
Decision 9 accepts that a store key lost passes over what it held; here the loss does more, bringing
back a store the operator set aside. It is the shape the start had before its stop: a start writes,
under each key it sets aside, a keep record naming the new key that no summary entry restates, so
that the earlier store is stopped should the new key be lost. **What would close it, not measured**:
the same stop under each key a keep sets aside, named in `after` by the keep records so that it
counts for nothing while the kept key is found.

### 6.2 A store from outside once the database's key is lost

**Shrunk**: `foreign 1 auth ; edit 1 ('auth', 'a0') ; pair 1`, and `del 0 ('auth', 'a0') 1 ; foreign
0 plain ; create 0`. In `keeps-hand`, 517 histories (392 `safety`, 82 about a renewal answer, 35
`one-loss`, 8 `aside-counts`); in `random` on files, the 2 steps wider than their own ideal and 4 of
the 9 merges that gave what neither copy gave. **What it takes**: the database's first authority
deleted or edited by hand, which decision 9 accepts as a store key lost, and a file from outside
whose store under a key of its own is whole, merged in before or after. §649 holds that a file from
outside stops the gate because two keys stand; with the database's key lost, the outsider's is the
only key found. The keep does not reach it: keeping `K` is refused where `K` is found nowhere.

### 6.3 Accepted, and counted

- **A store set aside kept later** (answer 1): `restart 0 ; keepstore 0 K` takes the start back, the
  earlier store's clients and rules in force again, wider than the store with no keep in 14,729
  histories of the `keeps-` parts (3,472, 2,392, 5,788, 1,133 and 1,944), each shrunk to a start or
  a keep, then a keep of a key it set aside. Answer 1 offers every key a start set aside, for as long
  as its entries stay (S30).
- **The store from outside kept** (`kept-other`, §639): 4,926 and 8,406 keeps in `keeps-hand` and
  `-hand-noauth`, held to the kept store's own ideal; none wider.
- **The holder of the database's key** (K7, §639).
- **A store kept once a start's new key is lost** (K9; 4 `safety` and 4 `aside-counts` in
  `exhaustive-4`, 7 and 7 in `keeps-hand`): the keep is the choice Seal again makes over a stop, and
  what was decided under the lost key is out of the kept store while the oracle reads that key.
- **Copies kept apart**, split until a later keep settles them (K3), and a start beside a key
  another copy holds, split until a start or a keep (configuration A's convergence on the ideal,
  neither wider).

## 7. The searches

| Part | Histories | Failing a property that ends a history, by class |
| --- | --- | --- |
| `exhaustive-5` | 7,962,624 | **none** |
| `exhaustive-4-noauth` | 614,656 | **none** |
| `exhaustive-4` | 1,336,336 | the stop deleted beside the new key's carrier (`measured-started-again` 9): 928 `aside-counts`, 920 `safety`, 460 `one-loss`; decision 9: 64, 64, 32 and 8; the new key lost alone: 4; the kept key lost (6.1): 10; a store kept once the new key is lost (6.3): 4 and 4 |
| `keeps-two`, `-three`, `-long` | 200,000 each | answer 1 alone: 3,472, 2,392, 5,788 |
| `keeps-hand-noauth` | 200,000 | answer 1: 1,944; the start's keep record and its summary entry deleted beside the stop (§639 rows 2 and 3): 1 |
| `keeps-hand` | 200,000 | 6.2: 517; the stop deleted beside the new key's carrier: 263; decision 9: 61; 6.1: 58; §639 rows 2 and 3: 18; the new key lost alone: 15; 6.3: 14; answer 1: 1,133 |
| `search-2`, `search-3` | 240,000 each | the classes of `measured-started-again` 7: decision 9, the stop deleted beside the new key's carrier, row 1, outdated and split by starts; besides, 6.1: 1 in `search-2` |
| `search-noauth-2`, `-3` | 240,000 each | row 1, outdated and split by starts alone |

`keep-settles` failed nowhere. With the writer's guard, a keep that would delete the last entry
carrying its key is refused (section 11, 3). In `search-3`, a history of `measured-started-again`'s
classes once more: the holder of the key writing over a lost new key (`unreadable`), no keep in it.

## 8. The marking, the law of a keep, the bridge

The 16 hand-made sets read as stated, the sixteenth among them: B names C, and A, standing beside B,
names B alone with r1 in `after`, so that C stands again beside A. Over 20,000 random sets, **for
every standing key of every set of two keys or more, a keep under that key naming every other key
found with every relation in `after` marks that key alone standing**: 52,661 of 52,661, read.py's
marking agreeing in every set. The control naming the standing keys alone leaves another key
standing in 31,314 keeps over 9,371 sets.

In 4,000 random histories, every file the Encoder wrote and read.py read gave the model's state,
authority, keys and clients at all 20,786 steps; and at every step where more than one key was
found, read.py's reading under each key alone gave the model's state, authority, clients and
keepability, 5,487 readings, **0 differing**.

## 9. What the chooser shows, K10 and K11

**The list** (`dialog`): for each key found, from read.py's reading under that key alone, its
authority, clients, names, nodes granting and entries, and whether it can be kept, the model's fold
under the key alone agreeing in every row. The row of a file from outside is told from the
database's by its authority (`none` or `f4`), no client, no name and three entries, against `a0`,
its client, its name and five or six entries. A key set aside (K9's `K`, K12c's third key, K4's
`K4`) can be kept under answer 1. A key whose store is stopped by a start's stop alone reads
`incomplete` under it and can be kept; **its clients count 0** in the reading under the key, which
serves nothing until kept (section 11, 4).

**K10** (`room`): the store under `K` at the names' ceiling reads stopped for no room under the key
alone; the keep compacts it first in the same write and the store is whole after, the next summary
entry naming a single summary entry. At the items' ceiling, 9,998 items under the key alone have
room; the keep's keep record takes the 9,999th place and the store reads stopped for no room after
the write, so the keep is refused, and Start store again applies over the store before it.

**K11** (`together`, and in the model): a keep and a revocation, a name, a rule or a pairing in a
single write leave every entry but the summary entries the same bytes as the keep and the act
written apart, and the same reading.

## 10. The vectors

`vectors.py --keeps` prints the files of `--trim --refuse` with the choice added; `compare_keeps.py`
holds them to `tests\Shared` at `d8df076f`.

| File | Added | Changed or removed |
| --- | --- | --- |
| `StoreRecordVectors.json` | 2 records, `kept,`: the keep record over two first stores, naming the other key and nothing in `after`, and over the circle a start, a lost new key and Seal again leave, naming the stop, the start's keep record and the seal's in `after` | none; the `about` extended |
| `StoreMeaningVectors.json` | 8 stores, `kept:`: a key kept over two first stores, the circle and its settling, three keys, the chain kept rightly and at the standing keys alone (split), a key kept whose store held a stop, the circle Seal again leaves kept | none; the `about` extended |
| `StoreWriteKeepsVectors.json` | new: 25 sequences, the 19 of `cells`, K5o and K5bo (K5 and K5b merged by Overwrite if newer), K11a to K11d; every step with `keysRead` | |

**Every member the product reads today is unchanged**, checked by script: the two files that grow
hold every record and store of `d8df076f` the same; every other file is the same bytes as
`tests\Shared` at `d8df076f`, or at `20429a1d` for `StoreWriteSealVectors.json`, which `d8df076f`
holds in the form with the lists trimmed.

## 11. Where the model sharpens the plan

1. **The keep needs a stop, or the kept key's loss is a class** (6.1). The plan's keep writes under
   the kept key alone; the start's stop is what closed the same class for the start.
2. **Keepable is judged over the planned write, not on the reading under the key alone** (2.4 and
   2.3's state column): a store stopped by a start's stop alone reads `incomplete` and can be kept
   (K9); a store past the names' ceiling reads stopped and can be kept, the keep compacting first; a
   store with room under the key alone can be refused, the keep records taking the last items (K10).
3. **The writer's guard applies to the keep**: where the kept key is carried only by an authority
   the summary entry's write deletes as retired (its retirement gone by hand), the keep would leave
   no entry carrying its key and another key would stand. Refused, as every write of the product.
4. **The list's clients of a stopped store** come from the admissions in force, not from what the
   reading under the key serves, which is nothing while the store is stopped.
5. **Answer 1 offers every key a start set aside**, and keeping it takes the start back, a start
   made to shut a client out included (6.3); the row of such a key can tell that Start store again
   set it aside.
6. **A key found from an entry beside its own deletion record** (K5b by KeePassXC) is kept with no
   authority and serves nothing; Create applies after it.
7. **A store from outside served once the database's key is lost** (6.2) belongs to the reading of
   §649 as built: the keep cannot reach it, the key kept being found nowhere.
8. **`after` matters, and so does naming every key found**: K3e and K13, the two controls, stay
   split.
9. **Synchronize settles K5 before any keep**: the new authority's deletion record wins, a single
   key is found and nothing is offered.

## 12. What the product needs

- `KeepActs`: under the key kept, a keep record naming every other key found, `after` the reading's
  `KeptRead`, the summary entry restating every keep record under the key, the stops among them;
  nothing deleted under another key; the writer's guard on the key kept.
- Keepable over the planned write: whole and of the plugin's format after it, a start's stop
  restated, a compaction first past the names' line, the keep records counted among the items;
  refused for damage, a summary entry lost, a later format.
- A decision on 6.1 (a stop under each key a keep sets aside, or the class accepted by a row of
  §639) and on 6.2 (§649's sentence on a file from outside, where the database's key is lost).
- `StoreChoice`: clients from admissions in force; a key set aside by a start told apart.
- Tests over `StoreWriteKeepsVectors.json`, K13 and K3e as the failing forms, K7 as the accepted
  class, K1d and K6d as the classes of section 6.

## 13. What was not run, and why

- **The product**: the design is measured here before anything of it is built.
- **The dialog in KeePass's window** and the tab; **a key past the ceiling on keys**; **a store from
  outside in a database of its own** (its records are written into a copy of the database and merged
  from there, so a foreign root and store group are not run); **K10 in the model**, which holds no
  ceiling; **the stop under a key a keep sets aside** (6.1); **a phone** and **the slow key
  derivation**.

## 14. The two runs

`run.ps1 -Keeps -Parallel 4`, from the branch root in Windows PowerShell 5.1 under an ordinary user
token, ran every part twice. A trial run before the record, not kept, found a keep deleting its own
key's last carrier and the kept key's loss classed with decision 9; the writer's guard and the
classes were added. In run 1, `search-3` and `search-noauth-3` stopped in the replay that classes a
history, which counted no import's copy; they were run again with `-Parts` once it did, and their
outputs are the record's. **Every output of run 2 is the same as `recorded-keeps\` line for line**,
with the masks of `compare.py`, and the three files of vectors the same bytes but the line ends.
The times of both runs are in `RUN.md`; the longest part, `exhaustive-5`, took 3,037 and 2,957
seconds.

## 15. The stop under each key a keep sets aside (answer 5)

The maintainer's answer 5 of 2026-12-01 closes 6.1 by the means section 6.1 names: the keep writes,
under each key it sets aside, the stop Start store again writes under the key it leaves
(`measured-started-again` 9 and 10.1, `STORE.md` §632). Answer 6 accepts 6.2, which stays as
measured. This section measures the keep with the stop, run on 2026-12-01 on top of `cabe05c4` as
`run.ps1 -KeepStops`, with its record in `recorded-keeps-stop\`; the family's `RUN.md`, section "A
store kept among several, with the stop", has the commands, both runs' times and the comparisons.

### 15.1 The verdict

**K1d is closed.** With the stop, the kept key lost by hand leaves every store the keep set aside
stopped (one key left) or split (several), and nothing is served: the shrunk history of 6.1 leaves
copy 0 `incomplete` under `K4` and fails no property; every history of the first run's class, 58
in `keeps-hand` (43 histories), 10 in `exhaustive-4` and 1 in `search-2`, drawn again with no stop
and replayed with it, drawn and shrunk alike, fails none of `crdt_model.run`'s properties, so none
is wider than the copy's own ideal and none serves under a key its ideal sets aside; on files K1d
is no longer wider in any cell. **No counterexample, and no class the searches had not found
before**: in every part the class of the kept key lost is gone and every other class counts as many
histories as before or fewer, but answer 1's, which grows by those of the first run's histories
that, no longer ended by the lost key, go on to a later keep of a key a start set aside. **One class
is left, by design, and named below**: the kept key and the stop both lost by hand, the shape the
start leaves (`measured-started-again` 9), which no search drew and which K1dd plays. **Nothing
else changes for the worse**: K1 to K15 read cell for cell as before on files and in the model, the
key and client labels apart; `exhaustive-5` and `exhaustive-4-noauth` still fail nothing;
`keep-settles` failed nowhere.

**What the stop leaves, each shrunk to a sequence and played on files:**

- **The kept key and the stop both lost by hand** (K1dd). The class of `measured-started-again` 9
  for a keep: two deletions or edits by hand of entries of the plugin's own that the guard keeps
  from deletion on the tab, the stop under a key set aside and the entry that carries the key kept.
  The store set aside stands alone, whole, and is served with its clients. Shrunk, in the model:
  `del 1 ('auth', 'a0') 0 ; create 1 ; merge kp_sync 0 1 ; keepstore 0 #1 ; save 0 ; del 0
  ('kept',) 1 ; del 0 ('auth',) 1` serves `a0` under `K` with `c0` admitted, failing `safety` and
  `aside-counts`, classed by `keep_runs.kind_of` as this class, and the same with the two deletions
  in the other order. On files (K1dd: K2 with both deletions at copy 0) copy 0 serves `a0` with `c0`,
  and Synchronize carries that into copy 1. **No search drew it as a failure**: it needs a keep, then
  the stop rather than the keep record taken by `('kept',)` (the model takes the keep record with
  the highest identifier, which is the stop only where the key kept sorts after the key set aside,
  as `K4` after `K`), then the kept key's carrier, all in one copy. Nothing in the design closes it
  but a second carrier of the stop, which `measured-started-again` 9 leaves open for the start as
  well; no row of §639 names it for a keep today.
- **Seal again over a store the stop holds** (K1ds). Once the kept key is lost the store set aside
  is stopped by the stop alone, and Seal again keeps it, as it keeps a store a start stopped
  (`measured-started-again` 5): whole, its clients admitted, wider than its own ideal at `N` by
  Synchronize, the oracle reading the circle the seal's keep record and the keep's make. The class
  is the accepted one of a seal keeping the earlier store, `measured-started-again` 7. By a merge
  that carries no deletion record, the kept key comes back and the circle splits the copy merged
  into, which a later keep settles.

### 15.2 The design measured

`crdt_model.KEEP_STOPS` (off by default, so that every earlier output prints as before): the
keep's write begins, under each key it names, with a stop, a keep record naming the key kept with
an empty `after`, which no summary entry under that key restates; the keep records under the key
kept name every stop of the write in `after` beside what the form names, so that while the key
kept is found the stop counts for nothing. Once the key kept is lost the store under a key set
aside stands alone and is stopped by a record no summary entry restates (§624). Nothing else of
the keep changed: what it names, what it refuses, the writer's guard, the compaction first and
`keepstore+`. With the controls the stop is written and named the same way, so that K3e (nothing
read named in `after`) and K13 (the standing keys alone) stay the failing forms they were.

**Answer 1 through the stop.** The Store page's later keep of a key a keep set aside needs nothing
the keep does not already write: the stop under the key now kept is among the keep records read, so
its keep records name it in `after`, and its summary entry restates every keep record under that
key, the stop among them, which is the lift; it writes a stop under each key it sets aside, the key
kept first among them. The store under such a key reads `incomplete` alone, stopped by a keep record
alone, which the plan's `keepable` already takes (K9), so it is offered and kept. Measured in K4
(every merge both ways: the later keep serves `a4` under `K4`; keeping `K` once more serves `a0`
again; copy 1, stale with the first answer alone, takes the later keep wherever a merge reaches it,
Create new IDs apart, as before), in K4d (the later key then lost by hand: copy 0 reads `K` stopped
by the later keep's stop and serves nothing, Synchronize carries that into copy 1 and Seal again
there keeps `K` whole with `c0`; a merge that carries no deletion record brings `a4` back into copy
1, served as the later keep decided, within its own ideal), in `dialog` (a key set aside by a keep
reads stopped by a keep record alone and can be kept) and in `cost`.

### 15.3 What was run

Every part of `-Keeps` but those named `earlier-`, with `KEEP_STOPS` set; `k1d`, `cost` and the
parts named `earlier-keeps-` are new, and `laws` holds a law more:

| Part | What it is | Size |
| --- | --- | --- |
| `k1d` | the shrunk history of 6.1 step by step without and with the stop; every history of the first run's class drawn again with no stop (`keeps-hand` seed 93, `exhaustive-4` with faults, `search-2`), its count held to the first run's, then replayed with the stop, drawn and shrunk, held to `crdt_model.run` and, from `keeps-hand`, to the same history with every keep left out | 69 histories, 128 replays |
| `cost` | 2, 3, 4, 8, 16 and 32 first authorities made apart and synchronized, kept at `K` without and with the stop, on files the Encoder writes and `read.py` reads; then `a0` deleted by hand; then the second key kept later | 6 stores |
| `laws` | the law of a keep with a stop under each other key found, and the key kept lost | 52,661 keeps |
| `earlier-keeps-` | `cells`, `search-2`, `room`, `dialog`, `together`, `bridge-hand`, `model-hand` and `laws` with `KEEP_STOPS` off, held to `recorded-keeps\` | 8 parts |

`cells` adds K1ds, K1dd and K4d to the 19 sequences of section 5 (396 cells); `model-hand` the same
in the model; the vectors are printed by `vectors.py --keep-stops`. The run of `-Keeps` with no stop
was made once more beside it, every output held to `recorded-keeps\`.

### 15.4 K1 to K15 and the sequences beside them, with the stop

| Sequence | With the stop |
| --- | --- |
| K1 to K15, K3e, K5b, K12c, K6d | every cell on files and in the model as in section 5, the key and client labels apart (each stop takes a number from the world, so a later Create's key is numbered later); K6d, K7 and K9 flagged as before |
| K1d | **copy 0 `incomplete` under `K4`, served nothing**; Synchronize carries that into copy 1; a merge that carries no deletion record brings `a0` back into copy 1, which serves `a0` within its own ideal (beyond both copies, since copy 0 serves nothing and copy 1 was split); no cell wider than its own ideal, none serving under a key its ideal sets aside |
| K1ds | K1d and Seal again at copy 0: `a4` under `K4` with `c1`, N rw; by Synchronize wider than its own ideal at `N`, the accepted class of 15.1; by every other merge, split |
| K1dd | 15.1: copy 0 serves `a0` with `c0` before the merge, wider than its own ideal; Synchronize carries it into copy 1; a merge that carries no deletion record brings the kept key back into copy 1, which serves `a4` as the keep decided |
| K4d | 15.2 |

Of the 396 cells, 21 give what neither copy gave just before the merge, 7 each of K1d, K1dd and K4d,
each the lost key's entry brought back by a merge that carries no deletion record into a copy that
was split or stale, within its own ideal; 12 are wider than their own ideal at the merge, 6 each of
K1ds (15.1, the seal) and K1dd (15.1, both lost); 52 are flagged after it, those of K6d, K7 and K9
as before and of K1ds and K1dd. The file and the model disagreed in no step.

### 15.5 The searches with the stop

| Part | Histories | Failing a property that ends a history, by class, against section 7 |
| --- | --- | --- |
| `exhaustive-5`, `exhaustive-4-noauth` | 7,962,624, 614,656 | **none**, as before |
| `exhaustive-4` | 1,336,336 | the kept key lost: 10 before, **none**; the new key lost alone with a keep in the history: 4 before, none; decision 9 under a start with a keep: 8 before, none; every other class as before |
| `keeps-hand` | 200,000 | the kept key lost: 58 before, **none**; 6.2: 517 before, 507; the stop deleted beside the new key's carrier: 263, as before; decision 9: 61 before, 40; §639 rows 2 and 3: 18, as before; the new key lost alone: 15 before, 6; 6.3: 14, as before; answer 1: 1,133 before, 1,179 |
| `keeps-hand-noauth` | 200,000 | §639 rows 2 and 3: 1 before, none; answer 1: 1,944, as before |
| `keeps-two`, `-three`, `-long` | 200,000 each | answer 1 alone, 3,472, 2,392 and 5,788, as before |
| `search-2` | 240,000 | the kept key lost: 1 before, **none**; every other class as before |
| `search-3`, `search-noauth-2`, `-3` | 240,000 each | as before, line for line |

`kept-other` counts 4,926 and 8,406 keeps, as before. **Every class but answer 1 counts as many
histories as before or fewer.** The histories a class lost were ended before by a key a keep set
aside standing again, which the stop now holds; answer 1 gains 46 histories that, run on past that
point, keep a key a start set aside later.

**The 69 histories of the first run's class**, replayed with the stop (`k1d`): none of the 128
replays fails a property of `crdt_model.run`; of the 116 from `keeps-hand`, 40 fail nothing and 76
fail only the comparison with the same history with every keep left out, each shrunk to answer 1;
the 10 of `exhaustive-4` and the 2 of `search-2` fail nothing.

### 15.6 The marking, the bridge, the files

**The law of a keep with the stop**: over the 20,000 random sets of section 8, the 52,661 keeps with
a stop under each other key found, named in `after`, mark the key kept alone standing, `read.py`'s
marking agreeing in every one; with the key kept then lost, every key left standing holds a stop no
relation names, in all 52,661, one key left standing in 8,476 and several in 44,185. The hand sets
and the law without the stop print as before.

**The bridge** (`bridge-two`, `bridge-hand`): 20,785 steps compared and 5,487 readings under a
single key, **0 differing**; among the readings, more keys set aside read `incomplete` and
keepable, stopped by the stop alone. **`random`** on files: 300 histories, 1,801 steps, no
disagreement; 26 of 26 keeps settle; the 2 steps wider than their own ideal are 6.2's, as before; no
step serves under a key its ideal sets aside. **`room`**, **`together`** and **`dialog`** read as
before, but that in `dialog` a key a keep set aside reads stopped by a keep record alone and can be
kept.

### 15.7 What the stop costs

**Under the key kept, no room**: the stops are written under the keys set aside, and the keep
records are as many as before, so the next summary entry under the key kept names and holds as many
as without the stop (`room` and `cost`: `named 2, content 141`, the items the same). **In
characters**, each keep record and each item restating it names one stop per key set aside in
`after`, so the keep's write grows with the square of the keys: with 2 keys, 259 characters of keep
record, 227 of stop and a summary entry of 524 against 227, 0 and 492; with 32 keys (the ceiling),
31 stops of 7,037 characters in all, keep records of 38,719 and a summary entry of 36,644, against
7,037, 0 and 4,962. The same as the start's, whose keep records name every stop in the same way.

**A store set aside and later chosen comes back whole** (answer 1, K4, `dialog`, `cost`): the later
keep lifts the stop under it by naming and restating it, and the store reads `ok`, its authority
served (K4 on files: `a4` under `K4`, `K` aside, in every cell but Create new IDs into the stale
copy; `dialog`: the key a keep set aside, read stopped by its stop alone, kept and read `ok`), its
clients and rules counting again, which is what the 1,179 histories of answer 1 in `keeps-hand`
show against the same history with no keep; its summary entry holds one item more, the stop.
**Once the kept key is lost**, the stores set aside serve nothing until the operator acts: one key left is stopped and Seal again keeps it
whole (K1ds), several left are split and a keep or a start settles them, as without the stop with
three keys or more (`cost`: the kept key lost with 3 to 32 keys splits the store either way).

### 15.8 K6d

Unchanged, as answer 6 accepts it: the keep cannot reach it, `K` being found nowhere. K6d's cells
on files and in the model read as in section 5, and 6.2's histories count 507 in `keeps-hand`
against 517, the difference being histories that before ended on 6.1.

### 15.9 The vectors

`vectors.py --keep-stops` prints the files of `--keeps` with the keep in the form with the stop;
`compare_keeps.py vectors` holds them to `tests\Shared` at `d8df076f` and `compare_keeps.py first` to
`recorded-keeps\vectors\`.

| File | Against `tests\Shared` at `d8df076f` | Against the vectors as first measured |
| --- | --- | --- |
| `StoreRecordVectors.json` | every member the product reads the same, the `about` extended; 3 records added, `kept,` | the stop, and the keep records over two first stores and over the circle naming their stop, in place of the 2 without it; the start's 3 the same |
| `StoreMeaningVectors.json` | every member the product reads the same; 12 stores added, `kept:` | the 8 stores with the stops, and 4 of the stop's own: the key kept lost, stopped; two kept later, the stop restated and a stop under one; that key then lost, stopped; the key kept lost beside the stop deleted, whole (the class of 15.1) |
| `StoreWriteKeepsVectors.json` | new: 28 sequences, each step with `keysRead` | K1ds, K1dd and K4d added; 21 changed by the stop; K5, K5b, K6d and K15, in which no keep is played, the same |
| every other file | the same bytes but the line ends, `StoreWriteSealVectors.json` as `20429a1d` holds it | |

Checked by script, every member of another name than `kept,`, `kept:` and `keeps,` is the same as
first measured, and every member the product reads today is unchanged.

### 15.10 What the product needs

- `KeepActs`: under each key the keep names, first, a stop: a keep record naming the key kept with
  an empty `after`, which no summary entry under that key restates, composed as
  `AuthorityService.Started` composes the start's; the keep records under the key kept name in
  `after` every keep record read and every stop of the write. Nothing else of the keep changes.
- `keepable` as section 11 has it covers the stop: a store stopped by a keep record no summary entry
  restates and by nothing else is kept, its summary entry restating the stop, whichever command
  wrote it.
- Seal again over a store a keep's stop holds is the seal over a start's stop: the stop names a key
  found nowhere, so it is listed and lifted as built.
- `StoreChoice`: a key a keep set aside reads stopped by the stop alone and can be kept (answer 1);
  its row tells it from a store stopped for damage.
- `STORE.md` §649 and §639: the kept key lost closed by the stop; the kept key and the stop both
  lost by hand named as the start's section 9 class is; K6d as answer 6 has it.
- Tests over `StoreWriteKeepsVectors.json` in the form with the stop, with the four stores of the
  stop's own in `StoreMeaningVectors.json`.

### 15.11 What was not run

The product; the dialog and the Store page in a window; a key past the ceiling on keys; a second
carrier of the stop, for the keep as for the start; the kept key and the stop both lost as a
history the searches draw (15.1); a phone and the slow key derivation.

### 15.12 The two runs

`run.ps1 -KeepStops -Parallel 4`, from the branch root in Windows PowerShell 5.1 under an ordinary
user token, ran every part twice. Two trial runs before the record, not kept, reproduced each other
in every part, and led to the law with the stop in `laws` and to K1dd, played once the probe of
15.1 found the class no search had drawn; the record is two runs over the code with both. **Every
output of run 2 is the same as `recorded-keeps-stop\` line for line**, with the masks of
`compare.py`, and the three files of vectors the same bytes but the line ends. `run.ps1 -Keeps`
once more gave every output of `recorded-keeps\` line for line. The times are in `RUN.md`; the
longest part, `exhaustive-5`, took 3,078 and 3,094 seconds.

## 16. A retirement counts under its own key alone (K6a)

`STORE.md` §614 holds that a retirement under another store key retires nothing, and §656 answers a
split store's word under each authority that stands under each key that stands. The model read
otherwise: where several keys stood, it counted a retirement under any of them. In K6a the file
from outside brings, under `F3`, a retirement naming `a0`, so the model answered the split store
under the foreign authority alone, where the product answers under `a0` and the foreign authority
both. The model is corrected to the contract, and both configurations of the keeps were run again,
twice each, on 2026-12-02 over `86c9c21c`.

### 16.1 Where the rule was

In `crdt_model.fold`, which is the reading of every copy and of every oracle, the refusals were one
set over every key held, and three things asked it whether an authority was retired: which
authorities stand (`auths`), which admissions count (`valid` and `chain_of`, an admission whose
issuer is retired counting for nothing), and the writer's deletions (`write_head`, which deletes the
entry of a retired authority and the admissions it issued). `read.py`, the reading of the files,
did the same in `auths`, `valid` and its `chain_of`. With a single key held every retirement is
under that key and the two readings are one; they part only where several keys are held: a split
copy, and an oracle reading several keys of the lineage. The corrected fold works out the
retirements under each key (`retired_by_key`: a retirement present, an item of a summary entry, an
item by identifier or by tag and subject hash, a deletion record that tells of one) and asks each
question
under the key of the authority or the admission it is about; `read.py` the same. A witness of the
design (`T|`), which names no key, counts under every key, as before. `RETIRE_POOLED` keeps the
reading as first measured, as a control.

**Outside the keeps.** The start, the seal and every act of the plugin's own write under the single
key that stands, so none of them writes a retirement under one key that names an authority under
another. Two things in the model do: the file from outside with an authority of its own (`foreign
auth`, with `KEEPS` alone) and, in the design's search configurations F, I and K, the planted
authority and the planted retirement naming `a0` under the key `F`. Under `STARTS` the second
reaches the reading of a split store in every configuration built on a store started again: the
store started again itself, the compaction and those built on it. `retire_runs.py reach` measures
that reach (16.3): there the correction changes a split copy's `auths` and `valid` and nothing any
property reads, and no failure, so no earlier record changes. A split copy's `auths` and `valid`
are printed only by the vectors, `keep.py` and the bridge's line for a copy that serves nothing, and
the vectors of every family before the keeps print the same bytes as before.

### 16.2 What it changes

**K6a, and nothing else of the record.** In both configurations of the keeps, every output of the
first run after the correction is the same as the record before it line for line, with the masks of
`compare.py`, but the family file of the keeps and the listing that holds it: cells on files, the
model's cells, the laws, the bridges, `dialog`, `room`, `together`, `random`, every search, every
exhaustive part, `k1d`, `cost`, and every part named `earlier-`. `keeps-hand` counts 6.2's
histories as before (517, and 507 with the stop), `kept-other` as before.

| Vector | Before | After |
| --- | --- | --- |
| K6a, steps 0 to 2 (the file from outside merged, and synchronized both ways): `auths` | `f5` | `a0`, `f5` |
| the same steps: `valid` | none | `c0`'s certificate |

`compare_keeps.py changed`, against the record at `370da4f4`: in `StoreWriteKeepsVectors.json`, of
25 sequences without the stop and 28 with it, K6a alone changes, at those six members; every member
of `kept,` and `kept:`, and every member of another name, is the same. `valid` follows from the same
rule: `c0`'s admission was counted out because its issuer `a0` was retired by the foreign
retirement, and a split store serves nothing either way. **Every member the product reads on
`master` (`5bf93a23`) is unchanged**: `StoreRecordVectors.json` and `StoreMeaningVectors.json` hold
every member there the same, and every other file is the same bytes as `tests\Shared` there but the
line ends, `StoreWriteSealVectors.json` as `20429a1d` holds it. The model's K6a answers the split
store under `a0` and `f5`, as the product of `feature/store-chooser` answers it (read from its
code, not run here), so its test of the keeps has no count to add for K6a.

### 16.3 Where it reaches

`retire_runs.py reach`: the design's search, its twelve configurations, 20,000 histories each over
two and over three files, in the configuration of the store started again (`starts`), of the
compaction (`compaction`), of the keeps (`keeps`) and of the keeps with the stop (`keeps-stop`);
after every step every copy and its own oracle read with the correction and as first measured, and
each history held to `crdt_model.run` under both.

| Configuration, files | Readings | Holding a retirement that names an authority under another key | A split copy's `auths` or `valid` differing | A member a property reads differing | Histories whose failures differ |
| --- | --- | --- | --- | --- | --- |
| `starts`, 2 and 3 | 2,882,646 and 4,323,510 | 71 and 25 | 139 and 52 | none | none |
| `compaction`, 2 and 3 | 2,882,190 and 4,308,243 | 60 and 38 | 113 and 74 | none | none |
| `keeps`, 2 and 3 | 2,872,384 and 4,326,141 | 5,098 and 5,380 | 9,897 and 10,589 | the oracle's, 28 and 36 | none |
| `keeps-stop`, 2 and 3 | 2,884,962 and 4,317,468 | 5,227 and 4,910 | 10,188 and 9,667 | the oracle's, 47 and 19 | none and 1 |

Every such reading is in configurations F, I and K, the configurations that plant entries. In the
configurations of the keeps the oracle of a copy differs as well (`auths`, `served`, `valid`,
`words`): once a keep has chosen a key from outside, the oracle reads that key as of the lineage
beside the database's, and with the correction the foreign retirement retires nothing of `a0`
there. No failure
follows from it.

**The one history whose failures differ ends narrower**, and is a counterexample of the reading as
first measured: `edit 0 ('ver', 'rule:N', 'old') ; merge kp_other 1 0 ; keepstore 1 2 ; foreign 2
auth ; newer 0 ; unreadable 2 c0 ; merge kp_other 0 1 ; rule 2 N rw ; merge kp_sync 1 2`. Copy 2,
split by the file from outside, takes a write by somebody holding a store key (`unreadable`); as
first measured the writer's deletions took the foreign retirement for a retirement of `a0` and
deleted `a0`'s entry and `c0`'s admission, the foreign store then stood alone, and the rule set at
copy 2 granted `rw` at N under `f4`, wider than its own ideal (`safety` at step 7). With the
correction nothing of `a0` is deleted, the copy stays split, and the history fails nothing.

### 16.4 The runs

`run.ps1 -Keeps -Parallel 4` twice and `run.ps1 -KeepStops -Parallel 4` twice, from the branch root
in Windows PowerShell 5.1 under an ordinary user token; `-KeepStops` holds the parts `reach-` of
16.3 beside its own. The first run of each was compared with the record before the correction, and
its outputs that differ (the family file of the keeps, the listing of the vectors, which names
`5bf93a23` and the family file's size, the listing `vectors-changed.txt`, and the parts `reach-`)
are the record's. **Every output of each second run is the same as the record line for line**,
with the masks of `compare.py`, and the three files of vectors the same bytes but the line ends.
The times are in `RUN.md`; the longest part, `exhaustive-5`, took 3,224 and 3,130 seconds in
`-Keeps` and 3,853 and 3,732 in `-KeepStops`.
