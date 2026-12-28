# The audit file

Every decision the rules make is written down, allowed or refused, and so is every certificate this
database issued that the gate turns away: the client that asked, the request it made, the group or
entry it was about, and the basis of the decision. So is every pairing and renewal the operator
answers, every client revoked and every certificate taken away on the Clients page, and every
certificate a client gives up itself. Nothing else in KeePassGate keeps that record, and it is the
one place where a node the rules refuse and a node that is not there are told apart, because a
client is told the same `404` for both.

**KeePass's own record of use counts only what a program changes.** KeePass keeps, for every entry,
when it was last accessed and how many times it has been used. A change the gate makes to an entry
moves both, and a read moves neither, so an entry a program reads and never changes looks unused in
KeePass however often it is read: this file is where its reads are.

## Location

By default, under this Windows account:

```text
%LOCALAPPDATA%\KeePassGate\audit.jsonl
```

That is usually `C:\Users\<account>\AppData\Local\KeePassGate\audit.jsonl`. The directory is made
the first time a decision is recorded. Every KeePass of the account that loads the plugin writes
this file, two running at the same time as well.

**Not beside the database**, and not inside it. A `.kdbx` is often on a share or in a synced folder,
and a record of which program read which entry does not belong in either. Keeping it inside the
database would be worse again: a record of what a program reached, held in the thing it reached, is
a record that whoever compromised the database can edit, and it is a record nobody can read while
KeePass is locked, which is exactly when somebody wants to read it.

**To put it somewhere else**, set `KEEPASSGATE_AUDIT_FILE` to the full path of the file, for the
account KeePass runs as, before KeePass starts. The plugin writes the path it settled on into
[its own log](getting-started.md#the-plugins-log) as it loads, so a machine where the file is not
where it was expected can be checked rather than guessed at.

**It works under an append-only ACL.** An administrator who wants the file to grow and never be
rewritten can give the Windows account KeePass runs as the right to append to it and nothing else
but the two rights Windows asks for on every open, which `icacls` spells `(AD,S,RA)`; `(AD)` alone
refuses even an append. A file that can be renamed away is not append only, so removing and renaming
in its directory has to be taken away as well. The plugin opens the file asking for the right to
append and no other, so every decision is still written down, and sets it aside only where the ACL
lets it, whatever privileges the account holds: a KeePass started from a shell that enables the
backup and restore privileges, as Git Bash run elevated does, records as any other. Two things change: the file can no
longer be set aside at eight megabytes, which the plugin's log states once while the file grows past
it, and the windows asking which authority or which store to keep cannot read the file, so they
state `unknown` for when each client last made a request.

**That ACL is something the plugin works under, not a defense it provides.** Anything running as
that account can do whatever the account can, and KeePassGate concedes code running as the user
throughout. The file stays append only because the account cannot change the ACL, so somebody else
has to own the file, and arranging that is the administrator's part.

## The contents of a line

One JSON object per line, so that a line is a record and whatever the operator already greps with
can read it.

| | |
| --- | --- |
| `at` | when it was decided, UTC, to the second |
| `database` | the database that answered: the SHA-256 of its authority's certificate, in hex, whose first sixteen characters are the **Fingerprint** on the Certificate Authority page. Recreating the authority gives the same file a new value here. `null` on the operator's revocation in a database serving no authority once **OK** is through, whatever the reason: its authority will not read, every authority it held is retired, or it holds several authorities that copies of it made separately and none of them has been kept yet. `null` too on a line about the store where the store serves none |
| `admissionKey` | the certificate the line is about, by its admission key, the fingerprint the Clients page names as **Admission key** in a row's tooltip: the certificate that asked, or a certificate a revocation ended. `null` on a pairing, whose program holds no certificate yet, and on the operator's revocation of a client of which the database admitted no certificate, or whose certificates could not be read as **OK** was applied. `null` too on every line about the store or an authority kept |
| `clientKey` | the client that certificate belongs to, by its **client key**, which the KPG tab counts and tells clients apart by and which a renewal keeps. The gate assigns it when the client pairs and hands it over in the pairing's answer, and a program takes it from there or from `GET /gate/whoami`, compares it and never computes it. `null` where no admission record stands behind the line, which is a pairing the operator did not approve, a certificate the gate refuses, a certificate taken away on the Clients page whose row admitted nobody, and every line about the store or an authority kept |
| `operation` | the operation it asked for, by the name the routing table gives it, or `null` for what the operator did in KeePass, which no route asked for |
| `node` | the group or entry it was about, by UUID, or `null` if it never reached one |
| `decidedAt` | the node whose rule answered, by UUID, or `null` if no rule did |
| `decision` | `permitted` or `refused` for the rules; `approved`, `refused`, `unanswered` or `revoked` for an admission; `sealed`, `started`, `kept`, `compacted` or `authority kept` for the store, each described below |
| `reason` | a few words stating why |

**The two keys answer two questions.** Every line a program caused while it was admitted carries the
same `clientKey`, however often it renewed, so searching for that one value finds that history, and
two programs that chose the same name are told apart by it. `admissionKey` states which of its
certificates asked, which is what to look for after revoking one: a renewal changes it, and the
renewal's own line names the old certificate under `admissionKey` and the new one under `issued`.
The names are the ones `GET /gate/whoami` answers with, so a word means one thing in both places.

**The reference client states which keys are its own.** PyKeePassGate prints both keys when it
pairs, its admission key when it renews or gives its certificate up, and the client key as well
when a renewal's answer corrected the key it had stored, and `pykeepassgate identity` prints both
keys at any time without connecting. `pykeepassgate whoami` asks the gate for both.
The gate assigns the client key at pairing and hands it over, the program stores it as it came, and
the key stays the program's for good.

**`permitted` means the rules allowed it, and nothing more.** The line records what the rules
answered and not what came of the request, so a request can be `permitted` here and still be
answered with a refusal of its body, `404 no field` or `404 no attachment`, a conflict, `412`,
a `503` or a failure. None of those gets a line of its own: the outcome of the request is the answer
the program got. The plugin's log has a warning with the reason for each conflict, `412`,
`busy` and text refused as `placeholder` or `control character`, and an error for a change that was
not saved, while a body that is `malformed` leaves no line. The log is the place to look when a
program's writes keep coming back `busy`: some of the reasons, a dialog left open or a database file
changed on disk, clear only when somebody at the desk acts.

**`refused` can stand beside `busy` as well.** A read is decided while KeePass is held still for
it, and a change is asked about the same way as it arrives, before it waits for its turn. When
KeePass could not be held still for long enough, the program is answered `503 busy` whatever the
rules answered, and the line is written all the same: a request the rules refused leaves its
`refused` line while the program is told `busy`, and asked again it leaves a second `refused` line
beside the `404` it is answered with.

**A request is decided at the moment it is served, and its line carries that moment.** A read is
decided as KeePass is held still for it, and a change as it is made, so a rule taken away, a
profile removed or a client revoked while a request waited for KeePass is what the line shows. A
change the rules allowed when it arrived and refused when its turn came leaves the `refused` line
and no other, and a client revoked in that wait leaves the line of a certificate turned away. The
time on a line is when the rules answered. The line reaches the file a moment later, once KeePass
is free again and the plugin's writer for this file comes to it, often a few milliseconds after the
program has its answer, so two lines close together can stand in the file out of the order of
their times.

**A `412` does not always mean the node changed.** It answers a program whose tag no longer matches
what the program may read of the group or entry, which a rule widened or narrowed over it brings
about as an edit does, and it also answers every `If-Match` from a program the gate hands
no tag to, because its rules do not hold `read` there, and an `If-Match` that does not
read as a tag at all: neither can ever be met, whether anything changed or not. Every `412` is in
the log, a change's and a read's alike, each a warning with its reason. A program refused `412`
over and over is writing over somebody, guessing, or naming a tag it was never handed, and each
warning names which: `the node no longer holds what If-Match named` for the first two, and for a
condition nothing could meet, that the program is handed no tags, that `If-Match` does not read as
a list of tags, or that it names no strong tag.

**A protected value withheld is a second decision, and gets a line of its own.** When the rules
allow a request whose answer would carry a value the database protects, and no rule of the
program's reaches protected values there, the value is withheld from the answer, or a write that
would set such a value is refused as its route answers something not there: `no such route` on
the routes about the entry and on a create, and `no field` on `updateField`. A strip that could put
an unprotected value back in the place of a protected field is refused the same way, as `no field`
on `stripField`. In each case a second line follows the request's `permitted` line, about the same
operation and node: `refused`, with the reason the rules give, usually
`a rule here does not reach protected values`. So `readEntry` permitted and then refused for one
node is a read that went ahead without its protected values. A request that withheld nothing gets no
second line, and nor does a listing that leaves out a protected title or address.

**A program asking what it may do at a group or an entry is a decision as well**, and written down
like any other: `permitted` when some profile it holds may do something there, `refused` when none
may.

**Four reasons point at the State column of a KPG tab.** Most refusals by the rules read `a rule
here does not grant it`, `a rule here refuses anything it does not name` or `no rule anywhere
grants it`, and `the tree is deeper than this walks` where [the search for a
rule](access-control.md#nearest-wins) ended first.
Four others arise where copies of the database were synchronized or an entry of the
plugin's group was deleted, and for each, `decidedAt` names the group or entry whose **KPG** tab
shows why:

| `reason` | On the tab of the group or entry `decidedAt` names |
| --- | --- |
| `a limit here does not let it through` | an **At most** row: a group above grants it, and this group or entry holds the grant back to what reached it earlier |
| `rules here made apart do not all grant it` | rows with **Unmerged** as their state: the rule of a copy grants it, and the rule of another copy does not or was taken off there |
| `a rule here was lost` | a row with **Missing** as its state: the rule's record was deleted |
| `a rule here could not be read` | a row with **Unreadable** as its state: the rule's record cannot be read |

[Reading the State column](access-control.md#reading-the-state-column) covers what to do about
each.

**A rule changed on a KPG tab gets no line here.** The audit records what the rules answered, and
[the plugin's log](getting-started.md#the-plugins-log) records that the rules of a group or an
entry were written, naming it by the first eight characters of its identifier.

**A locked database is not a decision, and gets no line.** A request that meets the database
locked, whether it was locked when the request arrived or KeePass locked it while the request was
still being read, is answered `503 locked` and written down nowhere, because no rule was asked. A
group or an entry that is simply not there while the database is open is still refused, and still
written down, with one more member, `requested`, naming the identifier the program asked for, so
the line states which entry a reference was following when the program was told only that there was
nothing there. It holds an identifier as the routes write one, 32 hexadecimal characters or `root`,
and is left out for anything else.

**A refusal that a removed profile would have allowed states so.** When the rules refuse a program
whose record still holds a profile this database no longer names, and that profile would have
allowed the request, `reason` is `profile removed`, `decidedAt` is the node whose rule would have
allowed it, and one more member, `removedProfiles`, lists the removed profiles that would have.
Every other line leaves that member out. A removed profile grants nothing, so naming it states why a
request failed without stating what anybody can reach. That is the reason whatever took the name
off the list, the operator on the Profiles page or a removal that a synchronize brought from
another copy of the database: [Naming profiles](access-control.md#naming-profiles) covers each.

**A revoked client is still written down.** A certificate this database issued and the gate
refuses, because its record has been taken away, it has expired, or it is not a client certificate,
gets a line for every operation it asks for: its key under `admissionKey`, `node` as `null`,
`refused`, and why. So a revoked program that keeps trying can be seen doing it. Its `clientKey` is
`null`: a client is named from a record that admits its certificate, which the record of a
revoked client does not, a certificate with no record names no client, and a certificate
that has expired or is not a client certificate is refused before its record is read, so naming
the client would cost every such request a read of the database of its own. The revocation's own
lines name both keys, so the client a revoked certificate belonged to is found there. A program
with no certificate, or with one from another database, names nobody this database issued and is
not written down.

**So is a program asking on an invitation for what its own certificate gives it.** A connection
that arrived on an invitation reaches the two pairing routes and nothing else, so a program the
database admits that also holds an invitation, and asks over it for any other operation, is answered
`404`. Its line is `refused`, with `node` as `null` and the reason
`this connection arrived on an invitation`, and names both keys, since its certificate is admitted.

`node` and `decidedAt` are usually different, and that is the point of both being there. Nearest
wins, so a refusal is normally decided somewhere above the node asked about: without the second
one, a line refusing an entry sends whoever reads it to an entry with no rule on it.

**No entry title, no field name, no value, no group path.** A log of titles would be an inventory
of the database sitting beside the database, readable by anybody who can read a file. A node is
identified by its UUID, which means something only to somebody holding the database.

**Nothing a caller can spell freely reaches a line.** The reason is a phrase this plugin chose out
of a fixed set, and `requested` is an identifier or left out, so a client cannot write into the file
that records what it did.

## Pairings, renewals and revocations

No rule decides these, and they are written down in the same file and the same form all the same:
the history of what a program reached starts with how it got in. Their `decision` is the operator's
word or the act's, so `permitted` goes on meaning only that the rules allowed something, and `node`
and `decidedAt` are always `null`.

| | |
| --- | --- |
| A pairing | `pairRequest`, with no `admissionKey`, since the program has no certificate yet. `approved`, `refused` or `unanswered`, as the operator answered the dialog or left it to close itself. One more member, `invitation`, names the invitation it arrived on, as the KPG tab and the dialog show it, and an approved pairing adds `issued`: the admission key of the certificate it admitted, which every later line from that program names under `admissionKey` until it renews, and its `clientKey` is the client key the record names the program by from then on, which the pairing assigned and handed over; a refused or unanswered pairing admitted nobody and its `clientKey` is `null` |
| A renewal | `renewCertificate`, with the certificate that asked under `admissionKey` and its client under `clientKey`, which the renewal does not change. `approved`, with the new certificate's key under `issued`; `refused`, with a reason stating which answer the operator gave, once, in this session, until a later date or forever, or that an answer given before refused it without asking; or `unanswered` |
| A revocation | `revoked`. The operator's revokes a client, so it is a line for each certificate of that client the database admitted until then, each with the certificate under `admissionKey` and the client under `clientKey`, also where its row read `expired`, or a single line with `admissionKey` as `null` where the database admitted no certificate of the client. A row the Clients page marks as admitting nobody, `not this authority`, `listed twice` or `not counted`, gets no line of its own, since the revocation ended nothing there. Each has `operation` as `null` and is written when the settings dialog's **OK** puts the revocation into the database, which is when it takes effect, and never on **Cancel**. Its `database` is the authority served once **OK** is through, which is the authority kept where the same dialog kept another. A single certificate taken away on the Clients page is written the same way and at the same moment, as a single line with that certificate under `admissionKey` and its client under `clientKey`, also where the row read `expired`, so the line states whose certificate ended. When the row read `not this authority`, `listed twice` or `not counted`, `clientKey` is `null`: the line records that the operator took the certificate away, and names no client as having held it. A certificate whose client is revoked by the same **OK** has the revocation's line and no second line, and a certificate the program gave up before **OK** was pressed has the program's own line alone. A program giving its own certificate up, `revokeCertificate`, is a single line with that certificate under `admissionKey` and its client under `clientKey`, written once it is in the database. When the plugin could not confirm that the file holds it, the reason ends in `and the file was not verified to hold it`: a database opened again from a file without it admits the certificate again |

**`approved` always names a client that was admitted.** An approval whose record did not reach the
database, or whose invitation had been spent or had run out by the time the operator answered,
admitted nobody: the program was told so, the plugin's log states why, and the audit has no line for
it. Nor is there a line when there was nobody to ask: no screen to show the dialog on, or a lock that
came while the request waited for the screen, so that it was never shown.

**And a change that reached the database is always here.** A pairing, a renewal or a program's
revocation of itself that reached the database is written down even when a defect in KeePass or in
another plugin ends the request afterwards. The program is then told `500`, and a pairing or a
renewal ended that way hands over no certificate, so the program asks again.

**Nothing waits for this file until a thousand lines are waiting for it.** Every line is handed to a
writer of the plugin's own at once rather than written by whatever recorded it, so a file on slow
storage costs neither KeePass nor a program its answer, and a file on unreachable storage costs
KeePass nothing and a program its answer only past those thousand lines, below. That holds for these
lines, for every line about the store or an authority kept and for the operator's revocation at
**OK**, recorded while KeePass's own window is busy with the change, for the `unanswered` line of a
pairing or renewal dialog that locking KeePass, closing its database or exiting KeePass takes away,
recorded as the dialog goes so that an exit under a dialog still leaves the line in the file, and
for every decision about a program's request. The lines reach
the file in the order they were handed over, so a pairing's line always comes before anything the
program it admitted asked for. Beyond what can stop any line being written, below, a line is lost
only if KeePass ends before the writer reaches it, and a program can have its answer a few
milliseconds before that, or a few tens of milliseconds on a computer whose processors other
programs keep busy. Closing KeePass waits two seconds at most for that writer, which on storage that
answers is far more than it needs, so the lines written as KeePass closes reach the file; on storage
that does not answer, KeePass closes after those two seconds with the lines still waiting lost.

**On storage that does not answer, the lines wait in memory, up to a thousand, and then the programs
wait.** On storage that answers the writer keeps a dozen waiting at most, as measured on a computer
whose processors other programs kept busy. Past a thousand, a request's line waits for room before
it is queued, and the request's answer waits with it, so no line is dropped for want of room. A
change naming a string the entry does not hold waits there as well, as the change of a protected
value refused does, so the two are still answered alike. KeePass itself never waits: the lines it
records go past the thousand at once. A request waiting there keeps its connection, and the gate
serves only so many connections at once, so storage that stays stalled long enough ends with every
program locked out until the storage answers again. Each further connection is then refused, even
where the plugin's log is on the same stalled storage, since nothing waits for the log. The log
names such refusals once a minute at most, the first at once and the rest as a count, and its file
has those lines once its storage answers, unless so much was logged meanwhile that the log dropped
them, which the file then counts among the lines missing. That is deliberate: locking programs out
is better than losing their lines. **A crash then costs the lines waiting**: up to those thousand,
each about a request already answered, and anything KeePass queued past them. Storage that ends the
stall with an error costs the lines it was writing, below.

**Not everything that changes who is admitted is here.** Recreating or deleting the authority takes
every record away and is not written down, and neither is a change to the rules or to the profiles,
**Allow renewal**, or the release of a former recycle bin, which the plugin's log has with the
group's identifier.

**Never a profile.** A pairing line does not state what the program asked for or what the operator
approved, and a renewal line does not state what it kept: the profiles a program holds are in its
record, and a second copy of them is what is worth stealing.

## Sealing the store again

**The store of this database sealed again is written down too**, when the settings dialog's **OK**
puts the seal into the database, and never on **Cancel**: it changes what every client reaches, so
an operator reading this file sees why every client's refusals changed. The line has `decision`
`sealed`, `reason` `store sealed again`, and `admissionKey`, `clientKey`, `operation`, `node` and
`decidedAt` as `null`; its `database` is the authority the sealed store serves, or `null` where it
serves none. Three members of its own follow: `stopped`, why the store was stopped, whole, where
the Certificate Authority page cuts a long reason short; `written`, the identifiers of the records
the seal wrote, each a version granting nothing for a rule, a switch or an answer to a renewal
whose version was lost, or a keep record that keeps the store over the key a store started again
made, its ledger of replaced entries left out; and `deleted`, the identifiers of the entries the
seal deleted because no version of them passed. `written` and `deleted` are lists, empty where the
seal wrote or deleted none.

## Starting the store again

**A store started again is written down as well**, when the settings dialog's **OK** puts the start
into the database, and never on **Cancel**: every client of the earlier store stops being admitted
at once. The line has `decision` `started`, `reason` `store started again`, and `admissionKey`,
`clientKey`, `operation`, `node` and `decidedAt` as `null`; its `database` is the authority the new
store serves. Three members of its own follow: `storeKey`, the first 16 characters of the name of
the new store's key, as the plugin's log writes it; `setAside`, the same of every key the start set
aside; and `clients`, how many clients the earlier store admitted, counted as the Clients page and
the
question Start store again asks count them: each client with an admission that gets in, none of
whom the new store admits. A revocation pressed before the same **OK** is not taken off it.

## Keeping a store

**A store kept among several is written down**, once the answer to the question over KeePass's
main window is written into the database, or once the settings dialog's **OK** puts a store
chosen with **Choose store** on the Store page into it, and never on **Cancel**: the stores set
aside stop admitting their clients at once. The line has `decision` `kept`, `reason` `store
kept`, and `admissionKey`, `clientKey`, `operation`, `node` and `decidedAt` as `null`; its
`database` is the authority the store kept serves, or `null` where it serves none. Three members
of its own follow, as on the line of a start: `storeKey`, the first characters of the name of the
key kept; `setAside`, the same of every other key found; and `clients`, how many clients stopped
being admitted. A store that an earlier keep or start had set aside adds none.

**A line written by an earlier version of the plugin can hold the whole name of a key.** The whole
name tells nothing of the key, but a file made with it can set the database's own store aside when
it is merged in. Such an audit file is best kept from people who cannot open the database.

**An authority kept among several is written down the same way**, with `decision` and `reason`
`authority kept` and its `database` the authority kept: once the answer to the question over
KeePass's main window is written into the database, or once the settings dialog's **OK** puts an
authority chosen with **Choose authority** on the Certificate Authority page into it, and never on
**Cancel**.

## Compacting the store

**A compaction of the store is written down as well**: a compaction pressed when the settings
dialog's **OK** puts it into the database, and never on **Cancel**, and a compaction the plugin
makes first, at the store's line, once the write it was made for stands. That line follows the line
of the pairing, the renewal, the certificate given up, the standing answer or the keep it was made
for. At the settings dialog's **OK** it comes before the lines of what **OK** wrote, a revocation's
among them, and it comes before the line of a program's change that records the recycle bin. It
changes nothing a client reaches; it is here so that an operator reading this file sees
when the store got its room back. The line has `decision` `compacted`, `reason` `store compacted`,
and `admissionKey`, `clientKey`, `operation`, `node` and `decidedAt` as `null`; its `database` is
the authority the store serves, or `null` where it serves none. Four members of its own follow:
`named`, how many identifiers the ledger of replaced entries the compaction wrote names, those of
every earlier ledger it folded among them; `carried`, how many statements of certificates taken
away that ledger carries, those every earlier ledger carried among them; `moved`, how many of those
the compaction took out of the summary entry, which no ledger in force carried before it; and
`automatic`, `true` for a compaction the plugin made first because the store reached half of its
room for names, or for items where the items a compaction keeps are below half or no item is left
beside a statement it moves, whatever write it was made for, a client's pairing among them, and
`false` for a compaction pressed.

## Size

At eight megabytes the file is set aside as `audit.jsonl.1` and a new file is started. The size is
checked before the plugin writes the lines waiting, up to a thousand at once, so a file set aside
can be larger by those lines. A single previous file is kept, and the file
before that is deleted. Anybody who needs more than the recent past is shipping the lines somewhere
else, which is what a line per decision is for.

**A client cannot roll the file away quickly.** Every request the rules decide about writes a line,
so a program sending requests as fast as it can would otherwise push everything before them out of
both files in a couple of minutes, including the lines recording what it did first. Each client is
recorded up to a thousand times at once and ten times a second after that, counted by its client
key so that renewing does not start it again, and a request past that is answered more slowly
rather than refused or left out. A certificate the gate refuses has no client key, since no
admission record stands behind it, and every certificate refused for a database is counted
together, apart from every client's own allowance. So the certificates a program renewed out of
give it one more allowance between them, however many it kept: presenting them beside its own
certificate, a program is recorded at up to twice the pace. A file holds about twenty thousand
lines, so a single client flooding the gate needs about half an hour to push a line out of both
files, and about a quarter of an hour while it also floods with refused certificates: a line
written just before the file is set aside goes once the next file fills, and only a line at the
start of a file lasts twice as long. A refusal naming many removed profiles is longer, so a program
holding them needs less time. Every line the client writes on the way names it, and where
what a client did first matters, the lines are worth shipping somewhere else more often than
that. A client's renewals and its revocation of itself count against the same allowance, since a
renewal refused by an earlier answer is answered at once and as often as it is asked. A change
naming a string the entry does not hold is paced, wherever the rules would refuse a protected value
on that entry, as a change of a protected value refused, whose second line takes a turn of its
own: the two are answered alike, so that a program that may only change the entry cannot tell which
of its custom names hold secrets, and pacing them alike keeps them alike. The turn counts against
the allowance as a
line does, inside the first thousand as well, so such a change spends two of them. Nothing is
written for the turn, since nothing was refused, and the refusal's own line goes to the file's
writer like every line, so neither answer waits for the file, and past a thousand lines waiting
both wait for room alike. A pairing waits on the operator, and the operator's revocation on
nobody, so neither is held back.

## A file that is not being written

A failed write costs the lines it was writing, up to a thousand, and never the request. A full disk
or a file somebody opened exclusively is reported in the plugin's log when it begins and the gate
carries on answering, because a plugin that refused every request while it could not write a log
would be a denial of service anybody could arrange. When a line can be written again the log states
so, with how many decisions went unrecorded in between, and a later failure is reported in its turn.

**A write that fails part way can leave some of what it was writing in the file**, which a share can
do. Those lines are still counted among the decisions that went unrecorded, so a decision counted
there can be in the file, whole or cut short, and the next write begins with a line break where the
file ends partway through a line. When the file cannot be read back, as an append-only file cannot,
the plugin cannot tell whether anything was left, and begins with a line break anyway, so such a
file can hold an empty line after a failure. **KeePass ending in the middle of a write can leave
part of a line too**, so the first write after KeePass starts also begins with a line break where
the file ends partway through a line, though not where the file cannot be read, since nothing then
points to anything having been left.

Not every failure lasts. A program that opens the file for reading without letting anybody else
write to it stops every line for exactly as long as it holds the file, and most programs that
follow a log leave writing open to others.

The same is true of having nowhere to write at all. If the account has no local application data
directory the plugin can find, there is no default path, nothing is recorded, and everything else
works exactly as before. Naming a file with `KEEPASSGATE_AUDIT_FILE` is what makes the audit
independent of that, and the plugin's log states which of the two happened as it loads.

A decision made once the plugin has stopped and written what it was given, by a request still
being answered as KeePass closes, has no writer left to go to. It is never recorded, however long
KeePass takes to close after that, and the plugin's log states it, once. **So is a decision still
waiting for room as the plugin stops**: stopping lets every request waiting there go, so that
closing KeePass waits for none of them, and their lines are not recorded either, in the same
single statement in the log.
