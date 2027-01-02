# Decisions

The settled decisions of this project, each with its argument and with what it reversed.
[`AGENTS.md`](AGENTS.md) lists them in short, and the measurements they rest on are in
[`FINDINGS.md`](FINDINGS.md). The text of a decision is here once: a change to a decision changes
this file and, where its short form moves, `AGENTS.md`.

These came out of a long design discussion and several rounds of adversarial review. Treat them as
settled unless there is new evidence, and where there is, say so explicitly rather than quietly
designing around them.

## The plugin in short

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

## Visibility and license

**The secrecy rule is in [`CONVENTIONS.md`](CONVENTIONS.md)** and holds on every branch: write every
file as if it were already public, and nothing about the author's actual database reaches any of
them. That holds whether the repository is private or public on a given day: it is written to be
published, and a file pushed while it was private is in the history on the day it is not, where
only a rewrite takes it back out.

**License: MIT.** KeePass is GPL-2.0-or-later and grants no plugin exception, but the FSF's own
requirement is a GPL-compatible license and MIT is one. This is deliberate and it constrains
dependencies: see the LGPL note under "The transport and
defects".

## The store and the authority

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
  changed, on the measured fact in `FINDINGS.md` that a KeePass merge never removes a key and never
  reads a value. Two measurements reversed it: a KeePassXC merge replaces that whole dictionary, and
  a revocation that named a single certificate let a renewal made at a gate not yet told of it
  escape. That key had itself reversed a revocation written empty rather than removed, resting
  on a merge carrying the newer value, which a dropped time, a slow clock or an import defeats.
  And the record of an expired certificate went with the plugin's next write of its own, with a
  revocation whose certificate had expired: **nothing is removed for its age now**, so an expired
  admission stays, listed as expired, until its certificate is taken away, its client revoked or
  its authority retired, STORE.md §643. A write deletes the admissions a decision refuses, each with
  a deletion record: those of a revoked client, of a certificate taken away and of a retired
  authority. So recreating or deleting the authority deletes every admission it issued, and no
  revocation. See CA.md §204.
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
  STORE.md §637. A database that 0.2 wrote keeps its keys and stays 4.1 while they are in it. A
  request of a client changes the format no more than a pairing does: the name of an icon, which
  needs 4.1, is stored only where the file is 4.1 already, `DESIGN.md` §148.
- **The plugin's data is entries in a group of its own**, each written once under a check keyed by a
  secret the database holds, with no custom data anywhere and nothing on the operator's own entries
  or groups. [`STORE.md`](STORE.md) §601 is the contract, §604 what it reverses and on which
  measurements, and `spikes/storage-survival` holds those measurements with the evaluation they
  were decided from. **Do not build anything new on custom data, and do not re-propose what those
  decisions closed**, which §612, §630 and §634 list with the measurement behind each.
- **The admission record is load bearing.** A certificate that chains, passes its EKU check and has
  no record in the database is refused, and so is a certificate whose client is revoked, that was
  itself taken away, or that more than a single record admits, STORE.md §615. The
  permitted profiles are read from the **record**, less any name the database's list of profiles no
  longer holds, and never from the certificate's SAN. This is not belt and braces: it is what makes
  a lost record fail closed. See the `GroupForm` trap
  in `FINDINGS.md`, "The trap that shaped the design".
- **Claims carry profile names only**: `kpg://profile/<name>`. No database identifier, because the
  issuing authority already identifies it. **There is no `kpg://any` wildcard**, and re-proposing one
  reopens a measured escalation.
- **The authority key has no passphrase.** It is protected by the kdbx encryption. An earlier draft
  wrapped it in Argon2 over AES-CBC with an encrypt-then-MAC construction and DPAPI; all deleted, and
  its backup story was broken anyway because a DPAPI blob restores nowhere.

## Pairing and renewal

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
  for as long as a dialog shown through it stands, the authority chooser and the window under
  Tools among them, and that, not registering a dialog, is the answer to it. The plugin's message
  boxes are shown without it. **The pairing dialog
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

## The settings tab and the dialogs

- **Everything on the KPG settings tab waits for that dialog's OK**, and this reverses an
  earlier decision rather than refining it. The tab used to write the moment a button was pressed,
  which was safe, because KeePass's database settings dialog holds no copy of anything the tab wrote
  and so never undid any of it. It was still wrong: a dialog with OK and Cancel promises that
  nothing has happened yet, and a tab in it that has already written breaks the promise of the
  buttons around it. `PendingDatabase` wraps `IGateDatabase` for the tab and nothing above it
  knows; `AuthorityPanelFactory` applies on `FormClosed` with `DialogResult.OK` and discards
  otherwise. KeePass's own `FormClosed` handler, subscribed when the dialog was made, has taken the
  page away by then, and that costs nothing: what is applied is the buffer the panel wrote into,
  which outlives it, and not the panel. **And that close never comes inside a save of the
  plugin's own**, a pairing's for example, pumping under the dialog: the dialog's own loop raises
  it once the save has returned, so the writer's guard against a write inside a save does not
  refuse the tab's OK there. The measured fact is in `FINDINGS.md`, and `STORE.md` §627.

  **Composed again at OK, never written back wholesale**, because a snapshot written back would be
  this plugin doing to itself exactly what `GroupForm` does to it: a renewal dialog that answers
  while the settings dialog is open writes a standing answer to the live database. **For the
  plugin's store, the tab holds acts**, `PendingRecords`. Each is composed at its press, and all are
  composed again and planned at OK against the store as it stands then, so an admission that landed
  meanwhile, a certificate a client gave up, or an answer the renewal dialog gave is in the store
  they are planned against.

  **A profile name is an act of the store as well**, an addition or a removal, `STORE.md` §616,
  and the buffer holds only the last press for each name, so a name added and removed on a single
  dialog writes nothing. A pairing adds an approved name in the admission's own write, so composing
  again at OK is what keeps both: an Add over a name a pairing added meanwhile writes nothing more,
  and a Remove deletes that addition. An Add composed again over a removal of the name the press
  never saw is not written, since the removal is a later word than the press, and the log names it.
  Composing again cannot settle one case, and it is left as it is: a client approved for a profile
  the operator is part way through removing is admitted to a name OK takes off the list, where it
  grants nothing. That is why a buffered profile edit kills the invite button and withdraws the code
  made on the dialog, as Cancel does. **This reverses `KPG.Profiles` replayed as a difference**, a
  key of the custom data merged at OK with what a pairing wrote into it, which also left out at OK a
  name past the list's ceiling; the list keeps no ceiling now.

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

  **The write that carries out a Recreate or a Delete also deletes everything the act takes away.**
  Every admission the retired authority issued names it as its issuer, and the write that retires
  the authority deletes those admissions, as the store stands at OK: an admission a pairing landed
  while the dialog was open goes with them. An act refused or left out at OK deletes nothing.
  **No revocation goes with any act**, which reverses taking every revocation out of the custom
  data with the records: a revocation names a client key and no authority. While such an act
  waits, the page reads those admissions as gone. A standing answer to a renewal stays, since
  nothing is removed for a client that is gone. `STORE.md` §614, §618 and §627.

  **Revocation waits too, and that is a cost that was argued and accepted.** Immediacy is something
  a revocation would rather have, and an operator who revokes and leaves the dialog open has revoked
  nothing. In return, the whole tab follows one model. With two, an operator would pay for assuming
  the wrong model on the page they are not looking at. **A revocation is of a client**: a client's
  certificates are a group of rows, and the X on the first of them revokes the client with every
  certificate it holds, by its client key. That reverses a row's X taking that row's certificate
  away and no other, STORE.md §615. **A single certificate is taken away from a row's menu**, **Take
  certificate away**, which writes the record a client's own giving up writes, for that row's
  certificate alone: the row goes, the next row of the group becomes the client's own, and a client
  whose last certificate went has no row and is not revoked, STORE.md §648. **The buffer holds which
  client or certificate, and the records are composed in the write at OK**, against the store as it
  stands then with the acts pressed before it planned over it together, as the single write OK makes
  of them, `StoreAct.Again`: a renewal that lands under the dialog is named by the certificate taken
  away, the second of two presses sees the first, and the pages read the store with every act held
  planned as that single write, so the room a page shows is the room OK leaves, STORE.md §627. A
  certificate that has nothing left to end, taken away by then or with no record left in force under
  a client the store still admits, as after a revocation of its client or a record deleted by hand,
  is refused at the press with nothing held, and at OK writes nothing, which the log names. The log
  tells what the store's write came to as soon as that is known, then the audit's lines are written,
  and the buffer is let go last. **When the store takes no write in the session**, no row carries
  the X, and a client's own row offers only Allow renewal, which lifts an answer for this
  session and refuses a stored answer with the reason, STORE.md §636.
  **A revocation or a certificate taken away that waits leaves inviting as it was**: only an
  act of the authority's waiting, a Create, a Recreate or a Delete, turns the invite button
  off, `IPendingChanges.AuthorityWaiting`, since a code made then pairs against an authority the
  gate does not serve yet or is about to lose, and neither of the two changes anything about
  that. **Allow renewal waits the same way**: the row's name stops being red at once, as a
  revoked client's rows go at once, and the answer is lifted, from the database and from the
  session alike, when the dialog is accepted.
- **The tabs read `KPG` and the menu item reads `KeePassGate (KPG)`**, and which form goes where is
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
- **Nothing about the plugin itself is on the KPG tab.** The listening socket and the port live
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
  to run rewrites nothing. **The whole window is captured**, frame, banner and buttons,
  because a tab strip cut out of a dialog is a picture of a page with no edges: a reader cannot see
  what it sits in, where the room runs out or which button ends it. The session is what makes that
  publishable, not the crop: the database settings dialog carries the open database's path in its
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
  same frames, but for the menu of the client's row, whose first line names the certificate of that
  run: the scaling, the font smoothing and the fonts installed all reach the pictures. The terminal
  shows written down values in place of those that are new in every run: the client key and the
  admission key the client is given with its certificate, that certificate's expiry, and the
  directory the client stored them in. The moments on the client's row of the clients page are
  covered, as is the main window's entry view, whose times are in the account's zone.
- **Nothing on a tab scrolls.** The content is held to 449 by 314 and has to fit it; horizontal
  scrolling is never acceptable. That is KeePass's own first page on the settings dialog, inside a
  padding of 3. The page this plugin adds has no padding and is laid out to the tab control's whole
  display area, a few pixels more even after the icon's share of the strip, and `TabRoom` holds a
  fit test to the smaller of the two, so the tests are strict by that padding on purpose.
  `GateTabFitsTests` measures it against the real dialog, including the longest text every label
  can hold at once. **The KPG tab has five pages of its own**, "Certificate Authority",
  "Profiles", "Clients", "Assignments" and "Store", because subjects competing for one page is
  what makes a tab that has to be shortened rather than read. Each page is measured in the room that
  page is given, not all of them in the sum, which is the whole point of there being several. A
  `TabControl` with no window handle never sizes its pages, so the measurement creates one and
  brings each page to the front before believing what it is told. **Content that does not fit a page
  gets a dialog of its own**, sized by what is in it and held to the smallest screen at every
  scaling: the authority chooser, the store chooser beside it, `StoreChooserTests`, the window
  **Seal store again** opens over a stopped store, which lists what was lost and scrolls only
  downward, `SealFormTests`, the window **Compact store** opens, `CompactFormTests`, and the window
  **Former bins** opens, `BinReleaseTests`.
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

## The transport and defects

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
  .NET Framework exposes no server-side SNI hook. The choice of the TLS stack is a decision of its
  own, below.
- **Handlers catch what they named.** `Diagnostics/Expected` holds the lists, used as exception
  filters. A few kinds of place catch everything instead, each because of what an escape would do
  there, and `DESIGN.md` §141 is the only account of them: the kinds and why each, the roots kept
  safe another way, and the places that catch everything without being a kind. Nothing else
  counts them, and each CodeQL suppression at a place of a listed kind names its kind and that
  section, so adding a kind is an edit there and at its places. Everything they catch is recorded,
  and an attached debugger stops there. Letting WinForms' own dialog ask the operator instead was
  tried and taken back, for the cost §141 sets out. **A line that has to outlive a defect is written
  before it rather than caught around it**: the audit line for a pairing, a renewal or a client's
  own revocation that landed is queued by `DatabaseWriter` on its own landed path, before any
  listener runs and before KeePass's window is redrawn, so no listener's defect can lose it and the
  operation writes none of its own. **Queued for a writer of the audit's own**, as every line the
  audit is given is, a connection's decisions as well as the operator's revocation at the settings
  dialog's OK, the operator's ruling of 2026-12-19, so that neither KeePass's thread nor an answer
  waits on the file. A thread holding KeePass's thread still for a read may wait for a file no more
  than that thread may, so the router keeps the lines of a request decided inside a hold and hands
  them over once it has ended; every line keeps its place, an answer can reach its client a few
  milliseconds, or a few tens on a busy computer, before its line is in the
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
- **A plain DLL on .NET Framework 4.8**, not a `.plgx`.

## The API

- **Spec-first routing.** The OpenAPI document at `src/KeePassGate/Spec/openapi.yaml` is the
  routing table, embedded in the assembly, and handlers bind to `operationId`, so an undeclared path
  has nowhere to go. Every declared operation must have a handler and every handler a declared
  operation, asserted when the router is built, which is as the plugin loads.
- **No schema library checks request bodies**, and that is a count rather than a preference:
  fourteen assemblies against three for reading the document. `BodyCheck` covers the subset this
  wire carries and **refuses at startup any schema it does not implement**, a path or query
  parameter's as well as a body's. It holds a schema's keywords to a list for each type, and a
  parameter's own fields to what OpenAPI defines for the place the parameter is in, which is what
  stops a subset becoming a gap. Re-proposing a schema library means arguing with the counts on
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

  **And nothing here escapes a JSON string.** A response, an audit line, a record of the store, a
  pairing bundle: every value this plugin writes as one is escaped by that library, because two
  implementations of escaping can only ever be found to disagree by something a caller sent. There
  was a second one, forty lines on `HttpResponse`, written before anything referenced could do it
  and deleted the moment something could. The library writes no string in pieces, so `JsonWriter`
  writes two itself, between quotes of its own: the base64 of an attachment, which holds nothing
  JSON escapes, and the value of a field, each piece of it escaped by the library.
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
  attachments are in sight, its expiry and its icon; a group's identifier, its
  parent, its two times, its name and its notes. Rules stay out. **An entry's
  answer and its tag are one projection**: `IVault.View` hands back a `VaultEntryView`, the whole
  of the entry as one caller may read it, every route about an entry renders from it, and
  `NodeTags.Of` hashes that view and never the `PwEntry`, a withheld value entering as a fixed
  mark and attachments the view does not hold entering nothing, with no mark of how far a rule
  reaches, so what is served and what is tagged cannot drift apart. A clock
  on its own was measured
  and refused, in `FINDINGS.md` under "Possible sources for the version of a node": it misses two
  changes inside one step, a merge at an equal time, a move and a plugin that never calls `Touch`.
  An entry has one tag for itself, its fields and its attachments, as the rules answer for all three
  by the entry. **A tag and what it is served with are of one moment**: a read is decided
  inside one hold of KeePass's thread, a group's tag and answer are made there, and an entry's
  are both made of the view of the entry taken there, so no change lands between the two.
  Attachment
  digests are kept per `ProtectedBinary` in a `ConditionalWeakTable` of `Lazy` values once they are
  made, and two readers asking at once may each decrypt the attachment, on the strength of KeePass
  never changing one in place, which `KeePassContractTests` pins. A lookup takes no tag:
  `VaultEntryView.Tag` and `IVault.GroupTag` are asked only by a route that will hand a tag out.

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
  The cost is that a client writing a value blind learns of a change in between only as far as
  `modified` shows it, and that a rule widened or narrowed over what a client sees fails its next
  `If-Match` once. **A caller's view of an entry holds everything any route shows that caller of the
  entry**: a protected title or URL is shown to a caller, by a listing and by a read alike, when it
  holds `protected` beside `list` or beside `read` in one rule on that entry, on whichever route its
  rules let it ask. The condition is in one place, `VaultHandlers.ShowsListedProtected`, asked
  by the listing and by `Sight` for `VaultSight.ListedInSight`, so the listing's answer and the
  view's cannot come apart in either direction. `readEntry` and `readField` serve exactly what
  the view holds, and a value the view withholds is written to the audit as the walk that
  decided the view, through `AccessCheck.Withheld`, with no second asking of the rules. This
  reverses a view that read protected values under `read` with `protected` alone, where such a
  caller was shown a title by a listing, refused it by a read, and held a tag the title was not
  in. **That in turn reversed handing every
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

  **`If-Match` is optional, at the operator's word**, so a request without it is served as it always
  was, and a request whose node no longer matches the tag is answered `412`, `API.md` §410.
  It is declared on exactly the operations whose target has a tag, reads among them, and the router
  hands it on only for those; `ApiTests` sweeps every one of them by `operationId` against the
  document, so a document declaring it somewhere a handler does not ask fails. A write's is asked
  inside the change, under the writer's lock, after every refusal that does not depend on it, as RFC
  9110 section 13.2.1 orders them, and one that cannot be read matches nothing, because every way of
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
  off how long the values it was withheld were, `NoSizeToldToAWriterTests`. The cost is in
  `DESIGN.md` §142: nothing bounds what a client holding `update` or `create` adds to an entry
  beyond a request's own limits, a read of such an entry costs its size in time on its own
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
  handed out and overwritten. **KeePass reads wherever that cannot be done**: for every attachment
  on a KeePass that keeps the buffer otherwise, `StoredBinaries.NothingInPlaceReason`, for a
  protected attachment on a KeePass or a Windows the read in place no longer fits,
  `StoredBinaries.NoProtectedInPlaceReason`, each checked as the plugin loads and logged as a
  warning, and for a protected attachment KeePass keeps any other way, above all through the
  cipher another plugin put in place by `ProtectedBinary.ExtCrypt`, asked at every piece, the
  attachment is read through `ReadData`: a single copy of the whole, handed out in the same
  pieces and overwritten, at any size, and alive for as long as the read takes. **Do not
  re-propose refusing such an attachment**: `500 unreadable` was ruled and reversed on
  2026-11-14, so that a field and an attachment are read alike. `KeePassContractTests` pins
  the fields and the chaining. A tag covers every attachment its caller may read at any size,
  its digest taken the same way. When an attachment is read in place, a read and a digest make no
  copy of the whole. `updateAttachment` still compares a replacement of the stored length through
  KeePass's own `ProtectedBinary.Equals`, which reads both whole, within the 512 KiB a write takes.
  `MaxAttachmentBytes` is what a write takes and nothing else. `JsonWriter.Base64` writes the base64
  itself, between quotes, which is no second way of escaping: base64 holds nothing JSON escapes.
  **This reverses "what the gate hands out it can also be given back"**: whatever others have
  written is readable, and whatever cannot be written through the gate is written in KeePass.
  `DESIGN.md` §144.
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
  `ReadString` sets the string before it lets the bytes go. **KeePass reads wherever that cannot be
  done**, as for an attachment: `ReadUtf8`, a copy of the whole value, on a KeePass that keeps a
  value otherwise, `StoredStrings.NotInPlaceReason`, and `ReadData` for the bytes of a value
  wherever a protected attachment is read through it, each logged as a warning as the plugin loads.
  `VaultViewField.Read` hands out pieces and no whole value. `DESIGN.md` §145.
- **A text KeePass would evaluate is refused wherever a client writes it**, `400 placeholder`, and
  so is a character KeePass would press a key for in a text of one line, `400 control character`,
  the operator's rulings of 2026-12-23 and `DESIGN.md` §146. **The rule is the search KeePass
  makes**, `Placeholders`: a list of fixed strings, the two kinds KeePass hands out itself, and the
  look of a name between two percent signs. **Keep it that simple**, the ruling of 2026-12-24: no
  parsing, no special case for a text the list lets through, no exception for a value that is there
  already, no switch for a client and no search for values stored before.
  `PlaceholdersAgainstKeePassTests` holds what is let through to KeePass, and
  `EveryWrittenTextTests` fails for a string of the routing document no handler asks about. The gate
  does not prevent the operator from building on a client's values, and `docs/access-control.md`
  documents the risk. §146 has what was weighed and not taken. The text is searched as KeePass's
  entry view may show it, `FINDINGS.md` section 27, and `TESTING.md` has what to compare when
  KeePass moves.
- **An entry's icon is set and read under the verbs there are**, as a built-in icon, a picture or an
  icon the database holds, by its identifier or its name. No request changes or removes an icon,
  since entries share them, and an equal picture is used again only where its name is equal too, so
  that no client is handed the name another entry's icon has. That a client can guess the name of an
  icon is accepted: the name protects nothing. **The plugin takes no file from KDBX 4.0 to 4.1**,
  which a named icon does, so a name is stored only in a file that is 4.1 already, and the answer
  tells whether it was. **A picture is a PNG or an ICO such as a favicon**, and a program converts
  any other itself: a GIF, a JPEG and a TIFF each needed a parser of its own to keep a small file
  from costing the KeePass process seconds or gigabytes. The operator ruled on the first two on
  2027-01-01 and on the formats on 2027-01-02. `DESIGN.md` §148.
- **A client's write that decides which window KeePass types an entry into switches auto-type off for
  the entry**, the operator's ruling of 2026-12-23 and `DESIGN.md` §147: a create, and a title or a
  URL that changes, since KeePass's global auto-type picks an entry by its title and, where it is
  set to, by its URL. Without it a client that may rename an entry and not read its password had the
  password typed into a window of its own. The operator alone switches it on again, and no route
  serves or sets the switch. **Not at every write**: a new password moves no window, and a switch
  that went off at each rotation would be switched on again unread. `KdbxVault.CreateEntry` turns it
  for a new entry and `KdbxVault.Put` for a string written later, and `Restoring` puts it back for a
  change that never reached the file. KeePass can match by tags as well, so a route that comes to
  write tags turns it too.
- **The API is generated by two rules**: the verb is the operation's own name, and the node is the
  nearest addressable thing, so a field or an attachment is answered for by the entry holding it.
  `root` is a group identifier, which is what stops `create` from implying `list`. A flat sweep is an
  operation on the root group. A node that is refused and one that is absent answer the same 404,
  because telling them apart would let a client map a database by asking. See
  [`API.md`](API.md) §401.

## The rules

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

## The client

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
  KeePass, never from the client. **The resolver follows KeePass's order, and it refuses anything it
  cannot be sure of**: a search other than by identifier, every placeholder beyond the entry's own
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

## Conventions of the code

**The rules that hold on every branch are in [`CONVENTIONS.md`](CONVENTIONS.md)**: secrecy, branch
layout, prose and commits. The rules below depend on the tools and the code of `master`.

- **Python is checked the way the C# is.** `ruff`, `mypy --strict` and `pytest` with a coverage
  floor, all configured in the root `pyproject.toml`, all run by `build.ps1 -Task Client`, which
  `Test` runs. `uv` owns the environment and `uv.lock` is committed, so every machine gets the same
  versions.

  **The lock pins what builds the client as well**, in a `build` group that nothing installs: every
  setup-uv a workflow here names installs the uv it holds, through `version-file: uv.lock`, and
  `build.ps1` and `release.yml` hold `uv build` to its hatchling by hash, so a release is built with
  what the gate built with rather than with whatever was newest that day. Dependabot moves both with
  the rest of the lock, `uv` included, each a week after its release. A machine of somebody's own
  keeps its own uv, because nothing sets `required-version`.

  **`ruff check` is the gate and `ruff format` is not**, which is a decision rather than an
  omission: most of the Python files have never been through the formatter, and running it would
  rewrite them. The gate enforces what a formatter cannot decide, and `pycodestyle` is in the
  selected rules, so a line too long or a trailing space still fails. The author decides where a
  line breaks, a judgment this project spends deliberately, including inside the fenced examples in
  `docs/`, where the formatter would take the alignment out of a block written to be read. Adopting
  it means reformatting everything in one commit that changes nothing else, not letting it arrive a
  file at a time under other work.
- **Docs stay with code.** A behavior or architecture change updates the design documents in the
  same pass, and reversals are recorded rather than edited away.
- **A CodeQL finding is fixed, or suppressed where it is, with the reason.** The one spelling is a
  comment of its own directly above the line the finding is on: `// codeql[cs/rule-id] why` in C#,
  `# codeql[py/rule-id] why` in Python, with a marker for each rule when two are found on one line,
  `// codeql[cs/one] codeql[cs/two] why`. `build.ps1 -Task Lint` refuses every other: a list in
  one bracket, a rule in another case, a marker after code, above a blank line or above another
  comment, most of which suppress nothing, and `lgtm` in every form and a Python `noqa` without
  codes, which suppress more than they look like. The `lint` of `suppression-review` decides that as
  CodeQL does. It has a repository of its own, `mfrnd/suppression-review`, whose tests hold it to
  what CodeQL itself answered. It finds the comments with tree-sitter's grammar of each language, in
  every branch of an `#if`, which covers whatever CodeQL reads across the two configurations it
  builds. A file that may hold a suppression and that the grammar cannot read for certain is refused
  rather than read with a guess. Its README lists the C# known to cause that, a variable named
  `with` among it.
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
- **A word with a letter beyond ASCII is written as it is**, with a `cspell:ignore` comment beside
  it, and never put together from character codes to get it past cspell, which hides the word from
  the reader. An escape stays where the character itself is the point of a test.
- **Every distance in the UI comes from `Spacing`**: `Gap` between things, `Tight` between a line
  and the line it belongs to, `Window` inside the edge of a window of the plugin's own. An offset
  that lines two controls up is a named constant beside its use. No number but zero
  is typed into a `Padding`.
- **KeePass's own commands are left alone.** The plugin never disables, hides or intercepts a
  command, a key or a dialog of KeePass's as a precaution against an edit by hand. The rules of the
  store are the protection, and reading KeePass's state to inform the operator is fine.
- **The version is written once, as `Version` in `Directory.Build.props`.** The build stamps the
  plugin with it and writes it into the routing document's `info.version` as it embeds that,
  hatchling reads it from there for the client's package, and the client's `__version__` comes
  from the installed metadata. **The document holds a placeholder rather than a version**, and
  the build fails on a document without it. This reverses a version written in it by hand and
  held to the number by a test on each side, which made every patch change a file under
  `src/KeePassGate`, so that every patch released the plugin. Moving the version is that one
  line; `CONVENTIONS.md` has when, and `CHANGELOG.md` what moved.
  A minor version releases both halves and a patch only the half it fixes, so a patch number may
  exist on one side only. The API's contract, `API.md` §411, settles which number a change moves and
  which client works with which gate, and the client refuses a gate it does not work with.

## Decisions by component

The reasons behind the shape of each part, by subject, for whoever is about to change that part.

### Storage, and the dialogs that copy it

**A dialog that copies what it edits puts the copy back at its OK**, and a write made meanwhile is
undone. The group dialog does that to a group's custom data, which `SnapshotHazardTests` holds, and
that was one reason to keep the plugin's data in entries. The entry dialog does it to an entry, so
a write is refused while that dialog holds an entry the write deletes or sets back, `STORE.md` §626
and §628. The settings dialog the KPG tab is on holds no copy of any custom data.

**That dialog does hold one other copy**, and it is the recycle bin choice rather than custom data.
A bin made underneath it is undone by its OK, so a removal that would make the first bin is refused
while it is open. `GroupDialogs` therefore watches the settings dialog beside the group and entry
dialogs, and more besides, which `DESIGN.md` §124 lists with what each refuses: KeePass's attachment
editor among them, which holds no node and writes an attachment back onto the entry it came from as
it closes. A KeePass that lacks any of them starts no watch, so every write and every pairing is
refused and the log names what is missing. It keeps no count of the dialogs that are open: a count
gated the profile purge, a button on that very dialog, was kept for the tests when the purge went,
and went too, since nothing in the plugin read it.

**A window under which KeePass may take back what it added holds back every save of its database**,
the operator's ruling of 2027-01-02: Edit Entries, Add Group and the window that collects entropy,
beside the TAN wizard and XML Replace, `DESIGN.md` §124. **This reverses two narrower answers.**
Under Add Group only a create in the new group was refused, since its Cancel takes that group away,
and the entropy window was left open, since the entry is new and only a client listing its group at
that moment knows of it. Both looked at the write and not at the save it ends in, which writes the
whole database: what KeePass then takes back stays in the file where the database is closed without
another save, since KeePass marks nothing as it takes back. To only document Add Group was weighed,
its leftover being an empty group, against every client waiting while the dialog is open. One rule
for all of them is easier to understand, and a refusal costs a client a retry, where a leftover
costs the operator a search for its origin.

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
the store key, and the list keeps no ceiling. When the store takes no write in the session, the
Profiles page offers neither the row that adds a name nor an X, as the clients page offers no X. The
same holds under a split or outdated store, where the clients page lists nobody, STORE.md §636.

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
seal refuses keeps its place and carries a line through the mask. Gray already means that the rule
comes from elsewhere, which stays true either way, and the mask is where the eye already is. Its
tooltip is replaced rather than extended, because the inherited one offers to replace a rule that
arrives, and on that row nothing arrives: naming the profile is what lets the grant through again.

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

**Everything derived from an entry's values is made after the hold.** No write is refused for an
entry's size, so reading an entry's values and digesting them into its tag grow with whatever a
client wrote. A read of an entry takes the caller's `VaultEntryView` inside the hold, which keeps
the `ProtectedString` and `ProtectedBinary` objects the entry held and reads none, and leaves the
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
in it, so `...S....` strips an attachment and a protected field alike. The routing table states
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
`405` for a declared path asked for with the wrong method reveals no more than the document does,
and `GET /pair/hello` answers exactly that. A `405` is about the path and never the query:
a query name nothing on the path declares makes an undeclared target, answered as one whichever
method asked, and so does a body sent where none is declared. An operation may carry a guard for a
precondition the document cannot state, which is how pairing keeps its routes to connections that
arrived on an invitation, and a guard runs **before** the body is checked so that nothing is
reported about a body on a route the caller may not reach. **And the reverse of that guard is the
router's**: a connection that arrived on an invitation reaches the pairing routes and nothing else,
which `PAIRING.md` §302 has always required and nothing enforced. A client the database already
admits can hold an invitation too, and its certificate was judged on the pairing path the way it is
judged anywhere, so it reached every ordinary route there. That grants it nothing extra, since the
same certificate reaches the same routes on its own name, and it did buy the pairing budget on a
connection with no person in it. And `PairingHandler` is two operations now rather than one
dispatcher: the document decides which path is which.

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
of attachments measured 80.6 seconds here, and a heavy KDF adds eight seconds a save. The deadline
never broke the peer's grip on the thread. It destroyed the answer to a write that landed anyway,
leaving an agent to retry and make a second entry under an identifier it never saw. The test
that pinned the floor is gone rather than rewritten, because what it asserted was a relation between
two constants that bounded nothing;
`GateListenerTests.A_write_that_outlasts_the_budget_is_still_answered` replaced it, over a real
socket. See DESIGN.md §119.

### Admission records

**Records are never cached, and the consequences cost time to learn.** They are read from the live
database on every connection, and again inside the hold a request is read in or the turn it changes
in, so a record that lands takes effect with nothing having to be reloaded or told: the KPG
tab's clients page lists every admitted client with the certificates it holds as a group of rows,
names in red the rows whose renewals stand refused and lifts that answer from the row's menu,
takes a single certificate away from that menu, and revokes a client from the X on its first
row, and from then on that client is refused, a request of its own that was already waiting
included. **Landing is what waits now**, as "The settings tab and the dialogs" above
has it: the rows go at once, the revocation or the certificate taken away
lands when the dialog is accepted, and the file changes when the database is saved. Until then
the certificates still work. The press itself goes into the dialog's buffer, so whether it
reached the database is written in the log when the dialog is accepted, not on the page. And a
record written into the `.kdbx` file underneath a running KeePass is invisible to it and will
be overwritten by its next save: KeePass serves the database it holds in memory, which is why
pairing writes through the plugin rather than through the file. **And no record goes for its
age.** The admission of an expired certificate admits nobody and stays, listed
as expired, until its certificate is taken away, its client revoked or its authority retired,
STORE.md §643, which reverses the records of expired certificates going with the plugin's next
write of its own. A write deletes the admissions a decision refuses, STORE.md §627.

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
transitive dependency failed to load with nothing in the log to explain why, which is what 34 of the
35 end to end tests reported the first time. It still fails to load, and now names what is missing
in its log, which has a file by default, and in KeePass's warning that the plugin cannot be loaded.
