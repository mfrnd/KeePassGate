# Testing

Four tiers, and the split is deliberate: each one buys something the others cannot, and each one
fails in a way that names its own cause.

| | Project | Needs | Runs in | Proves |
| --- | --- | --- | --- | --- |
| **Unit** | `tests/KeePassGate.Tests` | a compiler, a loopback socket, and a composited desktop session for the fixtures that show a form or hide a window from captures | a few minutes | the logic, and the whole transport, against stand-ins shaped like KeePass |
| **Host** | `tests/KeePassGate.Host.Tests` | a KeePass to reference, and a desktop session for the fixtures that show a form | about ten minutes | the same code against real KeePass types, dialogs and events |
| **End to end** | the same project, category `Live` | a desktop, and the machine to itself | about a quarter of an hour | the plugin loading into a KeePass a user could have started |
| **Client** | `tests/pykeepassgate` | Python, and `uv` to arrange it | under a minute on Linux, two to three minutes on Windows | PyKeePassGate against stand-ins, its protocol code against vectors the plugin produced, and its resolver against vectors KeePass produced |

```powershell
.\build.ps1                     # the prose, then the client, unit and host tiers at the same time
.\build.ps1 -Task Live          # the end to end tier
.\build.ps1 -Task All           # everything
.\build.ps1 -Task Screenshots   # retake the pictures in docs/
```

**One category inside the unit tier draws rather than asserts.** `Gallery` builds the authority,
profiles and clients pages, the grant tab, the authority chooser, the approval and renewal dialogs
and the window under Tools, each at the states that change its shape, and writes a picture of it,
into `.gallery` beside the solution or
wherever `KPG_GALLERY_DIR` names. It runs with the ordinary tests, because it needs no KeePass and
no network, only a desktop session to show its forms on, off screen, and because a picture nobody
generates is a picture nobody looks at. Two things follow from its writing files: `.gallery` is
gitignored, and every picture in the directory is replaced on every run, so nothing meant to be
kept belongs there. A directory the gallery writes to is marked as its own with `.kpg-gallery`, and
one `KPG_GALLERY_DIR` names that already holds pictures and no mark is refused rather than emptied,
failing the run with its path, since a mistyped path or a directory shared with something else
would otherwise lose every picture in it. `docs/images` is the set that is committed, and a task of
its own draws those.

**The screenshots are another use of the end to end tier rather than a tier of their own.** Same
throwaway KeePass, same driver, and it writes into `docs/images` instead of asserting: the
documentation shows the real tab, so the pictures are generated the same way everything else
about that tab is checked. It is excluded from `Live` because it writes into the working tree,
and it is ignored entirely unless the build task asks for it. [`docs/`](docs/README.md) is what
it feeds.

**It also makes the one picture that moves**, `docs/images/lifecycle.gif`, in the same run and for
the same reason. After the stills, `DocumentationLifecycle.cs` puts back the database as the fixture
filled it and walks the whole journey, every dialog opened from its menu: the authority, an
invitation copied and pasted at the client's prompt, the approval, a rule and a seal on the group
dialogs, and the revocation. PyKeePassGate's real command line pairs with that KeePass, run through
`uv` as `LiveReferenceClientTests` runs it and typing the commands the documentation gives, is
refused before the rules are written, then reads what they allow, is refused what they do not, and
is refused again once revoked. `Storyboard` then composes the frames from a fixed timeline rather
than from the clock, out of the stills taken, the rectangles of the controls pressed and the text
typed and printed: the terminal is drawn, a character at a time, and so are the pointer and its
clicks and the keys pressed, on caps. **Not every click it draws was made.** A press inside a dialog
is made with the pointer, where the picture draws it. A menu is opened through UI automation only to
be photographed and is then chosen by its keys, so the two clicks drawn on it pressed nothing;
Create authority is drawn, because the pictures after it are of the written down authority; and so
is the paste at the client's prompt, since the code reaches the client on its standard input.
`AnimatedGif` writes the frames, each only the rectangle that changed, with nothing random in it and
every tie broken by a color's value, so the same frames make the same file. A second run on the same
machine and account makes the same frames, but for the menu of the client's row, whose first line
names the certificate of that run. The display scaling, the font smoothing and the fonts installed
reach the pictures as well, and the fixture checks none of them. `AnimatedGifTests`, in the host
tier, holds that encoder to GDI+'s own decoder, since nothing else reads it until the pictures are
retaken, and `StoryboardTests` tells `Storyboard` a short story of its own, holding it to the same
file however long the telling took and to an invented value drawn wherever the real one would have
been.

**No tier runs `build.ps1 -Task Package`**, since it packages only a clean commit. It checks its own
output instead, every time it runs: the zip is read back against the files it was made from and
`SHA256SUMS` against what `sha256sum -c` reads. **`release.yml` runs it**, as its check on a pull
request that touches what a release is built from, and that check is the only place before a tag
where an assembly the notices do not name, a file naming the directory it was built in or a symbol
document outside `/_/` is refused. No ruleset requires it, so a pull request it fails can still be
merged by whoever does not read it.

## The unit tier without KeePass

Everything above the KeePass boundary is written against small interfaces: `IWindowEventSource`
announces dialogs, `IFormMatcher` recognizes them, `IFormDecorator` decorates them,
`IGatePanelFactory` fills them, `IGateStore` reads and writes the plugin's store, `IGateTargets`
answers what can be served, `IGateContext` is a single request, and `IGateLog` records all of it.
Two things touch KeePass: `KeePassGateExt`, which KeePass itself instantiates, and everything under
`src/KeePassGate/Bridge`. `grep -rlE '^using (KeePass|KeePassLib)[.;]' src` is the check, and it is
a check rather than a claim. Anchored, because the plugin's own namespaces begin `KeePassGate` and a
bare `using KeePass` matches every file that imports one of them. `KeePassContract` also names some
of KeePass's members through `nameof`, which compiles to the string the host tier pins and leaves no
reference to KeePass behind, so the check rightly does not list it.

The consequence worth having: the unit project **has no reference** to KeePass, so a dependency that
creeps up into the pipeline shows up as a failure rather than as a design argument. It is a build
error where a member a test uses names a KeePass type, and otherwise a missing assembly at run time
once a test reaches the member; the grep above is what catches a creep no test reaches.

**The transport is tested there too**, over a real loopback socket with real TLS 1.3 and real
certificates, because none of that needs a password manager. `GateListenerTests` is the one to read
first: it is where the pieces stop being separately correct and start being a server.

## The host tier

Two jobs.

**It pins the names.** `KeePassContractTests` asserts the names the plugin reaches for inside
KeePass: the dialog types, the tab control called `m_tabMain`, the window manager's events, the
plugin base class; and `GroupDialogsTests` holds every window the watch looks for to the real
assembly, the progress window among them. A KeePass upgrade that moves one of these is caught here,
before anybody runs it. At run time the plugin notices some of them itself and refuses rather than
guessing: a dialog the watch cannot find stops every write and every pairing and the log names it,
and a field a tab reads on a dialog it decorates leaves that tab read only with a sentence giving
the reason. The rest would break it quietly.

**It uses the real thing.** `DatabaseSettingsForm` can be constructed outside a running KeePass, and
`GlobalWindowManager.AddWindow` is public, so the plugin is driven exactly as KeePass drives it:
initialize, open the real dialog, close it, terminate, and check that the tab went with the dialog
and that a terminated plugin no longer hears the window manager. The authority is exercised against
a real `PwDatabase` as well, written to a real KDBX4 file and opened again, because a dictionary
cannot prove that KeePass keeps what it is given. So are a node's tags, in `NodeTagsTests`, where
every change is made the way KeePass makes it rather than through the API: an edit as the entry
dialog leaves it, a move as the main window makes one, a synchronize at an equal modification time,
a save and a reopen, and an operator's edit landing on KeePass's thread just before a queued write,
which has to be refused.

The access control rules are split the same way, and the split is worth reading as an example of the
whole arrangement. The **meaning** of a grant is decided against `IAclNode`, a node's rules and a
parent, so `AclResolverTests` builds the interesting trees in three lines each and runs in the
unit tier. `AclInRealDatabaseTests` asks the questions KeePass alone can answer, which are that
the parent chain really reaches the root from an entry three groups down, that a group KeePass
moves keeps its rule and a duplicate KeePass makes holds none, and that nothing of a rule is
written on any group or entry. Then it runs the resolver's own rules over a real tree, with
rules the product wrote into the store, to see them hold on what KeePass hands back rather than
to settle what they mean: nearest wins, a seal, a tree with no rule granting nothing, the rules
surviving a save and a reopen, a decision naming its node by identifier, and a walk taken while
KeePass moves the tree.

**Every press the grant editor offers is played through the real acts**, in the unit tier, by
`GrantSheetWritesTests`: from each of its starting stores, every sequence of up to two presses,
each a press the tab offers where the press before left it, is handed to `RuleActs` over a store the
tests compose and written. Each sequence is held to a property, not to a list of cases: the table
after OK is the table the tab showed before OK, no press offered comes to nothing, and what each
node below holds afterwards is what a write above has to leave there, worked out in the test by
letters from the texts the store holds and from nothing the product resolves. So a press added to
the tab is covered when its row is, and a press whose write differs from what the tab promised fails
without anybody having thought of its case.

**It holds the plugin's store out of every route.** `StoreOnEveryRouteTests` is generated from the
routing document: each operation it declares is a case, a case is held to the operation's own
shape, and an operation with no case fails, so a route cannot be added without stating how it
names a node. Each case drives the real router over the real vault, against a store composed in a
real tree, and holds every answer byte for byte to the answer about a node that is not there.
`STORE.md` §633 lists what it drives, and the store's formats are held to the code the store was measured
with by `StoreFormatTests`, in the unit tier.

**It reads the store out of real databases.** `StoreInRealDatabaseTests` walks a real tree, the
recycle bin and its groups among it, holds a hold to a single reading, and reads a store again
after a lock and an unlock. `StoreStatesInRealDatabaseTests` makes the history KeePass makes, with
its limit, deletes with deletion records, and merges by `PwDatabase.MergeIn` under each method,
and holds the state the store reads as after each. Every record in them, and in the unit tier's
`StoreReadingTests` and the fixtures that read a `ComposedStore`, is made by
`tests/Shared/StoreComposer.cs`, which keeps an HMAC of its own so that no record is one only the
plugin's code could make.

**The store's vectors come from the measured code and never from this side.** The values in
`StoreFormatTests` and the stores in `tests/Shared/StoreReadingVectors.json`, with what the
measured reading answered for each, are the output of
`spikes/storage/probes/store-as-a-whole/vectors.py` on `spikes/storage-survival`, committed there
at `05c8cc64`, which calls nothing but `probe/store.py` and `probe/read.py` beside it; the versions
of a profile's rule and of a node's switch and the tags of the profiles' names are its output at
`53579025`, which also imports `probe/bridge.py` and `model/crdt_model.py`, for the store as
decided and the model's profiles and letters. They are regenerated there and never from this
side, offline, by
`uv run --no-project python -I -X utf8 spikes/storage/probes/store-as-a-whole/vectors.py`, and the
JSON file is that command's output with `--bins --readings`, byte for byte, so a reader checks it
with the one command. The three words of the measured reading's status are written as the product's
states by the script's `STATES` table. `tests/Shared/StoreMeaningVectors.json`, small stores and
what the measured reading found in force in each, and stores of rules in a tree with what the
model gives at each node, is the same script's output with `--meanings`, byte for byte, at its
commit `5d6d34d0`, which imports `probe/bridge.py` and `model/crdt_model.py` as well. It keeps
the measured reading's own words for a store's status, and `StoreInForceTests` names the state it
holds each to, while `ProfileNamesTests` holds the names the product reads in each store to the
names the measured reading found, and `StoredRulesTests` holds what the product's walk gives at
each node of each store of rules to what the model gave. `tests/Shared/StoreRecordVectors.json`,
records composed by the measured code, and the writes, the file after each act of sequences the
measured model played, kept as `tests/Shared/StoreWrite*Vectors.json` (below), are the same
script's output with `--records` and `--writes`, byte for byte, the first at `53579025` and the
second at `e90c3ca4`. `StoreRecordTests` composes every record of the first through the
product, the versions of a profile's rule and of a node's switch and a summary
entry restating them among them, and holds the content, the check, the identifier and every
string to it, `ProfileActsTests` holds the members of the additions and removals the product's
acts compose to it, and `RuleActsTests` holds the versions the product's acts at a node compose
to it byte for byte; `StoreWriteShapeTests` holds the product's writes to the second by shape,
since its records hold stand-ins the product does not compose. It plays each sequence through the
product's own acts, `AuthorityService`, `AdmissionActs`, `ProfileActs` and `RuleActs`, with the
admissions compared as every other kind is; the third sequence, a revocation in a copy and a
renewal of the same client in the other, synchronized, ends with the same records in both copies
and the renewed certificate refused in each; the fourth, names added and removed in two copies
and synchronized, ends with the names the model named and the same records in both copies. A
merge in the fourth is held by what is present after it rather than by what it deleted, since the
model derives a summary entry's identifier from its height and the product does not.

**Every file as it stands is printed at the commit `9d488737` with `--bins`**, which plays and reads
everything at format 2 with the records of a recycle bin: beside `--readings`, `--meanings`,
`--records`, `--carried` and `--trimmed` for the files of those names, and beside `--writes --split`
and a directory for the files of the writes, where the seal's takes `--trim-writes` as well. The
options and commits named beside each family are those that first made it.

**The three files hold the refinement**, in which a version names in `lost` the
lost versions it settles apart from the versions it replaces in `after`: the same script's output
with `--lost` beside `--records`, `--meanings` and `--writes`, byte for byte, at its commit
`c0c17f01`, which reads and plays every vector with `model/crdt_model.py` and `probe/read.py` as
`b3886dc4` made them; every member the files held before is unchanged in them, and they add the
records, the stores whose names begin with `rules` and a comma and the sequences whose names
begin with `lost` and a comma. `model/lost_runs.py` at `5ba1d034` played the three readings side
by side, its runs are recorded at `2517673c`, and `papers/ground/measured-lost-settled.md` at
`4165ca3b` is the report. `StoreWriteShapeTests` plays those sequences with names searched under
the store's own key that do there what the model's searched names do under its key, two whose
tags meet or a name whose tag is 0, and over the sequence's tree, which the model reads a
deletion record at.

**The seal's vectors are those of `papers/ground/measured-seal.md`**, printed by the same script
with `--seal` into its record `recorded-seal`, every member the files held before unchanged: the
seal's versions among the records, the stores whose names begin `stopped:` with what
`probe/read.py` listed of what each lost, and the sequences R1 to R21 and R3s. `StoreLossesTests`
holds the listing to the stores, `SealActsTests` the seal's versions to the records and to what
the listing planned, and `StoreWriteShapeTests` plays the sequences through the product's acts,
the seal pressed where the model's dialog is shown and written at the step that seals through the
KPG tab's buffer, composed again there over the store as it stands. **The sequences of what the
seal restates are those of `papers/ground/measured-seal-restates.md`**, printed with `--restates`
into its record `recorded-restates`, every member the files held before unchanged: R5 to R7 and F5
to F7r, a decision a deletion record alone tells of whose subject nothing names, each followed by a
merge by Overwrite if newer and by KeePassXC into the other copy and by those and by
Synchronize with the sealed copy's deletion records cleared, under names beginning `restates` and
a comma. `StoreWriteShapeTests` plays them as it plays R1 to R21, and holds each summary entry's
items with no subject to the model's by the subject each is about, read off the model's deletion
records; where R1 to R21, printed with the model's form that restates such a decision by its
subject, hold an item by the subject the product's file names nowhere, the product holds an item
with no subject for it instead, `STORE.md` §611.
`SealFormTests` holds every string of the seal's window and its room at each scaling, a hundred
rows of the longest texts among them, with nothing scrolling sideways. `StorePanelTests` holds
every string of the KPG tab's Store page, state by state, Compact store on and off, the press
holding the compaction for OK with the room before and after it, and Cancel dropping it;
`CompactFormTests` every string of the compaction's window and its room at each scaling; and
`PendingRecordsTests` the compaction held first in the buffer, written with every other press in
a single write, composed again at OK, and the press that comes to nothing there.
`StoreReadingPassedOverTests` holds the entries the reading passes over, `STORE.md` §621 and §649,
with the count the log names as it was; and `StoreSourcePlacesTests`, in the host tier, the order of
KeePass's tree they come in and the path of the group each sits in, made when asked for.

**The writes are kept as a file for each family of sequences**, `tests/Shared/StoreWrite`, the
family and `Vectors.json`: `Acts`, the fixed sequences of the authority's and the admissions' acts
and of the names, and a file for each family whose names begin with `rules`, `form`, `lost`,
`answers`, `seal`, `starts`, `restates`, `compaction`, `auto` or `keeps` and a comma. They are what
the same script writes with `--writes --split`: `Acts` and the families of rules, form, lost
versions and answers as `--restates` writes them at its commit `dc0ef020`, into its record
`recorded-families`,
where `compare_families.py` holds each sequence to be the same bytes as in the single file
`--writes` prints; the families of the seal, of a store started again, of what the seal restates and
of the compaction as `--seal-ledger` writes them, with the seal writing its ledger, into its record
`recorded-seal-ledger`; the family of the compaction at the plugin's own write as `--auto` writes
it, into its record `recorded-auto`; and the family of a store kept among several as `--keep-stops`
writes it, into its record `recorded-keeps-stop`. Each file's `about` is the text every family
shares and the family's own part. `StoreWriteShapeTests` plays every sequence of every file of the
writes `tests/Shared/` holds, and fails where a file holds a sequence no case plays or a case plays
a sequence twice.

**The vectors of a store started again are those of `papers/ground/measured-started-again.md`**,
printed with `--starts` into its record `recorded-starts`, every member the files held before
unchanged: the stop, the keep records and the summary entry of a start among the records, the
stores whose names begin `keys:` with the keys `probe/read.py` found, stood and set aside and the
keep records it read, and the sequences T1 to T16. `StoreReadingKeysTests` holds the reading to the
stores, `SealActsTests` the keep record the seal writes over a stop, and `StoreWriteShapeTests`
plays the sequences through the product's acts, the start pressed on the KPG tab's buffer and
written at its OK, every key the product makes taken for the model's label of the key that stands
after the same step, and what is held under a key held under the key that stands alone. T16, the
new key's carrier and the stop both deleted by hand, is pinned as the class `STORE.md` §639 accepts.
A split store has nothing in force, so the tests that read every store of the meanings expect no
names and no refusals of it, where the measured reading lists what its records under every key hold.

**The vectors of the ledger of replaced entries are those of
`papers/ground/measured-compaction.md`**, printed with `--compaction` into its record
`recorded-compaction`, every member the files held before unchanged: the ledgers a compaction and
the seal write and the compaction's summary entry among the records, and the stores whose names
begin `compacted:` with the ledgers `probe/read.py` found and the seal's row for a ledger lost.
`StoreRecordTests` composes every ledger through the product, `StoreInForceTests` holds the reading
of each store and its ledgers to them, and `StoreLossesTests` the listing of each stopped store, the
seal's row among it. The writes of the family are `tests/Shared/StoreWriteCompactionVectors.json`:
C1 to C16 but C11, which `StoreWriteShapeTests` plays as it plays a seal, the compaction pressed on
the KPG
tab's buffer where the model shows it, every step held besides to the ledgers the model's reading
found, the ledgers deleted that nothing answers by their identifiers, each of the model's ledgers
taken for the product's ledger the same step brings into the copy; C9 and C9b, which start the
store again, are played as the sequences of a store started again are, the compaction pressed on
the KPG tab's buffer and the ledgers held under the key that stands, the model's keys taken as its
steps find them. **The sequences that hold Seal again are printed with the seal writing its
ledger**, as the product's seal writes it, `measured-compaction.md` section 13: R1 to R21 and R3s
in the seal's family, every sequence of what the seal restates, and T13 to T15 of a store started
again, each step holding the ledgers the model read, and `StoreWriteShapeTests` holds every step of
them to those. When a renewal's origin was deleted by a revocation's write, the model, which holds
no origin of a renewal, admits the renewal and the product refuses it, which is narrower and held
as such where the fifth rule of `STORE.md` §648 alone refuses it: the renewal's own admission
counting, and its origin neither admitted nor taken away. A renewal the product refuses for any
other reason fails.

**The vectors of the compaction at the plugin's own write are those of
`papers/ground/measured-auto-compaction.md`**, printed with `--auto` into its record
`recorded-auto`, every file held before unchanged: `tests/Shared/StoreWriteAutoVectors.json`, U1 to
U6, the family `Auto`. `StoreWriteShapeTests` plays them as it plays a seal, each at the sequence's
own line, `autoLine`, a count of the summary entries the next summary entry names, which the test
store holds as `MemoryStore.Line`, `IGateStore.Line`, as a database's store holds `StoreRoom.Line`,
and which the tab's buffer and the authority over it plan their writes at; before each step the
summary entries a write would name are held to `namedBefore`, and after it whether its write
compacted first to `compactedFirst`. When a write before it compacted already, U6 holds Compact
store beside a name with nothing left to compact; the Store page offers no press there, so the name
is pressed alone and written alone, as the model writes it. Every other sequence is played at the
plugin's own line, which none of them reaches.

**The vectors of the statements a ledger carries are those of `papers/ground/measured-carry.md`
with the record staying where it is**, its control and the form built (`STORE.md` §611): the
family file `tests/Shared/StoreCarryVectors.json`, holding its own `records`, `meanings` and
`sequences`, printed by the script with `--carry --stays --carried`, the model's `CARRY_RECORD`
`stays`, into the measurement's record `recorded-carry-stays`, where `recorded-carry` holds the
same file printed with the record moving. Beside that print every store is the same member for
member, and of the records the ledger a compaction writes names the summary entry it replaces
alone and carries the same statements; a check of the print holds that no ledger names a record
of kind `withdrawn` and no step of a sequence deletes such a record but a deletion by hand or a
merge. The stores of the family `carried:` whose ledger names a record whose statement it
carries, a form no compaction writes with the record staying, are kept as vectors of what a
reading makes of such a ledger. `StoreCarriedTests` reads the records and the stores.

**The vectors of the versions' lists trimmed are those of `papers/ground/measured-trimmed-lists.md`
with the seal writing the refusals**, the form built (`STORE.md` §617 and §625): the family file
`tests/Shared/StoreTrimVectors.json`, printed by the script with `--trim --refuse --trimmed` into
the measurement's record `recorded-trim-refuse`, where `recorded-trim` holds the same file printed
with the seal taking the records. It holds L1 to L4 with L2's variants, and L2, L2s, L2e and L2d
once more with a plus, every object the seal left granting nothing set again by one act each.
`StoreWriteShapeTests` plays every sequence as it plays a seal, the two names whose tags meet under
the model's key taken for two that meet under the store's as for the lost versions, every step held
besides to the most identifiers a version in force names in `after` and, over a stopped store, to
the objects refusing while the ledger is lost. **With the lists trimmed the seal's ledger names the
versions as well**, so R1 to R21 and R3s of `tests/Shared/StoreWriteSealVectors.json` are printed
the same way, with `--trim --refuse --trim-writes`, into the same record; every other file the
script prints so is the same, sequence for sequence, as the file held, but for the members the
reading with the lists trimmed adds (`versionAfter`, and in the seal's row `versionsTakenAsOwn` and
`objectsRefusing`), and stays as it was printed. Over real databases `StoreCompactionMergeTests`
plays L1, L2, L2s and L2d in a copy that compacts beside the same history with no compaction, each
brought together with a copy from before by KeePass's five methods both ways, and holds that no
cell grants what the store with no compaction denies; `StoreTrimmedListsTests` holds the shapes
`StoreReadingCostTests` times to read alike trimmed and untrimmed.

**No vector is changed to agree where the product is stricter than the measured code on purpose.** A
write above renews, where nothing arrived, only a version that recorded nothing; the
remark at the place states the difference, `STORE.md` §644 records it as owed to the model, and
no sequence of the vectors holds that state, so the product still reads and writes every vector
as printed.

**It writes the store into real databases.** `StoreWritesInRealDatabaseTests` writes through the
product's own commands into a real tree and holds the entries KeePass keeps, the group a write
goes into, the deletions with their records, a record set back under the database's history
limit, a save and a reload, and copies brought together by `PwDatabase.MergeIn`; and it takes
each part of a write's application back by its own undo, and every part in the order a write
takes them, and holds the database to what it was before.

**It seals a stopped store again in real databases.** `SealInRealDatabaseTests` makes each stop of
`STORE.md` §624 with KeePass's own types, presses the seal on the KPG tab's buffer and writes it at
the dialog's OK through the real writer, then saves and reopens the file;
`StoreWritesUnderDialogsTests` refuses the seal under each window that would take it back; and
`StoreSealMergeTests` brings a sealed copy together with a copy from before the loss by each of
KeePass's five merge methods in both directions, the copy merged into whole in every cell, the class
`STORE.md` §639 row 5 accepts pinned by name, and F5 of `measured-seal-restates`, a revocation whose
client nothing names, with the sealed copy's deletion records kept and cleared.

**It starts a store again in real databases.** `StartAgainInRealDatabaseTests` holds a whole, a
stopped, a frozen, a split and an outdated store made with KeePass's own types, presses Start store
again on the KPG tab's buffer and writes it at the dialog's OK through the real writer, then saves
and reopens the file: a new key stands, the earlier entries and group stay, and the new key lost
leaves the earlier store stopped until the seal keeps it. `StoreStartAgainMergeTests` plays T4 to T7
and T14 of `measured-started-again` over two real databases by each of KeePass's five merge methods
in both directions, a copy merged into by new identifiers held to how it read, and
`OpenDatabaseTargetsTests` refuses the handshake of a client of the earlier authority.
`StoreReadingCostTests` holds, explicitly, a reading beside the entries of three earlier stores.

**It keeps one store among several in real databases.** `KeepStoreInRealDatabaseTests` brings
copies of one file that each made a first authority apart together with KeePass's own merge, asks
which store to keep through the real chooser's seams with the dialog answered by the test, and
writes the answer through the real writer: marked and not saved, the store kept served from the
next hold with its client and the other store's client refused, nothing of either store deleted but
the summary entry the write replaces, and a target taken while the store was split answered `busy`.
It keeps the store set aside later on the tab's buffer and writes it at the dialog's OK, tells a
file from outside from the database's own store by Synchronize and by each import method that keeps
identifiers, with and without an authority of its own, settles copies that kept different stores and
a new key brought back over a seal, closes the question at a lock, puts it again over a third key a
merge brought under it, refuses it under an entry dialog on the kept store's summary entry and
writes it under Database Maintenance. `StoreKeepMergeTests` plays K1, K2, K8 and K12 of
`measured-kept-store` over two real databases by each of KeePass's five merge methods in both
directions, a copy merged into by new identifiers held to how it read. `StoreReadingCostTests`
holds, explicitly, the question of which store to keep over thirty-two keys and the keep written
after it, and both part by part over two, three, eight and thirty-two keys.

**It compacts a store in real databases.** `CompactInRealDatabaseTests` presses Compact store on the
KPG tab's buffer over a store of a hundred writes and writes it at the dialog's OK through the real
writer, then saves and reopens the file: the ledger names every summary entry replaced, the summary
entry names nothing, and nothing a client reaches changes; it holds the seal's own ledger, a ledger
deleted for good that the seal's row takes as the plugin's own, a compaction never saved, and a name
added at OK over a store seeded past its line, whose write compacts first through the real writer,
which writes the line of a compaction made first, `automatic`, once the write stands, the tab
holding none. `StoreInRealDatabaseTests` holds a pairing's write through the real writer over a
store written to its ceiling of names, compacting first and kept by a save, and over a store with no
item left, answered `frozen`. `StoreWritesUnderDialogsTests` refuses the compaction under each
window that would take it back, and `StoreCompactionMergeTests` plays C2 to C9 of
`measured-compaction` over real databases by each of KeePass's five merge methods in both
directions: the warning C3 under the ledger alone, the compacted copy a synchronize brings the stale
copy's lost summary entry into stopped and its seal listing it, and with the deletion records
cleared no cell wider with the ledger than without it. `StoreReadingCostTests` holds, explicitly, a
hold beside a ledger of 30,000 and of 300,000 names, the compaction's write at the most names a
summary entry holds, and the guard of a client's write over a store frozen for want of an item and
over a store frozen for want of names.

**The clients a store admits are tested in both tiers.** In the unit tier `StoreAdmissionsTests`
reads stores the test composes, each rule of `STORE.md` §615 on its own, and `AdmissionActsTests`
holds what an admission, a revocation and a certificate taken away are composed of. In this tier
`AdmissionInRealDatabaseTests` holds the entry an admission is in a real database, saved and
opened again, `PairingInRealDatabaseTests` and `RenewalInRealDatabaseTests` the write that is
saved before a certificate is handed over, the second also a standing answer's write, saved the
same way, with each cause of a refused write holding the answer for this session and telling the
operator, and `MergeInRealDatabaseTests` copies brought together
by `PwDatabase.MergeIn`: clients paired apart both admitted, a revoked client refused in both,
and an expired admission that stays and admits nobody. `StoreAdmissionMergeTests` runs a
certificate taken away over such copies, `STORE.md` §648: two copies written apart by the
product's own acts, the operator's removal through the tab's buffer, its press and its OK, and
a client's giving up through the writer, each merged into the other from its file opened
afresh, under each of KeePass's merge methods, with the copy merged into asked which
certificates it admits, of the gate's own target for it, and asked again after its next write,
every sequence a second time with the first copy compacted before the copies meet and the same
answers asked of it, a sequence among them whose compacted copy then loses its ledger by hand,
with a deletion record and with none, and is sealed again; some sequences take a certificate
away in the copy merged into after the merge, and where a sequence leaves a store stopped, that
state is held. The edits of a record past the history limit are run a second apart and within
the second the record was written, since KeePass compares modification times to the second and
the two merge otherwise, `STORE.md` §622.

**The names a store lists are tested in both tiers as well**, `STORE.md` §616. In the unit tier
`ProfileNamesTests` reads stores the test composes, each rule of that section on its own,
`ProfileActsTests` holds what an addition and a removal are composed of and what each comes to
composed again at OK, and `PendingRecordsTests` what the tab's buffer keeps of the presses about
a name, an Add that a removal overtook left out at OK among them. In this tier
`PairingInRealDatabaseTests` holds the name a pairing adds in its admission's own write, and
`StoreProfileMergeTests` runs names over copies: each copy written apart by the product's own
acts, each merged into the other from its file opened afresh, under each of KeePass's merge
methods, with the copy merged into asked which names its list holds, and asked again after its
next write, which deletes every addition a removal defeated.

`StoreReadingCostTests` is explicit, as `Headroom_at_one_room_size` is: it times what reading the
store holds KeePass's thread for through the real router and vault, with a connection's admission
read by meaning through the gate's own target and at the ceiling of statements, and what a write
of the operator's and a pairing's write with its save hold the thread for, and what the standing
answers to a renewal cost a connection's hold, their write with its save and the store, and is
run by name and read. Each line it prints names the configuration it was built in, since the figures are
quoted from a Release build, whose command the fixture's remark gives, and it prints a figure
as the first only for a hold with nothing kept. The filter names the fixture alone: joined
with another test by `|`, only the other test ran. `StoredRulesCostTests`, in the unit tier, is
explicit in the same way: it times, and counts the bytes allocated for, working out the rules
of a reading and walking every node where every version names many others, run alone since
allocations are counted for the whole application domain. `StoreReadingBoundTests` holds a single
explicit test beside its gated ones: it compares a second reading of 20,000 entries that each bring a
store key with 20,000 that bring none, for the figures `STORE.md` §649 quotes. A bound on the cost of
a computation is on the work of its thread, through `ThreadWork`, so that a busy machine does not
fail it: on the processor time for a bound of a second, and on the processor cycles for a comparison
of short runs. A bound on a wait or a timeout is on the clock.

**The cost of a write above is timed there as well**, in
`The_time_an_OK_above_versions_that_follow_holds_the_thread`: an OK at the root group above
versions that follow it, with the reading in the writer's turn, the composition, the plan and
the application each timed apart, the opening of that group's tab, and a hold of the gate
before and after the OKs. `STORE.md` §643 has the figures.

**The cost that every renewal adds for good is timed there too**, in
`The_cost_of_a_hold_and_an_OK_after_this_many_renewals`: a store composed as writes above leave
a store, each renewal an identifier in the list of its version with a deletion record at that
version's place, in the order the writes leave them, then a hold reading an entry and an OK
above those versions. `STORE.md` §643 has the line each follows.

**It is also where KeePass's own compiler is asked.** `ReferenceVectorsTests` builds a database in
memory holding the entries `tests/Shared/ReferenceVectors.json` writes down, compiles every value
in it with KeePass's `SprEngine`, as a copy of the field compiles one less what acts, and holds the
file to what comes out. The client's resolver is held to the same file in its own tier, so a KeePass
that compiles differently fails here and a resolver that does fails there. The file is regenerated
from KeePass and never from the client, by running the fixture with `KPG_WRITE_REFERENCE_VECTORS`
set:

```powershell
$env:KPG_WRITE_REFERENCE_VECTORS = '1'
dotnet test tests\KeePassGate.Host.Tests --filter "FullyQualifiedName~ReferenceVectorsTests"
```

**And it holds KeePass to leaving alone what a client may write**, `DESIGN.md` §146.
`PlaceholdersAgainstKeePassTests` makes texts at random out of KeePass's placeholders and pieces of
them and has KeePass evaluate those the plugin lets through, on their own, joined as KeePass joins
them and as its pane under the entry list shows them. Each has to come back as it went in. A text
the plugin refuses is not evaluated, since it can start a program or replace a password.

**This tier cannot show KeePass's own dialogs.** `Show` throws inside the message pump outside a
running KeePass, and WinForms answers with its unhandled-exception dialog, which blocks the run
until something kills it. So `SnapshotHazardTests` measures the group dialog's custom data snapshot
in two halves: the mechanism by reflection over the real types, and the behavior by reproducing it
with KeePass's own `CloneDeep` and a real group. `StoreWritesUnderDialogsTests` asks the same of
every window the plugin watches about an entry, and of Database Maintenance beside them, and
reproduces the entry dialog's copy put back over a write of the plugin's own.
`MaintenancePressInsideASaveTests` calls Database Maintenance's own handlers, on a window
registered as its load registers it and never shown, before a write of the plugin's own and at
each point that write's save pumps, for a pairing, a renewal, a certificate given up and a
standing answer to a renewal, and holds every write landed and the store whole in memory, in the
file the save left and after the next save. Pressing buttons for real belongs to the tier below.
The plugin's own dialogs are another matter, and `ApprovalsUnderLoadTests` shows how: an approval
dialog put up through the real prompt, transparent and off screen, on a message loop of its own,
so the tier needs a session that can show a form.

## The end to end tier

The claims only a KeePass somebody could have started can answer, each held by a fixture of its
own.

**The plugin**, in `LiveKeePassTests`: the plugin loads into KeePass, shows a KPG tab on the database
settings dialog, and stops cleanly.

**The authority**, in `LiveAuthorityTests`: an authority created from that tab in a real KeePass is still
there, with the same fingerprint, after the database has been saved and KeePass has been closed and
started again. That second session is the whole point. Everything else in the suite proves the
plugin writes what it means to write; only this proves KeePass keeps it.

**The gate**, in `LiveGateTests`: a real client, in the test process, reaches a real KeePass
over mutual TLS 1.3 and is answered, and a second certificate from the same authority is refused
because the database holds no record for it. It issues itself both certificates from the authority
inside the database file, because it holds the file and its password, which is exactly what the
design holds possession of the file to mean. Nothing about this fixture drives the desktop:
KeePass's window is on the screen, and the fixture types nothing into it, clicks nothing and reads
nothing through it, and ends KeePass by closing that window.

The fixture does **not** write a record while KeePass is running. A running KeePass serves the
database it holds in memory, so a record written to the file underneath it is invisible and would be
overwritten. Pairing writes through the plugin for that reason, which is what `LivePairingTests`
covers.

**The lock**, in `LiveLockTests`: a real KeePass locked from its own shortcut, and a client answered
a moment before is told `503 locked`, by the responder the plugin kept in memory for exactly this.
It is the fixture about the chain from KeePass's own lock to an answer on a socket, which
`LiveReferenceClientTests` and `LiveLockTimerTests` end on as well. The host tier drives the
plugin's half with the events in the order KeePass raises them, which is a model read off one
KeePass; this is what notices a KeePass that raises them differently.

**The lock timer**, in `LiveLockTimerTests`: the one session that sets KeePass's own inactivity
lock, ten seconds, and lets it fall due under a renewal dialog nobody answers. The dialog closes as
unanswered and the client is told `503 locked`, `PAIRING.md` §308.

**A save KeePass abandoned**, in `LiveAbandonedSaveTests`: a second plugin, compiled by the fixture,
rewrites the database file from inside the save a write makes, KeePass asks about the file and is
answered Cancel, and the title bar is read once the change is taken back out. The flag stays up over
a file that is not what KeePass read, and the title bar has to show it, which only the real window
can.

**An exit under an approval dialog**, in `LiveExitUnderARenewalTests` and
`LiveExitUnderAPairingTests`: Exit pressed on KeePass's tray menu with the pointer while a renewal's
or a pairing's dialog stands, which closes every database and unloads the plugin inside the
dialog's own modal loop. The audit holds the request as unanswered once KeePass has gone, and the
client sees its connection end with no answer, `PAIRING.md` §308. The menu is opened on the real
notification icon where the taskbar or its overflow shows it, and otherwise by posting the shell's
message for a right press to the icon's window.

**The lock under writes that never pause**, in `LiveLockUnderLoadTests`: KeePass set to lock after
ten seconds without keyboard or mouse input to Windows, and two clients creating entries whose saves
follow each other. KeePass compares its deadline once a second and not inside a save, so the title
bar shows the lock only where the gate stopped answering at the deadline.

**A menu command inside a save**, in `LiveMenuInsideASaveTests`: an entry deleted from a KeePass
menu that was open as a client's write began to save a database of 40,000 entries. The write is
answered as written, the title bar shows the deletion as unsaved, and the operator's save brings it
into the file.

**A Windows lock during a save**, in `LiveSessionLockTests`: KeePass set to lock when Windows does,
and the message Windows sends when the session locks posted to KeePass the moment a write's save is
seen to begin. KeePass drops a lock asked for while its interaction is blocked, and every save
blocks it, so the write is answered, the plugin makes the lock KeePass dropped, and the next
client is told `503 locked`. Posted rather than locked, because locking the desktop would end the
session the tests run in, and timed by the file the save writes first rather than by a wait,
because how long a save takes is the machine's.

**A database closed inside a save**, in `LiveCloseAfterTheFileTests` and
`LiveCloseBeforeTheFileTests`: KeePass given a trigger that closes the active database, on Saved
database file in the first and on Saving database file with the changes discarded in the second,
and a client giving its own certificate up. The close ends the client's connection before the
write has an answer, and the audit holds its line exactly where the file holds the record of kind
`withdrawn` that takes the certificate away: after the file
was written, and not when the changes were discarded before it. The host tier reads off the IL that
a save failing on a closed database still raises `FileSaved` as a failure; this is where KeePass
is seen doing it.

**KeePass's own dialogs over a node, for real**, in `LiveAttachmentEditorTests` and
`LiveTanWizardTests`, for the two the host tier cannot stand up whole. KeePass's attachment editor
writes the bytes it holds back onto the entry when it closes changed, whatever happened to the
entry meanwhile, so a removal of that attachment through the gate is refused `503 busy` while it is
open, the attachment then holds what the operator typed, and the removal goes ahead once the editor
has closed. The TAN wizard adds its entries from inside its own OK, which a write's save would have
handling its messages part way through a walk of the tree, so a write is refused `503 busy` while
the wizard is open, its OK is pressed once that write has been answered, and the wizard's entries
and a write made after it are both in the file.

**Pairing**, in `LivePairingTests`, the longest chain the C# pairing client drives. The operator
presses the invite button on the real tab; the token is read off the real screen; a client holding
nothing but that token and a port number derives its own connection names, proves itself and is
proved to; the approval dialog is a real window, approved by a real button press on a thread that is
not the one waiting for the answer; the certificate that comes back is then used on the very next
connection; and the record is looked for in the `.kdbx`, read as the plugin's store reads it, as
the pairing's own save left it, before anything else saves the database, and again after KeePass
has exited. A refusal is driven the same way, spends its invitation, and writes no record and no
profile it was asked for. On the way the real pointer rests on Refresh, disabled on a first dialog,
whose tooltip comes up and goes as the pointer leaves it, and on the cell under **Approve also** of
the profile the refused request asks for, whose tooltip comes up: the tooltips a rest of the
pointer brings up, which the unit tier proves without the pointer, with moves sent through the loop
and with a tooltip put up over the cell.

**The API**, in `LiveApiTests`: a real client with a certificate the database's own authority issued
creates an entry through the gate, adds a field, reads it back, lists it, and the entry is read out
of the `.kdbx` after KeePass has exited. Then the lost update: another write overtakes the read, a
write under the tag that read handed back is refused `412`, and a write under the tag read again
goes ahead and hands back the next, which a third write uses without reading in between; the file
holds the overtaking change and the two that followed. A second client, whose record names a profile
no rule mentions, is answered `404` and not shown the entry's title, as a missing entry is answered;
that the two answers are the same is held in the unit tier. The grant and both admission records are
written before KeePass starts, because a running KeePass would overwrite anything put into the file
underneath it. The admissions are written into the file's store by the product's own act,
`AdmissionActs.Admit`, under a fixed store key and fixed nonces, so a seeded file is the same
file at every run; `SeededAuthority` and `SeededCopies` hold certificates that are written down,
with the admissions those make.

**The reference client**, in `LiveReferenceClientTests`: PyKeePassGate itself, run through `uv` from
the repository as the client tier runs it, pairs with a real KeePass through an invitation read off
the real tab and approved on the real dialog, then asks for the status, creates an entry, lists it
and reads it back. It is the one test of the gated tiers in which the PKCS#12 the plugin writes
meets `cryptography`, Bouncy Castle's TLS meets Python's `ssl`, and the plugin's framing meets the
client's reader; the screenshot run's moving picture pairs the same command line with the plugin as
well, but only when the pictures are retaken. Without `uv` it is ignored, as the tier is without a
KeePass.

It goes on to hold the client's answers against the plugin's own. The admission key the client works
out from its certificate is the key the gate names it by, the client key it stored at pairing and
again at its renewal is the key its admission record carries in the file, and the gate names which
profile counts. Under a rule granting `P`, the password the client stored reads back through the
field route, and a new password it sets reads back as that password. The gate answers what the
client may do at the entry and at the root, in the tab's notation. A write with `--if-match` under
the tag `show -o json` printed goes ahead, and a second under the same tag, stale by then, is met as
`PreconditionFailed` and writes nothing, which is the one end to end test of the command line's
conditional write. It then renews through the real renewal dialog with `pykeepassgate renew`, which
stores the new identity and gives up the certificate it renewed from, so `renew` and
`revoke_certificate` meet the plugin as well; every step after that runs on the renewed identity. A
write made while the entry's dialog is open in KeePass is turned away as `GateBusy` and changes
nothing, and once KeePass is locked the client meets `DatabaseLocked`. The protected value is read
on its own route with `field`, and the password changed with `update --password` from standard
input, so both meet the plugin through the command line as well.

**The grant editor**, in `LiveGrantEditorTests`: a rule made on the KPG tab of the entry dialog,
the group dialog and the Add Entry dialog of a real KeePass, written into the plugin's store as
the dialog closes with **OK**, and read out of the `.kdbx` after the operator's save and after the
process has gone. Pressing OK rather than Escape is what it is for: the tab holds every press
until the dialog closes with OK, and any other close discards them. On the entry dialog nothing of
the entry is changed, because KeePass marks nothing at that OK, so the mark the save needs is the
mark the store's own write sets, which the fixture reads off KeePass's title; the same session
reads the title unmarked after the entry dialog's Cancel and Escape, so that a title marked
whatever happened fails the fixture. A client holding a certificate the database's own authority
issued asks the gate what it may do at each node, and is answered by the rule from that OK on,
before anything is saved, while a copy of the file read then holds no rule there. Cancel and
Escape on either dialog write nothing, leave the title unmarked, the file as it was and the
client's answers as they were. The Add Entry dialog's tab shows the rule arriving from the group
the entry is added to, and a rule chosen there is in force for the entry from the dialog's OK.
`LiveAuthorityTests` presses OK too, for the reason the paragraph on accepting dialogs below gives,
so this is not the only fixture that does. It clicks with the pointer, because neither column on
that table can be typed into and a list is not something the accessibility tree can be asked to
operate, and `LiveRenewalTests` below does too, to choose from a menu. The screenshot run moves it
as well: its moving picture presses nearly every control inside the dialogs with it, and for the
stills it parks the pointer clear of each window before the picture is taken, so that no tooltip
covers what the picture shows, and chooses from the menu one picture leaves open once it has been
taken.

**A rule waiting for the next save**, in `LiveRuleWaitsForTheSaveTests`: a rule set in an entry
dialog with nothing of the entry changed, and the file then replaced underneath KeePass by another
copy that sets a rule of its own, as a file synchronizer replaces it. KeePass asks at the
operator's save: Synchronize keeps both rules, in the file and for the client; Overwrite keeps the
window's rule and loses the other copy's; Cancel writes nothing and leaves the database marked, the
window's rule in force from memory, until a later save answered Synchronize writes both. With a
rule unsaved, KeePass asks before it closes the database and before it locks the workspace, Cancel
keeping both open and marked, and before it exits, where Save writes the rule. Started again under
"Automatically save after modifying an entry using the entry editing dialog", an entry edited with
its rule is saved, rule and all, right after the dialog; a rule changed alone marks the database,
and closing it with its changes discarded leaves the rule out of the file.

**An OK inside a save of the plugin's own**, in `LiveRuleOkInsideASaveTests`: under a key
derivation made to take seconds, a client gives its own certificate up while a group dialog, and
then an entry dialog, stands with a rule set on its tab, and the dialog's OK is pressed with the
pointer once that save's transaction file is seen. The dialog stays open until the save has
returned; the file the save left holds the certificate given up and not the rule, the database
stays marked, the client is answered by the rule, and the operator's next save writes it.
`NodeDialogOkBesideSaveTests` holds the same order over the real writer in the host tier.

**A Database Maintenance press beside a write of the plugin's own**, in
`LiveMaintenanceInsideASaveTests`: under a key derivation made to take seconds, the window is
opened from KeePass's Tools menu and each of its buttons pressed with the pointer before a
renewal, inside the renewal's save once its transaction file is seen, and the moment that file is
gone. Delete under entry history is given a number of days that takes a band of history items of
its own off every entry, Delete under deleted objects clears whatever the writes before it left,
and a key deleted on the Plugin Data page makes Close the press. Every renewal lands and is
answered as landed; the file the save left and the file the operator's next save left hold it,
with the store whole; anything a press took away reaches the file by a save or by the mark KeePass
sets as the window closes; a Delete pressed inside the save is in the file that save left; a Close
pressed inside the save closes the window once the save has returned; an admitted reader is served
throughout, and KeePass exits cleanly. `MaintenancePressInsideASaveTests` holds the same presses
at every point the save pumps, in the host tier, for a pairing, a certificate given up and a
standing answer to a renewal as well: the writes differ in the writer's own part, and KeePass's
pointer and pump treat a press inside a save the same way whichever write it is for.

**The rows of a seeded store**, in `LiveRuleSeededStatesTests`: copies of the file each change a
rule and are merged before KeePass starts, so that a group's rule for a profile stands in several
versions below rules of other profiles. UI automation reads every line of the table, each State
cell's word and help text held to the tab's own sentences, with the versions out of view until the
table is scrolled by the wheel and the same once it is; the X on a version and OK write each version
left again, and the client is granted what those share. A limit shows its two lines, and its X and
OK let the client through. A rule widened at a group carries the entry below that follows it, as the
client's answer at the entry shows. And an OK whose new version of a rule does not fit the room
writes the rest, and the plugin's message telling so comes up once the dialog has closed, is read
through UI automation and is closed with its OK.

**A grant picker its dialog goes out from under**, in `LiveGrantPickerCloseTests`: the profile
picker opened with the pointer on the group dialog's KPG tab, and the dialog then closed by a close
posted to its window, as another program closes it. An operator's own ways of leaving the dialog
close the picker first; this leaves it open, and WinForms closes it after the dialog has gone.
KeePass goes on running and then exits cleanly, and the plugin logs no warning. The two are separate
tests, so that a picker the plugin could not let go of for want of a window fails the second and
not the first. `GrantPickerTests` holds the same sequence in the unit tier, on a form of its own.

**A client's own certificate**, in `LiveCertificateTests` and `LiveRenewalTests`. A client gives up
the certificate it presents and is refused on its very next connection, and after KeePass has
exited the `.kdbx` holds a record of kind `withdrawn` for that certificate and no admission of
it, `The_certificate_given_up_is_taken_away_in_the_file_afterwards`. And an admitted client asks
to renew: the renewal dialog is a real window approved by a real button press, and the
certificate that comes back opens a route on the next connection. The new certificate's own
renewal is then refused in this session from the Refuse button's menu, opened and chosen with
the pointer in KeePass's own modal loop, and asking again is answered `409 this session` with
nobody asked, while the file holds no answer of it. That answer is
then lifted from the clients page, the row's menu opened with Shift and F10 and Allow renewal
pressed, and the settings dialog accepted, so that the next renewal raises the dialog again and is
refused once: the one end to end test of Allow renewal. After that the client gives the old
certificate up by presenting it and is refused with it, and once KeePass has gone the file holds the
new record and not the old record, with a record of kind `withdrawn` for the old certificate that
names the certificate renewed to, which is read from the file as the give-up's own save wrote
it, before any later save. **Every command of the clients page is taken to the file there**,
`Every_command_of_the_clients_page_reached_the_file_once_OK_landed_it_and_KeePass_saved`: the
file holds further clients before KeePass starts, the X is pressed on the first, Revoke chosen
from the menu of the second, Take certificate away from the menu of the third, and Allow
renewal on an answer the file keeps, each press waited out until the page shows what it does,
with no order of the rows relied on; the dialog is accepted and the database saved, and once
KeePass has gone the file holds a revocation of each of the first two, a record of kind
`withdrawn` and no revocation for the third, no standing answer but the lift, a version `ask`
that names the refusal the file held, nothing of the plugin's in the custom data, and the audit
a line for each of the three. The refusal is about the client, so the renewed certificate's
refusal in this session is read from the file by the client key, made from the certificate the
client paired with.

**A standing answer whose write is refused**, in `LiveRefusalNotWrittenTests`. The database's file
is saved again from outside while the renewal dialog stands, so that its bytes are not those
KeePass read, and the renewal is refused forever from the Refuse button's menu: the questions put
before the dialog have passed, and the answer's write, which saves as Approve's record does,
refuses the save KeePass would stop to ask about. The client is answered `403`, the plugin's
message comes up under its name once the renewal dialog has gone, with the writer's reason, and
is acknowledged; the next renewal is answered `409 this session` with nobody asked, KeePass's
title shows nothing to save, and File, Exit closes KeePass with no question and no message,
leaving a file that holds no answer. Only the real window shows where the message stands.

**The store**, in `LiveStoreTests` and `LiveStoreSetBackTests`: a store whose summary entry was
deleted for good before KeePass opened the file answers every request `503 stopped`, and the log
names the stop once for all of them; and a record emptied in KeePass's own entry dialog is set back
by the next OK on the KPG tab, and read out of the file after KeePass has exited.

**The authority chooser**, in `LiveAuthorityChooserTests`: two copies of one database each replace
the authority they share and admit a client of their own, the copy KeePass opens is merged with the
other through File, Synchronize, and the dialog that raises is answered through its own buttons. It
runs what the chooser's timing was read off KeePass to be, as the store chooser's test below does:
that a synchronize announces itself only by the save it ends with. While the dialog is open both
clients are told `503 undecided`; once one authority is kept it serves at once, the other copy's
client reaches nothing, and the database is marked changed and left unsaved until the test saves it.

**The store chooser**, in `LiveStoreChooserTests`: two copies of one database each make a first
authority, and so a store under a key of its own, and admit a client of their own; the copy KeePass
opens is merged with the other through File, Synchronize, and the store chooser that raises over the
main window lists both stores and is answered through its own buttons. While it is open both clients
are told `503 split`; once a store is kept its client is served at once, the other copy's client is
refused at the handshake, the database is marked changed and left unsaved, and after the test's save
the file holds the keep record and the summary entry restating it, the log and the audit their lines.
The screenshot run raises the chooser by a synchronize with a copy holding a store from outside, and
photographs it and the Certificate Authority page over the split store, when the pictures are retaken.

**The main window under the chooser**, in `LiveChooserOverTheMainWindowTests`: a database holding
two authorities raises the chooser as KeePass opens it, and a trigger of KeePass's own synchronizes
it with a copy every ten seconds, which KeePass runs inside the chooser's modal loop because the
chooser is not registered with its window manager. The synchronize ends by unblocking the main
window, which enabled it behind the question; the main window is read from Windows until a while
after that save and stays disabled, and is enabled again once the chooser is canceled. The host
and unit tiers make KeePass's two assignments themselves, under the chooser and under the approval
dialogs; this is what notices a KeePass whose trigger or unblock behaves differently.

**A stopped store sealed again**, in `LiveSealTests`: a seeded store loses its summary entry and the
version of the root's rule, each deleted for good with a deletion record before KeePass opens the
file, and a client is answered `503 stopped`. Seal store again on the KPG tab raises the seal's
dialog with the lost rule and the summary entry deleted as its rows, Seal again there holds the
seal, the client is still refused while the settings dialog stands, and its OK writes the seal: the
client is served from the next request, KeePass's title carries the mark of a change, and after a
save the file holds the version granting nothing and a store that serves its authority.

**A store started again**, in `LiveStartAgainTests`: a seeded store holds a version record of a
later format, put in before KeePass opens the file, and a client is answered `503 outdated`. Start
store again on the KPG tab raises its warning, Yes there holds the start, the page reads the new
store while the client is still refused, and the settings dialog's OK writes it, waited for by the
tab's own line: the client of the earlier store is refused at the handshake, an invitation made on
the new store pairs a client that is served, KeePass's title carries the mark of a change, and
after a save the file serves the new authority.

**A full store**, in `LiveFrozenStoreTests`: a seeded store's summary entry holds as many items as
a summary entry has names for, put in before KeePass opens the file, so the store is frozen. A
client that reads is served, its renewal is answered `503 frozen` before any dialog, and the log
names the full store once.

**A store compacted by a client's write**, in `LiveAutoCompactTests`: a store seeded past its line
before KeePass opens the file, and a client giving its certificate up; the write compacts first,
the plugin's log names the compaction as made first by a write of the plugin's own, the audit holds
its `compacted` line with `automatic` `true` after the line of the certificate given up, and
another client is served after it.

**A store compacted**, in `LiveCompactTests`: a seeded store's summary entry names thousands of
summary entries replaced, each with a deletion record, put in before KeePass opens the file, so the
store is past the share at which it compacts itself. The Certificate Authority page and the KPG
tab's Store page state it 50% full, Compact store raises the compaction's dialog with the room
before and after, the names it moves and what the compaction rests on, Compact there holds it, the
page reads the compacted store, and the settings dialog's OK writes it: a client is served before,
during and after, KeePass's title carries the mark of a change, and after a save the file holds the
ledger and a summary entry naming nothing. A certificate given up before KeePass opens the file,
its renewal admitted beside it, is refused and the renewal served before and after, and the file
holds the ledger carrying its statement and its record. `DocumentationScreenshots` takes the Store
page and the compaction's dialog over the same seeded store.

The client half of pairing lives in `tests/Shared/PairingClient.cs` and is compiled into **both**
test assemblies. That is deliberate: if the loopback tests and the end to end test each had their
own client, either could pass against a protocol only it knew.

**A test's rules and request bodies are written by the plugin's own writers**, through
`tests/Shared/Rules.cs` and `tests/Shared/Bodies.cs`, compiled into both test assemblies the same
way. Spelled by hand, either fails in the safe direction: a letter misplaced in a rule is a text
out of form, and a value holding a quote or a line break is a body that is not
JSON, and each is refused, so a test expecting a refusal passes for the wrong reason. `Rules` takes
a `CRUSDLAP` mask, composes the versions an OK on the grant editor would leave in the store, and
throws as the test sets up when the mask is not exactly a mask, and `Bodies`
escapes every value as the plugin escapes what it writes and throws on a name given twice. Raw text
stays where the text is what is being tested: a reader's own tests, a version no editor would
write, an escape spelled one particular way, and a body that is not JSON.

**Every certificate a C# test makes for itself is made through Bouncy Castle**, as the plugin makes
its own. `tests/Shared/Minted.cs` builds one of whatever shape a test needs, another name, dates of
its own or an extension a stranger is free to write, and `AnchorPinTests` makes what `Minted`
cannot, an RSA authority among them, with Bouncy Castle directly. `tests/Shared/Certificates.cs`
hands a certificate the plugin issued to Windows: without its key, to read, or with a key file, for
a test whose client is `SslStream`. A test that asks what Windows makes of a PKCS#12, one the plugin
wrote, one Windows wrote or one crafted for it, loads it itself under `EphemeralKeySet`, and
`PairingClient` loads the identity a pairing hands over with a key file, as `Certificates` does.
No test signs through `CertificateRequest` or `RSA`, asks Windows to export a
key, or builds a chain with `X509Chain`, and two sign through `ECDsa`, with a key Windows loaded:
`CertificateBlobTests`, from what the plugin stores, and `HostCertificateHandshakeTests`, to show
that the key SChannel refuses still signs. The authorities Windows did write are kept
for what that makes them, a database written before, which both tiers hold to what it keeps:
`tests/Shared/SeededAuthority.cs`, and the two in
`tests/KeePassGate.Host.Tests/Live/SeededCopies.cs` that the authority chooser's picture is taken
of. The client tier makes none of these: it mints its own through `cryptography`, in
`pykeepassgate.testing`, so none of its certificates is one the plugin wrote.

It builds a **throwaway KeePass** under `%ProgramData%\KeePassGateLive` rather than the temporary
directory, whose path names the account that ran it: a copy of the program, a local configuration,
the plugin in a directory of its own under `plugins`, and a database created with KeePassLib.
Nothing it touches is the developer's own. Everything in the database is invented, and the password
is passed on the command line, which is acceptable for exactly this reason and no other; the
session's directory goes when its fixture passes and stays when it fails, below.

Then it starts that KeePass. `LiveAuthorityTests`, for one, walks File, Database Settings with the
keyboard, reads the tab through the accessibility tree, presses the buttons on it, accepts the
dialog with OK, saves with the keyboard, closes KeePass, and checks that it exited, with the exit
code zero that `KeePassDriver.ShutDown` holds every KeePass it closes to. It also reads
the plugin's own log, which `KEEPASSGATE_LOG_FILE` puts in the session's own directory: that log is
how a test sees from outside what the plugin did inside a process it does not otherwise hold.

**Dialogs are dismissed with Escape, unless what OK does is what the test is about or keeps
something the test needs.** A test that closes a dialog with Cancel can never be the reason
something was lost, which is why Escape is the default. The KPG tab holds everything until the
dialog is accepted, so `LiveAuthorityTests` has to press OK or it would measure nothing;
`LiveGrantEditorTests` and the fixtures of rules beside it press OK because the write a node
dialog's OK makes is exactly what they are asserting about; `LivePairingTests` and
`LiveReferenceClientTests` accept the settings dialog because any other close withdraws the
invitation made on it, which the rest of the fixture needs; and `LiveRenewalTests` accepts it to
apply Allow renewal. Everything the snapshot hazard still requires is measured directly in the host
tier, against the group dialog that does carry one.

**It types on the real desktop**, so leave the machine alone while it runs. It is excluded from the
default run for that reason, not because it is optional. [`FINDINGS.md`](FINDINGS.md), under
"Driving KeePass through the desktop", records the traps that make automating a WinForms menu
harder than it looks. Cited by its title rather than its number, because the numbering shifts
as sections are added above it and a number here goes stale without anything noticing.

**A failed run prints what it left behind**, because the console is often all that a run keeps. A
session whose fixture failed keeps its directory rather than deleting it, plugin log and all, and a
KeePass that had to be ended rather than closing leaves a line there naming which windows it was
showing. `build.ps1 -Task Live` writes out how many tests failed and the name, message and stack of
the first few from `live.trx`, each shortened, with a count of the rest, then the end of every
plugin log and every such line a session of that run kept, before failing as it would have anyway.
The next run of the same fixture deletes the directory as it begins.

## The KeePass the end to end tier starts

The KeePass it starts is the one `keepass.version` pins, provided into `.keepass\<version>\` by
`build.ps1` before anything runs. That matters more here than anywhere else: a live test measures a
real program, so which program it is has to be a fact about the repository rather than about the
machine, or a failure means nothing until somebody asks what was installed.

`KeePassDev.MatchesTheAssemblyUnderTest` is the other half of that, and it stays: the directory the
tests drive has to hold the same KeePass the tests compiled against, or the live tier is measuring
something the rest of the suite is not.

**Unless another KeePass is named to run in, which is a different question asked on purpose.** A
KeePass release asks of a plugin already shipped whether that plugin, as it was built, loads and
serves in the new release, and no tier that builds and runs against the same KeePass can answer
it. `-RunInKeePassDir` can, with the end to end tier and nothing else:

```powershell
.\build.ps1 -Task Live -Configuration Release `
    -KeePassDir "$PWD\.keepass\<earlier>" -RunInKeePassDir "$PWD\.keepass\<later>"
```

The plugin and the tests are compiled against the KeePass `-KeePassDir` names, or the pinned
release without it, and each session copies and starts the KeePass `-RunInKeePassDir` names. The
directory reaches the fixtures in `KPG_RUN_IN_KEEPASS_DIR`, as the directory of the pictures
reaches the screenshot run, and with it set no release is compared with any other: the fixtures
write which release was built against and which is run in, and fail, where otherwise they would
ignore themselves, over a directory with no KeePass in it. Such a run has these properties:

- **The plugin installed is the build beside the tests**, so it names the KeePass it was compiled
  against, by version. It loads in the later KeePass because that KeePass's own
  `KeePass.exe.config` redirects every earlier version of KeePass to itself, which is the
  arrangement every plugin shipped as a DLL relies on. The reverse does not load: a KeePass
  redirects nothing newer than itself, so a plugin built against a release needs that release or
  a later release.
- **The test process keeps the KeePass it was built against.** Everything a fixture does to the
  database outside the KeePass under test, making it, seeding it and reading it back once KeePass
  has gone, goes through that KeePassLib, so the file one release wrote is opened by the other in
  both directions. That is part of what such a run measures, and a release that changed the file
  format would show there first.
- **Only the end to end tier takes it.** The unit and host tiers run KeePass's types in the test
  process, where there is one KeePass, and the pictures are of the KeePass the build is against,
  so `build.ps1` refuses the parameter with any other task. A directory for an earlier release is
  provided the way any release is: by pinning it in `keepass.version` for one run of
  `.\build.ps1 -Task KeePass`, which `keepass.sha256` allows for every release it has a line for.

## Placeholder checks for a new KeePass version

The gate refuses a text holding a string KeePass would replace or act on, `DESIGN.md` §146, and
those strings are a list in `Placeholders`. A placeholder that a new release brings is stored until
the list has it, and no test fails. KeePass publishes the source of every release, so moving
`keepass.version` includes comparing the new release with the pinned release in the four files that
hold the whole of KeePass's search, all under `KeePass/Util`:

- `Spr/SprEngine.cs` and `Spr/SprEngine.PickChars.cs`, for most of the strings
- `EntryUtil.cs`, for new passwords, one-time passwords and the choice of a field
- `AppLocator.cs`, for the browsers

A string that is new there goes into `Placeholders`, as far as its parameters where it takes any,
and into `REFUSED` in the reference client's `refs.py`, and a string that is gone comes off both:
`test_refs.py` holds the two lists to each other. The files are read for what they do and nothing is
copied out of them, since KeePass's license is not this repository's.

**And the release notes are read for a new way of picking the entry for a window**, beside its
title, its URL and the tags: a write that decides the window switches auto-type off, `DESIGN.md`
§147, and no test finds another way. That KeePass picks the entry by its title, and types nothing
for an entry whose own switch is off, is held by `AutoTypeAfterWritesTests`.

## The client tier

PyKeePassGate has tiers of its own, and the first two draw the same line the C# ones do.

**Against a gate that is not KeePass.** `pykeepassgate.testing` holds an authority, a host
certificate under it, and a TLS 1.3 server that answers one request per connection, which is what
the plugin's transport does, and the fixtures in `tests/pykeepassgate/conftest.py` build one for
each test. The package ships it, so that a program built on the client can be tested the same way,
and that is why it imports no test framework. That covers everything a client has to get right
about the protocol, including the parts `ssl` decides: that the rotating name arrives as SNI, that
the server's certificate is readable before a body is written, and that loading one authority really
is a pin. It differs from the plugin in one respect, as its docstring states: a client certificate
that is offered is verified in the handshake, since `ssl` cannot ask for one without, so an expired,
not yet valid or foreign one ends the handshake with an alert where the plugin completes it and
answers `401`.

**Against the plugin's own output.** `tests/pykeepassgate/test_protocol.py` pins the token encoding,
the name construction, all three proofs and the responder marker against vectors produced by
`PairingToken`, `SniName` and `PairingProof`, and read off a responder `AuthorityIssuer` issued.
Without those, the two halves could agree on something neither document describes, because both
halves would be code somebody wrote here. `ProtocolVectorsTests` holds the plugin to the same values
over the same inputs, so a change to either half fails in that half's own tier rather than at the
first real pairing.

**Against KeePass's own compiler.** `tests/pykeepassgate/test_refs.py` holds `pykeepassgate.refs`
to `tests/Shared/ReferenceVectors.json`, which the host tier made with KeePass's `SprEngine`: a
value the resolver follows has to come to what KeePass makes of the same value, a value it refuses
has to raise, and the one thing it keeps that KeePass changes, an environment variable, has to stay
as it was. Without that file the resolver would be a reading of KeePass's documentation checked
against itself.

**Against the document the plugin embeds.** `tests/pykeepassgate/test_reference.py` reads the
same `openapi.yaml` the plugin ships and holds the client to it: a route the document declares
with no call here fails, and a call here with no route fails. It needs no server and no
vectors, because the document is the thing both halves are being compared against. That is
what stops "the reference client" being a claim rather than a check.

**Against the plugin itself, in the end to end tier rather than here.** Every tier above runs
PyKeePassGate against a stand-in, a vector or the document, so three things are held only by
`LiveReferenceClientTests`, which pairs this client with a real KeePass and reads through the gate:
the pairing identity, a PKCS#12 Bouncy Castle writes for the plugin, `CertifiedKey.ToPkcs12`, with
a SHA-1 MAC and both bags under triple DES, which this client reads with `cryptography`, since the
stand-in's identity is one `cryptography` wrote with its own defaults and cannot write in that
shape, having no way to encrypt under an empty password; the TLS 1.3 handshake between Bouncy
Castle's server and Python's `ssl`; and the plugin's framing under the client's reader. A
`cryptography` release that stopped reading that shape would break every pairing, and that test is
the one that would show it. It runs where the end to end tier does, so a green client tier
answers for none of the three.

**Some of the client's tests do not run on Windows, and run on Linux in CI.** The client
narrows the directory and the files it keeps a paired identity in, and a file it fetches, refuses a
directory other accounts may write to, refuses a link where one of those files is about to go, and
reads `XDG_CONFIG_HOME` where Windows reads `LOCALAPPDATA`. The tests that ask questions Windows
answers with an access control list rather than with nine bits, the one that reads a variable
Windows does not, and those of a directory flush, a FIFO and a reader outside Windows, are skipped
there by the same platform test the code is guarded by, so what is skipped is
the check rather than the behavior. The tests that need a file link are skipped only where the
account cannot make one, which on Windows takes Developer Mode or an elevated process, since the
refusal they test has no platform guard: they run in CI's Windows job and on the machine this is
developed on, so how many are skipped depends on the account. The checks are not skipped
everywhere: `build.ps1 -ListGates` gives the client's check a second runner, `ubuntu-latest`, where
all of them run and the tests about a Windows roaming profile and a console's code page are skipped
instead.

```shell
uv run pytest --cov        # the client, with the coverage floor the gate enforces
```

```powershell
.\build.ps1 -Task Client         # the same thing, and its style and types
```

## Conventions

- One assertion subject per test, and the name is a sentence about behavior rather than about a
  method.
- Tests touching WinForms carry `[Apartment(ApartmentState.STA)]`.
- A test that needs something the machine may not have calls `Assert.Ignore` with the reason, so a
  missing KeePass reads as "not measured here" rather than as a failure. **A member of the pinned
  KeePass is not such a thing**: the host tier runs against the release `keepass.version` names,
  which no machine lacks, so a test reaching a member by reflection fails when the member is gone,
  as `KeePassContractTests` does, and neither ignores itself nor assumes the member is there.
- Failure messages carry what was actually there: the tabs on the dialog, the windows on screen, the
  text that was read.
- A unit test that touches anything the whole process shares carries `[NonParallelizable]`, on the
  test or on its fixture, with the reason beside it. The next section lists what counts.
- **A near copy is a row of its neighbor's table.** A case that differs from the tests beside it
  only in its input and its answer is a row of their `TestCase` table, or of the `parametrize`
  beside it, under a `TestName` or an `id` that keeps its own sentence. A merge drops nothing:
  every row keeps its input, its answer and its name.
- **Anything costly to build is built once for each fixture.** An authority, a key, a database or an
  application domain that a fixture's tests only read is made in `OneTimeSetUp`, or by a fixture
  scoped to the module, and a test that changes what it was given takes a copy of its own, as
  `TestAuthority.Afresh` hands out.
- **Time goes through a seam, never a real wait.** A countdown, a bound or a held back moment is
  moved by an internal member the test calls, `TickASecondOn`, `EndHeldBack` or `Elapsed`, and a
  single test for each timer still runs it on the real clock, so the seam cannot hide a timer
  that never runs.
- **A guard is an `Assert`, and an inconclusive test fails the gate.** `Assume` makes a test
  inconclusive, and the gate refuses a tier in which NUnit left any test inconclusive, by `Assume`
  or by `Assert.Inconclusive`, in the test or in its fixture's setup or teardown. So a precondition
  the test sets up itself is asserted, and so is how fast the machine was, in a test that goes on
  until it has measured enough. An older test keeps the `Assume` it has. Anything the machine may
  lack is answered by `Assert.Ignore`, which the gate lists with its reason and passes. A `[Theory]`
  is refused for a value its `Assume` leaves out, so its values are written out as cases instead.
- **A guard runs on the test's own thread.** NUnit records nothing of an `Assume` that fails on
  another thread, or whose exception the test catches, nor of an assertion on a thread started
  without the test's execution context, and the test passes. Anything another thread found is handed
  back and asserted by the test.
- **A failure after the tests have their results fails the gate too.** NUnit records a failure in
  `OneTimeTearDown`, or on a thread that outlives its test, on the fixture or the test, and
  `dotnet test` reports a run that passed, so the gate reads NUnit's own result and refuses the
  tier.
- **A fixture parameter is read by every test it runs**, since a test that ignores it runs again
  for each value and measures nothing more.

## Checks that run in parallel

**The unit tier runs its fixtures side by side**, `[assembly: Parallelizable(ParallelScope.Fixtures)]`
in `Parallelism.cs`, and the tests inside a fixture still run in order. A fixture or a test marked
`[NonParallelizable]` runs with nothing else beside it. These are what earn the mark, because each
is shared by the whole process or the whole account:

- an environment variable the plugin reads;
- `Trace.Listeners`, and anything counting the lines that reach them;
- the time zone, which every `NotAfter` reads;
- a shown window, the focus, a posted key or a menu left open, since a window another fixture shows
  takes the activation and closes the menu. Another test process on the same desktop shows its
  windows on the same screen, and no mark reaches it, so such a fixture carries `[Desktop]` as
  well, which holds the desktop against every other test process on it for each of its tests. A
  fixture with one such test among many that show nothing carries it on that test alone. The lock
  is the logon session's mutex on the visible desktop and a mutex named for the desktop and its
  window station on any other, so two runs on the visible desktop take turns, while a run started
  on a desktop of its own takes no turn with a run on the visible desktop or on any other. A run
  that cannot read its desktop's name takes the visible desktop's lock;
- a static the plugin lends out for a while and takes back;
- a timing written tight enough that a loaded machine misses it, which is better widened than
  marked.

**The account's key directories are shared as widely, and a test watching them is marked.** A
certificate loaded with its key and without `EphemeralKeySet` writes that key there, which
`Certificates.WithKeyFile` does for a test whose client is `SslStream`, and `PairingClient` does
with the identity a pairing hands over, and so does every other test run on the account, in any
logon session. A test asserting that no key reached the disk asks
`PrivateKeyFiles.AssertNoneWritten`, which counts a file only when the key in it is a key the test
made, read once the file has lived 50 ms, so a file written beside the test and read acquits it, and
nothing needs a lock. A file that goes before it can be read clears nothing, though, so the attempt
is made again, and the fixtures of the same tier write and delete such files throughout: unmarked,
the key tests failed on every attempt in a full unit tier. Another test process, a batch beside this
one or a run in another logon session, is held off by no mark, and fails such a test only by writing
and deleting keys that fast in every attempt of it.

**No test outside the end to end tier reads or moves the real pointer, takes the foreground or
synthesizes input**, so that the unit tier and the host tier pass on a desktop of their own, where
there is no pointer, and move nothing another run depends on: a move or a key is sent or posted to
a window through the loop, and a proof that needs the real pointer is an end to end test.

A fake that the gate's threads write while a test reads takes a lock, as `RecordingGateLog` does.
Without one the test reads a list that is being added to, which throws only when the timing is
unlucky and so reads as a flake.

**A privilege a test needs is enabled on its own thread**, by `BackupPrivileges`, which wears a copy
of the process's token for the work, since a privilege enabled on the process would reach every
fixture beside it. Only an elevated account holds the backup and restore privileges to enable, so
the tests needing them ignore themselves under the gate, which runs unelevated, and run in CI,
whose runner is elevated, and in a session started elevated. The opposite case is a process
holding both already enabled, which is every process Git Bash run elevated starts: a test of an
ACL that fails only when started from there is meeting them, and `FINDINGS.md` has what that
measured.

**The host tier runs one test after another inside a process**, and that is a choice rather than an
omission. Its fixtures drive KeePass's own statics, which belong to the whole process as much as
anything above does, and the plugin reads them. A mark forgotten there would fail now and then
rather than plainly. Its batches are processes of their own, each with its own statics, so they run
at the same time, below.

**The batches of the unit and host tiers and the client tier run at the same time**, each as a job
of `build.ps1` in a process of its own. The jobs wait in a queue, and as many run as `-Runners`
allows, by default the number of logical processors. `-Sequential` runs them one after the other.
The two exclude each other. The build comes before the queue, and the test jobs run with `-NoBuild`,
so that none writes an assembly another has loaded. Every line a job prints appears at once, behind
the job's name, and every test is a line, so a job that is stuck or in a long test shows. The output
of a job on its own is in `.tmp`, as `host-2.log` and `host-2.err`. After a failure no further job
is started, and those running are waited for, so that each of their failures is reported.

A machine that busy can keep the client's tests off the processor for seconds at a time, so every
wait they make on a peer in their own process, the stand-in gate or a peer a test writes for itself,
is `PEER_TIMEOUT` from `tests/pykeepassgate/timeouts.py`, at both ends of a connection to a peer a
test writes, and a test about a timeout gives its own, short and beside what it asserts. The
stand-in's own end waits for the stand-in's default, which is what a program's tests meet, and
`test_testing.py` holds that default no shorter than `PEER_TIMEOUT`.

**The end to end tier is no job of the queue, because it needs the machine to itself.** It types
into a KeePass on the desktop, so `-Task All` runs it once the queue is done, as a whole.

## The coverage floor

`.\build.ps1 -Task Coverage` runs the unit and host tiers and measures what they reach in the
plugin, failing under `-CoverageFloor`, which defaults to 80. Both tiers rather than either,
because neither answers on its own: a line the host tests reach and the unit tests do not is
covered, and read apart the two show far less than they show together. Only the `KeePassGate`
package is counted, since that is the code that ships, and counting the test assemblies would
mostly be the unit tests covering themselves.

The floor sits below where the plugin measures, and that gap is deliberate: a commit that adds a
file before the tests that cover it should not fail a check about the whole. A run that finds no
report fails rather than passing, because a check that is silently measuring nothing is worse than
no check.

**And `-Task Coverage` measures only the reports it wrote.** `.cov` is emptied before the tiers run,
and each report is read once, since the logger that writes a tier's results copies every attachment
into a directory of its own. A report an earlier run left behind would count the lines that run
reached as covered now, which can only overstate, and for as long as nothing emptied `.cov` that is
what the figure did.

**In CI the tiers run once, and the floor is a job of its own.** The unit and host tiers write their
reports wherever they run, so the jobs that run them hand the reports over, and a last job,
`coverage floor`, brings them together under `.cov` and runs `.\build.ps1 -Task Floor`, which is the
part of `-Task Coverage` after the tiers. A report that never arrived can only lower the figure. The
task reads whatever reports are there, so run by hand it answers for every run since `.cov` was last
emptied.

## Batches of the test tiers

A run takes as long as its longest job, so the unit, host and end to end tiers are split into
batches. In CI, `build.ps1 -ListGates` names each batch as a job on a runner of its own, run with
`-Batch`. In a run by hand, each batch of the unit and host tiers is a job of the queue, as "Checks
that run in parallel" explains, and the end to end tier runs whole. A batch after the first is the
fixtures in the category of its number, `Batches` in `tests/Shared`, and the first batch is every
test in none of those. So a new fixture needs no category and runs in the first batch, and moving a
category changes which job a test runs in and nothing it is held to. A fixture carries at most a
single category of these, since it runs in the batch of each it carries, and a nested fixture
carries its own.

**The fixtures are chosen by time.** The longest fixtures of a tier, as many as take four fifths of
its time, are dealt out, the longest first and each to the batch with the least so far, and the
first batch starts with all the others, which are too many to mark and too short to matter. Every
job that runs such a batch keeps NUnit's result file for two weeks, as an artifact named for its
tier and batch, as `results-Host-2-windows-latest`, and the times to balance by are in it:

- **In the host and end to end tiers, a fixture's own duration.** They run a test at a time, so the
  durations add up to the run. A fixture run with several arguments counts by its instances, since
  the element around them also spans what ran between them.
- **In the unit tier, the durations of a fixture's tests, in two sums.** Its fixtures run beside
  each other on a runner's four processors, and those with tests under `[NonParallelizable]` run
  these alone once the others are done. So a batch takes at least the time of its longest parallel
  fixture, or a quarter of all its parallel tests where that is more, and then the time of the tests
  that run alone. It takes longer where the longest fixture waits for a processor before it starts.
  A fixture's own duration is no measure here, since it counts the time its tests waited.

No batch is shorter than its longest fixture, since a fixture runs whole: most of the end to end
fixtures start a KeePass and then ask it many things.

## Before a commit

There is CI, and `master` requires its `gate passed` check before a pull request merges into it, as
"The build and the checks on GitHub" below explains. That check passes once every check
`build.ps1 -ListGates` names has passed, the end to end tier among them, and the coverage floor over
their reports, so the default `.\build.ps1` is what each commit is held to and not the whole gate.
The default runs the prose checks, the build, then the client's checks and both test tiers at the
same time, and the coverage floor, and all of it but the prose and the client is `-Task Coverage` on
its own; `-Task All` adds the end to end tier. Nothing stops a push to a branch that skipped any of
them: only the merge is stopped.

**Every commit of a branch can be held to the gate in CI as well**, each on its own tree and all at
once, by `.github/workflows/per-commit.yml`, which runs the default `.\build.ps1` at every commit
after the base a run is given, `master` by default, a job for each commit. It is started by hand
and by nothing else, as `gh workflow run per-commit.yml --ref <branch>`, with `-f last=<count>` or
`-f base=<commit>` to gate a part of the branch. It is not a required check, and it runs neither
the end to end tier nor the code scan; its header has the rest.

**The fast half can run at the commit itself, once it is installed.** `.pre-commit-config.yaml`
holds the checks cheap enough to run on what is being committed: the client's style and types, the
spelling and the markdown rules, each run by the tool and the configuration the gate uses, and a
refusal of a `.kdbx`, a private key, a large file or a merge left half done. It holds checks the
gate does not make as well, of YAML, of TOML, of trailing whitespace and of the end of each file,
and the last two put right what they find, so a commit can be refused for something the gate
passes. Nothing installs it, so a clone has none of it until somebody runs this once:

```powershell
uv run pre-commit install
```

It is not the gate, and does not try to be: the C# build and every test tier are left to
`build.ps1`, which is what a branch is judged by.

## The build and the checks on GitHub

**`build.ps1` is the entry point.** It is also the gate, and CI runs the same script on every pull
request and on every push to `master`, because there is one definition of clean and it is in that
file.

```powershell
.\build.ps1                # prose, the client, the build, and every test that needs no running KeePass
.\build.ps1 -Task Lint     # markdownlint, cspell and the suppression comments, on their own
.\build.ps1 -Task Client   # PyKeePassGate on its own: ruff, mypy, pytest
.\build.ps1 -Task All      # the default, then the end to end tests
.\build.ps1 -Task Deploy   # copy the plugin into plugins\KeePassGate in the provided KeePass
.\build.ps1 -Task Package  # the plugin as Release, zipped with a SHA256SUMS into dist\, from a clean clone
.\run-debug.ps1            # deploy, then start that KeePass, Debug
.\run-release.ps1          # deploy, then start that KeePass, Release
```

**The two launchers exist because the step done by hand between a build and a look is the step
that goes wrong.** They start the KeePass this repository pins and verifies rather than whichever
is on the `PATH`, which is how a plugin comes to be judged against a version nobody chose, and
they end by naming the Tools menu item that shows the plugin loaded, since a plugin deployed and
not loaded looks exactly like a plugin loaded and doing nothing.

**`build.ps1 -ListGates` is what CI asks for.** It answers one line per check and the runner CI
gives it, and the workflow builds one job per line, so a task added to the script, or a runner added
for one, is checked without anybody editing `.github/workflows/gate.yml`. Every check runs on
Windows, and the client's on Linux as well, under PowerShell 7. The unit, host and end to end tiers
get a line for each batch, since a run takes as long as its longest job, and "Batches of the test
tiers" explains the batches. The jobs are never written there and neither is where they run,
but for the job `coverage floor`, which has to wait for the tiers' reports, so what changes in that
file is the commit each action is pinned to, as its header explains.

**Every commit of a branch can be gated on its own in CI too.** `.github/workflows/per-commit.yml`
runs the default `.\build.ps1` at each commit after a base, a job for each commit and all at once,
started by hand alone, with `gh workflow run per-commit.yml --ref <branch>`. It is not a required
check, and its last job is `every commit passed` rather than `gate passed`, so that no ruleset
takes it for the gate, which runs the end to end tier too.

**The fast half can also run at a commit.** `.pre-commit-config.yaml` holds the client's style and
types, the spelling and the markdown rules, run on what is being committed, and nothing installs it:
`uv run pre-commit install` does, once per clone. It is not the gate, and "Before a commit" has what
it leaves to `build.ps1`.

The projects are SDK-style, target `net48` and build with the **.NET SDK's `dotnet` CLI**, which is
what makes `dotnet test` available. **`global.json` holds the SDK to 9 or later**, the first to
compile C# 13, and rolls forward to the newest installed, so a machine with only an older SDK
refuses to build rather than failing on the language. **Never to a preview**, which the SDK's
resolver takes by default outside Visual Studio: a preview's compiler and analyzers, under
`TreatWarningsAsErrors`, are the newer SDK that can pass or fail a build on a machine where CI
judges it otherwise. `msbuild` is not on `PATH`, so if it is
ever needed directly, locate it:

```powershell
$vswhere = "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe"
$msbuild = & $vswhere -latest -requires Microsoft.Component.MSBuild -find "MSBuild\**\Bin\MSBuild.exe"
```

**KeePass is provided, not found.** `keepass.version` at the root pins the release, `keepass.sha256`
pins the archive it must arrive as, and `tools/KeePass.ps1` fetches it into `.keepass\<version>\`,
which is gitignored, and keeps the archive beside it. `Directory.Build.props` reads the same file,
so an editor build compiles against the same KeePass. Override with `-KeePassDir` or
`-p:KeePassDevDir=` for a machine that keeps its own somewhere else.

Three things about it that are decisions rather than details. The directory is **named after the
version**, so changing the pin cannot silently reuse the old directory. **The pinned hash is the
whole of the verification**, and nothing is extracted from an archive that does not match it: CI
caches the archive rather than the directory and extracts it afresh on every run once its hash has
matched, in under a second, so nothing a cache brings back is believed as it came, while a
directory already on somebody's own machine is taken as it is, being code running as them. And a
version with no line in `keepass.sha256` is **refused** whether its directory is there or not,
with the hash that arrived printed and the archive kept, so that whoever moves `keepass.version`
checks by hand that its `KeePass.exe` carries a valid Authenticode signature of KeePass's author
before writing that hash down.

**This reverses a second check, of that signature, on every build**, which was described as the
check that does not depend on where the bytes came from. It checked less than that: the signer by
a substring of the certificate's subject, which any certificate carrying KeePass's author's name
inside a longer name passed, and the version by a prefix, so that 2.61.1 took 2.61.10; and on a
restored cache it judged `KeePass.exe` alone, with every other file beside it believed unchecked.
Asked again of bytes whose hash matched the pin, a signature settles nothing the hash had not, so
it is asked once, by a person, when the hash is written down.

A KeePass launched from there writes its own `KeePass.config.xml` next to the exe, which is why
testing there cannot damage the real configuration.

**The end to end tier can be run in another KeePass than the build is against**:
`build.ps1 -Task Live -RunInKeePassDir <directory>` has each session copy and start the KeePass
named, while the plugin and the tests stay compiled against the pinned release or the KeePass
`-KeePassDir` names. That is the question a new KeePass release asks of a plugin already
shipped, whether it loads and serves there as it was built, which no tier that builds and runs
against the same KeePass answers. The plugin's DLL names the KeePass it was compiled against by
version and loads in a later KeePass because that KeePass redirects every earlier version to
itself; the reverse does not load. The directory reaches the fixtures in `KPG_RUN_IN_KEEPASS_DIR`,
and `build.ps1` refuses the parameter with any other task. "The KeePass the end to end tier starts"
has the rest.

**The plugin's `ProductName` must be exactly `KeePass Plugin`**, which `src/KeePassGate/KeePassGate.csproj`
sets with `<Product>`. KeePass reads it from the file before it opens the assembly and **silently
skips** anything else: no error, no message, no entry in its plugin list. `PluginNamingTests` pins it
against the constant read out of KeePass itself. The entry point must likewise be named for the file,
`KeePassGate.KeePassGateExt` in `KeePassGate.dll`, namespace included.

**There is CI, and `master` requires it.** The workflow runs every gate on every pull request and on
every push to `master`, and a ruleset on `master` requires `gate passed`, which passes only when
every other job did, and `code scanning passed`, below, both on a branch up to date with `master`.
GitHub does not run a pull request's checks again when `master` moves, so a check that passed before
another merge landed is no check of the two together; a branch that is behind is updated, which
runs the gate again, before it merges, and rebased rather than merged, so its commits stay its own.
So `master` changes through a pull request, merged with a merge commit, and is never force pushed or
deleted. The ruleset asks for no approval, because a sole maintainer cannot approve their own pull
request, and the repository's administrators may bypass it. It names `gate passed` rather than each
gate, because the gates are what `build.ps1 -ListGates` answers, and a list written into a setting
would go stale the first time a gate was added. This reverses "there is no branch protection", which
held until the first stack of pull requests had all been merged, since a required check on a stack
being merged would have held every one of them. **A release tag requires it too, and the code
scan**: the tag ruleset `release gate` refuses a `v` tag on a commit without GitHub Actions'
`gate passed` and `code scanning passed`, before the tag exists and with nobody allowed past it,
since `master` holding a commit is not both having passed on it. `RELEASING.md` lists it among the
settings a release needs, and `release.yml` asks for both again.

**Pins move in pull requests of their own, proposed rather than noticed.** `.github/dependabot.yml`
opens one pull request a week for each kind, grouped but for the hooks: the actions' commits,
`uv.lock`, the prose tools, the plugin's libraries and the commit the pre-commit hooks are pinned
to, never a library's next major version and never a floor in `pyproject.toml`, and each a week
after its release. Only the prose tools and a minor or patch version of the actions merge
themselves, through `dependabot-auto-merge.yml`, since a green gate shows that an update breaks
nothing and not that it is what it claims to be; the libraries, the lock and the hooks wait for a
person, and so do the actions of `mfrnd/suppression-review`, a group of their own, and those that
workflow's header names. The header also has the reasons for judging every head on its own and for
merging with a GitHub App's token; without the app's two secrets, which `RELEASING.md` lists,
nothing merges itself. A security update, which GitHub opens as soon as an advisory is out under two
settings `RELEASING.md` lists, waits for a person as well. KeePass is pinned where no such service
reads, so `keepass-watch.yml` opens an issue when it releases a newer version, and moving that pin
stays a person's job, since `tools/KeePass.ps1` refuses a version until its hash is written down,
and the person writing it checks the new archive's signature by hand first.

**CodeQL reads what the gate does not.** `codeql.yml` analyzes the C#, the Python and the workflows
on every pull request, every push to `master` and once a week, with what
`.github/codeql/codeql-config.yml` names: the `security-and-quality` queries and each language's
alert-suppression query, with no rule left out. The C# is compiled by `build.ps1 -Task Build`
against the pinned KeePass, because CodeQL analyzes a compiled language from what the compiler sees,
and without the build every call into KeePass resolves to nothing. The CodeQL that runs is what the
pinned action ships, `tools: linked`, so a new version arrives in Dependabot's pull request rather
than on a day nothing changed. **A pull request's own upload reports only what its lines
introduce**, and code scanning ignores the mark CodeQL puts on a suppressed finding, so each
analysis is kept as CodeQL wrote it and judged by the job `code scanning passed`, with the action
`judge` of `mfrnd/suppression-review`: it uploads a pull request's findings without those the code
suppresses and everything else as it is, and fails on any finding nothing suppresses, on any
suppression under which CodeQL found nothing, but for a branch of a C# `#if`, and on any finding
CodeQL took a comment to suppress that `judge` does not read as a suppression, anywhere in the code.
**And no suppression merges unseen**: `suppressions.yml` runs the action `review` of
`mfrnd/suppression-review`, which opens a review thread on every suppression a pull request adds,
changes or removes, which the merge waits for, and deletes its own thread again once that
suppression is no longer in the pull request, unless somebody answered in it or resolved it. It
keeps one comment on the pull request listing them. It runs on `pull_request_target`, as the
workflow is on `master` and with a token that may write, so a fork's pull request is reviewed as
well, and **nothing of the pull request may ever be checked out or run there**. A fork's author may
resolve the threads, so there the comment is what to read. It rests on settings `RELEASING.md`
lists: a policy, without which GitHub blocks that event, and its check `suppressions reviewed` in
the ruleset, without which a review that failed or never started holds no merge. **And the Security
tab lists every suppression**: on `master` and the weekly run, `judge` dismisses the alert of each
finding the code suppresses, with the comment's reason, also when that is reworded, and opens again
every alert it dismissed that the code no longer suppresses, since GitHub leaves an alert dismissed
after its finding is gone. **And the ruleset holds a merge to all of it**: it requires every
conversation resolved, `code scanning passed` and no new CodeQL alert at any severity, the last
because the CodeQL check succeeds with a new warning and only the ruleset's threshold stops the
merge, as `spikes/codeql-suppressions` measured. The PowerShell is left out, because CodeQL reads
none.
