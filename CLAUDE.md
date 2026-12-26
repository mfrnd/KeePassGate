# CLAUDE.md

Guidance for anyone, human or AI assistant, working in this repository.

## What this is

**A KeePass 2.x plugin, written from scratch**, serving a small specification-defined HTTP API over
mutual TLS, so that automation and AI agents can each be given a narrow, revocable, audited slice of
a database.

**Status: released, and changed through pull requests into `master`.** The plugin makes each
database its own certificate authority, kept with the admissions, the revocations, the profile
names and the rules as entries of a group of the plugin's own in that database, `STORE.md`, and
serves a
gate on loopback over mutual TLS 1.3, on Windows only. A client is served only while the database
holds an admission record for its certificate that nothing refuses. A stranger becomes a client
by pairing, on an invitation from the KPG tab and an approval dialog the operator answers, and a
client's certificate is renewed on a dialog of the same kind, given up by the client, taken away
alone by the operator, or revoked by the operator with every other certificate of its client. The
OpenAPI document is the routing table, and every route declares the verb it needs: the router
intersects the record's profiles with the rules the store holds for groups and entries, which
the KPG tab of their dialogs sets as a `CRUSDLAP` mask and writes as the dialog closes with OK,
and writes every decision the rules make, and
every pairing, renewal, revocation and certificate taken away, to an audit file outside the
database. A rule changed apart in copies of a database stands in every version and grants what
all versions allow, and a group or an entry whose rule was removed is given at most what
reached it then, until the operator settles either on the tab. A locked database answers `503
locked`, and a store that is not whole answers `503 stopped` until the operator seals it again on
the KPG tab, after a window of its own lists what the deletion records show as lost, or starts it
again under a new key, which sets every earlier store aside and stops it. A store split between
store keys answers `503 split` until the operator keeps a store in a dialog KeePass raises over its
main window, which writes a stop under each key it sets aside. A store that has grown is
given its room back by Compact store, on the tab's Store page, which moves the names of the summary
entries every write replaced into a ledger of their own, with the statements of certificates taken
away, whose records stay where they are, and the names of the versions every rule and answer
replaced, so that every version written after it names only what was replaced since (a ledger
lost by hand leaves each such rule granting nothing, once sealed, until it is set again), and
which every write of the plugin's own makes first once
the store is half full of names, or of items that a compaction brings back under half, and a store
with no room left is frozen: served,
with a pairing, a renewal and a certificate given up compacting it first where a compaction gives it
room, and answered `503 frozen` and every press of the tab whose write needs an item more refused
where a compaction gives it none, until it has room.
PyKeePassGate is the reference client, a library and a command line covering every route, and a `v`
tag publishes the two, the plugin's zip as a GitHub release and the client on PyPI.
[`docs/`](docs/README.md) is the operator's account of all of it.

## Read these before proposing anything

| | |
| --- | --- |
| [`DESIGN.md`](DESIGN.md) | what to build, and a section attacking it. **The contract.** |
| [`docs/`](docs/README.md) | the operator's documentation, and the screenshots it is written around |
| [`API.md`](API.md) | the reasoning behind the routes and what is deliberately absent, with the per-route detail in [`openapi.yaml`](src/KeePassGate/Spec/openapi.yaml) |
| [`CA.md`](CA.md) | the certificate authority: issuance, claims, validation, revocation |
| [`PAIRING.md`](PAIRING.md) | how a stranger becomes a client, with the flow diagrams |
| [`STORE.md`](STORE.md) | the store decided for 0.3.0: where the plugin's data lives in a database, how it is written and read, and a section attacking it. **Decided, and built only in part**, the guard, the reading, the authority, the admissions and revocations, the profile names and the rules: 0.2.0 ships the store of `CA.md` §204 |
| [`FINDINGS.md`](FINDINGS.md) | what was measured rather than assumed, and what turned out wrong |
| [`TESTING.md`](TESTING.md) | the four test tiers, what each one buys, and how to run them |
| [`RELEASING.md`](RELEASING.md) | how a version is published, and the settings a release needs |

**One document is historical and says so at the top.** [`ANALYSIS.md`](ANALYSIS.md) is the argument
that was made, and several of its conclusions were later reversed; it opens with a banner naming
them. **Do not build from it.** It is kept because the reasoning is worth having and because a
reversal without its argument is just an assertion.

**The code those two measured is not on any mainline branch.** `spikes/http-lib-measurements`, taken
from `master` and never merged, keeps the three vendored HTTP proofs and gathers what they settled
in its own `RESULTS.md`. A spike lives on its own branch so that no mainline history has to carry it
being added and deleted again.

**How the screenshots are taken was worked out on a third.** `spikes/window-capture` holds the
survey of what Windows offers for getting one window into a file, and what was measured on these
dialogs: two methods were tried and found wrong before the one in use. What is on the mainline is
the method and the reason; the alternatives are there.

**The measurements the transport rests on are on two more.** `spikes/tls-and-certificates` holds
what was measured about TLS and X.509 on .NET Framework, and `spikes/build-environment` whether the
gate can fail while nothing is wrong. Both are kept runnable rather than retired, because each is a
claim about somebody else's code that a later release could make false. What they settled is under
"Measured facts that cost time if rediscovered".

**Whether CI needs a machine of its own was settled on a seventh.** `spikes/hosted-runner-desktop`
drives a desktop GUI on `windows-latest` and answers yes: the end to end tier runs on a hosted
runner, with no self-hosted machine and no container. It is a claim about somebody else's runner
image, so it is kept runnable too.

**How a read holds KeePass's thread still was measured on another.** `spikes/keepass-thread` holds
the probes behind `DESIGN.md` §119's reads: what a read meets while KeePass changes the tree, what
holding the thread costs, and which way of taking a turn leaves the operator's input and KeePass's
timers alone. Each is a claim about KeePass or WinForms that a later release could make false, so
they are kept runnable as well.

## Visibility

**The secrecy rule is in [`CONVENTIONS.md`](CONVENTIONS.md)** and holds on every branch: write every
file as if it were already public, and nothing about the author's actual database reaches any of
them. That holds whatever the repository's setting says on a given day: it is written to be
published, and a file pushed while it was private is in the history on the day it is not, where
only a rewrite takes it back out.

**License: MIT.** KeePass is GPL-2.0-or-later and grants no plugin exception, but the FSF's own
requirement is a GPL-compatible license and MIT is one. This is deliberate and it constrains
dependencies: see the LGPL note under "already decided".

## Things that are already decided

These came out of a long design discussion and several rounds of adversarial review. Treat them as
settled unless there is new evidence, and where there is, say so explicitly rather than quietly
designing around them.

- **Every database is its own certificate authority**, stored inside itself as a record of the
  plugin's store, an entry in a group of the plugin's own, STORE.md §614. A malicious `.kdbx`
  therefore vouches only for itself. An earlier design
  put one authority on the host with a registry beside it, and that registry had to name databases,
  which an attacker-supplied file could forge. **Do not re-propose a host-level authority or
  registry.**
- **Nothing of the plugin's is in any custom data**, the database's own or a node's. The
  standing answers to a renewal were the last of it, kept in the database's own `CustomData`,
  never the root group's: it was the root group's until a merge was measured, since KeePass
  merges `PwDatabase.CustomData` key by key and a group's dictionary whole, CA.md §204. They are
  versions of the plugin's store now, STORE.md §618.
- **An admission and a revocation are records of the plugin's store**, STORE.md §615. An admission
  is a record for each certificate, naming its client by the client key and the authority that
  issued it. A revocation names the client's key, refuses every certificate under that key
  wherever and whenever it was issued, is restated by the summary entry every write of the
  plugin's writes, and is never removed and never pruned. A single certificate that its client
  gives up, or that the operator takes away on the clients page, gets a record of a kind of its
  own, which names every certificate its copy holds as renewed from it when the record is
  written, by an admission in force or by a record that has since taken the renewal away. So
  the certificate a renewal issued keeps working, what a client keeps does not turn on which of
  its certificates was taken away first, and a renewal made from it at a gate not yet told is
  refused once the copies meet, STORE.md §648, run over copies merged by each of KeePass's
  methods, `StoreAdmissionMergeTests`. **Taking a certificate away ends that certificate alone
  and not what was already renewed from it**: where a certificate may have been taken and
  renewed from, the act is the revocation of the client. **This reverses three rules.** A
  revocation was `KPG.Revoked.<key>` in the custom data beside an emptied record, never
  changed, on the measured fact below that a KeePass merge never removes a key and never reads
  a value. Two measurements reversed it: a KeePassXC merge replaces that whole dictionary, and
  a revocation that named a single certificate let a renewal made at a gate not yet told of it
  escape. That key had itself reversed a revocation written empty rather than removed, resting
  on a merge carrying the newer value, which a dropped time, a slow clock or an import defeats.
  And the record of an expired certificate went with the plugin's next write of its own, with a
  revocation whose certificate had expired: **nothing is removed for its age now**, so an expired
  admission stays, listed as expired, until its certificate is taken away, its client revoked or
  its authority retired, STORE.md §643. What a write deletes is what a decision refuses, each with
  a deletion record: the admissions of a revoked client, of a certificate taken away and of a
  retired authority. So recreating or deleting the authority deletes every admission it issued,
  and no revocation. See CA.md §204.
- **An authority is one record, written once, and a retirement beside it takes it out of
  service**, so which authority is served is decided by the retirements and never by counting
  authorities. Its three parts are one record, `AuthorityRecord`, because merged apart a
  certificate from one replica and a private key from another read as damage. More than one
  authority with no retirement serves nothing: every connection is answered `503 undecided`, and
  KeePass asks the operator which to keep in a dialog over its main window, never raised from a
  connection. **This reverses the authority in custom data**, a key per authority with a
  retirement key beside it, which itself reversed a single key for the only authority: a KeePassXC
  merge replaces the whole of the custom data with the other copy's, which took the authority
  away or put a retired authority back. An authority 0.2 made is neither read nor migrated, so a
  database 0.2 paired is given an authority again and every client paired again. See CA.md §204
  and STORE.md §614.
- **A paired database is a KDBX 4.0 file, whatever is refused**, because the plugin keeps nothing
  in custom data, whose per-key modification time is a 4.1 field. **This reverses "the authority
  takes the file to KDBX 4.1"**, and after it "an admission record takes the file to 4.1", then
  "a profile name takes it to 4.1", and last "a standing answer to a renewal takes it to 4.1":
  the authority, the admissions, the profile names and the standing answers are entries now,
  which need nothing above 4.0, so a saved database with an authority, an admission, a profile
  name and a standing answer in the store is a 4.0 file, measured, `AdmissionInRealDatabaseTests`,
  through the pairing's own write as well. That is a format and not a gate: other programs open
  it, and what saving and merging in them does to it is measured and stated in CA.md §204 and
  STORE.md §637. A database that 0.2 wrote keeps its keys and stays 4.1 while they are in it.
- **That store is replaced in 0.3.0, where 0.2.0 kept custom data.** The plugin's data is
  decided and built in part: entries in a group of its own, each written once under a check
  keyed by a secret the database holds, with no custom data anywhere and nothing on the operator's
  own entries or groups. [`STORE.md`](STORE.md) §601 is the contract, §604 what it reverses and on
  which measurements, and `spikes/storage-survival` holds those measurements with the evaluation
  they were decided from. **Do not build anything new on custom data, and do not re-propose what
  those decisions closed**, which §612, §630 and §634 list with the measurement behind each. **What
  of it is built**: the API's guard, §633; the store's reading, §620 to §624, with what is in force
  and the room a store has for its next write, read once for each hold and answered `503 split`,
  `outdated` or `stopped` before a route is chosen, §656, and a store with no room that a compaction
  would give it frozen, served and answering `503 frozen` to the operations through which a client
  writes into it, §643, §656;
  and the authority, §614, read from the store, served from what stands in it and written into
  it by the KPG tab's commands at the settings dialog's OK and by keeping an authority, §627, with
  every record edited in KeePass set back at the next write, §628, and every write refused while an
  entry dialog holds an entry it deletes, sets back or protects, since that dialog's OK puts its
  copy back, §626. A database whose store holds no key is served nothing, but by a gate that was
  serving it when the key went, which answers `503 lost` from what it served with until the database
  is locked or closed, §656. And the admissions and the revocations, §615, with a single certificate
  taken away, by its client or by the operator, and the rule about renewals made from it, §648: read
  by their meaning from the reading of every hold, `StoreAdmissions`, written by a pairing's, a
  renewal's and a given up certificate's write, each saved, read back and taken back out whole where
  it did not land, §627, and by the clients page's revocation of a client and its removal of a
  single certificate at the settings dialog's OK. And the profile names, §616, an addition and a
  removal for each name: read with a client's admission in its hold, `ProfileNames`, added by a
  pairing in the admission's own write and added and removed by the Profiles page at the settings
  dialog's OK, `ProfileActs`. And the rules, §617, a version of a profile's rule and of a node's
  switch as records: read by the walk from the reading of the hold a rule is asked in,
  `StoredRules`, and written as a group's or an entry's dialog closes with OK, `RuleActs`, §629,
  with the versions below a node that a change above writes anew in the same write, §617. And the
  standing answers to a renewal, §618, a version of `renew:` and the client key: read with the
  admission a renewal renews, from the same reading, written by the renewal dialog's Refuse menu
  in a turn of the writer and saved, falling back to this session with a message where it cannot
  be, and lifted by **Allow renewal** on the client's own row at the settings dialog's OK.
- **The admission record is load bearing.** A certificate that chains, passes its EKU check and has
  no record in the database is refused, and so is a certificate whose client is revoked, that was
  itself taken away, or that more than a single record admits, STORE.md §615. The
  permitted profiles are read from the **record**, less any name the database's list of profiles no
  longer holds, and never from the certificate's SAN. This is not belt and braces: it is what makes
  a lost record fail closed. See the `GroupForm` trap below.
- **Claims carry profile names only**: `kpg://profile/<name>`. No database identifier, because the
  issuing authority already identifies it. **There is no `kpg://any` wildcard**, and re-proposing one
  reopens a measured escalation.
- **The authority key has no passphrase.** It is protected by the kdbx encryption. An earlier draft
  wrapped it in Argon2 over AES-CBC with an encrypt-then-MAC construction and DPAPI; all deleted, and
  its backup story was broken anyway because a DPAPI blob restores nowhere.
- **Pairing tokens live in plugin memory only**, expiring on TTL or KeePass exit, whichever first.
  They are never written to the database. `InvitationBook` is the whole of it, under one lock, and a
  burn cannot be reverted. **So are approvals KeePass was too busy to write**, in `ApprovalBook`
  beside it, the operator's ruling of 2026-10-14 over an HMAC token on the wire: keyed by a digest of
  exactly the approved request, held for the rest of the pairing budget, used once, let go by a
  lock, a close of its database, an exit, the settings dialog's OK of a start of the store, a
  Recreate or a Delete that sets its authority aside, and for a renewal by any refusal of its
  client, a refusal once included, so the operator's latest word counts: another request of the
  client is put to the operator again, since an approval belongs to the request and not the
  client. It is compared under the writer's lock at the write with the authority, the profile
  list, the removals of each approved name off the list that its dialog held and the clients it
  showed regaining that name, and the renewed record it was approved against. The client is told
  `heldUntil` in its `503 busy`. **A pairing whose write finds its approval stale is not answered
  there**: the same request puts the dialog to the
  operator again, keeping
  the screen and what the operator approved as state of its own
  that goes with it, until an approval is written, the operator refuses, or the pairing budget is
  used up, `PAIRING.md` §311. A held approval is the only approval a later request can find stale,
  and that request puts the dialog up again the same way. And the settings dialog a
  token was made on withdraws it unless that dialog is accepted, so Cancel means Cancel for the
  one thing on the tab that takes effect before OK.
- **The approval dialogs are not registered with `GlobalWindowManager`**, and that is the reverse of
  every dialog KeePass shows. A registered dialog holds KeePass's inactivity lock off and drops a
  Windows lock, a session switch or a suspend asked for while it stands, and a dialog a client can
  raise, one after another, would then keep KeePass unlocked with nobody at the desk. So a lock goes
  through under either dialog and closes it as unanswered, `PAIRING.md` §308. Do not register one to
  keep it from being left over a locked database: closing it at the lock is what does that. **A
  close of the database a dialog is about closes it the same way**, the operator's ruling of
  2026-11-08, which replaced leaving it standing over a database that was gone, and spares its
  connection as a lock does, by a second ruling that day, so its client is told `503 locked`
  where it used to see the connection end with the database's others. **Nor do they hold KeePass's
  periodic trigger off**, so a synchronize or a save it runs happens inside their modal loop and
  ends by enabling KeePass's main window behind them. `WindowEnabling.ShowDialog` disables it again
  for as long as any dialog of the plugin's stands, the authority chooser and the window under
  Tools among them, and that, not registering a dialog, is the answer to it. **The pairing dialog
  reads the store on KeePass's thread with the store key**, afresh, as it comes up and on each tick
  of its countdown, skipping a tick while KeePass is part way through work of its own, and lets the
  reading go within the turn, `PAIRING.md` §303. **It does not change by itself**: a change it
  finds disables Approve and enables Refresh, which shows the change and highlights the rows it
  changed, so that no row moves under the pointer. A change no tick has read yet, inside work of
  KeePass's own or after the last tick before the press, is caught by the write, which holds the
  approval to the list, the removals and the clients the dialog last showed; the request then
  shows the dialog again where a row differs, and writes the approval over the new reading where
  none does.
- **A refusal that stands is saved as an approval's record is.** "Refuse until a date..." and
  "Refuse forever" on the renewal dialog are written in a turn of the writer and saved, before the
  client is answered `403 refused`, and the dialog states which answers save in a line of its
  own. A write refused, or a save that did not land, is taken back out and the answer holds for
  this session in `SessionRefusals`, with the operator told at once by a message the renewal
  handler asks for through `IRenewalApproval.Tell`, shown by `FreeMessage` once KeePass is free;
  a save the file does not verify leaves the answer in force and marked, and the operator is told
  of that the same way. **Nothing waits for a later save**: no answer is held in memory for a
  database, nothing of the plugin's listens to `FileSavingPre`, and nothing is told at exit. This
  reverses answers owed to a database and written by its next save, `PAIRING.md` §312,
  `DESIGN.md` §119.
- **The proofs need nothing from the transport.** `tls-server-end-point` is a hash of the
  certificate in use, so each side computes it from bytes it already holds. Do not re-propose
  `TransportContext.GetChannelBinding`: it was necessary while `SslStream` terminated the TLS and
  the reason went away with it.
- **Two host certificates per database**: a normal one in the kdbx, and a responder held only in
  memory, minted at unlock and again at the lock it answers and good for ninety days, so a locked
  KeePass can answer `503 locked` rather than failing at the transport. It was seven days and minted
  at unlock until a long lock outlived it. The normal host key is let go at lock, and `CA.md` §208
  is exact about how much of that is erasure: the plugin's own byte arrays, the stored PKCS#12 among
  them, are overwritten, a copy of the gate key is kept for the responder, and the keys, the host's
  that the TLS server signs with and the authority's, are BouncyCastle values over an immutable
  integer that offer nothing to overwrite, so the last reference goes and nothing more, as it does
  for the stored text the cache compares. The responder is marked by a `kpg://host/responder` URI in
  its subject alternative name, **not** a private OID: the UUID arc `2.25` encodes on .NET Framework
  and does not survive being read back, and `1.3.6.1.4.1` would be squatting on somebody else's
  enterprise number.
- **We own the transport.** Accept loop, ClientHello peek, TLS termination, request parser, body
  read, response write. Selecting a host certificate by SNI makes this unavoidable, because
  .NET Framework exposes no server-side SNI hook. Which TLS stack terminates it is the bullet
  below.
- **Handlers catch what they named.** `Diagnostics/Expected` holds the lists, used as exception
  filters. A few kinds of place catch everything instead, each because of what an escape would do
  there, and `DESIGN.md` §141 is the only account of them: the kinds and why each, the roots kept
  safe another way, and the places that catch everything without being a kind. Nothing else
  counts them, and each CodeQL suppression at a place of a listed kind names its kind and that
  section, so adding a kind is an edit there and at its places. What they catch is recorded, and a
  debugger attached stops there. Letting WinForms' own dialog ask the operator instead was tried
  and taken back, for the cost §141 sets out.
  **A line that has to outlive a defect is written before it rather than caught around it**: the
  audit line for a pairing, a renewal or a client's own revocation that landed is queued by
  `DatabaseWriter` on its own landed path, before any listener runs and before KeePass's window is
  redrawn, so no listener's defect can lose it and the operation writes none of its own. **Queued
  for a writer of the audit's own**, as every line the audit is given is, a connection's decisions
  as well as the operator's revocation at the settings dialog's OK, the operator's ruling of
  2026-12-19, so that neither KeePass's thread nor an answer waits on the file. A thread holding
  KeePass's thread still for a read may wait for a file no more than that thread may, so what the
  audit is given inside a hold is queued the same way, `ControlUiThread.MayNotWait`; every line
  keeps its place, an answer can reach its client a few milliseconds before its line is in the
  file, KeePass's exit waits for both writers for two seconds at most, `PluginFiles.ExitWait`, and
  a line still queued when the process ends is lost. **The audit's queue is bounded at a thousand
  lines**, the operator's ruling of 2026-12-20, because locking clients out is better than losing
  audit lines: past it a connection's line waits for room with no limit, its answer and its
  connection held with it, so storage that stays stalled ends with every connection held, while
  KeePass's thread, and a thread holding it still, queues past the bound without waiting. **The
  plugin's log hands every line to a writer of its own, and nothing waits for it**, the operator's
  ruling of 2026-12-21: past 4096 lines a line is dropped and counted in the file once it answers,
  because the log is beside the audit by default, and a log that held its callers held the accept
  thread as well, and with it the refusals at the ceiling that the audit's bound rests on. A defect
  in the save itself, which runs every other plugin's handlers, is settled by a `finally` as the
  database leaves it, and still reaches the connection thread: a change the file received is written
  down, and a change it never received is taken back out.
- **Everything on the KPG settings tab waits for that dialog's OK**, and this reverses an
  earlier decision rather than refining it. The tab used to write the moment a button was pressed,
  which was safe, because KeePass's database settings dialog holds no copy of anything this
  plugin writes and so never undid any of it. It was still wrong: a dialog offering OK and Cancel
  says nothing has happened yet, and a tab inside one that has already happened is a tab lying about
  the buttons around it. `PendingDatabase` wraps `IGateDatabase` for the tab and nothing above it
  knows; `AuthorityPanelFactory` applies on `FormClosed` with `DialogResult.OK` and discards
  otherwise. KeePass's own `FormClosed` handler, subscribed when the dialog was made, has taken the
  page away by then, and that costs nothing: what is applied is the buffer the panel wrote into,
  which outlives it, and not the panel. **And that close never comes inside a save of the
  plugin's own**, a pairing's for example, pumping under the dialog: the dialog's own loop raises
  it once the save has returned, so the writer's guard against a write inside a save does not
  refuse the tab's OK there. The measured fact is below, and `STORE.md` §627.

  **Composed again at OK, never written back wholesale**, because a snapshot written back would be
  this plugin doing to itself exactly what `GroupForm` does to it: a renewal dialog that answers
  while the settings dialog is open writes a standing answer to the live database. **What the
  tab holds for the plugin's store is acts**, `PendingRecords`: each composed at its press and
  all composed again and planned at OK against the store as it stands then, so an admission that
  landed meanwhile, a certificate a client gave up, or an answer the renewal dialog gave, is in
  what they are planned against.

  **A profile name is an act of the store as well**, an addition or a removal, `STORE.md` §616,
  and the buffer holds only the last press for each name, so a name added and removed on a single
  dialog writes nothing. A pairing adds an approved name in the admission's own write, so composing
  again at OK is what keeps both: an Add over a name a pairing added meanwhile writes nothing more,
  and a Remove deletes that addition. An Add composed again over a removal of the name the press
  never saw is not written, since the removal is a later word than the press, and the log names it.
  What no composing can decide is left where it is: a client approved for a profile the operator
  is part way through removing is admitted to a name OK takes off the list, where it grants
  nothing, which is why a buffered profile edit kills the invite button and withdraws the code
  made on the dialog, as Cancel does.
  **This reverses `KPG.Profiles` replayed as a difference**, a key of the custom data merged at OK
  with what a pairing wrote into it, which also left out at OK a name past the list's ceiling; the
  list keeps no ceiling now.

  **A lift of a standing answer to a renewal is an act of the store as well**, Allow renewal on
  the client's own row, STORE.md §618: a version `ask` naming each standing and lost version the
  page showed at the press, `RenewalActs.Lift`, and the buffer holds the last press for each
  client, naming what every press about the client was shown, `RenewalActs.Folded`. The renewal
  dialog can write an answer live once an until-date passes while the settings dialog is open, and
  composing again at OK keeps it: the lift names nothing it was not shown, so a refusal it was not
  shown stands at OK, and a lift whose versions were all replaced since writes nothing, which the
  log names. **This reverses a merge registered for every `KPG.RenewalRefused.` key**, through
  `PendingStore`, which went with the custom data. An answer for this session has no record:
  `PendingSessionRefusals` holds the lift beside the buffer, by client key, and the factory
  applies it to the plugin's one `SessionRefusals` on OK and drops it otherwise.

  **What a Recreate or a Delete takes away is deleted by the write that takes the act.** Every
  admission the retired authority issued names it as its issuer, and the write that retires the
  authority deletes those admissions, as the store stands at OK: an admission a pairing landed
  while the dialog was open goes with them. An act refused or left out at OK deletes nothing.
  **No revocation goes with any act**, which reverses taking every revocation out of the custom
  data with the records: a revocation names a client key and no authority. While such an act
  waits, the page reads those admissions as gone. A standing answer to a renewal stays, since
  nothing is removed for a client that is gone. `STORE.md` §614, §618 and §627.

  **Revocation waits too, and that is a cost that was argued and accepted.** Immediacy is something
  a revocation would rather have, and an operator who revokes and leaves the dialog open has revoked
  nothing. What it buys is one model for the whole tab, because whichever model somebody assumes on
  the page they are not looking at is the one that costs them. **A revocation is of a client**:
  a client's certificates are a group of rows, and the X on the first of them revokes the client
  with every certificate it holds, by its client key. That reverses a row's X taking that row's
  certificate away and no other, STORE.md §615. **A single certificate is taken away from a
  row's menu**, **Take certificate away**, which writes the record a client's own giving up
  writes, for that row's certificate alone: the row goes, the next row of the group becomes the
  client's own, and a client whose last certificate went has no row and is not revoked, STORE.md
  §648. **The buffer holds which client or certificate, and the records are composed in the
  write at OK**, against the store as it stands then with the acts pressed before it planned
  over it together, as the single write OK makes of them, `AdmissionActs.Again`: a renewal that
  lands under the dialog is named by the certificate taken away, the second of two presses sees
  the first, and the pages read the store with every act held planned as that single write, so
  the room a page shows is the room OK leaves, STORE.md §627. A certificate that has nothing
  left to end, taken away by then or with no record left in force under a client the store
  still admits, as after a revocation of its client or a record deleted by hand, is refused at
  the press with nothing held, and at OK writes nothing, which the log names. The log tells
  what the store's write came to as soon as that is known, then the audit's lines are written,
  and the buffer is let go last. **Where the store takes no write in the session**, no row
  carries the X and a client's own row offers Allow renewal alone, which lifts an answer for this
  session and refuses a stored answer with the reason, STORE.md §636.
  **A revocation or a certificate taken away that waits leaves inviting as it was**: only an
  act of the authority's waiting, a Create, a Recreate or a Delete, turns the invite button
  off, `IPendingChanges.AuthorityWaiting`, since a code made then pairs against an authority the
  gate does not serve yet or is about to lose, and neither of the two changes anything about
  that. **Allow renewal waits the same way**: the row's name stops being red at once, as a
  revoked client's rows go at once, and the answer is lifted, from the database and from the
  session alike, when the dialog is accepted.

- **The tabs say `KPG` and the menu item says `KeePassGate (KPG)`**, and which form goes where is
  about space rather than style. A tab strip is not ours: KeePass puts four or five of its own tabs
  on those dialogs and any other plugin may add one, so every character spent there is width taken
  from everybody, and the icon does the work a long caption was doing. A menu item is a line of its
  own, costs nobody anything, and is the only place that can teach the abbreviation. `GateName` has
  all three forms and every caption reads one of them.

- **The plugin's own name carries KeePass's icon 29, `TerminalEncrypted`**, on the Tools menu item
  and on all three tabs. Read off `MainWindow.ClientIcons` rather than shipped as a resource, so it
  matches the window it is in and follows a KeePass that restyles its icons, and copied every time
  because each copy is kept by what it is handed to: a menu keeps its copy for the process, and a
  tab's is disposed with the tab, after its image list. **A tab strip shows
  pictures only if the whole control has an `ImageList`**, and none of the three dialogs brings one,
  so `TabPageInjector` gives it one and takes it away again on detach: that makes every tab on
  those dialogs a little taller, which WinForms offers no way around. **The tab's copy lives as long
  as that list** and is disposed after it, because neither platform has read the picture when
  `Images.Add` returns: Windows copies it into the native list when the list's handle is made, at
  the `TabControl.ImageList` setter or when the control gets its window, and Mono reads it when the
  tab is first drawn, so a picture disposed straight after `Add` is lost on either. `GateIconTests`
  pins both the icon's identity and the fact that KeePass brings no list of its own, because a
  KeePass that started putting icons on its own tabs would have us appending to somebody else's
  list.

- **What is about the plugin is not on the KPG tab.** The listening socket and the port live
  on the window `Plugin.GetMenuItem` puts under Tools, because that answer is the same whichever
  database is open and is wanted when none is. The tab carries what is about the database it is on,
  and nothing else. **The version is not shown on either**, which is a deletion rather than an
  oversight: KeePass's own plugins dialog lists every plugin with its version, which is where
  somebody checking one looks and where the answer is right for all of them at once. The menu item
  is given a mnemonic of its own: `K`, since KeePass spends g, l, t, d, a, r, p and o on that
  menu's own items. It is handed over through `Plugin.GetMenuItem` rather than added to the Tools
  menu by hand, because that is the seam KeePass offers, and KeePass takes the item away itself when
  the plugin is unloaded.

- **The screenshots in `docs/` are a build output.** `build.ps1 -Task Screenshots` drives a
  throwaway KeePass through the whole operator flow and screenshots each step where it happens,
  writing into `docs/images`, so a change to a tab is a change to its pictures in the same pass: a
  screenshot taken by hand is right on the day it is taken and wrong from the next change on, with
  nothing to show which day that was. It is in the `Live` category so ordinary runs exclude it, and
  in a `Screenshots` category so the end to end run excludes it too, because it writes into the
  working tree. The output directory arrives in an environment variable, so a fixture nobody asked
  to run rewrites nothing. **What is captured is the whole window**, frame, banner and buttons,
  because a tab strip cut out of a dialog is a picture of a page with no edges: a reader cannot see
  what it sits in, where the room runs out or which button ends it. What makes that publishable is
  the session, not the crop: the database settings dialog carries the open database's path in its
  banner, so `LiveSession` builds the session where that path names nobody. `build.ps1 -Task Lint`
  refuses a picture no page refers to and a reference to a picture that is not there; that a picture
  is named in `DocumentationImages` is checked by the fixture that takes it, which is in the
  `Screenshots` category and so runs only when the pictures are retaken. **One picture moves, and it
  is a build output too**: `lifecycle.gif`, taken last in the same run. It is a click journey
  somebody can follow, from the database the fixture filled, entries in two folders and nothing
  else: every dialog opened from the menu bar, the authority created, an invitation copied and
  pasted at the client's prompt, the pairing approved, a rule on the top group and a seal on one
  folder written on the group dialogs, then PyKeePassGate's real command line reading what the rules
  allow and refused what they do not, revoked from the clients page and refused again. Not every
  press it draws is made: a press inside a dialog is made with the pointer where the picture draws
  it, while each menu is photographed open through UI automation and chosen by its keys, the paste
  at the client's prompt is drawn while the code goes over standard input, and Create authority is
  drawn because the pictures after it are of the written down authority, for the reason the stills
  have one. The frames are then composed from a fixed timeline, not from the clock: the pictures it
  took, the rectangles of the controls it pressed, and the text the client typed and printed, with
  the terminal drawn beside the windows, typed a character at a time, a pointer and its clicks drawn
  where the presses go, and the keys pressed drawn on caps. `AnimatedGif` writes them with nothing
  random in it, so the same frames make the same file, and the same machine and account make the
  same frames: the scaling, the font smoothing, the regional format and the fonts installed all
  reach the pictures. What is new every run, the client key and the admission key the client is
  given with its certificate, that certificate's expiry and the directory the client stored them
  in, is shown in the terminal as written down values, and the moments on its row of the clients
  page are covered, as is the main window's entry view, whose times are the account's zone and
  regional format.
- **Nothing on a tab scrolls.** The content is held to 449 by 314 and has to fit it; horizontal
  scrolling is never acceptable. That is KeePass's own first page on the settings dialog, inside a
  padding of 3. The page this plugin adds has no padding and is laid out to the tab control's whole
  display area, a few pixels more even after the icon's share of the strip, and `TabRoom` holds a
  fit test to the smaller of the two, so the tests are strict by that padding on purpose.
  `GateTabFitsTests` measures it against the real dialog, including the longest text every label
  can hold at once. **The KPG tab has five pages of its own**, "Certificate Authority",
  "Profiles", "Clients", "Assignments" and "Store", because subjects competing for one page is
  what makes a tab that has to be shortened rather than read. Each page is measured in the room that page is
  given, not all of them in the sum, which is the whole point of there being several. A
  `TabControl` with no window handle never sizes its pages, so the measurement creates one and
  brings each page to the front before believing what it is told. **What does not fit a page is a
  dialog of its own**, sized by what is in it and held to the smallest screen at every scaling:
  the authority chooser, the store chooser beside it, `StoreChooserTests`, the window **Seal
  store again** opens over a stopped store, which
  lists what was lost and scrolls only downward, `SealFormTests`, and the window **Compact
  store** opens, `CompactFormTests`.
- **The grant editor is a buffer, applied as the dialog closes with OK**, `STORE.md` §629. A press
  on the KPG tab of a group or entry dialog changes `GrantSheet` and nothing else. The handler of
  the dialog's close, where its result is OK, hands the changes to `DatabaseWriter.ByOperator`,
  which writes them into the plugin's store in memory and marks the database; Cancel, Escape and
  the close box write nothing. At the close and not at the press, because KeePass's own handler
  has applied the dialog's fields by then, and because an OK pressed while a save of the plugin's
  own pumps under the dialog is handled inside that save, where a write would lose its mark to it.
  **A change that was not kept is told**, in the log and in a message box of the plugin's own
  posted after the close, since a narrowing the operator takes to be in force has to be seen to
  be missing; a box of KeePass's own would have every write of the API's refused while it stood.
  **This reverses an editor that wrote into the dialog's own copy**, `m_sdCustomData`, on the
  group dialog and the entry dialog alike, which is what made those dialogs' OK keep a rule and
  their Cancel discard it while a rule was a key of the node's custom data. The plugin reaches
  for no field of that copy now, and `SnapshotHazardTests` keeps the copy measured as the reason
  nothing of the plugin's is kept on a node.
- **No third-party HTTP dependency.** `uHttpSharp` fits the seam natively with zero changes and is
  ruled out on **license** (LGPL-2.1) and liveness (no commits since 2021), not on fit. Wanting
  WebSocket, HTTP/2 or chunked request bodies flips this; nothing else does. **Writing a chunked
  answer does not**: `ChunkedContent` puts a size line ahead of bytes the plugin already writes,
  parses nothing and takes nothing from a peer, and a request carrying `Transfer-Encoding` is
  refused as before, `DESIGN.md` §143.
- **The TLS is Bouncy Castle, not SChannel**, and that reverses an earlier decision on a
  measurement: SChannel will not serve with a key that has not been written to the user's profile,
  so the platform's own TLS meant a host key on the disk. `Org.BouncyCastle.Tls` is MIT, alive, and
  parses the stored PKCS#12 itself. Do not re-propose `SslStream` for the server without measuring
  `EphemeralKeyProbe.cs` on `spikes/tls-and-certificates` again first. **And it issues every
  certificate**, signing with the authority's key as it reads that key out of the stored PKCS#12,
  so no key of the plugin's own is handed to Windows, which is given certificates to read. The one
  thing Windows parses that could hold a key is an admission record's certificate, bytes a
  database chose, read under `EphemeralKeySet`, `CA.md` §222. Names are UTF8String, and a leaf's
  issuer is its authority's subject copied as stored, so an authority Windows wrote, in
  PrintableString, still chains what it issues. `CA.md` §203.
- **Spec-first routing.** The OpenAPI document at `src/KeePassGate/Spec/openapi.yaml` is the
  routing table, embedded in the assembly, and handlers bind to `operationId`, so an undeclared path
  has nowhere to go. Every declared operation must have a handler and every handler a declared
  operation, asserted when the router is built, which is as the plugin loads.
- **No schema library checks request bodies**, and that is a count rather than a preference:
  fourteen assemblies against three for reading the document. `BodyCheck` covers the subset this
  wire carries and **refuses at startup any schema it does not implement**, a path or query
  parameter's as well as a body's, holding every keyword to a list of what its type may say, and a
  parameter's own fields to what OpenAPI has where it sits, which is what stops a subset becoming
  a gap. Re-proposing one means arguing with the counts on
  `spikes/json-reading`.
- **The JSON grammar is `Newtonsoft.Json`'s and the policy is ours**, which is the split worth
  keeping. `JsonBody` decides what this wire may carry, which is one object of strings and arrays of
  strings, with a map where an operation's schema declares a map and nowhere else, no NUL anywhere
  in it and no string a `.kdbx` would not give back: nothing XML 1.0 cannot represent, and nothing
  that is whitespace alone. A carriage return is the one change it lets through: it is stored as
  sent, and reads back as a line feed once KeePass has opened the file again, which is KeePass's own
  behavior. `JsonWriter` shapes what a handler writes, and neither owns a parser. Three alternatives
  were measured and refused, on assembly count and on license. The counts are on
  `spikes/json-reading`, and re-proposing an alternative means arguing with them.

  **A map is the one nesting, and `createEntry` is where the document declares it**, so that an
  entry and its custom fields are one write and a failure between two requests cannot leave an entry
  missing a field. That reverses the rule that a body is one flat object of strings and arrays of
  strings, from which `API.md` §409 argued that a field is added one request at a time. The map is a
  member of `type: object` whose `additionalProperties` is an object of strings with fixed names and
  whose `maxProperties` bounds it, read under the names the operation's schema declares a map under,
  `SpecOperation.Maps`, and refused under any other. The router refuses to load a document in which
  an operation declares a map its handler does not name, `VaultHandlers.Maps`. `BodyCheck`
  implements those keywords there and refuses them everywhere else. **Nothing else loosens**: every
  string of the store, the rules among them, is read by the flat reader, which refuses an object
  inside it as it always did, and the subset is still small enough that the counts on
  `spikes/json-reading` decide against a library. `DESIGN.md` §118.

  **And nothing here escapes a JSON string.** A response, an audit line, an ACL document, a
  profile list, a pairing bundle: every value this plugin writes as one goes out through that
  library, the base64 of an attachment excepted, because two implementations of escaping can
  only ever be found to disagree by something a caller sent. There was a second one, forty lines
  on `HttpResponse`, written before anything referenced could do it and deleted the moment
  something could. The exception is to who writes and not to who escapes: the library writes no
  string in pieces, so `JsonWriter.Base64` writes the base64 of an attachment itself, a piece at
  a time between quotes, and base64 holds nothing JSON escapes.
- **Every GET declares the HEAD that answers for it**, bound to the same handler and carrying
  the same `x-kpg-verb`. Declared rather than derived, so the document stays the whole account
  of what the API answers; one handler, so the two cannot come to disagree about whether
  something is there. The plugin refuses to load a `get` with no `head`, or a pair that differs in
  anything that decides who may ask or what is asked: the verb, the reach, the certificate, the
  lengths a path parameter allows, the body, the query parameters, `If-Match` or the guard. The
  answer omits `Content-Length` rather than sending a wrong one, which RFC 9110 section 9.3.2
  permits.
- **A node's `ETag` is a keyed digest of what its caller may read of it, never a clock and never
  a plain hash.** `NodeTags` takes an HMAC-SHA256 over exactly what the routes serve that caller,
  as they serve it: an entry's identifier, its group, its two times to the second, every string
  with its name, whether it is protected and, where it is in sight, the SHA-256 of its value as
  a read decodes it, every attachment's name, size and the SHA-256 of its bytes, as far as
  attachments are in sight, and its expiry; a group's identifier, its
  parent, its two times, its name and its notes. Rules stay out. **An entry's
  answer and its tag are one projection**: `IVault.View` hands back a `VaultEntryView`, the whole
  of the entry as one caller may read it, every route about an entry renders from it, and
  `NodeTags.Of` hashes that view and never the `PwEntry`, a withheld value entering as a fixed
  mark and attachments the view does not hold entering nothing, with no mark of how far a rule
  reaches, so what is served and what is tagged cannot drift apart. A clock
  on its own was measured
  and refused, in `FINDINGS.md` under "What a version of a node can be made of": it misses two
  changes inside one step, a merge at an equal time, a move and a plugin that never calls `Touch`.
  An entry has one tag for itself, its fields and its attachments, as the rules answer for all three
  by the entry. **A tag and what it is served with are of one moment**: a read is decided
  inside one hold of KeePass's thread, a group's tag and answer are made there, and an entry's
  are both made of the view of the entry taken there, so no change lands between the two.
  Attachment
  digests are kept per `ProtectedBinary` in a `ConditionalWeakTable` of `Lazy` values, so two
  readers decrypt one once between them, on the strength of KeePass never changing one in place,
  which `KeePassContractTests` pins. A lookup takes no tag: `VaultEntryView.Tag` and
  `IVault.GroupTag` are asked only by a route that will hand a tag out.

  **The key is derived from the host certificate's stored PKCS#12**, `NodeTags.KeyFrom`, never the
  gate key, which every paired client holds. So a tag is the same across a lock, a restart and a
  reload, and changes when the authority is recreated, or when a version of the plugin makes a
  tag of other bytes, which is no part of the contract. **This reverses a key drawn when the
  plugin loaded**, which changed every tag whenever KeePass started, for nothing anybody wrote.

  **A tag covers what its caller may read, and every client holding `read` is handed a tag.** The
  caller's `VaultSight` decides the view: `read`, protected values where `read` and `protected`
  stand in one rule, a protected title or URL also where `list` and `protected` stand in one rule
  beside `read`, and attachments at `VaultAttachmentSight.Read` for `read` with
  `attachments`, at `Listed`, names and sizes, for `list` with `attachments`, and at `None`
  otherwise, through any profile. The sight is about the caller and the node and never the
  route, so a client has one tag for an entry whichever route hands it out, and a write is asked
  against that tag and answers with it: `VaultAsking.Tagging` carries the sight into the change's
  turn, asked of the node the change found and again of the node it left. A view whose sight does
  not read has no tag, `VaultEntryView.Tag`, and holds no value of any string, protected or not,
  so a client without `read` gets no tag, any `If-Match` it sends fails, and what it lists is
  names, flags and sizes. Nothing about the rule or the client is in the tag, so two clients
  that see the same hold the same tag, two that see different things hold different tags, and a
  rule widened over an entry where nothing new comes into sight, `attachments` granted over an
  entry holding none, moves no tag.
  **This reverses handing a tag only to a client whose one rule read everything the node held**,
  the operator's ruling of 2026-11-10: that rule closed the guessing attack below and left every
  rule without `protected` with no tag at all on an entry holding a password. The attack stays
  closed because a tag holds nothing its holder may not read, so a guess written blind moves the
  tag the same whether the guess was right, through `modified` and through nothing of the value.
  What it costs: a client writing a value blind is told the
  value changed in between only as far as `modified` tells it, and a rule widened or narrowed
  over what a client sees fails its next `If-Match` once.
  **A caller's view of an entry holds everything any route shows that caller of the entry**: a
  protected title or URL is shown to a caller, by a listing and by a read alike, when it holds
  `protected` beside `list` or beside `read` in one rule on that entry, on whichever route its
  rules let it ask. The condition is in one place, `VaultHandlers.ShowsListedProtected`, asked
  by the listing and by `Sight` for `VaultSight.ListedInSight`, so the listing's answer and the
  view's cannot come apart in either direction. `readEntry` and `readField` serve exactly what
  the view holds, and a value the view withholds is written to the audit as the walk that
  decided the view, through `AccessCheck.Withheld`, with no second asking of the rules. This
  reverses a view that read protected values under `read` with `protected` alone, where such a
  caller was shown a title by a listing, refused it by a read, and held a tag the title was not
  in.
  **That in turn reversed handing every
  caller the tag of the whole node**, which a review measured as a way to recover a password a
  client may update and not read, by writing guesses and comparing the tags that came back,
  `API.md` §410. A key stops a tag being computed; only keeping a value out of the tag stops it
  being compared.

  **An update that would change nothing is skipped only for a client that may read every value it
  names**, the operator's ruling of 2026-11-10, `VaultEntryView.Reads`, read off the view the
  tag is taken of and never worked out again from the rules: `read` on a group, and for an entry
  a view that holds the value of every named string the entry carries, or the bytes of the
  attachment named, so a protected title a listing shows a client is a value it reads. For any
  other client it is written like any change, revision, time and save, because a skip would tell
  a client that may write a value
  and not read it that the value it sent is the value stored. A request naming nothing is skipped
  for everybody. The vault decides it inside the change's turn, of the strings as it finds them.

  **`If-Match` is optional, at the operator's word**, so a request without one is served as it
  always was, and one whose node no longer holds what the tag says is `412`, `API.md` §410. It is
  declared on exactly the operations whose target has a tag, reads among them, and the router hands
  it on only for those; `ApiTests` sweeps every one of them by `operationId` against the document,
  so a document declaring it somewhere a handler does not ask fails. A write's is asked inside the
  change, under the writer's lock, after every refusal that does not depend on it, as RFC 9110
  section 13.2.1 orders them, and one that cannot be read matches nothing, because every way of
  ignoring it ends with the write going ahead. A write answers with its tag in the body, as
  `etag`, since RFC 9110 section 9.3.4 gives an `ETag` header on a `PUT` another meaning.
- **A read of an entry or of a field is written as it is sent and held to no size, and no write is
  refused for an entry's size.** `readEntry` and `readField` hand the transport what writes their
  answer, `IGateContext.Respond` with content, and the transport writes it under `Transfer-Encoding:
  chunked`, the operator's ruling of 2026-11-14: each value is read where it is written,
  `VaultViewField.Read`, and kept nowhere, so what a read keeps alive is a piece of the value it is
  writing. Everything that can refuse, the lookup, the rules, the tag and `If-Match`, comes before
  the first byte, and so does handing the audit a withheld value's line; what the content throws
  afterwards cannot be answered: it is thrown on as `AnswerContentFailed`, counted as a defect, and
  ends the connection with the last chunk never sent, which is how a client tells an answer cut
  short, `DESIGN.md` §143. A HEAD runs no content, so no value is read for its answer; its tag is
  taken first, and a tag reads each value in sight the first time a tag is taken over that value. A
  `VaultViewField` keeps nothing a withheld value could be read with and no length of any value, so
  nothing rendered from a view can tell how long a withheld value is. **`listFields` is written the
  same way, every name in a single answer**, since no write bounds how many strings an entry holds:
  it was served in parts while it was handed over whole, and there is no `from` and no `next`. So is
  `listAttachments`, names and sizes, and so are the listings of groups and of entries, which grow
  with the database: the rule is that an answer growing with what the database holds is written as
  it is sent, an attachment among them, and an answer of a bounded size, a single group and the
  gate's own routes, is handed over whole with a `Content-Length`. PyKeePassGate reads a chunked
  answer with its own strict reader, never `http.client`. It holds an answer of a bounded shape,
  a pairing's among them, to a limit no setting reaches, and a read's answer to its own
  `max_response_kilobytes`, given for that read or for the client, `DESIGN.md` §144. **This
  reverses a ceiling on reads**, 524288 characters over what the caller would be handed, answered
  `413`, the ruling of 2026-11-10, **which had reversed a ceiling held on writes as well**, "what
  the gate lets a client write it also hands back whole": the write's refusal named the entry's
  whole count, so a client that may write and not read padded an entry to the ceiling and read
  off how long the values it was withheld were, `NoSizeToldToAWriterTests`.
  What it costs, `DESIGN.md` §142: nothing bounds what a client holding `update` or `create` adds to
  an entry beyond a request's own limits, a read of such an entry costs its size in time on its own
  connection, and a tag is still taken over a caller's whole view however large, by a read with
  KeePass's thread free. **Do not re-propose** a floor or rounding for each string, a ceiling for
  each protection class, the refusal without its count, random slack or pacing: each keeps an answer
  to a write that moves with a value its caller may not read. The ceiling on an attachment a write
  takes and the transport's limit on a body stay, since each measures what the caller itself sent.
- **An attachment is read at any size, a piece at a time from where KeePass keeps it, and
  written at up to 512 KiB.** `StoredBinaries` reads KeePass's own buffer, the private
  `m_pbData` of a `ProtectedBinary`, 48 KiB at a time, and `readAttachment` writes each piece as
  base64 as it is sent, the operator's rulings of 2026-11-14: read in place, no copy of the
  whole is made, so a read keeps a piece alive, and none is refused for size. An attachment
  held in the open, as a file attached in KeePass's dialog is, is read in place wherever
  KeePass keeps the buffer where the reader looks, since that rests on nothing of Windows. A
  protected attachment, as the gate's own are, is kept encrypted in place by Windows'
  protection of process memory, which chains its blocks: a piece is copied with the block
  ahead of it under KeePass's own lock, `m_objSync`, held for the copy alone, then decrypted,
  handed out and overwritten. **Where that cannot be done, KeePass reads**: for every
  attachment on a KeePass that keeps the buffer otherwise, `StoredBinaries.WhyNothingInPlace`,
  for a protected attachment on a KeePass or a Windows the read in place no longer fits,
  `StoredBinaries.WhyNoProtectedInPlace`, each checked as the plugin loads and logged as a
  warning, and for a protected attachment KeePass keeps any other way, above all through the
  cipher another plugin put in place by `ProtectedBinary.ExtCrypt`, asked at every piece, the
  attachment is read through `ReadData`: a single copy of the whole, handed out in the same
  pieces and overwritten, at any size, and alive for as long as the read takes. **Do not
  re-propose refusing such an attachment**: `500 unreadable` was ruled and reversed on
  2026-11-14, so that a field and an attachment are read alike. `KeePassContractTests` pins
  the fields and the chaining. A tag covers every attachment its caller may read at any size,
  its digest taken the same way. What makes no copy of the whole, where an attachment is read
  in place, is a read and a digest: `updateAttachment` still compares a replacement of
  the stored length through KeePass's own `ProtectedBinary.Equals`, which reads both whole,
  within the 512 KiB a write takes. `MaxAttachmentBytes` is what a write takes and nothing
  else. `JsonWriter.Base64` writes the base64 itself, between quotes, which is no second way of
  escaping: base64 holds nothing JSON escapes. **This reverses "what the gate hands out
  it can also be given back"**: what others have written is readable, and what cannot be
  written through the gate is written in KeePass. `DESIGN.md` §144.
- **A field's value is read as an attachment is, and the two differ in nothing but being
  protected or not**, the operator's ruling of 2026-11-14. KeePass keeps a value as a string,
  `m_strPlainText`, or as UTF-8 in a `ProtectedBinary` of the string's own, `m_pbUtf8`: a
  string for a value that is not protected, for a protected value made from a string and for
  any value KeePass has read as a string; bytes for a protected value a file was loaded with
  or the gate wrote. `StoredStrings` hands a value kept as a string out as that string, in a
  single piece with nothing copied, and reads a value kept as bytes through `StoredBinaries`,
  decoding 16 KiB at a time, so a read of a protected field in place holds no more of its
  bytes or its text than a piece at a time, a value shorter than a piece being that piece. A
  title or an address a listing shows is joined into a single string, `DESIGN.md` §136.
  `JsonWriter.TextInPieces` writes the pieces between a single pair of quotes, each escaped by
  Json.NET a step at a time, which is no second way of escaping: a piece of any length, the
  string KeePass keeps for a long value among them, is escaped in steps, since Json.NET's own
  writer copies each run of a string between two characters it escapes into a buffer as long
  as the run. The answer and every tag are byte for byte what they were, stored bytes that
  are not UTF-8 included. The bytes are asked for ahead of the string, since KeePass's own
  `ReadString` sets the string before it lets the bytes go. **Where that cannot be done,
  KeePass reads**, as for an attachment: `ReadUtf8`, a copy of the whole value, on a KeePass
  that keeps a value otherwise, `StoredStrings.WhyNotInPlace`, and `ReadData` for the bytes of
  a value wherever a protected attachment is read through it, each logged as a warning as the
  plugin loads. `VaultViewField.Read` hands out pieces and no whole value. `DESIGN.md` §145.
- **A plain DLL on .NET Framework 4.8**, not a `.plgx`.
- **The access control model is a record for each node and profile**, in the plugin's store,
  `STORE.md` §617: a version of a profile's rule at a node, and a version of the node's switch
  "Refuse any profile not named here", each naming its node by the node's identifier. `RuleText`
  reads and composes the texts, `NodeRule` and `StoredRules` hold what a reading's versions come
  to, `AclResolver`, `AclGrant` and `AclVerb` decide, and `KdbxNodes` adapts a `PwGroup` or a
  `PwEntry`. Nothing of a rule is on a group or an entry, so a rule stays with its node wherever
  the node is moved, and a copy, an entry made from a template and an earlier version of an entry
  hold none. A rule changed apart in two copies of a database stands in both versions and grants
  what both allow, until the operator has removed versions on the tab.

  **A node that lets a profile through gives what arrives, cut to what had arrived when it was
  made to let through.** A rule taken off records the mask that arrived, as `off:` and the
  letters, or `off:deny` where the node's own switch refused, and a box cleared records a mask
  for each profile. Without the record, a rule taken off in a copy and a rule widened above it
  in another gave, once the copies met, what neither copy's table gave, `STORE.md` §639. A mask
  recorded is what the tab showed arriving at the press, cut to what arrives at the node in the
  write's own reading, so that a narrowing above that landed under the open dialog is not
  recorded away. **Do not re-propose a version that lets through with no record**, and do not
  re-propose refusing wherever what stands above differs from what was named: both were measured,
  `STORE.md` §617.

  **A version lost, or a text that cannot be read, refuses**: that profile at that node for a
  row, and every profile the node does not name for the switch. A record of a rule that fails
  the store's check is damage, and stops the store for the whole database.

  **This reverses one document per node**: `AclDocument` and `AclDefault`, a `KPG` key of the
  node's custom data holding a flat object of strings and arrays of strings, chosen because
  `JsonBody` already read it and no parser arrived with the ACL. A KeePassXC merge never merged a
  node's custom data, KeePass's merge took the whole dictionary from whichever copy touched the
  node last, and the node's own dialog put its copy back at OK; a document that would not read
  refused at its node alone, and a document held 31 profiles at most. `DESIGN.md` §114 and §136
  have each reversal with its argument.

  **`protected` is a scope and not a verb**, like `attachments`, and it is the one scope a handler
  asks about and records rather than the router. An attachment is a route of its own, so the router
  asks before dispatch; a protected value arrives inside the answer to a route that is allowed, so
  each handler that writes or takes a field value asks it, through one helper that records a
  refusal, `DESIGN.md` §137, a read's inside
  its hold and a write's inside its own turn, of the node as the vault finds it there. **Beside
  that helper, how far a caller may read is asked silently for every view**: `VaultHandlers.Sight`
  puts `read` and both switches to the resolver with no line, for each entry read and twice for
  each change, and the vault leaves out of the view what that answer does not open. It governs
  writing as well as reading, and what counts as protected is `IVault.Protects`, which is KeePass's
  own `MemoryProtection` rather than a list kept here. **Both sides ask it now**: a read used to
  trust the stored string's own flag, so a standard field the database protects and the string did
  not was handed out as though nothing protected it.

  **Nearest wins, per profile**, and profiles are combined with or. An empty rule grants nothing
  from there down; a profile the node holds no rule for is silence, answered by the node's
  switch; and a rule taken off is a third thing, a version that lets through what arrives as far
  as it had arrived. **A change is allowed by one profile**, the operator's ruling R10 as amended on
  2026-11-03: a removal needs `delete` from one profile on both of its sides, and the strip guard
  asks each profile on its own whether it could put an unprotected value back. A listing is the
  exception, being a read: some profile has to list from where it is taken, and its items are shown
  through any profile the client holds. A version lost or out of form refuses where it is found
  rather than being skipped, because walking past it would answer with a permission it may have been
  taking away.

  **There is no per-subject opt-in, and adding one would be a defect.** The ACL guards every route
  there is, because there is one API generation and no legacy to exempt. A setting that let a
  subject out of the ACL could only ever be wrong here, however sensible it looks in a design that
  has something older to carry.

- **A text KeePass would evaluate is refused wherever a client writes it**, `400 placeholder`, and
  so is a character KeePass would press a key for in a text of one line, `400 control character`,
  the operator's rulings of 2026-12-23 and `DESIGN.md` §146. **The rule is the search KeePass
  makes**, `Placeholders`: a list of fixed strings, the two kinds KeePass hands out itself, and the
  look of a name between two percent signs. **Keep it that simple**, the ruling of 2026-12-24: no
  parsing, no special case for a text the list lets through, no exception for a value that is there
  already, no switch for a client and no search for values stored before.
  `PlaceholdersAgainstKeePassTests` holds what is let through to KeePass, and
  `EveryWrittenTextTests` fails for a string of the routing document no handler asks about. What the
  operator builds on a client's values is documented in `docs/access-control.md` and not prevented.
  §146 has what was weighed and not taken. The text is searched as KeePass's entry view may show it,
  `FINDINGS.md` section 27, and `TESTING.md` has what to compare when KeePass moves.
- **The API is generated by two rules**: the verb is the operation's own name, and the node is the
  nearest addressable thing, so a field or an attachment is answered for by the entry holding it.
  `root` is a group identifier, which is what stops `create` from implying `list`. A flat sweep is an
  operation on the root group. A node that is refused and one that is absent answer the same 404,
  because telling them apart would let a client map a database by asking. See
  [`API.md`](API.md) §401.
- **PyKeePassGate is the reference client, and reference means load bearing.** It lives at
  `src/pykeepassgate/`, imports as `pykeepassgate`, and is split into `pykeepassgate.api`, the
  library, and `pykeepassgate.cli`, a command line that can do nothing the library cannot, with
  `pykeepassgate.testing` beside them, a scripted stand-in gate for testing a program built on the
  library, which is not a model of the rules, and `pykeepassgate.refs`, which follows field
  references as KeePass does under the caller's own rules, in a module of its own so that the
  client stays one method per route. A route the gate serves and this does not cover is a
  gap, and a method here with no route behind it is a lie. The command line is held to the routing
  table the same way: `test_cli_routes.py` fails a route other than a `head` that has no command,
  as `test_reference.py` fails a route with no call in the library. Its `pyproject.toml` is at the
  repository root because there is one Python project.
- **The client's protocol code is pinned against the plugin's own output.**
  `tests/pykeepassgate/test_protocol.py` holds vectors produced by `PairingToken`, `SniName` and
  `PairingProof` over inputs written down beside them, and the responder marker read off a responder
  the plugin issued. Without those, both halves could agree on something neither document describes,
  because both halves are code written here. Regenerate them from the plugin rather than from the
  client if they ever have to change. `ProtocolVectorsTests` holds the plugin to the same values, so
  a change to either half fails in that half's own tier.
  **The resolver is pinned against KeePass's own compiler the same way**:
  `tests/Shared/ReferenceVectors.json` is what `SprEngine` makes of every case, written by
  `ReferenceVectorsTests` in the host tier and read by `test_refs.py`, and it is regenerated from
  KeePass, never from the client. **What it follows is KeePass's order, and what it cannot be sure
  of it refuses**: a search other than by identifier, every placeholder beyond the entry's own
  strings, and a placeholder that matches a name only once letters beyond ASCII lose their case.
- **The client cannot be a `pykeepass` backend, and the reason is the design.** A `PyKeePass` is a
  decrypted `.kdbx`, and this side of the API has neither the file nor the master password on
  purpose. Its `save` writes the file it was opened from, so an edit to a synthesized one would
  change a copy while the real database carried on and the ACL never saw the write.

  **The read model that replaces it has two rules**: no `save`, because a method that looks like
  theirs and does something else is worse than no method, and absent rather than empty, so a
  missing feature is an attribute that is not there rather than a blank value. `model.py` follows
  both, and a third that comes of the second: **withheld is not empty either**, so a protected value
  the caller's rule does not open raises `Withheld` from every way of reading it, never `None` or
  an empty string, while its name stays where the gate put it.

  Measured on `spikes/pykeepass-compatibility`, taken from `master` and never merged, and remeasured
  on 2026-10-25 over the four classes a program holds, `PyKeePass`, `Entry`, `Group` and
  `Attachment`: of their 122 public members, 65 are servable over the routes the gate already has, 4
  are served under a name that means something else there, the deletes, which go to the recycle bin
  where `pykeepass`'s are for good, and are for good as well in a database that keeps no bin, 9
  would need routes nothing forbids, among them an entry's tags and history, and 44 cannot exist
  here, the database's name and description among them. The first measurement counted `PyKeePass`
  alone, the deletes as served and `trash_*` and `deref` as missing, and its `RESULTS.md` records
  both, with the per member table and what would have to change on each side.

## Measured facts that cost time if rediscovered

Every one of these was established by running code, and most contradict what the documentation
suggests. The code is on branches of its own, each gathering what it settled in its own
`RESULTS.md`: `spikes/tls-and-certificates` measured TLS and X.509, `spikes/build-environment`
whether the gate can fail while nothing is wrong, `spikes/revocation-merge` how KeePass merges a
database's custom data and what KeePassXC and the Android programs do to it, `spikes/entity-tags`
what a node's version could be made of, and `spikes/automation-unload` why a domain that drove
KeePass through UI automation cannot unload. Run them from **Windows PowerShell**, not PowerShell
7, which is .NET Core and answers a different question.

- **`X509Chain` does not pin an anchor.** `ExtraStore` plus `AllowUnknownCertificateAuthority`
  accepts a certificate from a completely foreign authority. `X509ChainTrustMode.CustomRootTrust`
  would fix it and is .NET 5 and later. A pin built on it has to byte-compare the chain's last
  element and require exactly two elements, which is what this plugin's pin did, `ChainProbe`.
  **`AnchorPin` builds no chain now**: the anchor has to be an authority signed by itself, the leaf
  has to name it in its very bytes and carry its signature, and both have to be of the one shape
  this plugin writes, anything else answered no rather than thrown, `CA.md` §214.
- **`X509Chain` goes out on the network for a certificate somebody else chose.** When the issuer is
  not in `ExtraStore`, CryptoAPI follows the `caIssuers` URLs written into the leaf before `Build`
  returns, so a peer names the address and the process fetches it. Measured at 15.0 seconds for one
  unanswered address, on a connection thread, with the request really arriving.
  `X509ChainPolicy.DisableCertificateDownloads` would forbid it and is .NET 5 and later, so on this
  framework `UrlRetrievalTimeout` is the whole of the vocabulary: zero means the platform's fifteen
  seconds, and a millisecond takes away the wait and the answer rather than the first packet.
  Measured by `AnchorPinTests` while the pin built a chain, rather than on a spike branch; the pin
  fetches nothing now, since it builds no chain:
  `AnchorPinTests.A_leaf_that_names_a_download_is_answered_without_anything_reaching_the_address`.
- **`ClientCertificateRequired = false` is what breaks optional client certificates.** Under TLS 1.3
  the server then sends no `CertificateRequest` at all, so a client holding a good certificate never
  offers one. Under TLS 1.2 it does, so testing on 1.2 and shipping on 1.3 is a silent
  authentication bypass. And `= true` requires nothing, since a certificate-less client completes the
  handshake anyway. `OptionalClientCertProbe`.
- **`SslPolicyErrors.None` is the wrong test.** A correct deployment always reports
  `RemoteCertificateChainErrors` (the authority is in no machine store) and
  `RemoteCertificateNameMismatch` (the SNI rotates). The callback ignores it entirely.
- **`X509Certificate2.Thumbprint` is SHA-1**, 40 hex characters. Admission keys on SHA-256 over
  `RawData`. `ChainProbe` prints it.
- **`new X509Certificate2(byte[])` accepts a PKCS#12, not just a certificate.** The constructor
  sniffs the blob, so 2350 bytes of password-less PFX load happily, report `HasPrivateKey` true, and
  answer `RawData` with the 676 bytes of the certificate inside. Anything keyed on the digest of
  what it stored therefore has to take the digest of `RawData` after parsing and refuse a
  disagreement, or a record admits a certificate whose stored bytes nobody ever checked and quietly
  carries a private key besides. `AdmissionRecord` does exactly that; measured by feeding a PFX to
  the byte constructor on .NET Framework 4.8 and printing all three numbers.
- **`X509Certificate2.NotAfter` cannot hold a certificate that never expires.** RFC 5280 writes
  "no well-defined expiration" as `99991231235959Z`, and Bouncy Castle encodes it exactly so, as
  `CertificateRequest` did. Read back, `NotAfter` converts to local time, and ahead of UTC that
  moment falls in the year 10000, which no `DateTime` holds: what comes back is
  `DateTime.MaxValue`, which converted back to UTC is up to fourteen hours early, and nothing
  throws. Measured in this machine's own zone as well as in simulated ones. The client's half is
  the same fact: `cryptography` reads the value exactly, and moving that `datetime` into a zone
  ahead of UTC raises `OverflowError`. A hundred years, the fallback the operator named, is read
  exactly by every reader on the path in every zone tried. `LongLivedCertificateTests` on this
  side, and `test_an_authority_and_a_host_good_for_a_hundred_years_are_accepted` on the client's.
- **Reading the plugin's store at every hold costs a walk of every entry with its history.**
  Through the real router and vault over ten thousand entries: 3.5 ms for a hold without history
  and 21 with ten history items on each, a listing of every entry 39 and 86. A version is kept
  checked between holds by the very string objects it holds, which is right only because KeePass
  replaces a string's object when its text changes and changes none in place, which
  `KeePassContractTests` pins. **And a file can bring a key for each of its entries**, since a key
  is found by passing under itself: asked of every version under every key, a thousand such
  entries took nineteen seconds a reading, so past `StoreFormat.MaxKeys` nothing is judged and the
  store is split. `StoreReadingCostTests`, explicit, `StoreReadingBoundTests`, and `FINDINGS.md`
  section 22.
- **A KeePass merge of `PwDatabase.CustomData` visits the source's keys and no others, and never
  reads a value.** `PwDatabase.MergeInDbProperties` is the whole of it, run at the end of every
  `MergeIn`, which is File then Synchronize and File then Import alike. So no method removes a key
  the target holds, a removal travels nowhere, and a key that is only ever added and never changed
  survives every KeePass merge, whatever the clocks read. What each method does with a key both
  sides hold is `CustomDataMergeRuleTests`, which pins it against the pinned KeePass, and
  `spikes/revocation-merge` holds the probe that measured every method in both directions and with
  the times lost on either side.
- **KeePassXC keeps the plugin's keys when it saves and replaces them when it merges.** Measured on
  `spikes/revocation-merge` from 2.4.1 to 2.8.0: a save keeps every key and value and usually drops
  the per-key times, and from 2.4.2 a merge hands the database it merges into the other copy's
  custom data whole, whenever that copy was read in a later second. Reading the source got the save
  wrong once: KeePassXC decides the version a file is written as from the rest of the tree, and the
  times on the database's own custom data do not count toward it. CA.md §204 states what all of
  that does to a paired database.
- **A save in KeePassDroid 2.7 deletes the custom data of every group and entry, and a save in
  KeePassDX 3.2.0 or 3.3.0 that of every group**, moving no modification time, so nothing on the
  node shows that it went. Measured with the rules that were kept there while a rule was a key
  of a node's custom data, on `spikes/revocation-merge` in an emulator of Android 11, beside
  Keepass2Android 1.15-r6 and 1.08d-r5 and KeePassDX 4.5.8, whose saves keep it. No save and no
  merge in any of them removed a key from the database's custom data. CA.md §204 states what
  their saves and merges do to a paired database, and a rule is a record of the store now.
- **KeePass keeps a protected attachment through whatever cipher stands when it last read
  it.** `ProtectedBinary.ReadData` decrypts the buffer in place under the object's lock and
  encrypts it again, through Windows' protection of process memory, or through the cipher a
  plugin set as `ProtectedBinary.ExtCrypt` if any stands then, and a save reads every
  attachment. So how an attachment is kept is read at every use and never remembered:
  `StoredBinariesTests.An_attachment_is_read_in_place_or_through_KeePass_by_how_KeePass_keeps_it_at_that_moment`.
  And at every piece of a read, since no lock is held while a piece is written to a peer:
  `An_attachment_KeePass_comes_to_keep_another_way_between_two_pieces_is_read_on_through_KeePass`.
- **Windows decrypts a piece of protected memory on its own, but for its first block.**
  `ProtectedMemory.Unprotect` on a copy of a piece of a buffer protected whole gives the right
  bytes in every block after the first, since the protection chains sixteen byte blocks, and
  the right bytes throughout once the block ahead is decrypted with the piece. Microsoft
  documents only the whole buffer.
  `KeePassContractTests` pins it, in
  `Windows_still_decrypts_a_piece_of_protected_memory_alone_once_the_block_ahead_is_decrypted_with_it`.
- **Never parse a SAN with `X509Extension.Format` or `GetNameInfo`.** `AddDnsName` accepts text that
  renders as a URI claim, the labels are localized, and `GetNameInfo` returns one entry. Read the
  ASN.1 tags: `0x86` URI, `0x82` dNSName, `0x81` rfc822Name. `SanProbe`. **The plugin reads
  none**: it writes the profile claims and the responder marker, and the marker is for the peer to
  read, `CA.md` §208. Its tests read what the authority wrote through Bouncy Castle's
  `GeneralNames`, which is what wrote it.
- **There is no RFC 5705 exporter** on .NET Framework, but
  `TransportContext.GetChannelBinding(ChannelBindingKind.Endpoint)` works on both sides under TLS 1.3
  and both agree. Take the application-data portion by its documented offsets, not the whole blob.
  `ChannelBindingKind.Unique` returns something under TLS 1.3 where tls-unique is undefined; ignore
  it. `BindingProbe`.
- **The SNI needs two labels.** 64 hex characters exceed the 63-octet DNS label limit.
- **Bouncy Castle turns whatever a server callback throws into a fatal alert.** Its record layer
  catches every exception on the way through and raises a `TlsFatalAlert` made from it, so a defect
  in the plugin's own handshake code reaches the connection thread looking exactly like a peer
  whose handshake failed, and was logged at `Info` as one. `GateTlsServer` keeps the first
  exception its callbacks throw, in `Failure`, and the listener counts a handshake that failed with
  one as an incident.
  `GateListenerTests.A_handshake_this_side_fails_is_counted_rather_than_put_down_to_the_peer`.
- **A `TcpClient` closed before its stream is taken answers `Client` with null.** `Dispose` clears
  it on .NET Framework 4.8, so the timeout setters then throw `NullReferenceException` and
  `GetStream` reads `Client` again: a lock closing an accepted connection before its thread's first
  line was counted as a defect. `GateListener.Opened` reads the socket once, and null is a
  connection that ended.
  `GateListenerTests.A_connection_closed_before_its_thread_starts_is_one_that_ended`.
- **KeePass's managed Argon2 waits on the CLR thread pool from KeePass's own thread.** Without its
  native library, or with native key transformations turned off, `Argon2Kdf.FillMemoryBlocks`
  queues every lane with `ThreadPool.QueueUserWorkItem` and blocks the caller on them without
  pumping, and the caller is KeePass's thread, in every save and every unlock. The pool hands out
  as many threads at once as there are processors and adds about a thread a second past that, so
  connections served from it left a save waiting on threads they held: thirty-one writes froze the
  first save for seventeen to twenty-two seconds, and on four processors answered some of them
  `503 busy`. `GateListener.Started` serves each connection on a thread of its own for that reason.
  `GateListenerTests.Connections_that_send_nothing_leave_the_thread_pool_free`.
- **Under TLS 1.3 a refused handshake's alert can lose the race to the reset behind it.** The gate
  refuses and closes with the client's request unread, so the client's first read after the
  handshake meets either the alert or the reset: a client half a second late to read lost the alert
  five times in five. A test that asks why a handshake was refused reads the gate's log, never what
  the client read, which is how `GateListenerTests` asks it of a handshake refused to
  `BouncyCastleGateClient`.
- **A locked document's close carries no path, and the document is what still knows it.** The lock
  ran `PwDatabase.Close` already, which resets the connection, so both `FileClosingPre` and
  `FileClosed` announce that document with an empty path. `PwDocument.LockedIoc` is where KeePass
  moved the file it was locked from, reachable through `MainForm.DocumentManager.FindDocument`.
  Anything that fills the gap from a single remembered string instead names whichever database last
  closed with a name. `MainWindowDatabasesTests` drives the four handlers in KeePass's own order.
- **`ProtectedString.ReadString` ends KeePass's protection of the value it reads.** A protected
  string a file was loaded with holds encrypted bytes; `ReadString` decodes them, keeps the
  string in `m_strPlainText` and lets the bytes go, so the value is in memory in the open for as
  long as the entry is loaded, and a `ProtectedString` made from text keeps that text whatever
  its flag. `Length`, `ReadUtf8` and `Equals` work on copies and leave the object as it was. So
  nothing in the plugin calls `ReadString` on a protected string or makes such a string from text:
  `StoredStrings` reads a protected value a piece at a time from the bytes KeePass keeps for it,
  `m_pbUtf8`, and with `ReadUtf8` only on a KeePass that keeps a value otherwise, and hands
  KeePass a protected value as bytes, and the digest a tag takes a protected value by is taken
  the same way, `NodeTags.DigestOf`. A title or a URL is read only by a listing that shows it:
  `VaultEntry.Title` and `Url` read when first asked, so describing an entry to find its node
  reads neither. KeePass's own save reads with `ReadString` each of an entry's five own strings
  that the database's setting for the name leaves unprotected, whatever the string's flag.
  `ProtectedInMemoryTests` asks the object's own field after each read and each write route it
  sends, and `KeePassContractTests` pins what each member does to it.
- **KeePass tells two database paths apart by lowering them in the current culture**,
  `Trim().ToLower()`, so under a Turkish culture `I` and `i` are different letters and two paths
  differing only there are two databases. A path matched against one of KeePass's has to be
  compared the same way, which is `KeePassPaths`, taking the culture of KeePass's own thread once;
  `OrdinalIgnoreCase` would join what KeePass keeps apart.
  `LockInRealDatabaseTests.Two_spellings_KeePass_keeps_apart_are_kept_apart_here_too`, under tr-TR.
- **KeePass's dictionaries look a key up in the culture of the thread asking, and only KeePass's
  thread runs in KeePass's.** Custom data, an entry's strings and its attachments are
  `SortedDictionary` trees under the default comparer. `MainForm` sets its own thread's culture
  from the language file, while a pool thread keeps the regional format's, because KeePass.exe
  declares no target framework and .NET Framework then lets no culture flow to a new thread or a
  pool item. So a tree KeePass's thread sorted is searched in another order, and a key that is
  there is missed wherever the two cultures order something on the way to it differently: Danish
  sorts `aa` after `z`. An untranslated KeePass sets no culture, which is why the end to end tier
  never meets it. `GateListener` serves every connection in the culture of the thread that made
  it. `KeePassContractTests.A_dictionary_still_finds_a_key_only_in_the_culture_it_was_sorted_in`
  pins the miss, and
  `GateListenerTests.A_connection_is_served_in_the_culture_of_the_thread_that_made_the_listener`
  the listener.
- **`MainForm.SaveDatabase(db, null)` saves a named database**; `UIFileSave` saves whichever document
  is active. Pairing names its database, so it uses the first. Neither reports anything, so a write
  is believed only after reading the record back and finding `PwDatabase.Modified` false. **And
  `Modified` is not enough on its own**, see "KeePass's save reports nothing to its caller" below:
  the file is hashed back as well.
- **KeePass's own two busy signals say nothing about an ordinary dialog.**
  `MainForm.UIIsInteractionBlocked` is raised only through `UIBlockInteraction`, whose callers in
  2.61.1 are save, save as, opening a database, search, the Find menu's reports, duplicate entry
  removal, the status dialog and logger, the shell command action and file search.
  `MessageService.CurrentMessageCount` moves only for message boxes, task dialogs, triggers,
  `PerformExport` and the secure desktop. An open `DatabaseSettingsForm`, or any plain dialog,
  raises neither: read off the IL, and a host probe holding the settings dialog open read a count of
  zero. So the writer's refusal of a write inside an operation KeePass is running covers no ordinary
  dialog, and the dialogs that write back are covered by `GroupDialogs`, one at a time.
  `KeePassContractTests` pins both calls, and a save raising the first and an export the second, in
  `The_main_window_still_says_when_it_has_blocked_itself` and
  `An_export_still_shows_in_the_count_of_windows_KeePass_is_waiting_on`. **Nor do they say anything
  about XML Replace**, under Tools then Database Tools, which merges into the live database with
  KeePass's progress window as its status logger, pumping on every step, and raises neither: a group
  created under the root there makes the merge throw out of `ApplyDeletions`, after the write's own
  save. So there is a third signal, the plugin's own: `GroupDialogs.Working` answers whether
  KeePass's `StatusProgressForm` is open, for any database, and the writer asks it after the two.
  `VaultWritesUnderDialogsTests` drives the real window and the real merge, registering the window
  by hand since it is never shown, and `KeePassContractTests` reads off the IL that the window
  registers itself as it loads and that XML Replace merges under it.
- **A synchronize shown in KeePass's status dialog pumps before it blocks interaction.**
  `OnDemandStatusDialog` constructs the progress window, which registers itself and pumps as it
  starts logging, and raises `UIBlockInteraction` only after; KeePass uses it with
  `ShowImportStatusDialog` set and for anything that runs before its main window has loaded, such
  as a synchronize a trigger starts as the first database opens. A call posted at `FileOpened` is
  delivered there, with the window up and no block, so the authority chooser's question waits on
  the writer's whole answer about KeePass, `GroupDialogs.Working` included.
  `AuthorityChooserInRealDatabaseTests` pins the waiting, and `FINDINGS.md` section 21 holds the
  measurement.
- **KeePass runs a periodic trigger under a dialog it does not know about.**
  `MainForm.OnTimerMainTick` raises `TimePeriodic` whenever `GlobalWindowManager.WindowCount` is
  zero, where a dialog the plugin does not register leaves it: a synchronize ran under the
  standing authority chooser and brought a third authority, which is why an answer carries the
  authorities its dialog listed and is refused for any other set.
  `AuthorityChooserInRealDatabaseTests` drives an authority arriving under the question, and
  `FINDINGS.md` section 21 holds the measurement.
- **A `ToolStripDropDown` must not be disposed inside its own `Closed` handler.** That event is
  raised while WinForms is still delivering the click or keystroke that closed it, and disposing
  there disposes the control whose event is running: the next message reaches
  `ToolStripDropDown.SetVisibleCore` through `ToolStripManager.ModalMenuFilter` and throws
  `ObjectDisposedException` **into the message loop**, where no handler on the page can see it and
  KeePass answers by closing the dialog. Rebuilding the grid underneath and restoring the dialog's
  `AcceptButton` were deferred with it for the same reason. `GrantPanel.Finish` defers all three
  with `BeginInvoke`, and `GrantPickerTests` reproduces the dispose's crash on a real shown form:
  revert that deferral and the test host dies rather than the assertion failing. The other two have
  no reproduction: moved back into the handler, neither fails a test, a picker closed by a posted
  press elsewhere or a posted Enter included. **And a dropdown can outlive the window it is about.**
  A dialog closed in code under an open picker, by a close another program posts it, goes first,
  and WinForms closes the picker at the next change of activation, after the panel and its window
  have gone. The work, with no window to post to, ran at once then and disposed the dropdown inside
  `Closed`, and KeePass showed its fatal error and ended. The dropdown still has a window of its
  own there, so `Finish` posts to that. Disposing it as the panel goes is no alternative: a
  dropdown disposed while open stays on `ModalMenuFilter`'s list, which closes it at that change
  of activation all the same and throws in the same place. `GrantPickerTests` closes a window
  under each picker and then shows the next.

- **A menu holding nothing but its items owns Enter and Escape while it is open**, which a dropdown
  hosting a list does not. Enter clicks the highlighted item, or does nothing when none is, Escape
  closes it, and the dialog's accept button and its own `ProcessDialogKey` see neither. Its
  `ItemClicked` is raised before its `Closing` and `Closed`, and the item's own `Click` after them,
  and a press outside it closes it and is then delivered to whatever it landed on. **And it must
  not be closed by code before its window goes**: the next window's menu then closed the moment it
  opened, as an `AppFocusChange`. `SplitButton` leans on all of it, and `SplitButtonTests` drives
  the first three through a real message loop. The fourth is a rule rather than a test: nothing in
  `SplitButton` closes its menu by code, and the fixture closes every menu it opened with Escape.

- **A control with an `AccessibleName` reports that to UI automation as its name**, in place of
  its text. That is why the desktop tests point at a control by its `AutomationId`, which comes
  from `Name` and is ours: with the lookup keyed on the identifier, `AccessibleName` is free to
  be the phrase a screen reader should say, and is set only where a control has no text of its
  own to say it. Keying the lookup on the name instead is what made the two collide.
- **UI automation's proxy for a Windows button reads its help off the tooltip's window, cut
  after 127 characters.** A check box is a Windows button, so whatever its accessible object
  answers as its help, a client of UI automation is handed the text of the tooltip window, with
  the tooltip's line breaks and direction marks in it, and no more than 127 characters of it.
  Nothing set on the control changes that reading. The whole text is on the accessible object,
  which is where a test has to ask for it:
  `GrantPickerTests.The_box_s_accessible_object_answers_the_whole_of_its_tooltip_as_its_help`.
  A cell of a `DataGridView` is no button, and its help arrives whole.
- **A caret cannot be hidden from another process, and both calls say nothing about it.**
  `HideCaret` hides a caret only if a window in the **calling process** owns it, and `DestroyCaret`
  destroys one only under the same condition; `AttachThreadInput` shares an input queue rather than
  ownership, so it does not bridge that. Both return as though they had worked. What does work is
  moving the focus to a control that draws no caret, which UI automation can do across the
  boundary. Do not ask the window which control that is: a `NumericUpDown` publishes no editable
  child, so its row answers as a focused `Pane`, while a grid cell does publish as a focused `Edit`
  and would be moved off a picture that was already steady. The caller names the control.
- **UI automation's managed client leaves a thread no AppDomain can unload.** The first walk into
  a window's controls loads the client-side providers into the domain that asks, and their
  `WinEventTracker` starts a queue on a background thread waiting in native code with no timeout
  and no way to be told to stop, so `AppDomain.Unload` gives up on it after fifteen seconds. NUnit
  unloads the test assembly's domain at the end of a run, which is why every end to end run ended
  with "Exception encountered unloading application domain". `ClientSideProviderQueue` ends the
  thread once the last fixture in the `Live` namespace has finished, through the queue's own way
  in, and `ClientSideProviderQueueTests` pins the framework's private names it reaches for, in the
  host tier. The run passes either way, exit code and counts alike, so `build.ps1` reads the
  engine's warning out of `live.trx` and refuses the run that carries it, whatever thread was left.
  An empty set of client-side providers does not prevent it, and was measured not to;
  `RunConfiguration.DisableAppDomain` does, and costs `GrantTabFitsTests` its themed child domain
  for the whole assembly or the end to end runs the test host's binding redirects for them alone.
  `spikes/automation-unload` holds the probe and the numbers.
- **`WM_SETTEXT` reaches a `TextBox` and not a `Label`.** A label paints from its managed `Text` and
  never reads the window's, so writing to one from outside changes nothing and reports success.
  Three of `Steadied`'s four substitutions were labels and had never once taken effect; what kept
  those pictures reproducible was the authority being written down rather than the writing. Settle
  a value at its source, and where that is impossible cover it with `Redacted` rather than trying
  to type over it.
- **A single line `TextBox` never raises `KeyDown` for Enter on a form with an `AcceptButton`.**
  `IsInputKey` is false for it, so `PreProcessMessage` hands the key to `Form.ProcessDialogKey`,
  which clicks the accept button and swallows the message: the box's own handler never runs, and
  `Handled` and `SuppressKeyPress` inside it are never consulted. A control says the key is its own
  through `PreviewKeyDown` and `IsInputKey`, which is the only thing that works here;
  `SuppressKeyPress` takes the beep away and nothing else. Measured on KeePass's own
  `DatabaseSettingsForm`, which does set an accept button and overrides none of the preprocessing.
  `ProfileListTests.Enter_on_a_dialog_with_an_accept_button_adds_the_name_rather_than_pressing_it`
  posts the key through a real message loop, which is the only way to see this: a test that calls
  the handler directly passes either way.
- **A `DataGridView` takes Enter on every row and Escape on its empty line as its own input.**
  On .NET Framework 4.8 Enter moves the current cell down a row, and Escape on the line for a
  new row ends an edit that no read only cell ever began, so on a dialog with an accept and a
  cancel button Enter never presses OK while the keyboard stands on the table, and Escape
  leaves the dialog open once the empty line was pressed. The table of the grant editor hands
  both keys to the dialog where no picker is open: Escape through the grid's own handling of a
  dialog key, and Enter by pressing the accept button. `GrantPickerTests` holds it on a shown
  form, in `Escape_after_a_press_on_the_table_presses_the_dialog_s_Cancel` and
  `Enter_after_a_press_on_the_table_presses_the_dialog_s_OK`.
- **KeePass hands an earlier version of an entry over with no parent group.** A revision read
  from the file is put into the history of its entry and given no parent, measured on KeePass
  2.62, so the entry dialog opened on it holds an entry from which nothing above can be reached:
  a walk up from it ends at once, and a tab read through it shows no rule from a group above.
  The entry of the revision's identifier, found in the database, is the node that stands in the
  tree. `NodeDialog` reads the tab of an earlier version through that entry, and
  `GrantEditorInRealDialogsTests.An_earlier_version_read_from_the_file_shows_every_row_the_entry_shows_as_the_rules_stand_now`
  holds it.
- **KeePass's dialogs scale, and by more than the text does.** They are `AutoScaleMode.Font` against
  `AutoScaleDimensions` of 6 by 13, so a larger system font makes a larger dialog: the settings
  dialog's own first page goes from 449 by 314 at font height 13 to 599 by 410 at 16, 674 by 482 at
  19 and 974 by 628 at 26. A page that fits at one scaling therefore fits at all of them, and a test
  that grows the text while holding the room is measuring something that cannot happen. What does
  happen is a window of ours that does not scale while its contents do, which is what a fixed
  `ClientSize` with no `AutoScaleMode` buys, and a page put on a dialog after the dialog has
  scaled, which nothing scales unless told to: `TabPageInjector` scales each one by its dialog's
  own factor as it attaches it. `GateTabFitsTests.Everything_still_fits_when_the_display_is_scaled`.
- **`Button.PerformClick()` does nothing on a form that was never shown**, silently. What a button
  does is public on the form, as it is on the tab, so tests reach the decision rather than the
  control.
- **A modal dialog's close is raised by the dialog's own loop, never by a pump running under
  it.** A press on OK that arrives while `Application.DoEvents` pumps under a modal dialog is
  handled inside that pump, as the button's click, and `FormClosing` and `FormClosed` are raised
  only once the pump has returned to the dialog's loop. A save of the plugin's own pumps under
  the settings dialog while a pairing lands, so what the KPG tab does at that dialog's OK always
  runs after such a save, and the writer's guard against a write inside a save never meets it.
  Read off the code alone, such an OK looked refused there, with the dialog closing as accepted.
  `ModalDialogCloseTests.A_modal_dialog_s_close_is_raised_only_once_a_pump_under_it_has_returned`
  holds the fact over a plain modal form, and
  `TabOkBesideOwnSaveTests.The_tab_s_OK_pressed_inside_a_pairing_s_save_is_made_once_that_save_has_returned`
  the sequence over the real writer and a real database, with the tab on a plain modal form,
  since KeePass's settings dialog cannot be shown outside a running KeePass.
- **A control made visible before its parent has a window gets a window of its own at once**, and
  when the parent's arrives WinForms moves the control in `Controls` to where its window lands,
  straight after the last sibling that already had one. Docking and flow order read `Controls`, so
  they change with nothing in the code having asked: the two lines under the clients list swapped
  places that way. `ClientList.OnLayout` puts its children back before docking reads them.
- **GDI+ answers a font family it does not have with Microsoft Sans Serif**, and says nothing. A
  font asked for by name is checked by name afterwards, which is how `AuthorityPanel.CodeFont`
  settles on Consolas where it is installed and a monospaced family where it is not.
- **`ToolTip` reads a tip right to left whenever the top-level form does**, whatever the control
  under the pointer says, so a tip on a panel pinned left to right is still drawn right to left
  under a right-to-left translation. `Tooltips.Wrapped` marks both ends of every line left to
  right, and `TooltipsTests` pins the flag and the drawing.
- **KeePass compares placeholders without case in .NET Framework's terms, which are not Python's.**
  `OrdinalIgnoreCase` and `char.ToUpperInvariant` leave the Turkish i with no dot, U+0131, and the
  long s, U+017F, as letters of their own, so `{TITLE}` spelled with the first is no placeholder to
  KeePass and a reference searching by it is no reference, while Python's `str.upper` turns both
  into ASCII and would have followed them. A `ü` and a `Ü` are one letter to both. So
  `pykeepassgate.refs` compares ASCII without case and refuses a placeholder that matches a name only
  beyond it, rather than guess at .NET Framework's tables. `ReferenceVectors.json` holds the cases,
  made by KeePass itself.
- **KeePass's modification time is not a version.** `Touch` stamps `DateTime.UtcNow`, which steps
  every 0.5 to 1.5 milliseconds here, so a thousand changes back to back shared their times in
  every pair; a KDBX 4 file keeps whole seconds, so every time moves across a reload; a synchronize
  takes the other copy's strings at an equal time and leaves the time alone; and a move stamps only
  `LocationChanged`. `FINDINGS.md` has the table, `NodeTagsTests` drives the merge and the
  reload, and `spikes/entity-tags` holds the probes.
- **CodeQL takes some comments for suppressions that do not look like one, and ignores some that
  do.** A Python comment that is `noqa` with no codes after a colon suppresses every rule on its
  line, and an `lgtm` at the start of a comment or after a `;` every rule on its line and the next.
  A rule named in another case, a list of two in one bracket, a marker after code on its line, and
  one in a `/* */` over several lines suppress nothing, while spaces inside the brackets are trimmed
  and the keyword is read in any case. Measured against the pinned bundle by
  `tools/suppression_vectors.py`, which `tests/tools/SuppressionVectors.json` records.
- **GitHub refuses a pull request review of more than 80 comments, pending or not, and answers 502
  to a large one it goes on making.** A review of 81 is refused at once as a secondary rate limit,
  with no `retry-after` and nothing made, which is the documented 80 content-generating requests a
  minute with each comment counted as one, and a pending review created with 112 is refused the
  same way. GitHub takes a quarter to a third of a second a comment, and a review it is still
  making after about ten seconds is answered 502 and finished all the same, so a 5xx leaves open
  whether a review landed. Threads added to a pending review one at a time are taken, 92 of them a
  second apart through GraphQL's `addPullRequestReviewThread`, which answers a line outside the
  diff with no thread and no error, and submitting all 113 was answered 502 and done. A user has
  one pending review a pull request. So `tools/suppression_review.py` opens one pending review a
  push, adds the other threads a second apart and submits it once, reading back what a 5xx left;
  `spikes/codeql-suppressions` measured it.
- **GitHub takes a review thread only on a line its own diff shows, and that diff is GitHub's.** A
  renamed file is listed with its old name and only its changed hunks, a rename that changes
  nothing takes no thread on any line, and a name git quotes comes back plain. A file of 25,000 new
  lines refuses every line with 422, "diff is too large", while one of 5,000 takes its lines though
  GitHub's list of the files gives it no diff either. A comment on the whole file is taken where
  no line is, and is a thread the merge waits for like any other. So `tools/suppression_review.py`
  reads what a pull request changes from GitHub's list and puts a note on the whole file where no
  line takes it; `spikes/codeql-suppressions` measured all of it.
- **The workflow's own token may delete a review thread it opened, and may not resolve one.** Under
  the review job's permissions, GraphQL's `resolveReviewThread` answers 200 with a `FORBIDDEN`
  error, "Resource not accessible by integration", and resolves nothing, whether the thread is
  outdated, on a line nothing changed or on a whole file; with `contents: write` added it resolves
  all three. Deleting a thread's only comment, `DELETE /pulls/comments/{id}`, is answered 204 under
  the same permissions, and the thread goes with it. A push that takes a thread's lines away
  leaves it outdated and unresolved, and the ruleset wants every comment resolved. So
  `tools/suppression_review.py` deletes its own threads whose suppression is gone rather than ask
  for a token that may write to the repository; `spikes/codeql-suppressions` measured it.
- **A read on a connection thread misses what KeePass's thread is moving, and cannot tell.** A
  lookup of the last group in its list missed it 20,762 times in two million while the list was
  changed on KeePass's thread, a sweep met a slot a removal had emptied and threw inside
  KeePassLib, and asking `List<T>` for its version caught almost none of it, because the version
  moves after the size. Holding KeePass's thread still for the read, in a turn of its own, missed
  nothing. `KdbxVaultTests.A_read_meets_a_tree_standing_still_while_KeePass_changes_it`, and
  `AclInRealDatabaseTests.A_walk_held_still_finds_a_seal_while_KeePass_moves_the_tree_around_it`
  for the rules.
- **A posted message goes ahead of the operator's input and of every timer.** Windows hands out a
  posted message before input and makes a timer's message only once nothing else is queued, and
  WinForms runs every queued `BeginInvoke` callback in one go. Thirty-two threads each posting a
  turn delivered one of sixty mouse moves in three seconds, and turns that let input through by
  asking first still held a timer off for six hundred milliseconds, which is what KeePass's
  inactivity lock runs on. Started on `Application.Idle`, which comes after all of them, the same
  turns left every timer on time. `UiThreadTests.KeePass_s_timers_keep_their_time_under_a_stream_of_work`.
- **`Application.Idle` is never raised inside `Application.DoEvents`**, and KeePass's save, its
  merges, XML Replace and its export all pump through `DoEvents`, read off its IL. So a turn that
  starts only on Idle never starts inside one of KeePass's own operations, where a posted write was
  delivered and had to be refused. A loop that is not WinForms', a message box's, never raises Idle
  either, which is why a read also starts on a fallback timer and a write does not.
  `UiThreadTests.Work_waits_for_KeePass_s_thread_to_be_idle_and_never_starts_inside_DoEvents`.
- **A native dialog on a thread is a visible window of class `#32770`**, a message box, a task
  dialog or a file dialog alike, and a WinForms form never is. Any thread can find one with
  `EnumThreadWindows` in about twenty microseconds without asking the thread anything, which is
  how a write under one is refused at once rather than after its timeout.
  `UiThreadTests.A_message_box_on_KeePass_s_thread_is_said_before_anything_is_queued`.
- **`dotnet test` with a filter that matches nothing exits 0**, having run nothing, and its trx
  counts nothing. A gate that believes the exit code is green over an empty run, so `build.ps1`
  reads each tier's trx and refuses one in which nothing executed, `Assert-Executed`.
- **Dependabot's NuGet discovery evaluates every project with `DesignTimeBuild=true` and runs
  `ResolveAssemblyReferences`**, with no KeePass anywhere near it (`dependabot-core`'s
  `DependencyDiscovery.props` and `.targets`, read at `650f2836`). So a check that stops a build
  without the pinned KeePass has to stand down there, or every project's discovery fails and
  Dependabot falls back to reading versions out of the XML: `RequireKeePassDevDir` asks
  `DesignTimeBuild` in the plugin's project and in the host tests'. Measured with MSBuild run the
  same way and with real builds, with and without KeePass: only the evaluation passes without it.
- **`File.Delete` and `File.Move` open for backup, so an enabled backup or restore privilege
  passes every ACL with them**, and Git Bash run elevated enables both in every process it starts.
  Making a file asks for no such thing, so in a directory sealed against removing and adding the
  audit set its file aside and then could not make the next file. `PluginFiles.SetAside`, which
  the audit and the plugin's log both roll through, renames through a handle opened for the right
  to delete and no other, which Windows holds to the ACLs either way. A test of an ACL that fails
  only when started from Git Bash is meeting this. `FINDINGS.md` has the measurement, and
  `BackupPrivileges` is for a test that needs the privileges.
- **Windows PowerShell 5.1 passes an argument ending in a backslash so that the backslash escapes
  the closing quote.** `-p:KeePassDevDir=C:\Program Files\KeePass\` reaches `dotnet` as one
  argument that swallows the `--nologo` after it. `Resolve-KeePass` trims a trailing separator for
  that reason, keeping it only on a drive root.
- **`ContinuousIntegrationBuild` maps nothing outside a git checkout.** The SDK builds the `/_/`
  path map from the source roots its git support reads out of `.git`, so in a source download or a
  `git archive` the switch is set and every full path is compiled into the plugin and its symbols.
  `build.ps1 -Task Package` asks git for the top of the repository first and refuses anything else,
  and refuses a tree with uncommitted changes, since the plugin reports HEAD's commit as the one it
  was built from.
- **C# 13 is available, and the packaging is why.** A `.plgx` would be recompiled by KeePass's
  in-box CodeDOM provider, which caps the language at C# 5. This ships a plain DLL and escapes that
  entirely; the probes are conservative only because `Add-Type` compiles them. A feature that needs
  the runtime's help, such as a default interface method, still does not compile for `net48`.
- **NUnit 4.6 needs C# 13, and neither its package nor the compiler names it.** It adds an
  `Action` overload beside every `TestDelegate` one, on `Assert.Throws`, `DoesNotThrow`, `Catch`
  and `That`, and marks the new ones `OverloadResolutionPriority(1)`. A language before 13 ignores
  the attribute, so a lambda matches both and every call is `CS0121`.

### The trap that shaped the design

**Two dialogs take a copy of custom data and write it back, and the second is easier to miss.**

**`GroupForm` takes a copy of a group's `CustomData` when it opens and writes that copy back on OK.**
A value written to the live group therefore **survives Cancel and is destroyed by OK**, silently and
completely.

Two consequences here. The admission record is checked on every connection precisely so that losing
one to a stale snapshot makes the certificate inert rather than invisible and irrevocable. And
**testing any `CustomData` work means pressing OK, not just looking**: make the change, press OK,
reopen the dialog, and only then believe it. Do the same after saving and reloading the file, because
those are two different failures.

**Nothing of the plugin's is on a group or an entry any more**, so the group and entry dialogs'
copies hold nothing of it: a rule is a record of the store, STORE.md §617, and the grant editor
writes into no copy. The hazard stays a fact about KeePass, kept measured by
`SnapshotHazardTests`, and it is the reason for that.

**`DatabaseOperationsForm`, under Tools then Database Maintenance, does the same to
`PwDatabase.CustomData`**, where this plugin's own keys lived until every one of them became an
entry of its store, the standing answers to a renewal last. Worse in two ways than the group
dialog. Its write-back is conditional on the key count differing rather than on anything the
operator did, so a key landing while it is open is destroyed with the Plugin Data tab never
opened. And the copy is written back as the dialog closes, whichever way it is closed: its single
button, which is both the accept and the cancel button, Enter, Escape, the close box and Alt+F4
alike, so there is no way to decline it. Nothing of the plugin's is in that dictionary, so the
hazard that made the plugin refuse to write while the dialog stood open is gone with the custom
data. **Nothing is refused under it, and `GroupDialogs` does not watch it**, which reverses a
refusal of a pairing, a renewal, a certificate given up and a standing answer to a renewal kept
for a reason of their own: its buttons delete history items and deletion records, and a press of
a button can be handled inside a save of the plugin's own, since that save pumps messages.
Measured through the window's own handlers at every point the save pumps
(`MaintenancePressInsideASaveTests`) and with the pointer in a real KeePass: every write landed and
the store stayed whole, and the press that damages, history deleted while a record counts by its
history, damages before any write, refused or not. STORE.md §626.

**A dialog that is adding something is about a group it does not hold**, which a watch keyed on the
node a dialog holds cannot see. Add Entry and the TAN wizard put what they made into their group
only on OK, so that group is empty while they are open and an API removal would pass; Add Group puts
its group into the tree before it opens and takes it back out on Cancel, with whatever was created
in it. So `GroupDialogs` also notes the group each of them will fill or may take away, and the vault
answers `503 busy` to a removal of a group Add Entry or the wizard will fill, and to anything created
in a group whose Add Group dialog is still open. Edit Group holds nothing about what is inside, so
creating under it stays allowed.

Equally load bearing: **KeePass's save reports nothing to its caller.** `MainForm.SaveDatabase` is
`void`, shows its own warnings, and leaves the caller no way to ask whether anything reached the
disk. What it does say is `PwDatabase.Modified`, which a successful save clears, so that is what a
write is believed on. Every write waits for its save on KeePass's thread and reads back what it
wrote, pairing's among them rather than pairing's alone as this once said, and it waits for a turn
from the one queue on that thread, with a bounded wait, never `Invoke`, which has none. `DESIGN.md`
§119 says why that wait is safe.

**`Modified` alone turned out to be too generous, and a write is now believed on two things.**
KeePass clears the flag from what it did in memory, so a save that wrote the file and then failed
its own verification, or never reached the disk at all, still reads as done. So the file is hashed
back against `PwDatabase.HashOfLastIO` after a landed write, and a disagreement answers
`500 not verified`, which is deliberately not `500 not saved`: the second has been taken back out,
so a retry duplicates nothing, while the first has not, because nothing knows whether the file holds
the change. The same asymmetry decides the null case: `Asking` lets an unreadable file through
because the next save is about to put it back, and both of these refuse it, since a commit that got
as far as deleting the old file is exactly the unreadable case.

## Build and toolchain

**`build.ps1` is the entry point.** It is also the gate, and CI runs the same script on every pull
request and on every push to `master`, because there is one definition of clean and it is in that
file.

```powershell
.\build.ps1                # prose, the client, the build, and every test that does not need KeePass
.\build.ps1 -Task Lint     # markdownlint, cspell and the suppression comments, on their own
.\build.ps1 -Task Client   # the Python on its own, PyKeePassGate and the tools: ruff, mypy, pytest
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
get a line for each batch, since a run takes as long as its longest job, and `TESTING.md` explains
the batches. The jobs are never written there and neither is where they run, but for the job
`coverage floor`, which has to wait for the tiers' reports, so what changes in that file is the
commit each action is pinned to, as its header explains.

**Every commit of a branch can be gated on its own in CI too.** `.github/workflows/per-commit.yml`
runs the default `.\build.ps1` at each commit after a base, a job for each commit and all at once,
started by hand alone, with `gh workflow run per-commit.yml --ref <branch>`. It is not a required
check, and its last job is `every commit passed` rather than `gate passed`, so that no ruleset
takes it for the gate, which runs the end to end tier too.

**The fast half can also run at a commit.** `.pre-commit-config.yaml` holds the client's style and
types, the spelling and the markdown rules, run on what is being committed, and nothing installs
it: `uv run pre-commit install` does, once per clone. It is not the gate, and `TESTING.md` says
what it leaves to `build.ps1`.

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
itself; the reverse does not load. The directory reaches the fixtures in
`KPG_RUN_IN_KEEPASS_DIR`, and `build.ps1` refuses the parameter with any other task.
`TESTING.md` has the rest.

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
being merged would have held every one of them. **A release tag requires it too**: the tag ruleset
`release gate` refuses a `v` tag on a commit without GitHub Actions' `gate passed`, before the tag
exists and with nobody allowed past it, since `master` holding a commit is not the gate having
passed on it. `RELEASING.md` lists it among the settings a release needs.

**Pins move in pull requests of their own, proposed rather than noticed.** `.github/dependabot.yml`
opens one grouped pull request a week for each kind: the actions' commits, `uv.lock`, the prose
tools, the plugin's libraries and the commit the pre-commit hooks are pinned to, never a library's
next major version and never a floor in `pyproject.toml`, and each a week after its release. Only
the prose tools and a minor or patch version of the actions merge themselves, through
`dependabot-auto-merge.yml`, since a green gate shows that an update breaks nothing and not that it
is what it claims to be; the libraries, the lock and the hooks wait for a person, and so does an
action only the release's publishing jobs run, since a rehearsal is the first run it gets and a
person runs that. **Every head is judged on its own**, since auto-merge stays on through a push by
anybody with write access, Dependabot included: each run switches it off first, and only a head
that qualifies switches it back on. **And with a GitHub App's token**, since GitHub merges as
whoever switched auto-merge on and a push made with the workflow's own token starts no workflow,
so a merge switched on with it would reach `master` with no gate and no CodeQL run there; without
the app's two secrets, which `RELEASING.md` lists, nothing merges itself. A security update, which
GitHub opens as soon as an advisory is out under two settings `RELEASING.md` lists, waits for a
person as well. KeePass is
pinned where no such service reads, so `keepass-watch.yml` opens an issue when it releases a newer
version, and moving that pin stays a person's job, since `tools/KeePass.ps1` refuses a version
until its hash is written down, and the person writing it checks the new archive's signature by
hand first.

**CodeQL reads what the gate does not.** `codeql.yml` analyzes the C#, the Python and the workflows
on every pull request, every push to `master` and once a week, with what
`.github/codeql/codeql-config.yml` names: the `security-and-quality` queries and each language's
alert-suppression query, with no rule left out. The C# is compiled
by `build.ps1 -Task Build` against the pinned KeePass, because CodeQL analyzes a compiled language
from what the compiler sees, and without the build every call into KeePass resolves to nothing. The
CodeQL is the one the pinned action ships, `tools: linked`, so a new version arrives in Dependabot's
pull request rather than on a day nothing changed. **A pull request's own upload reports only what
its lines introduce**, and code scanning ignores the mark CodeQL puts on a suppressed finding, so
each analysis is kept as CodeQL wrote it and judged by the job `code scanning passed`, which
`tools/code_scanning.py` does the work of: it uploads a pull request's findings without the ones
the code suppresses and everything else as it is, and fails on any finding nothing suppresses,
anywhere in the code. **And no suppression merges unseen**: `tools/suppression_review.py` opens a
review thread on every suppression a pull request adds, changes or removes, which the merge waits
for, and deletes its own thread again once that suppression is no longer in the pull request,
unless somebody answered in it or resolved it. It keeps one comment on the pull request listing
what it suppresses anew and what it changes, and counting the rest by rule, and warns about a
suppression under which CodeQL found nothing and a finding CodeQL suppressed that no comment
accounts for. It fails only when it cannot write to the pull request, which is what a fork's pull
request is given. **And the Security tab lists every suppression**: on `master` and the weekly run,
`tools/dismissals.py` dismisses the alert of each finding the code suppresses, with the comment's
reason, and opens again every one it dismissed that the code no longer suppresses, since GitHub
leaves an alert dismissed after its finding is gone. **And the ruleset holds a merge to all of it**:
it requires `code scanning passed`, every conversation resolved, and no new CodeQL alert at any
severity, the last because the CodeQL check succeeds with a new warning and only the ruleset's
threshold stops one, as `spikes/codeql-suppressions` measured. The PowerShell is left out, because
CodeQL reads none.

## Testing

[`TESTING.md`](TESTING.md) is the full account. In short: unit tests that never load KeePass, host
tests that drive the real KeePass types in process, and an end to end tier under the `Live` category
that starts a throwaway KeePass and types into it.

**Never test against the author's real database.** The end to end tier builds its own KeePass and its
own KDBX4 under `%ProgramData%\KeePassGateLive`, creating the database with KeePassLib, which is already
referenced. For ad hoc work `pykeepass` (ephemerally, via `uv run --no-project --with pykeepass`) is
equally fine. Keep any driver scripts in the session scratchpad; a `.kdbx` must never be committed,
and `-pw:` puts the password in the process list, so it is only ever acceptable for a dummy.

## Conventions

**The rules that hold on every branch are in [`CONVENTIONS.md`](CONVENTIONS.md)**: secrecy, branch
layout, prose and commits. What follows is what this branch adds, because each of these depends on
the tools this branch carries.

- **Python is checked the way the C# is.** `ruff`, `mypy --strict` and `pytest` with a coverage
  floor, all configured in the root `pyproject.toml`, all run by `build.ps1 -Task Client`, which
  `Test` runs. `uv` owns the environment and `uv.lock` is committed, so every machine gets the same
  versions. The tools written in Python are held to the same checks and the same floor, with their
  tests in `tests/tools`, and imported by those as the scripts they are.

  **The lock pins what builds the client as well**, in a `build` group that nothing installs:
  every workflow's setup-uv installs the uv it holds, through `version-file: uv.lock`, and
  `build.ps1` and `release.yml` hold `uv build` to its hatchling by hash, so a release is built
  with what the gate built with rather than with whatever was newest that day. Dependabot moves
  both with the rest of the lock, `uv` included, each a week after its release. A machine of
  somebody's own keeps its own uv, because nothing sets `required-version`.

  **`ruff check` is the gate and `ruff format` is not**, which is a decision rather than an
  omission: most of the Python files have never been through the formatter, and running it would
  rewrite them. What is enforced is what a formatter cannot decide, and `pycodestyle` is in the
  selected rules, so a line too long or a space in the wrong place still fails. What is left to the
  author is where a line breaks, which is a judgment this project spends deliberately, including
  inside the fenced examples in `docs/`, where the formatter would take the alignment out of a block
  written to be read. Adopting it means reformatting everything in one commit that changes nothing
  else, not letting it arrive a file at a time under other work.
- **Docs stay with code.** A behavior or architecture change updates the design documents in the
  same pass, and reversals are recorded rather than edited away.
- **A CodeQL finding is fixed, or suppressed where it is, with the reason.** The one spelling is a
  comment of its own directly above the line the finding is on: `// codeql[cs/rule-id] why` in C#,
  `# codeql[py/rule-id] why` in Python, with a marker for each rule when two are found on one line,
  `// codeql[cs/one] codeql[cs/two] why`. `build.ps1 -Task Lint` refuses every other: a list in
  one bracket, a rule in another case, a marker after code, above a blank line or above another
  comment, all of which suppress nothing, and `lgtm` in every form and a Python `noqa` without
  codes, which suppress more than they look like. `tools/suppressions.py` decides that as CodeQL
  does: it finds the comments with tree-sitter's grammar of each language and applies CodeQL's own
  patterns to them, and `tests/tools/SuppressionVectors.json` holds it to what the pinned CodeQL
  made of 47 cases. **tree-sitter was chosen over each language's own parser**, Roslyn and
  `tokenize`, once both had been built: they found the same comments in every file of the
  repository and agreed with CodeQL on every vector, and this one is a third of the size, needs no
  build, and reads every branch of an `#if`, which covers whatever CodeQL reads across the two
  configurations it builds. A file holding a marker that does not parse cleanly is refused, so a
  grammar older than the code fails loudly rather than being read with a guess.
- **A call into Windows goes through one class on each side**: `Ui/NativeMethods` in the plugin and
  `Shared/TestNativeMethods` in the tests, built alike. The methods every caller uses come first,
  and below them a private class for each DLL holds its declarations, each called once, by the
  method of its name. CodeQL reports every declaration of unmanaged code and every call to one, and
  nothing managed does what these do, so both are suppressed there with the reason, and nowhere
  else. A new call into Windows is a new pair of them in that file. The tests' class has a name of
  its own because the plugin's is visible to the tests, and a test importing the plugin's
  `KeePassGate.Ui` would find two classes of one name.
- **A path is joined with `Paths.Join`, never `Path.Combine`**, which starts again at any rooted
  part after the first and drops what came before it, silently. The helper refuses that part, and
  one climbing out with `..`, and is the plugin's and the tests' alike; CodeQL reports every call
  to `Path.Combine`, which is what keeps it so.
- **American English is checked, not only asked for.** cspell's own `en_US` dictionary accepts the
  British doubled L, the past tense of cancel or dial spelled with two, and its language
  dictionaries accept a British spelling or two in code, so `cspell.yaml` refuses about 250 British
  spellings by name, in `flagWords`. A name that is somebody else's keeps its own spelling behind a
  `cspell:ignore` where it is quoted.
- **The version is written once, as `Version` in `Directory.Build.props`.** The build stamps the
  plugin with it and writes it into the routing document's `info.version` as it embeds that,
  hatchling reads it from there for the client's package, and the client's `__version__` comes
  from the installed metadata. **The document holds a placeholder rather than a version**, and
  the build fails on a document without it. This reverses a version written in it by hand and
  held to the number by a test on each side, which made every patch change a file under
  `src/KeePassGate`, so that every patch released the plugin. Moving the version is that one
  line; `CONVENTIONS.md` has when, and `CHANGELOG.md` what moved.
  A minor version releases both halves and a patch only the half it fixes, so a patch number may
  exist on one side only. Which number a change moves, and which client works with which gate,
  is the API's contract, `API.md` §411, and the client refuses a gate it does not work with.

## Security posture

This plugin guards every secret the author has, and it runs inside the KeePass UI process, so a bug
here can hang or crash the password manager.

- **Fail closed, always.** A malformed marker, an unknown subject, an unparseable claim, a missing
  record: all deny. There is no permissive default anywhere.
- **The threat model includes the caller.** AI agents are intended consumers and can be
  prompt-injected, so the ACL is not defending against a hostile network, it is defending against a
  legitimate client asking for more than it should.
- **Local code execution as the user is conceded**, throughout. Do not add a control that only
  defends against it, and do not claim one does.
- **Where a URL leads is not checked, deliberately, and through it a client reaches past the ACL.**
  What KeePass would evaluate in a URL is refused as in any text, §146, but KeePass's Open URL
  starts whatever Windows has for an address, which no refusal written here kept up with. So until
  one checker can judge a URL with the gate's context and KeePass's, a URL is stored wherever it
  leads and `docs/access-control.md` warns the operator. Do not add a refusal for one more kind of
  address, and do not claim that the address is checked. DESIGN.md §140 has the argument.

## Where to start

**Start with [`docs/`](docs/README.md) if the question is what this does**, and with the documents
listed under "Read these before proposing anything" if the question is why it does it that way. A
change goes in as a pull request into `master`, one topic to each, as
[`CONVENTIONS.md`](CONVENTIONS.md) sets out. **For the rules**, [`STORE.md`](STORE.md) §617 is the
contract, §629 the write a group's or an entry's dialog makes at OK and §657 the grant editor;
[`docs/access-control.md`](docs/access-control.md) is what an operator is told of them, and
`STORE.md` §644 what is still owed a run: rules changed apart over synchronized copies beyond
the histories that ran, the rest of the drive in a real KeePass, and the pictures of the tab.

## What each part settled

Why each part is shaped as it is, by subject, for whoever is about to change that part.

### Storage, and the dialogs that copy it

**The storage decision survived the thing most likely to invalidate it.** The `GroupForm` snapshot
hazard is real and now measured rather than remembered: `SnapshotHazardTests` reads the mechanism off
the real KeePass and reproduces the behavior with KeePass's own types. What it established, and what
pairing built on: the settings dialog the KPG tab lives on carries **no** snapshot of custom data, so
those buttons are safe from their own dialog, and anything written while a **group** dialog is open
is destroyed by its OK.

**That dialog does hold one other copy**, and it is the recycle bin choice rather than custom data.
A bin made underneath it is undone by its OK, so a removal that would make the first bin is refused
while it is open. `GroupDialogs` therefore watches the settings dialog beside the group and entry
dialogs, and more besides, which `DESIGN.md` §124 lists with what each refuses: KeePass's attachment
editor among them, which holds no node and writes an attachment back onto the entry it came from as
it closes. A KeePass that lacks any of them starts no watch, so every write and every pairing is
refused and the log names what is missing. It keeps no count of the dialogs that are open: a count
gated the profile purge, a button on that very dialog, was kept for the tests when the purge went,
and went too, since nothing in the plugin read it.

### Profiles

**The profile list is the database's own names.** `GrantSheet.Available` is what the profile
picker offers, being `ProfileNames` less every profile already on the table, **explicit and
inherited alike**, because a profile is one row however it got there and narrowing an inherited
one is done on the row that is already there.

**And the list decides what a client holds.** A client is given the profiles its record holds less
every name not on the list, read with the record in its hold on every request, so removing a
profile touches the list and nothing else: a rule still naming it grants nothing and the grant
editor strikes it through, and adding the name back restores every rule and every client holding
it, which the Profiles page and the approval dialog both state before it happens. This reverses a
purge that took a removed name out of every rule, revisions included, and still lost to a stale
copy merged in; see DESIGN.md §139. **The names are records of the plugin's store**, an addition
and a removal for each name, which a merge carries apart, STORE.md §616: a record of a name that
will not read stops the store as any record of it does, and every client is answered `stopped`.
This reverses an unreadable list read as an empty list, which left every client admitted and
reaching nothing, with the Profiles page showing it as damaged and writing over it only when the
operator replaced it there. A name needs the authority first, since its record is written under
the store key, and the list keeps no ceiling. Where nothing is written into the store in the
session, the Profiles page offers neither the row that adds a name nor an X, as the clients page
offers no X, and neither under a store that is split or outdated, where the clients page lists
nobody, STORE.md §636.

### The grant editor

**The editor is what makes a grant possible at all.** KeePass's own group and entry dialogs offer
no way to set a rule, so without the editor no rule could be made and the model would be inert.
**A press writes nothing**: the tab is a buffer, and the dialog's OK writes it into the plugin's
store as the dialog closes, "The grant editor is a buffer" above. So OK and Cancel on the dialog
do what the two words promise. **A rule cannot be written before the database has an
authority**, since a rule is a record under the store key that creating the authority writes.

The tab is captioned `KPG` with the plugin's icon, and not "Access control", because another plugin
may well put an access control page on the same dialogs and two pages with one name governing
different clients is a trap. Neither column on the table is typed into: a mask spelled by hand is a
rule nobody meant, and a profile spelled by hand is a rule for a name that may not exist, which
grants nobody anything and reads exactly like a rule that works. Both are chosen from a list, and
choosing a profile opens the rule picker straight after it, because a profile with no rule grants
nothing and nobody opened the list to say that. `F2` and `Alt+Down` are the keyboard's way into
either picker, and while a picker is open `Enter` and `Escape` belong to it, which is what
`DialogKeys.Suspend` takes away from the dialog's own OK and Cancel: without that, choosing a verb
presses OK on the group dialog and closes it with the rule half made.

**The profile picker holds any number of names**, since the list keeps no ceiling, STORE.md §616.
It shows at most `GrantTab.MostProfileRows` rows, 20, and fewer where the working area of the
table's screen holds fewer, a whole number of rows less a row for the drop-down's edges, and
scrolls down past them with a scroll bar, its width the list's own and the scroll bar's beside
it, so nothing scrolls across and no name is cut. A list whose names all fit is left to the host
exactly as before. The focus stays on the table while a drop-down is open, so every key is
offered to the picker and none reaches its list: the picker moves the choice itself, Up and Down
a row, Page Up and Page Down a page less a row, Home and End to either end, a letter or a digit
to the next name it starts, and the row chosen is scrolled into view. The wheel scrolls the list.
`GrantPickerTests` measures it on a shown window with a hundred names, opening downward and
upward.

A rule is a `CRUSDLAP` mask in a monospaced column rather than a row of check boxes, so two rules
differ in the place the eye is already looking. Inherited rules are shown among the local ones in
gray, because a table listing only what this node grants reports nothing for
an entry that a group above already opens wide. **A third state was missing and is now drawn**: a
seal does not take away what a group above grants, it stops it arriving, so an inherited row the
seal refuses keeps its place and carries a line through the mask. Gray was already spent saying the
rule comes from elsewhere, which stays true either way, and the mask is where the eye already is.
Its tooltip is replaced rather than extended, because the inherited one offers to replace a rule
that arrives, and on that row nothing arrives: naming the profile is what lets the grant through
again.

**A state has a column of its own, and a tooltip for each word.** The table is Profile,
Permissions, State and the X. A State cell holds a word and never a name, the first that holds of
No profile, Missing, Unreadable, Unmerged, Removed, At most, Refused and Inherited, and the tooltip
of the cell explains the word to an operator meeting it for the first time: what happened, what
the gate does for the profile at the node in that state, and what a press does; the same text is
the cell's accessible description, and none of it is printed under the table. Missing, a version
whose record is gone, and Unreadable, a version whose text will not read, are two states of the
sheet, so the panel draws the word of each and never tells them apart by a text. A state joined
to a name in a single text was the alternative, and a reader could not then tell the name from
the state. A sentence of the tab names no profile and no client, which a cell may, and names the
noun where a pronoun would stand. A row or a box that a press changed is told by a line of its
tooltip and by its accessible text, never by a color alone.

**The rows the store adds.** A rule changed apart in copies shows a row for each version, bound
together, each with an X that removes that version and no list of rules: no single press there
grants more than some version held. A profile that the node cuts shows its inherited row and an
At most row under it, and the X on the At most row settles it in a single press. A rule Missing or
Unreadable shows as granting nothing, and a rule chosen there settles it. Every row but an inherited row has an
X, and the last version that reads beside a lost version has none, since no press is offered
that OK could not write. The X takes the rule off, also under a box that refuses; a rule the X
removed shows, until the dialog closes, as the inherited row in its place, marked as changed.
The check box shows a
mixed mark, counted as ticked, where copies set it apart, and a press only ticks or clears it.
`GrantMarks` draws what binds and marks those rows: a bracket before the names of a group's
rows, a light red behind them and behind a box in the mixed mark, in bold the letters in which
the masks of a group differ, and a light yellow behind every row and box that a press changed
and OK writes. Each tells nothing that a word of the State column, a tooltip and an accessible
text do not tell as well, and under a high contrast setting no fixed color is drawn.

**Every text above the table takes at most two lines**, the reasons for which the tab takes no
change among them, because in the group dialog every line above the table is a row less:
`GrantTabFitsTests` counts the lines in the real dialogs at each scaling. For the same reason a
reason stands in place of the line at the top rather than under it, and so does the notice of a
database that names no profile, over a table on which no profile can be chosen.

**The editor used to take care never to write the same rules in other words**, and that care is
gone with its reason. While a rule was a key of the node's custom data, the entry dialog compared
the entry it handed back with the entry it was given, so a rule respelled by a byte was a changed
entry, with a revision in its history and the database marked modified, for having been looked
at. A rule is no part of its node now: a change of rules alone gives an entry no revision, and a
row or a box brought back to what the store holds writes nothing. The Discard button for rules
that would not read went the same way, since a rule that will not read is no state of a node:
a version lost or out of form refuses its own row, and a damaged record stops the store.

### Authorization

The intersection is structural: the profiles handed to the resolver are those the admission record
carries, less any the database's list no longer names, so the rules can only ever answer about what
the operator approved when the client was admitted, at pairing or at a renewal, and has not taken
away since, and there is no place where the two halves could be compared wrongly. The **router**
asks, before the body is checked and before any handler runs, because a handler could forget to. A
node that may not be reached and a node that is not there answer the same 404, and the audit is
where the operator is told which it was.

**A request is decided at the moment it is served**, the operator's ruling of 2026-11-10. A request
that changes nothing is held once: inside one hold of KeePass's thread the caller's record and the
list of profiles are read again, the node is found, the rules are asked and the handler reads and
makes its answer, which goes out once the hold has ended, and a hold that could not be taken or did
not last answers `503 busy`. No rule is asked about such a request before its hold. A change is
asked on arrival, in a single hold that finds its node and asks the rules, both sides of a
removal among them, where the answer can only refuse, and again inside its own turn on KeePass's
thread, where the vault asks the router's question, left as a `DecidedInside` and passed in a
`VaultAsking`, of the node it finds before anything else about that node is answered. A caller the
database stopped admitting while its request waited is answered there as its next request would be:
`401 unpaired` with the refused certificate's line, or the `503` of a database that locked or came
to hold two authorities. `DESIGN.md` §119 has the argument and what a hold costs.

**What is made of an entry's values is made after the hold.** No write is refused for an entry's
size, so reading an entry's values and digesting them into its tag grow with whatever a client
wrote. A read of an entry takes the caller's `VaultEntryView` inside the hold, which keeps the
`ProtectedString` and `ProtectedBinary` objects the entry held and reads none, and leaves the
rest to `ServedAfter`, run by `DecidedContext.Deliver` on the connection's thread: the tag, the
condition asked of it and the handing over of what writes the answer. The values are read later
still, by the transport as it writes the answer, `DESIGN.md` §143. KeePass replaces those
objects and changes neither in place, and both can be read from a second thread, which
`KeePassContractTests` pins, so the answer is of the entry as it stood when the rules were asked.
**Nothing left for after the hold may read the database**: no lookup, no walk of the rules, no
node's name. The line for a value a view withholds is composed inside the hold, by
`ProtectedWithheld`, and what that hands back adds the line where the answer is served, so a
read refused by its condition writes none. A change takes its tags inside its
own turn, where the comparison and the change are one step. **A value enters a tag by a digest
kept against its `ProtectedString`**, `NodeTags.DigestOf`, taken once for as long as KeePass
keeps the object, as an attachment's is kept against its `ProtectedBinary`: KeePass replaces
the object when a value changes and never changes it in place, `KeePassContractTests`, so a
synchronize, a lock or an edit needs nothing told. The digest of a value KeePass holds
encrypted, by the string's own flag, is kept inside a `ProtectedBinary` and handed out as a
copy the tag overwrites; nothing bounds or evicts the digests, which live as long as their
objects. An attachment's digest is kept and handed out the same way, encrypted where its
`ProtectedBinary` is protected. `NodeTags.Of` refuses a string in sight that carries no digest
and never reads the value in its place. Whether a digest was already kept shows in a tag's
timing for a long
value, after anything that makes KeePass put the value in another object, accepted on the
operator's ruling of 2026-11-14 over a digest kept for each client, `DESIGN.md` §136. Do not
re-propose a size threshold for which values
get a digest, an upper bound on them, or a cache for each client without new evidence. **A
view's strings and attachments are made after the
hold too, and a listing is written after it.** `KdbxVault.Seen` copies the lists the entry keeps
them in, which KeePass changes in place, and the database's settings for which names it
protects, and hands `VaultEntryView` what makes the view's lists of those when first asked;
whether each string is protected is several comparisons by the culture's collation, and no
write bounds how many strings an entry holds. So no handler of a read asks a view for its
`Fields`, its `Attachments` or a name in them inside the hold: `HeldReadTests` counts it. A
listing decides inside the hold which entries and which titles a caller is shown and hands
`Listed` what writes it, run by `Later`. `Withholding` composes both forms of a withheld
value's line inside the hold, for any sight that could withhold, since which strings are
withheld is known once they are made.

**A request has one decision line, written once KeePass's thread is free.** `AccessCheck` composes
a line where it decides and keeps it in a `DecisionLines`, the answer inside a change's turn in
place of the router's, and the router writes what was kept on the caller's own connection, so the
audit's pacing is never paid for on KeePass's thread, and each line goes to the audit's own writer
once its turn has come, so its file is paid for by no answer while the writer keeps up. Past the
writer's bound of a thousand lines waiting, a line waits for room, its answer with it, and so does
the turn an absent field name is charged, so the two stay answered alike. A line carries the moment
of its decision, so lines can stand in the file out of the order of their times.
**Each client's lines are paced**, by `DecisionPace`: a
thousand at once and ten a second after that, per client key, so a renewal keeps the allowance the
client has spent, and a decision past that waits on the caller's own connection rather than being
dropped or refused, because the file rolls by size and a client that could fill it quickly could
push its own earlier lines out of it. `DESIGN.md` §120 has the argument.

### Verbs

A rule holds **six verbs and two switches**, which is `CRUSDLAP` and is the order they are
declared, written and shown in. The verbs are create, read, update, strip, delete and list, and
`list` sits below `read` because knowing an entry exists is not knowing what is in it. Removal is
two verbs rather than one: `strip` is may remove the parts inside a node, `delete` is removals are
allowed here, and removing a node asks for `delete` from the group it leaves and from itself.

**A switch is not a verb**, and getting that wrong is the mistake worth naming: `attachments` does
not mean "may read attachments" and `protected` does not mean "may read passwords". Each means "and
those too", for whichever verbs the same rule grants. `.R...LA.` is read and list over entries and
over the attachments inside them, and `.R...L.P` is read and list with the protected values in them.
A rule holding switches and no verb grants nothing. **Neither switch is asked about for a removal**,
because removing shows nobody anything and a rule that may remove an entry already takes everything
in it, so `...S....` strips an attachment and a protected field alike. The routing table says
separately, as `x-kpg-attachments`, whether an operation reaches that far, and declaring the switch
as a verb stops the plugin loading, because no operation does attachments.

A grant is a **set** rather than a rung on a ladder, so `create` without `read` is expressible, which
is what an append-only agent wants.

`x-kpg-verb` is read out of the document as an `AclVerb`, and an operation that declares none stops
the plugin loading. It stays in the document rather than becoming an attribute in code so that the
two cannot disagree, and `none` is a decision written down rather than a field left absent: the
status route and the caller's identity read nothing a rule is about, a client's revocation of itself
touches no node a rule is about, and pairing and renewal are authorized by a person reading a dialog
rather than by a grant, because a client that is pairing holds no profiles yet. `any` is the one
value no rule can hold: the two routes asking what a client may do at a node declare it, and the
router answers it profile by profile, every verb and switch through the resolver's own walk,
refusing it as an absent node unless some profile is granted a verb there. One mask per profile,
because a switch belongs to its rule and a union across profiles would claim combinations the gate
refuses.

### The router

**Four things about the router that are decisions rather than details.** A caller with no
certificate is refused the same way everywhere, so an undeclared path and one it may not use answer
alike and only an admitted client is told which it was. That is about the *refusal*, not about
whether a route exists: the routes are declared in a document that ships inside the plugin, so a
`405` for a declared path asked for with the wrong method says no more than reading that document
says, and `GET /pair/hello` answers exactly that. A `405` is about the path and never the query:
a query name nothing on the path declares makes an undeclared target, answered as one whichever
method asked, and so does a body sent where none is declared. An operation may carry a guard for a
precondition the document cannot state, which is how pairing keeps its routes to connections that
arrived on an invitation, and a guard runs **before** the body is checked so that nothing is
reported about a body on a route the caller may not reach. **And the reverse of that guard is the
router's**: a connection that arrived on an invitation reaches the pairing routes and nothing else,
which `PAIRING.md` §302 has always said and nothing enforced. A client the database already admits
can hold an invitation too, and its certificate was judged on the pairing path the way it is judged
anywhere, so it reached every ordinary route there. That grants it nothing extra, since the same
certificate reaches the same routes on its own name, and it did buy the pairing budget on a
connection with no person in it. And `PairingHandler` is two operations now rather than one
dispatcher: which path is which is the document's answer.

### The writer, the dialog watch and the lock

`DatabaseWriter` is the single writer, and the only place a request writes to a database.
`GroupDialogs` watches for the dialog that would take a write back, tracking specific `GroupForm`
instances rather than counting windows, because the question is per node and a count cannot answer
it, and because a count would also depend on what this plugin's own dialogs register with
`GlobalWindowManager`. **It refuses while it is not watching**, which is a different answer from
seeing nothing open and is the fail-closed direction on the one guard this design rests on.
`LockWatch` drives both lock transitions against seams rather than KeePass, and
`OpenDatabaseTargets` is where a database becomes a `LockedTarget` and back. `JsonBody` reads
request bodies strictly, as one object of strings and arrays of strings with a map only where the
schema declares a map, and what a route allows within that is `BodyCheck`'s to decide, against
the schema the routing document declares.

### Connection budgets

**A pairing connection is measured against `GateOptions.PairingBudget` rather than `Budget`.** The
ordinary budget is what stops a peer holding a thread by feeding it slowly, and phase 4 exceeds it
on purpose, because it is blocked on a person. Closing the socket there cancels nothing: the
invitation is still spent and the record still saved, and only the answer is lost.

**The ordinary budget ends with the request, and only pairing's and renewal's are a sum.** A
connection's deadline is dropped once the whole request is off the wire, because that is where the
peer stops being able to make the connection take longer: what is left is this plugin's own write
and save. Pairing keeps its deadline until its write, and that asymmetry is the argument rather
than an exception to it, since what a pairing waits for ahead of its write is a list of waits
somebody wrote down: the screen, because one pairing at a time is put to the operator and a second
waits as long again just to get in front of them, then the dialog and the grace on it, then the
settling of a busy KeePass. `PairingBudget` is what those are added up against, and a pairing
whose write finds its approval stale takes the deadline up again, to the same end, for the dialog
it puts up again. **A dialog that
comes up late is given only what is left of it**, once what follows the dialog up to the save is
set aside, the writer's lock and turn included so that a client waiting the same six minutes is
still waiting when the save begins, and is not shown at all with under thirty seconds left: that
reverses giving every dialog its whole two minutes, which took the worst case past the budget,
`DESIGN.md` §119. `GateOptionsTests` pins the floor against the waits. A renewal waits for the
same things on the same screen, so the listener gives it the same deadline once it has read which
request arrived, and its dialog is shortened the same way.

**And both drop it at their write**, through `ConnectionDeadline`, which the handler calls just
before handing the record to the writer. The write is a save like any other, and the invitation is
spent inside it, so a deadline kept through it closed the socket over a record that landed. It was
kept through it until that was found, on the ground that the write's timeouts made it part of the
sum, which they do not, for the reason below.

**And it starts again for the answer.** Once the handler has decided, a disarmed connection's
answer is written under the ordinary budget counted afresh, `GateListener.Deadline.Writing`,
because how fast it is read is the peer's doing again, and the socket's send timeout bounds one
TLS record rather than an answer. For an answer written as it is sent that span holds the
plugin's reading of the values as well, so what the deadline cuts short there is the answer to a
read and never a change, `DESIGN.md` §143.

**This used to claim a floor for both**, `DatabaseWriter.LockTimeout + DatabaseWriter.WriteTimeout`,
and it was wrong: `WriteTimeout` bounds the wait for the marshaled call to *start*, and a call that
has started is waited out with no clock on it. No sum of this plugin's timeouts bounds a save, which
is a whole-database write of whatever size the database is on whatever storage it sits on: 201 MiB
of attachments measured 80.6 seconds here, and a heavy KDF adds eight seconds a save. What the
deadline destroyed was never the peer's grip on the thread but the answer to a write that landed
anyway, leaving an agent to retry and make a second entry under an identifier it never saw. The test
that pinned the floor is gone rather than rewritten, because what it asserted was a relation between
two constants that bounded nothing; `GateListenerTests.A_write_that_outlasts_the_budget_is_still_answered`
replaced it, over a real socket. See DESIGN.md §119.

### Admission records

**What about records cost time to learn.** They are read from the live database on every
connection, and again inside the hold a request is read in or the turn it changes in, and never
cached, so a record that lands takes effect with nothing having to be reloaded or told: the KPG
tab's clients page lists every admitted client with the certificates it holds as a group of rows,
names in red the rows whose renewals stand refused and lifts that answer from the row's menu,
takes a single certificate away from that menu, and revokes a client from the X on its first
row, and from then on that client is refused, a request of its own that was already waiting
included. **Landing is what waits now**, as the settings tab's entry under "Things that are
already decided" has it: the rows go at once, the revocation or the certificate taken away
lands when the dialog is accepted, and the file changes when the database is saved. Until then
the certificates still work. The press itself goes into the dialog's buffer, so whether it
reached the database is written in the log when the dialog is accepted, not on the page. And a
record written into the `.kdbx` file underneath a running KeePass is invisible to it and will
be overwritten by its next save: KeePass serves the database it holds in memory, which is why
pairing writes through the plugin rather than through the file. **And no record goes for its
age.** The admission of an expired certificate admits nobody and stays, listed
as expired, until its certificate is taken away, its client revoked or its authority retired,
STORE.md §643, which reverses the records of expired certificates going with the plugin's next
write of its own. What a write deletes is the admissions a decision refuses, STORE.md §627.

### The transport

**One thing to know before touching the transport.** An `EphemeralKeySet` certificate signs happily
and SChannel will not do TLS with it in either direction. That is why `Org.BouncyCastle.Tls`
terminates the transport, so that every key the plugin loads can stay off the disk.
`HostCertificateHandshakeTests` pins both halves, including the SChannel refusal, over handshakes it
makes for itself: it records why the transport is not `SslStream`, and does not watch the
listener's. A tidy-up back to `SslStream` that kept the key ephemeral fails loudly, in
`GateListenerTests`; a tidy-up that gave the key a file so that SChannel would serve with it would
serve, and write the host key to somebody's profile at every connection, which only
`OpenDatabaseTargetsTests` would notice, in the host tier, watching the key directories around the
listener's own handshake. That no key of the plugin's own is handed to Windows at all is a later
decision with another reason: the issuer moved to Bouncy Castle because Mono has no ECDSA and no
`CertificateRequest` a .NET Framework build can reach, `CA.md` §203 and its row in §221.

### Dependencies

**A dependency ships beside the plugin, and so does everything it drags in.** `build.ps1 -Task
Deploy` copies every DLL from the build output into `plugins\KeePassGate`, because KeePass loads
plugins with `Assembly.LoadFrom`, which probes the plugin's own directory rather than KeePass's.
**A directory of its own, not `plugins` itself**: KeePass finds a plugin anywhere under `plugins`,
and a flat install shares every dependency by file name with every other plugin installed flat.
Only KeePass has a binding redirect, so one `Newtonsoft.Json.dll` cannot serve two plugins built
against different major versions, and whichever was there first stops binding.
**And a directory of its own keeps file names apart and nothing more.** The runtime binds a
reference to an assembly of the same identity already loaded, from whichever directory it came,
and every Bouncy Castle 2.x is `2.0.0.0`, so a copy another plugin loaded first is the one this
plugin is given, measured with a copy loaded from a second directory. So as it starts the plugin
compares the file version of the Bouncy Castle it was given with the one beside it, and refuses to
start, naming both, when the one it was given is older.
**The whole closure, not the direct references**: copying what the plugin names was enough while its
one dependency had none of its own, and stopped being enough the moment one did. A plugin missing a
transitive dependency failed to load with nothing in the log to say why, which is what 34 of the 35
end to end tests said the first time. It still fails to load, and now names what is missing in its
log, which has a file by default, and in KeePass's warning that the plugin cannot be loaded.
