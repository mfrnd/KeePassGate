# The system on one page

<!-- A policy option of KeePass's own, named the way KeePass names it. -->
<!-- cspell:ignore Unhide -->

This page describes the pieces and the path of a request through them.
[`../DESIGN.md`](../DESIGN.md) has the reasons.

## The parts

```mermaid
flowchart TB
    subgraph client["A client program"]
        lib["PyKeePassGate<br/>or anything that speaks the API"]
        key["Its certificate<br/>and private key"]
    end

    subgraph process["KeePass, running as the operator"]
        subgraph plugin["KeePassGate"]
            listener["Gate listener<br/>loopback only"]
            tls["TLS 1.3<br/>mutual, Bouncy Castle"]
            router["Router<br/>the OpenAPI document"]
            check["Authorization"]
            handlers["Handlers"]
            tab["KPG tab<br/>on the settings, group and entry dialogs"]
        end

        db[("The open database")]
    end

    audit["Audit file<br/>JSON Lines, outside the database"]

    lib --> listener
    key -.presented at.-> tls
    listener --> tls
    tls --> router
    router --> check
    check --> handlers
    handlers --> db
    check --> audit
    tab --> db
```

**Everything is inside KeePass.** There is no service, no daemon and no second process. Close
KeePass and nothing is served.

**The listener is on loopback only.** It takes no connection from another machine. The port is the
plugin's one setting, on the window under **Tools**, **KeePassGate (KPG)**, and it is stored in
KeePass's configuration rather than in any database: one KeePass runs one gate for every database
open in it.

## The contents of the database

Every database is its own certificate authority, stored inside itself. A malicious `.kdbx` therefore
vouches for nothing but itself.

```mermaid
flowchart LR
    subgraph kdbx["The .kdbx file"]
        ca["Authority<br/>certificate and key"]
        host["Host certificate"]
        records["Admission records<br/>one per client certificate"]
        rules["Rules<br/>for groups and entries"]
    end

    ca -->|issues| host
    ca -->|issues| clientCertificate["A client certificate"]
    records -->|names the profiles for| clientCertificate
    rules -->|say what a profile reaches| tree["Groups and entries"]
```

The authority, with the host certificate and the gate key, is an entry in a group of the plugin's
own, named `KeePassGate (internal state)`, under a check keyed by a secret the database holds, and a
retirement beside it is a further entry. Each admission record is an entry of that group as well,
and so is each revocation of a client and each certificate that a program gave up or the operator
took away. A profile name is added by an entry of that group and taken off the list by a further
entry. Each version of a rule is an entry of that group too, under the identifier of the group or
entry it is about, and so is each standing answer to a renewal, under the program it is about. All
of it is inside the database, covered by the database's own encryption, and none of it is anywhere
else on the machine.

**Nothing of a rule is written on the group or entry it is about**, so a rule stays with its
group or entry wherever that is moved, and a copy of either carries none. A rule changed in two
copies of the database stands in both versions once the copies are synchronized, and the gate
grants what both allow until the operator has chosen between them, as
[`access-control.md`](access-control.md#copies-of-a-database) describes.

## The decision about a request

```mermaid
sequenceDiagram
    autonumber
    participant C as Client
    participant G as Gate
    participant R as Router
    participant A as Authorization
    participant H as Handler
    participant D as Database

    C->>G: connect, present certificate
    G->>G: does it chain to this database's authority?
    G->>D: is there an admission record for it?
    D-->>G: the profiles that record allows, less any the database no longer names
    G->>R: the request
    R->>R: does the document declare this path?
    R->>A: the verb it needs, and the node it is about
    A->>D: what do the rules say for those profiles?
    D-->>A: nearest rule wins, per profile
    A-->>R: allowed, or refused
    R->>H: only if allowed
    H->>D: read or change
    H-->>C: the answer
```

**Both halves have to allow it.** The record states which profiles a certificate may use, and only
the ones the database still names count; the rules state what those profiles reach. Neither is
enough on its own, and the record is read from the open database every time, which is what makes
revoking one immediate. The rules are read the same way, from the plugin's group in the open
database at every request, so a rule is in force from the **OK** of the dialog it was set on,
before the database is saved.

**KeePass's own policies do not narrow what a program gets.** The options under **Tools**,
**Options**, **Policy**, whether set there or enforced by an administrator, govern the person at
KeePass's window. With **Unhide Passwords**, **Export** or **Clipboard** turned off, the gate still
serves a program whatever its rules allow, protected values and whole listings included, and the
button beside an invitation on the KPG tab still copies it. **Save Database** is the exception:
with it turned off, KeePass answers a save with a warning box and saves nothing, so the gate
answers "busy" to every request that would save the database rather than put that box on the
screen.

**Every decision is written to the audit file**, allowed or refused, and so is every pairing and
renewal the operator answers and every client revoked, outside the database so that a program with
access to the database cannot edit the record of what it did.
[`audit.md`](audit.md) states where that file is and what a line in it holds.

**A change is saved as it is made, and the whole database is saved with it.** Every route that
changes something ends in KeePass's own save of the database it changed, the same save as pressing
Save, so anything else in that database that had not been saved yet reaches the disk with it: an
edit made in KeePass and left unsaved is saved by the next program that writes. While the save
runs KeePass does not respond, which on a small database is a moment and on a large one with a long
history is seconds, and with a database KeePass opened from a URL is as long as its server takes for
several downloads and an upload. Changes take their turn, so a program writing often keeps the
window busy for as long as it writes. A trigger set on saving a database runs for these saves as for
any other, message boxes included. And each save counts as activity, so a program that writes
regularly keeps KeePass from locking itself after a period of KeePass inactivity.

**A read holds KeePass still while it decides and takes what it will answer with**, so that
nothing KeePass does can change the database under it, and whether the program may have the
answer is decided at that same moment: a rule changed, a profile removed or a client revoked
while a read waited is what the read is answered by. The hold grows with the database: beside ten
thousand entries it is about four milliseconds for an entry and forty to list them all, and 25 and
86 where every entry has ten versions in its history. The values of an entry and the text of a
listing are written out once KeePass is free again.
A read waits for KeePass to have nothing else to do first, so what is typed or clicked in
the window goes ahead of it, and so do KeePass's own timers, among them the one that locks it after
a period of inactivity: each waits at most for the read it arrived during. A read that KeePass
cannot make room for within ten seconds, because it is busy with something it does not pause in,
answers "busy". **And no read starts inside a merge**: while KeePass imports, synchronizes or runs
XML Replace, what it holds is part of one database and part of another, so a read asked for then
waits for the merge to end and is answered from what it leaves, or "busy" when the merge takes more
than ten seconds. A connection made while KeePass stays that busy is closed before any certificate
instead, since which database it is for is read from KeePass first. A change is asked about the same
way as it arrives, before it waits for its turn: KeePass is held still while the group or entry it
names is found and the rules are asked, and that waits, and answers "busy", as a read does. KeePass
is free again while the change waits, so the change is asked about once more as it is made, and
that answer is the answer acted on.

**A program can ask not to write over what changed since it read.** Reading a group or an entry
hands back a tag of what it holds, and a program that hands the tag back with its write is
refused, with nothing changed, when that changed in between: for an entry anything in it that the
program may read, its fields and attachments included, and for a group its own name, notes, place
and times, but not the groups and entries inside it. The change can be an edit made in KeePass,
another program's write or a synchronize. A program that does not hand a tag back writes over
whatever is there, and the entry's history keeps what it replaced, as for any change. The program's
author chooses between the two, and no rule can require either.

A tag goes to every program holding `read` on the group or the entry, and an entry's tag covers
what that program's rules let it read: protected values where the rule holding `read` holds `P` too,
a protected title or address also where a rule holding `list` holds `P`, attachments where it holds
`A`, their names and sizes alone where `A` stands beside `list`
and not beside `read`, and nothing of either otherwise. A program without `read` is
handed no tag and cannot write under a tag. A tag never covers a value its holder may not read,
because a tag compared by a program that may not read what it covers would let it test guesses at
that. [Access control](access-control.md) has what follows from it. A tag is made with a
secret derived from the database's own host key, so it tells anyone
else nothing about what is in the entry, and it stays the same when KeePass starts again; any change
of the authority the database serves changes every tag, and so can installing a new version of the
plugin, once.

**The lock after global user inactivity is the one writes cannot postpone.** KeePass has two
timeouts, both under **Tools**, **Options**, **Security**. **Lock workspace after KeePass
inactivity** counts from the last thing KeePass did on its own screen, and a save made for a
program is one. **Lock workspace after global user inactivity** counts from the last time Windows
saw the keyboard or the mouse, which KeePass asks Windows for every second, and nothing that comes
through the gate moves it. KeePass compares both with the clock once a second, and not while it
saves. From the moment either has passed, the gate answers every request that the database is
locked, so that no further change is saved and KeePass can lock at its next check. A change being
saved at that moment is finished and answered first. A lock that falls due while KeePass has a
question of its own on the screen waits for the answer, as below. The plugin's pairing and renewal
dialogs are not such a question: a lock goes through under one and closes it as unanswered, and the
program is told the database is locked. Reading moves neither timeout.
[`getting-started.md`](getting-started.md#locking-while-a-program-writes) states which to set.

**The answer can be wrong for a second, in both directions.** Programs that read without a pause
can delay KeePass's check, and with it the lock, by a few seconds, during which they are answered
that the database is locked. And an operator who comes back to the desk in the second between the
deadline and KeePass's check keeps the database open, while a program asking in that second is told
it is locked. The next request is served.

## The states of a database

| State | Answer |
| --- | --- |
| Open | everything the record and the rules allow |
| Locked | every route answers that the database is locked, and nothing else |
| Undecided | the database holds more than one authority and the operator has not yet kept any of them: every route answers that, and nothing else |
| Held back by the store | the plugin's group in the database is lost, split between several stores, outdated or stopped: every route answers which, and nothing else, until the operator settles it as [Getting started](getting-started.md) describes |
| Full store | everything the record and the rules allow, except that pairing, renewing and giving a certificate up can be refused as `503 frozen` |
| Open twice | two copies of one database holding the same authority, a backup opened beside the original for instance, answer to the same name and cannot be told apart, so neither is served: a connection is dropped before TLS until one of them is closed |
| Closed | the gate is listening, but nothing resolves, so a connection is dropped before TLS |
| KeePass not running | nothing is listening |

A locked KeePass still answers, using a second host certificate held only in memory, made when the
database is opened and made again as it is locked, and good for ninety days from then, so a client
gets a refusal it can read rather than a connection failure it cannot interpret. At lock the plugin
lets go of the key of the host certificate the gate serves the open database with, and
[`../CA.md`](../CA.md) §208 states how much of that is erasure. The key that reads the database is
KeePass's own, and the plugin never holds it. A database locked while Undecided answers nothing,
since a responder would have to be made under one of its authorities, and neither does a database
locked with no current responder to answer with: until it is unlocked, a connection to it is
dropped before TLS, as a connection to a closed database is.

**KeePass does not lock while it has a question of its own on the screen**, and that is worth
knowing because an agent can put one there. When a save fails, KeePass warns that writing to the
file may have failed and waits for somebody to answer. Until they do, the inactivity countdown
restarts every second and nothing can lock: the database stays Open and the gate goes on serving it.
This is how KeePass behaves for any failed save, including a save the operator caused; what is new
is that a write arriving over the gate can cause it while nobody is at the desk. If a database is
kept somewhere its saves can fail, that is worth knowing before leaving the machine on a lock
timeout.

**A Windows lock during a save that a program's write makes is applied a second or two after the
save.** KeePass itself drops a Windows lock, a user switch, a suspend or a change of remote
control that arrives while it is saving, so the plugin notes such a lock arriving during its own
save, where KeePass is set to lock for it, and has KeePass lock once the save is over and the
program that wrote has had a second to receive its answer. The screen is locked by then, since
Windows locks it whatever KeePass does, so this happens behind it. After a failed save that is once
the warning is answered. `KeePass.exe --lock-all` and the lock on minimize are lost during a save, a
program's included.

## Deliberately not defended against

**A program running as the same account.** It can read the database file, the plugin's memory and
anything else that account can reach. Conceded throughout the design.

**A caller deliberately let in asking for too much.** That is what the record and the rules are for, and it
is the threat this is actually built against: an automated client, including one driven by a model,
can be talked into asking for more than it should, so what it may reach is decided here rather than
there.

**A URL a program wrote, opened by the operator.** The gate refuses a text KeePass would evaluate,
in a URL as anywhere else, and does not look at where a URL points: KeePass's Open URL starts
whatever Windows has for it, a program on a network share included, and fills in override command
lines. So a program allowed to change one entry can reach further through the operator's click than
its rules let it reach through the gate. This is conceded until one check can judge a URL with what
the gate and KeePass both know, and [access-control.md](access-control.md) describes what to watch
for.

**A text of the operator's own that takes in what a program wrote.** KeePass joins the two and
evaluates the result, and no check of the program's value alone can judge that. A URL or a field
with placeholders in it, a URL override, a trigger or a reference is to take in only what programs
trusted with the whole database may write, which [access-control.md](access-control.md) sets out.
