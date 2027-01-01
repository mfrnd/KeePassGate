# The API

This document explains the shape of the routes and records what was deliberately left out of them.

**The routing document defines what each route answers.**
[`src/KeePassGate/Spec/openapi.yaml`](src/KeePassGate/Spec/openapi.yaml) ships inside the plugin and
is read at startup. It holds the statuses, the shapes and the limits, each beside the operation,
schema, parameter or response it belongs to, and gives the reason for any one of them in a comment
beside it, where a section number in the 500 block marks whatever something cites. This document
holds what spans the API, which no one key could carry. If the two disagree, the routing
document is right and this is out of date.

Calling it from a program is [`docs/pykeepassgate.md`](docs/pykeepassgate.md), and what decides
whether a call is allowed is [`docs/access-control.md`](docs/access-control.md).

## Two rules generate the whole table §401

**The verb is the operation's own name.** Create is `create`, read is `read`, update is `update`,
strip is `strip`, delete is `delete`, list is `list`. No route decides for itself, so a reviewer
checks the routing document by reading each `operationId` beside its `x-kpg-verb`, and a route
added later has one obvious answer rather than an argument. The two routes asking what a client
may do at a node do none of the six, so they are named `get` and declare `any`, which asks about
all of them at once. Their masks are made by the walk every other question takes, `DESIGN.md`
§137, so a mask is what the gate grants the profile at the node as the rules stand: what
arrives from above cut to a limit the node holds, the letters that all versions hold of a rule
changed apart in copies of the database, and no letter where a version of the rule was lost or
cannot be read. A mask tells the client the result and not which of those made it. `sealed`,
below, is read beside the walk rather than made by it, and where it is true, a mask granting
anything there comes from a rule at the node rather than from above.

**Beside the masks the answer carries `sealed`**: whether the node's own rules refuse every
profile they do not name, which is the KPG tab's **Refuse any profile not named here** on that
node. The box counts as ticked in its third mark, where copies of the database set it
differently, and where it stands for a setting whose record is missing or unreadable, since the
gate refuses then as it does for a ticked box. A client is told only its own masks, so without it
a program given a group cannot check that the group keeps every other profile out: a group that
lets through whatever a rule above comes to grant somebody else and a group that refuses it look
the same from inside. It is the node's own setting and nothing more. The answer names no profile
the client does not hold, and nothing about what the rules grant such a profile. If `sealed`
is true, a profile the client holds that is granted anything there is named by the rules there,
since nothing from above reaches any other profile. A group above that refuses is not reported
at a node under it, as the box on that node does not show it either.

**The node is the nearest addressable thing.** A field and an attachment are not nodes, so a rule
about them is a rule on the entry that holds them. A create's node is the container it goes into,
because that is what somebody has to be allowed to add to.

**A part the entry does not carry is answered as the part, and an entry out of reach as the
entry.** A route naming a field or an attachment in its path answers `404 no field` or
`404 no attachment` once the rules let the caller reach the entry for the operation and the
entry carries no such part, and `404 no such route` for an entry that is not there or that the
caller may not reach, those two answered alike as every node is. **This reverses the answer
those routes gave before**, which was `no such route` for all three, settled by writing down
that they were one answer rather than by telling them apart. A program then had to read the
entry again after every such `404` to learn which it was, and what that read told it is what the
word tells it now: a caller the rules let reach the entry for the operation learns that the
entry is there from `getEntryAccess` if from nothing else, and a caller that may read the entry
is shown the names it carries, so telling a missing part from a missing entry shows it nothing
the entry does not show already. A caller that may only update or strip is told the word as well,
the maintainer's ruling of 2026-12-19, since a conditional write already tells it a part that is
there from a part that is not. An entry out of reach is answered as before, since an entry not there
and an entry refused are still one answer. On those routes a protected value the caller may not
write or strip is `no field`, and so is a string whose name begins `KPG.`, so
that neither reads differently from a name the entry does not hold. `openapi.yaml` §515 has the
detail. A create names a part that is not there yet, so its refusals by the rules stay the entry's,
and a field `createField` would make under a name beginning `KPG.` is `400 malformed`, §407.

## Bodies are flat, but for the fields of a new entry §409

Flat objects of strings and arrays of strings, because a request body is bytes from a caller that
has proved nothing yet and `JsonBody` reads no more where no schema asks it to. **The one
exception is a map**, which `createEntry` declares under `fields`: the custom fields an entry is
made with, keyed by name, each an object of strings with the names `NewField` fixes. It is one
level deep and read only under a name the operation's schema declares a map under, and every
other body, and every rule the store keeps, is read flat as before.

**This reverses the argument this section made**, that fields are addressed rather than patched
because a map of name to value is nesting, and that one field per request is the better REST
anyway, since a partial failure cannot leave half an entry written. That holds for a field added
to an entry that exists, so `createField` and `updateField` are unchanged. It did not hold for an
entry made with custom fields, which took a request for the entry and a request for each field
after it, and a failure between them left exactly the half entry the argument was meant to rule
out: an entry without the protected field a program made it for. So `createEntry` takes them with
the entry, the operator's ruling of 2026-12-18, and the entry is made with every field or not at
all. Each field asks what `createField` would ask, `create` and for a protected value `protected`
beside it in one rule, of the group whose rules the new entry has, and is held to what
`createField` holds its body to, `openapi.yaml` §514. `DESIGN.md` §118 has what the reader takes
and refuses.

Responses are not bound by the reader: a list of entries is an array of objects, and a read carries a
`fields` object. `JsonWriter` writes them, as widely as the reader is narrow.

## Deliberately not here §407

**Query parameters, but for what a listing needs.** Scoping is a path, so
`GET /groups/{uuid}/entries` rather than `?group=`. Filtering and paging of groups and entries
were proposed and cut, and a listing is served whole, written as it is sent, so that what it
costs the gate is the descriptions it is written from, `DESIGN.md` §143; when a database is
large enough to need them, they arrive as query
parameters on the list routes, which is where selecting among a collection belongs, and where
the only query parameter there is arrived: `includeExpired`, on the two entry listings and the
heads beside them. The listing of an entry's fields was paged for a while, since no write is
refused for how many strings an entry holds, and is a single answer written as it is sent
instead, §412. A query name nothing declares is refused, `openapi.yaml` §507, rather than every
query being refused for all time, so paging arrives by being declared.

**Moving an entry or a group between parents.** It is the one operation about two nodes, and the
router authorizes exactly one. A client holding `create` in the destination and `delete` in the
source can already do it in two calls, each properly decided and each recorded.

**Recursive delete.** A group that still holds something is refused, for the reason `deleteGroup`
gives.

**Optimistic concurrency was on this list, and both halves of its entry were wrong.** It read "an
`If-Match` over the modification time is the obvious shape and nothing needs it yet". Something
did: the operator asked for it, for the lost update below. And the modification time turned out
not to be a shape at all once it was measured. §410 has what replaced it.

**A group's expiry.** KeePass keeps an expiry on groups as well as on entries, and a group's expiry
is neither served nor accepted. KeePass does nothing with it but draw the group with its expired
icon: the entries inside an expired group are listed, searched and auto-typed as any others, so
there is nothing in it for a client to heed. An entry's own expiry is served and can be set, as
`Entry` and `EntryFields` describe.

**An entry's auto-type settings**, whether it auto-types, its sequence and the windows it is
associated with, are neither served nor accepted, and adding them would be a way around the rules
rather than a field. Auto-type is KeePass typing an entry's values into another window, the
password among them. A client allowed to update an entry and not to read its password could
associate the entry with a window of its own, or write a sequence that types the password into a
field it reads, and the next time the operator auto-types there, KeePass would hand the client the
value the rules withhold, while the audit records an update and nothing more. The `protected` switch cannot
govern it either, since the value never crosses the gate. So an entry's auto-type settings stay the
operator's, set in KeePass's own entry dialog.

**That alone does not keep auto-type the operator's, which is what this used to conclude.** KeePass's
global auto-type needs no association to choose an entry: by default an entry matches when its
title is contained in the title of the window in front, and a single match is typed at once, with
the default sequence of the user name, a tab, the password and Enter. The title is a field
`update` may change. So a client allowed to update an entry and not to read its password could give
the entry the title of a window it controls, a web page it serves among them, and have the password
typed into it. Refusing a title change to a client without `protected` would change what `update`
means across the API, so the operator's ruling of 2026-11-01 left that to a change of its own. That
change switches auto-type off for an entry a client makes, and for an entry whose title or URL a
client changes, until the operator switches it on again, `DESIGN.md` §147. So a client's write
reaches this one setting, in the one direction that takes something away from the client.

**The database's name, description and default username**, and which group is its recycle bin, are
neither served nor accepted. The name and the description are what the operator wrote in KeePass for
themselves, and either can name a person or describe what the database is for, while
`GET /gate/status` names the database by the first characters of its authority's digest, which is
what tells a client which database answered without telling it what the operator calls it. Serving
the name would undo that and help no client: a client paired with several databases already tells
them apart by the client profile each pairing is stored under, a name it chose itself. That covers
the database's own name and nothing else: **the root group's name is served like any group's**,
under the rules, and KeePass names a new database's root group after its file, so a client allowed
to list or read at the root learns that name unless the operator has renamed the group. The default
username is what KeePass's own Add Entry dialog fills in, so if it is ever wanted it is a question
about what `createEntry` fills in rather than a value to read. And the recycle bin is out of reach,
so naming it is all a route would do.

**Writing a reference or a placeholder.** A text KeePass would evaluate is refused wherever a client
writes it, `DESIGN.md` §146, so no route makes an entry that borrows its password from another
entry. A field reference read is the text it is, `openapi.yaml` §512, and the reference client
follows it under the caller's own rules. Written, KeePass would follow it under nobody's. So
references are the operator's to make, in KeePass, and a client that sends back all it read of an
entry is refused over a reference among it: an update writes only what it names.

**Destroying what a removal keeps.** The recycle bin is out of reach, so an entry already in it is
answered `404`, and no operation clears an entry's history: each keeps an overwritten or removed
value recoverable, and making it unrecoverable is the operator's, in KeePass, as emptying the bin
is. A client that may delete an entry sends it to the bin, and a client that may update it leaves a
revision behind, so neither takes away what the operator would restore, within two limits the
operator sets in KeePass: a database that keeps no bin deletes for good, from the gate as from
KeePass's own window, and an entry keeps only as many revisions as Database Settings allows, so a
client that changes it more often than that has pushed out every revision from before it started, as
`docs/access-control.md` warns the operator.

**Nodes and strings reserved for the plugin.** The plugin's own group with everything in it, and
every entry that carries a string whose name begins `KPG.`, now or in its history and wherever it
sits, the recycle bin included, are out of reach as the recycle bin is: in no listing and no sweep,
not readable, in no tag, not offered by the routes that answer what a client may do at a node, and
answered like a node that is not there, §401. Reading, changing or stripping a string of such a name
on any other entry is answered as a string the entry does not carry, `no field`, §401, and a body
that would make such a string is `400 malformed`, through `createField` and among the fields of
`createEntry` alike, as the `name` of `createField` in `openapi.yaml` describes. A group that holds
an entry of the store is refused its removal as any group that holds something is, which tells a
client that something it cannot see is there, as the bin does. `STORE.md` §633 states which nodes
those are, and why no route may serve such a node. Every group that was the recycle bin and that the
store records is out of reach as the bin is, until the operator releases it, `STORE.md` §619.

**Tags are not here yet, and nothing refuses them.** An entry's tags and a group's are neither
served nor accepted, and nothing in the rules stands against serving them, or filtering a listing on
them, since each is a field of a node the rules already answer for, §401. Writing them takes a thing
more: an option of KeePass's matches an entry to a window by its tags and its groups', so a new tag
has to switch auto-type off as a new title does, `DESIGN.md` §147. Of what a program reading entries
finds missing, tags matter most, and they wait for a change of their own.

## Optimistic concurrency §410

**The lost update.** A program reads an entry, works on it, and writes back what it read beside its
own change. Whatever the operator changed in KeePass in the meantime, or another client, or a
synchronize, is carried over by the old values, and nothing tells either side. An agent is the
caller that does exactly this, because it reads, thinks for a while and then writes.

**So a read of one group or one entry carries an `ETag`, and every request about one may carry
`If-Match`**, answered `412` when the node no longer matches the tag, as RFC 9110 section
13.1.1 has it. The targets that have a tag are a group, an entry, and an entry's fields and
attachments, one at a time or listed, which all carry the entry's tag, because a field and an
attachment are not nodes and the entry answers for them, §401. A listing of groups or entries
answers about a collection and carries none, and so does an access answer, a create sent to a
collection and the gate's own routes: those declare no `If-Match` and never read the header,
which is what a server may do for a resource it has no tag for, and the only conditional header
read anywhere is this one.

**A tag covers what its caller may read, and every caller holding `read` is handed a tag.** A
group's tag covers what `read` serves, and a group has no switches to scope it by. An entry's
covers the entry as its caller's rules open it: every string's name and whether it is protected,
the value of every string nothing protects, the values of protected strings where `read` and
`protected` stand in one rule, a protected title or URL also where `list` and `protected` stand
in one rule beside `read`, which is what a listing of entries shows such a caller, the
attachments' names, sizes and bytes where `read` and
`attachments` stand in one rule, and their names and sizes alone where `attachments` stands with
`list` and not with `read`, which is what the listing of attachments serves such a caller. A
switch counts in the rule it is written in, and profiles are combined with or, as a read combines
them. A value the caller may not read enters as a fixed mark beside its name, the same mark
whatever the value is and however long, and attachments the caller is shown nothing of enter
nothing at all, with no mark of how far its rules reach. So an entry holding no attachment has
the same tag for a caller that may read attachments and for a caller that may not, since neither
is shown any, and a rule widened over an entry where nothing new comes into sight moves no tag.
A caller without `read` is handed no tag, on a read or in a write's answer, and any `If-Match` it
sends is answered `412` without anything being written, because a condition it can never be told
the answer to is one it cannot meet and ignoring it would make the write unconditional.

**So a caller has one tag for an entry, whichever route hands it out**, and a write is asked
against that tag and answers with it: what a caller may read depends on its rules and the entry
and never on the route. Nothing about the rule is in the tag, no scope, no mask and no client, so
two callers that see the same of an entry hold the same tag, and a reader can hand its tag to a
writer that sees what it sees. Mixing the scope in was considered and dropped: the content
already differs wherever two views differ, and a scope would move a tag when an operator widens a
rule over an entry where nothing new comes into sight, a `412` for nothing anybody can see.
Binding the tag to the client's certificate would move every tag at a renewal, for nothing
anybody wrote, and would close no attack, since the guessing attack compares a client's own tags.

**This is the third answer.** The first handed every caller the tag of the whole node, and the
tag is a digest of the content: a client that may update a password and not read it wrote a
guess, compared the tag that came back with the tag it held, and had the password in as many
writes as it had guesses, measured at 614 writes and under eight seconds; a client holding `list`
alone polled the tag to learn when a protected value changed. A key keeps a tag from being
computed and does nothing about it being compared. Mixing a time or a counter into the tag stops
a write reproducing an old tag, and leaves the comparison between two reads, which a client that
may not read the value can still make; a signed token over a counter is the same thing with a
second key. The second answer kept the tag of the whole node and handed it only to a caller
whose one rule read everything it covered, `read` reaching attachments and protected values in
one rule. That closed the attack and left most agents with no tag at all: an entry KeePass or
`createEntry` makes holds a protected value from the start, its `Password`, so a rule without
`protected`, which is the rule an operator writes for a program that should not see passwords,
was never handed a tag, and its writes could not be made against what it had read. **The
operator ruled on 2026-11-10 to reverse it**: the tag follows the view. A tag holds nothing its
holder may not read, so comparing two of its tags tells a caller nothing a read does not. A guess
written blind does move the tag, through the entry's `modified`, which is in every view, and it
moves it the same whether the guess was right or wrong, with nothing derived from the value in
either tag. That rests on an update that would change nothing being written for a caller that
may not read what it names, below: a skipped guess would leave `modified`, and with it the tag,
where it was, and show there exactly as it shows in a listing.

**The cost of the third answer.** A client writing a protected value it may not read is told that
the value changed in between only by the entry's `modified`, which is in every view: a change
that moves the served second moves its tag, and a change that does not is missed. That is what
`modified` misses, two changes inside one second, a synchronize taking the other copy's strings
at an equal time, and a plugin that never calls `Touch`, and for a value in sight the content
catches all three. The client never read the old value, so nothing it read is carried over a
change it was not told of. A caller's tag changes when the operator widens or narrows its rules
in a way that changes what it sees of the node, so its next `If-Match` fails once and it reads
again, which is right, since it now sees something else. And two callers that see different
things of one node hold different tags for it, so a tag passed from one program to another is
good only between programs that see the same.

**A caller's view of an entry holds everything any route shows that caller of the entry**, and
the read routes serve what the view holds. The listing of entries shows a protected title or URL
to a caller holding `list` and `protected` in one rule, §401, so for a caller holding that beside
`read` the title and the URL are in its view: `readEntry` and `readField` serve them and its tag
covers them, while every other protected string still needs `read` with `protected`. **This
reverses a view that read protected values under `read` with `protected` alone**, under which
such a caller was shown a title by a listing and refused the same title by a read, and held a tag
that did not move when the title it had been shown changed, so its conditional write went ahead
over a change a listing would have shown it. That was first written down as a cost and then
closed, on the operator's word that a listing and a read have to agree: `list` with `protected`
brings
the listed strings into the view the way `list` with `attachments` brings in names and sizes.
Without `read` it brings nothing in, since a view that does not read holds no value. **And the
same rule decides the listing, so the two agree in both directions**: a protected title or URL
is shown to a caller, by a listing and by a read alike, when the caller may list or read the
entry on that route's own verb and holds `protected` beside `list` or beside `read` in one rule
on that entry. So a listing also shows the title to a caller holding `read` with `protected`
beside `list` without it, where it answered `null` for a title the same caller's read served.
The condition is in one place that the listing and the view both ask, and what a listing shows
of an entry's title and URL is what that caller's view holds of them whenever it reads the
entry. A caller that lists and does not read the entry is shown the title by the listing under
`list` with `protected`, as it was, and its view of the entry holds no value. One edge
of another kind is kept: a caller holding `read` and `attachments` with no `list` is
listed no attachments and reads any of them by its name, so every attachment is in its view and
in its tag, and its tag moves for an attachment it has not named.

**Rejected on the way, so they are not proposed again.** A counter or version number: KeePass
offers nothing that serves as either, the modification time having been measured and refused, the
history stopping at its ceiling and the usage count counting use; a counter of the plugin's own
in an entry's custom data, moved only on API writes, has to report the operator's edits as the
counter plus one without storing it, so two edits in a row share a number and an update is lost
between them, and closing that means writing on every edit the operator makes. A random token
per state, kept in memory, is gone at every restart, which is the behavior the key's own
reversal below took away.

**`If-Match` is optional**, at the operator's word, and that was argued rather than assumed. A
required `If-Match`, answering `428` without it, would make the safe write the easy one for an
agent; it would also turn every write a script makes into a read first, which a script that wanted
to write blindly would do anyway and learn nothing from. Optional leaves the choice with the caller,
which is where the knowledge of whether it read anything is.

**The tag is a keyed digest of the content, not a clock.** The modification time was the obvious
tag and was measured before it was used, `FINDINGS.md` under "Possible sources for the version of a
node": it steps every half to one and a half milliseconds, so two changes inside one step share it;
a synchronize takes the other copy's strings at an equal time and leaves it alone; a move does not
touch it; and a plugin that never calls `Touch` moves nothing. A digest of what the routes serve
misses none of those, for whatever its caller may read. It covers what the routes serve that caller,
as they serve it: the times to the second, which is all a file keeps of them, the strings as a read
decodes them, the expiry, the icon with its name and its digest, and an attachment's bytes at any
size, since a read hands an attachment out whatever its size, §412. An attachment's size stood for
its bytes above the largest the gate handed out, while a read was held to that.

**It is an HMAC under a key derived from the database's host certificate**, as the database stores
it, which no client holds: the gate key would have been the obvious choice and every paired client
has it. So nothing outside the gate can compute a tag for a guess, and one content gives one tag
across a lock, a restart and a reload, until the authority served changes. **The bytes a tag is made
of are no part of the contract.** A client is promised that a tag it was handed matches while what
it may read of the node is unchanged, and that a tag that does not match is refused `412`; it is
not promised the bytes. So a version of the plugin may make a tag of other bytes, which changes
every tag it touches once, and costs a client that kept a tag across the upgrade a `412` and a read,
as a change of the authority served does. That moves no version number by §411, since no program
that worked has to change: 0.2.0 does it to every entry's tag, which enters a value by a digest
kept for as long as KeePass keeps the value, `DESIGN.md` §136. **This reverses a key drawn
when the plugin loaded and kept in memory**, which made every tag change whenever KeePass started:
a client that read on one day and wrote on the next was refused for nothing anybody wrote, and the
operator asked why a tag should change when the node had not.

**A write's condition is decided where the write is made**, under the writer's lock on KeePass's
thread, against the node as the change finds it, so nothing can land between the check and the
change, and after every refusal that does not depend on it, as RFC 9110 section 13.2.1 orders
them: a node gone is `404`, a name taken or a group not empty `409`, and a dialog open on the node
`503 busy`, whatever the tag is. An update that would change nothing is asked the condition too,
under the same lock, and then writes nothing, for a caller that may read every value it names; for
any other caller it is written like any change, so that a guess at a value it may not read costs
the same right or wrong. The caller's view of the node, the same view its tag is taken of, decides
which values it may read, so a protected title or URL a listing shows the caller counts as read, on
`protected` beside `list` as well as beside `read`. A read's is decided against the tag it is
answered
with, and the tag and what it is answered with are of one moment: a group's are taken inside the
hold of KeePass's thread the read is decided in, and an entry's are both made of the view of the
entry taken inside that hold, `DESIGN.md` §119. **That reverses a tag taken
before its content**, which was the safe order while a change could land between the two: a
client was left an older tag over newer content, which its next write failed over, and never a
newer tag over older content, which its next write would have carried straight over the change.

**A write answers with the tag it left, in its body as `etag`** and not as an `ETag` header: RFC
9110 section 9.3.4 makes an `ETag` on the answer to a `PUT` mean that the body sent was stored as
sent, and on a `POST` or a `DELETE` it names nothing the request had, while this is the tag of the
caller's view of the whole node. It is taken of the node as the change left it, and of what the
caller may read of that: a change that makes a string protected leaves a view its own caller
reads less of, and the tag in the answer is of the view after. Taking a field or an attachment off
answers the entry's tag, since the entry is still there; removing a group or an entry, or creating
one, answers none.

**A condition reveals nothing about a node the caller may not reach.** It is asked after the router
has decided, so a refused node is the same `404` whatever tag was named.

**It does tell a client which names an entry carries, where the client may change or strip a part
it is not shown.** A condition is asked after a field or an attachment the entry does not carry
has been answered `404 no field` or `404 no attachment`, so a condition that cannot hold, any
condition from a client handed no tag and a made-up tag from any other, is answered `412` for a
name that is there and `404` for a name that is not. A client that may change or strip an entry
without holding `read` on it learns the entry's names that way, a name at a time and without writing
anything, and so does a client that reads the entry without `attachments` and may strip: it is
handed a tag, is shown nothing of the attachments, and a strip asks no switch, so it learns their
names the same way. A write without the condition tells it as much, by making the change wherever
the name is there, and answering the condition first would go against RFC 9110 section 13.2.1, which
has a server ignore a condition on a request that would be refused without it. The same is conceded
to `create`, whose `409` tells a client that may add and not list that a name is taken.

**A client that may change an entry, and may not read, list, strip or add to it, is not told which
of the entry's custom names hold secrets, and a secret and a missing name are paced alike.** A
protected value the client may not write or strip is answered as a
name that is not there, `404 no field`, before any condition is asked, so no such name is learned by
a condition either. A client that may add or strip as well learns it from two answers: the `409` of
a create or the `412` of a strip tells that the name is there, and the `404 no field` of a change
then tells that its value is protected. Only the refusal is written down as a second line beside the
request's decision. Every line waits for its turn once a client has spent its burst, so a change
naming a string the entry does not carry is charged the turn the refusal's line takes wherever a
protected string would have been refused, with nothing written for it, `DESIGN.md` §120. The
refusal's own line is handed to the audit's writer like every line rather than appended to the file
before the answer, which reverses a concession of the same day that the append was a fraction of a
millisecond the answer to a name that is not there did not take: what the connection runs for the
two now differs by that hand-off and by a few questions of the rules, some microseconds in all, and
waking the writer never raises it above the connection that woke it, so its append seldom comes
ahead of the answer, though on a host with no idle core the scheduler can put it there, which
`DESIGN.md` §120 states as the scheduler's part. If the writer's queue is full, the absent name's
charge waits for room as the refusal's line does, so the two are held alike there too. **The five
standard names are conceded as well**, being on every entry KeePass or the gate makes, so a
condition that cannot hold is `412` for a standard string in the
open and `404` for a protected standard string: `PUT /entries/{uuid}/fields/Notes` with a
made-up tag tells a client that may change the entry and may not set protected values whether its
notes are protected.

## A read is written as it is sent §412

**No read of an entry or of a field is refused for its size.** The answer to `readEntry` and to
`readField` is written as it is sent: each value is read where it is written into the answer, the
answer goes out in chunks, `Transfer-Encoding: chunked`, and nothing of it is kept. So what such a
read keeps alive inside KeePass is a piece of the value it is writing and a chunk of the answer,
whatever the entry holds: a protected value is decrypted, decoded and written a piece at a time from
where KeePass keeps it, wherever it can be read there, as an attachment is, and a value held in the
open is written from the string KeePass keeps, `DESIGN.md` §145. Everything that can refuse comes
before the first byte, in the order a read's refusals had already, `404` and then `412`, and the
audit line for a withheld value with them. A failure once the status has gone out cannot be
answered: the connection is closed with the last chunk never sent, so a client takes an answer for
whole only when its last chunk arrived. A `HEAD` of either runs none of it, so no value is read for
its answer. It carries the tag, which is taken first, and the first tag taken over a value reads
that value, as below. `DESIGN.md` §143 has the transport's half.

**This reverses a ceiling on reads**, the operator's ruling of 2026-11-14. An answer was built
whole, at several times the entry's strings in memory inside KeePass, 99 MB alive at once for
two hundred protected fields of 65536 characters, so a read was held to 524288 characters of
names and values,
counted over what its caller would be handed, and answered `413` past that, the ruling of
2026-11-10. An entry past the ceiling was read a field at a time, which took `list` beside
`read`, and a single value past it could not be read through the gate at all. `FINDINGS.md`
has both forms measured: the two hundred fields are about a hundred megabytes of short-lived
pieces, with a tenth of a megabyte alive at once, and a quarter less time.

**The client decides how much of an answer it holds.** The gate hands out an entry of any size, so
the bound on what a client reads is its own: a read by PyKeePassGate takes at most
`max_response_kilobytes` of its answer, 4096 kilobytes of 1024 bytes unless raised for that read or
for the client, and refuses a larger answer whole. An entry past that is read with the limit raised
or a field at a time, `listFields` and then `readField`. The limit is given for each read by the
operator's ruling of 2026-11-15, which reversed a single setting of the client, in bytes, that every
answer was read under; an exchange with a bounded answer, a pairing's among them, is read under a
limit of its own, `DESIGN.md` §144.

**The names are listed in a single answer, written as it is sent.** `listFields` serves names
and nothing else, and no write is refused for how many strings an entry holds, so the names
can come to any size. The listing is written as it is sent, as a read of the entry is, so it is
never refused, it is of the entry at a single moment, and what it keeps alive is the view's own
strings. Handed over whole it was served in parts of 524288 characters, by a `from` and a
`next`, each part a request of its own decided at its own moment, and before that it was
refused past that size, which left an entry with no route naming its strings. Neither form
was released. `listAttachments` is written as it is sent for the same reason: names and sizes,
of as many attachments as writes gave the entry.

**An attachment is read at any size, and written at up to 512 KiB.** `readAttachment` is
written as it is sent as well, and what it sends is read a piece at a time from where KeePass
keeps the attachment, `DESIGN.md` §144, so a read keeps a piece of the attachment alive wherever it
can be read there, and none is refused for size. A write is held to 524288 bytes, since it arrives
as base64 in a request's body. **This reverses a ceiling held alike on reads and writes**, "what the
gate hands out it can also be given back", the operator's ruling of 2026-11-14: a file attached in
KeePass is to be readable through the gate whatever its size, and what cannot be written through the
gate is written in KeePass. A read past the ceiling was `413`, since an answer built whole kept
about eight times the attachment alive at once. A tag covers the bytes of every attachment its
caller may read, at any size, where it covered them up to the ceiling.

**An attachment KeePass keeps another way is read through KeePass's own read, and none is
refused.** The gate reads a protected attachment in place only from the memory KeePass has
Windows protect, and another KeePass plugin can put a cipher of its own in place of that
protection, `ProtectedBinary.ExtCrypt`. A protected attachment KeePass keeps through such a
cipher, at that moment, is read through KeePass: a copy of the whole attachment for as long as
the read takes, at any size, with the answer and its tag what they are for any attachment.
**This reverses `500 unreadable`**, which answered every request that took a tag over such an
attachment and every write of an attachment while such a cipher stood, under a ruling of
2026-11-14 that the operator reversed the same day: a field and an attachment are read alike,
and a field was read through KeePass whatever kept it, and is read as an attachment is since,
`DESIGN.md` §145. It was never released. `DESIGN.md` §144.

**No write is refused for what an entry's strings come to, which reverses a ceiling held in both
directions**, the operator's ruling of 2026-11-10. A create, an update or a new field that would
take an entry's strings past the ceiling was refused `413` under the writer's lock, so that what
the gate let a client write it also handed back whole, and the refusal named what the strings
would come to, protected values included. That count was a measurement of what its caller may not
read. A client holding `update` and not `read`, or `read` without `protected`, padded an entry to
just under the ceiling and read the length of the values it was withheld off the refusal, and
with the count left out of the message it would have searched for the padding the refusals began
at. `FINDINGS.md` has the measurement, under "Possible sources for the version of a node".
Considered in its place and refused, because each keeps a refusal that depends on a value its
caller may not read: a floor or a rounding for each string, a ceiling for each protection class,
the message without its count, random slack in the ceiling, and pacing the refusals.

**The cost of these reversals.** Nothing bounds what a client holding `update` or `create`
can add to an entry beyond what a request may carry, 65536 characters in a value and 1 MiB in a
body, so how large an entry and the file around it grow is that client's to decide, a request
at a time. And a read of such an entry costs what the entry holds, in time and in short-lived
memory, on its own connection's thread: for fifty protected strings of a million characters,
about a quarter of a second and 401 MB of pieces made and let go for the writing alone,
beside the tag taken before it and the TLS under it, for as long as its peer takes to read it
within the budget a connection is given to have its answer read. A client holding
`read` on an entry it or another client can grow can keep a connection's thread that busy, on
each of the connections the transport serves at once. PyKeePassGate raises on an answer past
its own limit and does not go on to read field by field: its caller decides which strings to fetch
of an entry past that limit.

**A tag is still taken over the whole of a caller's view, however large, and it reads each value
once.** Every answer that hands a tag out, a listing of the fields and a read of a short field among
them, and every write under `If-Match` or answered with an `etag`, covers every value in its
caller's sight. A value enters a tag by its digest, and the digest is taken once for as long as
KeePass keeps the object the value is held in, as an attachment's is: KeePass replaces that object
when the value changes and never changes it in place. So the first tag anybody is handed over a
value reads it, and every tag after it costs by how many strings the entry holds and not by how long
they are. Measured on an entry of fifty protected strings of a million characters each: the first
tagged read takes about sixty to ninety milliseconds and 48 MB on its own connection's thread,
measured while a copy of each protected value was digested and overwritten, where each is digested a
piece at a time since, `DESIGN.md` §145, so that KeePass goes on protecting the value in memory,
`DESIGN.md` §136, and every tagged read after it a quarter of a millisecond. A read takes its tag
once the hold of KeePass's thread has ended, `DESIGN.md` §119, and a write inside its own turn on
that thread, where the comparison and the change are one step. `FINDINGS.md` has the numbers. No
ceiling was added for it.

## A create can be sent again §413

**The answer to a create can be lost.** A connection that breaks once the request is sent, a client
that stops waiting, or a `500` other than `not saved`, which alone is taken back out with the file
as it was, leaves a program not knowing whether its entry was made, and sending the create again
made a second entry beside the first. A client holding `list` could look. A client holding `create`
and nothing else, which is what an operator grants an agent that should add and never see, cannot.

**So `createEntry` takes a `createKey`**, and makes the entry under an identifier derived from it,
the operator's ruling of 2026-12-18: SHA-256 over the ASCII label `kpg-entry-uuid`, the client key
as its 32 bytes and the create key in UTF-8, of which the first 16 bytes are stamped as a version 8
identifier, as `NewEntry` in `openapi.yaml` sets out bit by bit. An identifier the database already
holds is `409 already created`, and nothing is made. That is asked in the write's own turn on
KeePass's thread, so of two tries carrying the same key only the first to reach the write makes the
entry, and a try whose save failed and was taken back out has left the identifier free. Without a
create key KeePass draws the identifier at random, as it always did, and a create sent again makes
another entry.

**A create key is a random value made fresh for one create, and is there only so that the create
can be sent again until it is answered**, the operator's ruling of 2026-12-20. It is not a name,
and it is never used for a second create. The client makes it, such as 16 random bytes in
hexadecimal, computes the identifier before the first try, and sends the same key with every try
of that create. So the `409` has two readings, and the program knows which applies, since it knows
whether it sent this create before. **On a try after the first, an earlier try landed**, and the
entry is under the identifier the client computed, which it reads where its rules let it. **On the
first try, the identifier the key gives is already taken**, which is all the gate knows, and the
program makes a new random key and creates again. A key made from what the entry is, its title for
instance, would have every entry sharing a title with an entry made before refused this way.

**Derived, because an identifier the client chose was refused.** An identifier somebody picks would
reach three things. A field reference `{REF:P@I:<uuid>}` left behind by an entry removed would be
taken over by whoever made an entry under that identifier next, and KeePass would fill every entry
referring to it from the new entry. An entry living only in another copy of the database would be
captured by the next synchronize, which matches entries by identifier, so a client could make an
entry under the identifier of an entry it may never reach and have the merge join the two. And a
create naming an identifier would answer whether the identifier is held, which tells a client about
nodes it cannot see. Each needs an identifier somebody else chose, and reaching such an identifier
through the derivation takes a SHA-256 preimage. The client key is in the input, so no key one
client sends reaches an identifier another client's keys give, and two clients that happen on the
same key make two entries. An identifier made from a random key gives nothing away about the key
either. **An entry the client made itself is still open to the merge**: its own key gives that
identifier again, and a gate serving a copy that has not met the entry, or its deletion, makes the
entry anew. The synchronize that joins the copies keeps the later version, so an entry the operator
moved, changed or deleted for good in the other copy comes back as the client sent it.

**A group takes no create key.** A group's create sent again after a lost answer makes a second
group of the same name, normally an empty one, which the operator can delete.

**The client key and not the certificate**, because a renewal keeps the client key and issues a
new certificate, `CA.md` §217, so a try sent after a renewal is still a try of the same create. A
client that pairs again holds a new client key, and its tries reach nothing its earlier pairing
made.

**A node refused and a node absent answer alike, §401, and the `409` is a concession to that.**
It is answered wherever the node carrying the identifier is: in the recycle bin, moved where this
client cannot reach it, under a rule that keeps it out, or a group rather than an entry. A `404`
there would read as a group out of reach, and making the entry again would make the second entry
the key is there to prevent. The concession costs nothing a client could use: the answer tells that
an identifier this client derived is taken, and nothing about where the node is, what it holds or
whether the client may reach it, and a key reaches an identifier somebody else chose only through a
SHA-256 preimage. The group the create is sent to is still asked about first, so a client that may
not create there is answered `404` before the identifier is looked at, and a body the routing table
refuses, or a body naming a field the database cannot tell from a field every entry has, is answered
for the body before the identifier as well.

**A create key whose entry was deleted for good is used up**, the operator's ruling of 2026-12-20.
KeePass records the identifier of every node it deletes for good among the database's deleted
objects, a removal with no recycle bin kept and an emptied bin alike, and a create key whose
identifier is there is `409 already created` as well, since making the entry again would bring
back a node the operator removed, under the identifier it was removed by. **That holds only as
long as the record does**: **Delete** under Deleted objects information in KeePass's Tools,
Database Maintenance takes it away, and so does a program that saves the file without it, a copy
that has not met the deletion never had it, and a try sent there makes the entry again. **Nor does
it stop a client that holds `create` from making the entry again under another key.** A create key
keeps one create from landing twice, which is what a client that lost an answer needs, and a client
that means to make another entry needs no key to do so.

**Stored nowhere.** The entry holds what the body named and not the key. The audit's line for a
create names the group, as every create's line does, and neither the key nor the identifier
derived from it, `DESIGN.md` §120: a line records the authorization rather than what the body
carried, and a random value tells the operator reading it nothing.

**The cost to the database.** An identifier made from a random key is as unpredictable as an
identifier KeePass draws, since 122 of its bits come from a digest of the key where 122 of KeePass's
are random. An entry whose identifier begins as an identifier of the plugin's store does, `STORE.md`
§609, is served as any other, since the plugin tells its own entries by their strings, `STORE.md`
§633. Copies of the database served by two hosts at once, `DESIGN.md` §113, make the
entry in each copy where a try lands at each host before they meet, and the synchronize that joins
them finds one identifier and keeps the later entry.

## Durability §408

Every write goes through the plugin's single writer: it takes one lock, marshals to the thread that
owns the database, makes the change, calls KeePass's own save, and does not answer until KeePass
reports nothing left unsaved. A `200` that meant "in memory, maybe" would be a lie an agent cannot
detect. An update that asks for nothing new saves nothing, and its `200` is about the database
KeePass holds. The routing document's own description, `openapi.yaml` §501, states how a client
meets that: a read that finds a change before its save lands, and the revision a change leaves.

## The version is the contract's §411

The plugin, PyKeePassGate and the routing document carry one version, and it is the version of
this API's contract, which is what makes it something a client can compare. **A change a client
may rely on moves the minor version, a change that breaks an existing client moves the major, and
a patch changes no contract.** Breaking is a program that worked before having to change: a route,
a status or a body on the wire, what a certificate or an admission record carries, or what the
client raises or returns. That is a design rule, written here as part of the contract, and not a
convention a release checks: nothing enforces it but whoever makes the change.

**A client works with a gate when their major versions are equal and the client's major and minor
do not lead the gate's.** Patches are released on each side on their own, so they are not
compared, and a gate ahead of its client is a working pair, since everything the client relies on
is still served. By that comparison a `0.3` client does not work with a `0.2` gate, and a `0.2`
client takes a `0.3` gate for a gate it works with. Release 0.3.0 breaks the `0.2` client on a
single route all the same, as the paragraphs below allow: `GET /gate/whoami` answers no
`profilesUnreadable`, which that client requires, so its `identity()` and `whoami` fail against a
`0.3` gate, and the release notes mark it as breaking.

**And the client refuses any other gate, before it sends anything else.** A paired client asks
the status route before its first request, and the pairing hello carries the version beside the
gate's proof, since a connection that arrived on an invitation reaches no other route: the client
reads it once the proof verifies and stops before the request that puts it in front of the
operator. Either raises an error naming both versions, and the command line exits with it. A
version that does not read as three whole numbers is refused as well, since nothing about it can
be compared.

**Under 0.x a release may break an earlier 0.x release.** While the version begins with 0, a
release owes an earlier release nothing, so a change that breaks an existing client can be a
0.x minor version, and the release notes mark it as breaking. Only a release from 1.0.0 on is
owed anything by a later release: from there on a change that breaks an existing client moves
the major, as the rule above has it. `STORE.md` §645 states the same for what a release stores
in a database.

**The comparison cannot tell such a break.** Every 0.x release has the same major version, so
a client that a later 0.x gate breaks still takes that gate for a gate it works with. Under
0.x the release notes are where a break is stated, and what the comparison still catches is a
client that leads its gate.

**This reverses a consequence this section drew, and the reason it drew it is the paragraph
above.** With the major versions required to be equal, a change that breaks an existing client
was held to be no 0.x minor version any longer, since the client it breaks would still take
the gate for a gate it works with, and the next such change was to be 1.0. The operator ruled
on 2026-11-15 that a 0.x release may break an earlier 0.x release and that earlier versions
count from 1.0 on. So the consequence is given up and what it guarded against is accepted
while the version begins with 0: a break that the client's check does not catch.

**0.2 breaks the 0.1 client.** 0.1.0 was released and had no users, so the operator ruled on
2026-11-08 that the changes of 0.2 that break it stay in 0.2. That ruling set the consequence
aside a single time and had it hold from 0.2.0 on, which the ruling of 2026-11-15 reversed. A
0.1 client checks no version and reads an answer under a `Content-Length` and nothing else, so
against a 0.2 gate it raises `ProtocolError` for every answer written as it is sent, §412: each
listing and each read of an entry, of a field or of an attachment.

**0.3 narrows what a program may name, and stays 0.3.** From 0.3.0 on a field whose name begins
`KPG.` is the plugin's own and out of every route, `STORE.md` §633, so a program that named
fields of its own with that prefix has to rename them, and the release notes mark that as
breaking. Nothing else changes for a program: the client is not changed by it, and a 0.2 client
works with a 0.3 gate as the rule above has it. It stays in 0.3 by the rule for 0.x, which the
ruling of 2026-11-15 gave.

**0.3 changes where an admission record is kept and what it names, and nothing a client is sent.**
From 0.3.0 on an admission is a record of the plugin's store, and it names the authority that
issued its certificate and, where a renewal wrote it, the certificate it was renewed from,
`STORE.md` §615 and §648. The record is the gate's own and no client reads it: the bundle a
pairing and a renewal answer with is as it was, a certificate carries the claims it carried, and
`DELETE /gate/certificate` gives up the certificate on the connection and no other, as it did.
An admission that 0.2 wrote is not read, `STORE.md` §645, so every program pairs again, which is
the operator's act and the client's ordinary command.

**0.3 adds words a client may rely on**, which is what moves the minor version. A `503` carries
`lost`, `split`, `outdated` or `stopped` where the database's store holds the gate back, `lost`
from a gate that was serving the database when its store key went and only until the database
is locked or closed, and `frozen` to a pairing, a renewal and a certificate given up alone
where the store has no room for its next write, `STORE.md` §656. A pairing, a renewal and a
certificate given up are answered the same words where the store came to hold the gate back or
to have no room by the time of their write, and `undecided` where a second authority came to
stand by then beside the request's own, `STORE.md` §627. Each is a
`503`, so a 0.2 client takes each for the gate being unavailable and works on, and the 0.3
client raises a class of its own for each.

**0.4 takes every former recycle bin out of the routes, and stays 0.4.** From 0.4.0 on a group
that was the database's recycle bin and that the store records is out of reach as the bin is,
with everything in it, until the operator releases it, `STORE.md` §619. Under 0.3 such a group was
served. A program is answered `404` for it, finds it in no listing and no sweep, and cannot remove a
group holding it, and the release notes mark that as breaking. A group that stopped being the bin
before the store was started again is not recorded, and stays served until the operator empties or
deletes it. The store moves to format 2 and 0.4 reads no store 0.3 wrote, `STORE.md` §645:
every route answers `503 outdated` until the operator starts the store again, and every program
then pairs again, as from 0.2 to 0.3. A change to the operator's entries is answered
`503 frozen` where the store has no room for the record of the bin the change leaves. The
client changes only in what its errors describe, so a 0.3 client works with a 0.4 gate as the
rule above has it. It stays in 0.4 by the rule for 0.x.

**0.5 changes how a client is named, and stays 0.5.** From 0.5.0 on the gate makes the client key at
the pairing, and it is never an admission key. The answers to a pairing and to a renewal carry it
as `clientKey`, and the client stores it as it came. A 0.4 client that pairs with a 0.5 gate does
not read it: it stores the admission key of its first certificate, which its record does not
carry. The gate admits it all the same, and it holds the right key once it has renewed or paired
again under 0.5, which the release notes mark as breaking. A client paired before keeps its key and
needs nothing done. The store stays at format 2, so 0.5 reads the store 0.4 wrote and no program
pairs again for the update alone.

**0.5 refuses texts 0.4 stored.** A text KeePass would evaluate is `400 placeholder`. A line
break or a tab in a title, a user name, a password, a URL or the name of a group is
`400 control character`, and so are the other characters `UnfitText` in `openapi.yaml` lists, some
of them in any text. A brace in the name of a custom field is `400 malformed`. A 0.4 client raises
`RouteRefused` for each, and a program that wrote such a text has to change, which the release notes
mark as breaking.

**0.5 takes an entry with a field whose name begins `KPG.` out of the routes**, now or in an
earlier version of the entry, as an entry of the plugin's own. 0.4 served such an entry without the
field, and the release notes mark that as breaking.

**0.5 adds words and members a client may rely on**, which is what moves the minor version. A
field or an attachment missing from an entry the caller may reach is `404 no field` or
`404 no attachment`, a create sent again under its `createKey` is `409 already created`, §413, a
create takes custom fields under `fields`, §409, and the answer about access at a node carries
`sealed`. PyKeePassGate 0.4 works on with each: it takes the two words for the `404` they were,
sends neither `createKey` nor `fields`, and passes over `sealed`. A program that holds an answer to
the schemas of the 0.4 document refuses `sealed` and `clientKey`, which the release notes mark as
breaking. A 0.5 client relies on all of these, and refuses a 0.4 gate before it asks anything else.

**0.6 adds the icon of an entry.** A create and an update take `icon`, `iconName` and `iconPicture`,
a read answers `icon`, `iconName` and `iconSha256`, a write that names a picture and a name for it
answers `iconNameStored`, and `409 no icon` is a word of its own, `DESIGN.md` §148. PyKeePassGate
0.5 works on with each: it sends none of the members and passes over the others. A program that
holds an answer to the schemas of the 0.5 document refuses the three members of a read entry, which
the release notes mark as breaking. The icon enters the tag of an entry, so every entry's tag
changes once with the update to 0.6.
