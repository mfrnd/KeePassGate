# PyKeePassGate

<!-- One of Python's built-in functions, named the way Python names it. -->
<!-- cspell:ignore repr -->
<!-- What Python calls what an `on_wait` must not hand back, named the way Python names it. -->
<!-- cspell:ignore awaitable coroutine -->

The reference client for [KeePassGate](https://github.com/mfrnd/KeePassGate), a KeePass 2.x plugin
that serves a small specification-defined API over mutual TLS so that automation and AI agents can
each be given a narrow, revocable, audited slice of a database.

**Reference implementation** means the code here is the second copy of the specification. Where the
plugin and this disagree, one of them is wrong and a test should already have said so. It also means
what is missing is a statement: a route with no method here is a route the gate does not serve.

## Install

```shell
uv add pykeepassgate              # as a dependency of the project this is run in
uv tool install pykeepassgate     # or the command line on its own
```

`pip install pykeepassgate` takes the same path. A client works with a plugin of its own major
version whose major and minor it does not lead, whatever the patch on either side, so `0.2` works
with `0.2` and `0.3` and not `0.1`, and it refuses any other before it sends anything else, as
[`API.md`](https://github.com/mfrnd/KeePassGate/blob/master/API.md) §411 has it. One dependency,
`cryptography`, because the gate
hands over a PKCS#12 and Python's `ssl` reads PEM. Everything else, the command line included, is
the standard library.

## Pair

The operator presses **Invite** on the **KPG** tab of the database's settings dialog and sends
the invitation over a second channel. What they see while doing it is
[`docs/pairing.md`](https://github.com/mfrnd/KeePassGate/blob/master/docs/pairing.md), and worked
examples of everything below are
[`docs/pykeepassgate.md`](https://github.com/mfrnd/KeePassGate/blob/master/docs/pykeepassgate.md).
It is spent by the first client to use it and it does not survive KeePass closing.

```shell
pykeepassgate pair --name agent-invented --profile-name reader
```

The gate listens on 51776 unless its operator chose another port, and `pair` dials that without
being told. A different one goes in `--port`, and the **Listening** row of the operator's
**Tools**, **KeePassGate (KPG)** window shows which it is.

Leave `--invitation` off and the token is read from standard input, so it stays out of the shell
history and out of the process list. At a terminal it is asked for, and each character typed or
pasted shows as a `*`.

The same thing from a program:

```python
from pykeepassgate import api

credentials = api.pair(
    invitation="...",
    name="agent-invented",
    profiles=["reader"],
)

print(credentials.profiles)  # what the operator approved, not what was asked for
print(credentials.admission_key)  # what the operator's audit file names this certificate by
print(credentials.client_key)  # what the KPG tab knows this client by, kept through renewals
```

`pair` prints the profiles and both keys, and `identity` prints them again without connecting.

## Use

```python
from pykeepassgate import GateClient

client = GateClient.open()
print(client.status())
print(client.identity())  # who the gate admits this client as, and which profiles count now
```

```shell
pykeepassgate status
pykeepassgate identity   # what is stored, without connecting
pykeepassgate whoami     # what the gate admits this client as now
```

**What a client may do at a node is something it can ask before trying.**
`client.entry_access(uuid)` and `client.group_access(uuid)` answer one mask per profile, in the
notation the operator's tab shows a rule in, and `.allows("RP")` asks whether one of those masks
reads the protected values there; `pykeepassgate access --entry <uuid>` prints them. A mask is
what the rules grant at the node rather than which operations would succeed there: removing the
node asks the group above it for `D` as well. `.sealed` is whether the node's own rules refuse
every profile they do not name, which a program given a group checks to know that a rule added
above the group reaches no profile the group does not name. A node where it may do nothing is
refused as a node that is not there.

An entry KeePass shows as expired is listed and read like any other, because an expiry is advice
rather than a control. `client.entries(include_expired=False)` leaves the expired ones out, a read
entry's `expires` says when it expires, and `client.update_entry(uuid, expires=False)` takes the
mark off a password that has just been rotated.

**A create is sent again when its answer is lost.** `create_entry` sends every create under a
create key, a random value made fresh for that one create and never used for another, and the gate
makes the entry under an identifier derived from it and the client's client key. So once a try may
have reached the gate and its answer was lost, the same create goes again under the same key, for
as long as `retry_create_timeout=` allows, thirty seconds by default, and a try finding the
identifier taken is an earlier try having landed: the call returns the identifier. When the repeats
run out it raises `CreateUncertain`, carrying `create_key` and `uuid`, and calling `create_entry`
again with `create_key=` that key settles it. `UuidTaken` on the first try is the identifier taken
already, which is all the gate knows: call again without a key. A program that has to survive its
own crash makes the key with `pykeepassgate.api.new_create_key()`, stores it with
`client.entry_uuid(key)`, and passes it in.

**A value comes back as the entry stores it**, a field reference such as `{REF:P@I:...}` included,
and `pykeepassgate.refs.resolve(client, entry, value)` gives what KeePass would give for it instead:
it follows a reference by identifier, reading the entry it names under this client's rules, and the
placeholders for the entry's own strings, and refuses with `Unresolved` what it cannot answer as
KeePass would, such as a search by title. A resolved value can hold a password of any entry this
client may read, chosen by whoever may change the entry, and `refs.resolve_entry` tells by
`protected` which values do. `pykeepassgate show <uuid> --resolve` prints an entry that way.

**A write can wait on the node still holding what was read.** A group, an entry, a field or an
attachment read on its own carries `etag`, and every write about one takes `if_match=`: the write
is refused with `PreconditionFailed`, and nothing changed, when somebody changed the node after it
was read, the operator in KeePass among them. An entry's tag covers everything in it that this
client may read, and a write answers with the tag it left, for the next write to name. The gate
hands a tag to every client holding `read`, so two clients that see different things of an entry
hold different tags for it, and a client writing a value it may not read is not told by its tag
that the value changed in between. It answers the `if_match` of a client without `read` with
`PreconditionFailed`.

**Nothing it hands back prints a value.** The `repr` of an entry, its fields, a field, an
attachment, a resolved string or a response names what it is and shows none of what it holds, so a
log line or a traceback carries no secret. A value is printed only by reading it.

**Every command takes `-o json`** for a program, such as `pykeepassgate entries -o json | jq`, and
`plain`, lines for a person, unless told otherwise. Both name a withheld value as withheld rather
than printing it empty, and a failure is a sentence on standard error and an exit code in either.

## Renew a certificate, or give one up

```shell
pykeepassgate renew --lifetime 30
pykeepassgate revoke
```

`renew` asks the operator for a new certificate in place of the certificate this client holds, which
they approve on screen as they did the pairing, so it waits while they read: six minutes, as pairing
does, or `--connection-timeout` where that is longer. It stores the new identity where the old
identity was, by writing it whole beside the old identity first and then writing the four files
over, leaving anything else in the directory alone, and then gives the old certificate up by
presenting it. A crash while it writes them over can leave a file cut short, and where the identity
then does not open, a command that reads it fails naming the directory ending `.renewing`, where the
new identity is whole, and how to put it in place unless it was given up since, wherever its
certificate has not expired and every file left is as that directory or the directory ending
`.retired` holds it, whole or cut short, with a file of them cut short. `--lifetime` is a proposal,
and the new `expires` is what the operator picked. When giving the old certificate up does not
happen, the renewal has still worked: the old identity is kept beside the new identity in a
directory ending `.retired`, `renew` states so and exits 1, and `revoke --directory` on that
directory gives it up. A later `renew` gives it up first itself, and forgets it once the gate takes
it back, already refuses it or it has expired, and only while the gate admits this client.

`revoke` asks the gate to take away the certificate this client presents, that certificate and
no other, so a certificate renewed from it stays admitted. Once the gate answers that this is
saved, `revoke` removes what is stored for the certificate. When the gate does not confirm it,
nothing is removed. A certificate the gate already refuses, taken away, of a client the operator
revoked, counts as given up, and so does a certificate that has expired by this machine's clock,
which the gate is not asked about. The files of either are removed as well. From a program,
`client.renew()` and `client.revoke_certificate()` ask the gate, and `api.forget(directory)`
removes the files.

A pairing, a renewal, the command `revoke` and a removal each hold the identity's directory while
they run, and a second one fails at once with `IdentityInUse`. From a program,
`api.exclusive(directory, ...)` holds it over a revocation and the removal after it,
`api.forget(directory, held=True)`.

## What to catch

Every exception says what to do next rather than what went wrong, because that is the part a caller
has to decide. Everything in the table but its last four rows derives from `GateError`, which
catches whatever this client raises of its own and nothing the standard library raises.

| Exception | What it means, and what to do |
| --- | --- |
| `DatabaseLocked` | The database is locked. Wait, and try again, or hand `retry_locked_timeout=` to the client and let it wait. Raised before anything is sent when the handshake was answered with the certificate only a locked database has, and as the gate's `503 locked` while the database is locked: nothing was done. A request under way as the database locks usually raises `TransportError` instead, because the gate closes its connection. |
| `GateBusy` | The gate cannot serve this right now: a write under a dialog open on what it would change, under a message box, or while KeePass is busy with something of its own for longer than a write waits, or a read, or a write as it is first asked about, while KeePass could not be held still for it. The same, with `retry_busy_timeout=`. |
| `AuthorityUndecided` | The database holds more than one certificate authority, this client's among them, and the operator has not yet kept any of them, which KeePass asks about on its own screen. The same, with `retry_undecided_timeout=`, and pair again if the authority kept is not this client's. |
| `StoreLost` | The database's file holds no store key any more, as the entry that carried it deleted for good leaves it. Only a gate that was serving the database answers it, until the database is locked or closed; it ends when the operator creates an authority again at KeePass, after which this client pairs again. Nothing waits it out. |
| `StoreSplit` | The database holds the plugin's store under more than one store key, and the operator has not yet kept one at KeePass. Every route answers it until somebody chooses; nothing waits it out, and a client of the store not kept pairs again. |
| `StoreOutdated` | The plugin serving the database does not read its store, which a later release raised or wrote a record of a kind it does not know into. Every route answers it until that plugin is updated; nothing waits it out. |
| `StoreStopped` | The database's store is not whole, as a record of the plugin's edited or deleted by hand leaves it. Every route answers it until the operator seals the store again at KeePass; nothing waits it out. |
| `StoreFrozen` | The database's store has no room for its next write. The gate answers this to pairing, renewal and giving a certificate up, and to nothing else, until the operator gives the store room at KeePass; a certificate given up stays admitted meanwhile, and nothing waits it out. |
| `GateUnavailable` | The base of every class above from `GateBusy` on, so catching it catches every `503`, and raised on its own for a `503` whose word this client does not know or that names none, with the word on `.error`. Nothing waits that one out. |
| `NotAdmitted` | The gate does not admit this certificate: it was never admitted, it was revoked, or it has expired, which is named as such, with the moment, before anything is dialed once this machine's clock is five minutes past it. To go on reaching the gate, pair again: a renewal needs a certificate that has not expired. To give the identity up, `revoke` removes what is stored for it. A client kept open while another program renewed or paired into its directory is told to open the identity again, which is all it takes. |
| `ProofRefused` | During pairing: the token is wrong, or whatever answered is not the KeePass whose operator holds it. Stop. |
| `PairingRefused` | The operator said no. The invitation is spent, so ask for another. |
| `PairingUnanswered` | Nobody answered the dialog. The invitation is **not** spent, so this can be tried again. |
| `PairingError` | The base of the three above, and raised on its own for the rest of what stops a pairing, with a message saying which. A name or a profile the gate would refuse, or more profiles than the 32 it takes, is caught before the request is sent: correct it and pair again. An invitation that is gone ran out or was spent: ask for another. An exchange the gate no longer holds leaves the invitation good: pair again with it. A pairing route the gate does not have is the two halves disagreeing about the wire. |
| `RenewalRefused` | The operator refused this renewal. On the dialog's own turn every refusal reads so, including one for this session, until a date or forever, which the next request is answered with at once, without the dialog. The certificate this client holds still works until it expires: ask again later, or pair again before then. |
| `RenewalRefusedThisSession` | The operator refused every renewal by this client until KeePass exits, and the gate keeps that answer in memory only. Ask again after KeePass has been restarted or once the operator has allowed renewal again on the KPG tab's clients page, or pair again before the certificate this client holds expires. |
| `RenewalTooEarly` | The operator refused the renewals of this client until `.not_before`, and asking before then is answered without anybody being asked. Ask again from then, or once the operator has allowed renewal again on the KPG tab's clients page. |
| `RenewalRefusedForever` | The operator refused every renewal by this client. Ask again once the operator has allowed renewal again on the KPG tab's clients page, or pair again, with an invitation from the operator, before the certificate this client holds expires. |
| `RenewalUnanswered` | Nobody answered the renewal dialog, and nothing changed. Ask again when somebody is at the screen. |
| `RenewalError` | The base of the five above, for a caller that only wants to know whether the operator let the renewal happen. Never raised on its own. |
| `PreconditionFailed` | The gate did not serve a request made with `if_match`, so nothing was read or changed: `412`. Most often the node no longer holds what the tag named: somebody changed it after the tag was taken, another client, the operator in KeePass, a merge or a plugin. Read it again, which hands back its tag as it is now, and decide again. Any `if_match` from a client the gate hands no tag to is answered the same; send none. An `if_match` the gate could not read, a tag without its quotes or a weak tag, is a `ProtocolError` before anything is sent. A `RouteRefused` with `status` `412`, so catching that catches this. |
| `NoField` | From `field`, `update_field` and `strip_field`: the entry is there and this client reached it, and no field of that name is there for it, `404 no field`. That is a name the entry does not hold, and a name beginning `KPG.`, whether or not the entry holds it. From `update_field` and `strip_field` the field may also be there and protected, where this client's rules do not let it set the value or take the field away. Where the entry holds no such name, add the field with `create_field` or go on without it, except under a name beginning `KPG.`, which no client can create: `create_field`, and `create_entry` among its `fields`, refuse it alike, `RouteRefused` with `400 malformed`. A protected field is the operator's to open. A `RouteRefused` with `status` `404`, so catching that catches this. |
| `NoAttachment` | The same, from `attachment`, `update_attachment` and `strip_attachment`, for an attachment the entry does not hold, `404 no attachment`. A `RouteRefused` with `status` `404`. |
| `RouteRefused` | Everything else the gate refuses, carrying the status and the reason it gave, usually one word. A `400 placeholder` is a text KeePass would evaluate, and a `400 control character` a text holding a character it has no use for, such as a line break in a password. A `413` tells in a sentence that the request's body is over the 1 MiB the gate takes. A refused `head` carries the status alone, because its answer has no body to tell anything in, a `503` aside, whose word the gate names in a field as well. A `404` other than `NoField` and `NoAttachment` is deliberately both "no such node" and "not yours", so a client cannot map a database by asking: if the node should be there, the rule is too narrow and the operator has to widen it. |
| `Withheld` | A protected value this client may not read, from every way of reading one: the rule that lets it read or list the entry does not grant `P`, which the operator can add. Never `None` or an empty string in its place; `entry.withheld` and `field.withheld` name what is kept back without a `try`, so `{name: entry.fields[name] for name in entry.fields if name not in entry.withheld}` reads every value this client may read. |
| `Unresolved` | From `pykeepassgate.refs.resolve` alone: a value it will not give as KeePass would, such as a reference that searches by title or names an entry this client cannot read, a placeholder KeePass replaces and it does not, or a value that takes more work than it spends. The message names which. |
| `AmbiguousName` | A name only KeePass's own comparison can match: an entry's standard strings, `password` among them, when the entry holds the string under no name spelled exactly so beside a name beyond ASCII or with a null in it that KeePass may read as it, and a placeholder naming a field only in another case beyond ASCII. Never an empty string in its place. |
| `IncompatibleGate` | This client does not work with the gate's version: another major version, or a minor version this client is ahead of. Raised before anything else is sent, naming both versions, which are `.client` and `.gate` as well. Update whichever half is behind. |
| `MalformedToken` | The text handed over is not an invitation, so nothing was sent. Check what was pasted. |
| `ProtocolError` | Something on the wire is not what the protocol allows: an answer this client cannot read, or a request it will not send. Do not retry an answer it cannot read: the two halves disagree about the wire, which `tests/pykeepassgate/test_protocol.py` exists to stop. An answer longer than the limit it was read under is refused this way too. For a read under `max_response_kilobytes` the message names the setting: raise it, for that read or for the client, rather than retry. An answer of a bounded shape, a pairing's or a write's among them, is read under a limit no setting raises, and its message names none: asking again reads the same answer. |
| `NotPaired` | Nothing is stored for a paired client where this looked: nothing has paired under that profile, its identity was given up, or the directory named is not the one the pairing used. Pair, or name the profile or the directory it used. A `StorageError`, so catching that catches this as well. |
| `IdentityInUse` | Another pairing, renewal, revocation or removal holds the identity's directory, in another program or on another thread. Nothing was asked of the gate and nothing was changed: try again once it has ended. A `StorageError`, so catching that catches this as well. |
| `StorageError` | From `pair`, before anything is sent: the directory cannot hold credentials, and the message says why. Nothing is spent, so fix that and pair again. Afterwards: what is stored for this client will not read, or could not be written, and the message names the file or the directory to look at. A key stored under a password is one of these when no password was given, or the one given does not open it. |
| `TransportError` | No whole answer arrived: nothing is listening, the socket a `dial` handed back could not be used, closed or never connected, the handshake failed, as below, or the connection broke or timed out once the request was on its way. After a read, send it again. After a write, the change may have landed, so look before sending it again: read or list what it changed, where the rules allow that, or ask the operator. `create_entry` sends a create again itself. |
| `CreateUncertain` | From `create_entry`: the answer to a try that may have reached the gate was lost and the repeats ran out, or would not read, or was a `500` other than `not saved`, so whether the entry was made is not known. A `TransportError` carrying `.create_key` and `.uuid` and no value of the entry: read the entry by `.uuid`, or call `create_entry` again with `create_key=` that key, where `UuidTaken` is an earlier try having made it. |
| `UuidTaken` | From `create_entry`, on a create's first try: the identifier its key gives is already taken, which is all the gate knows, and nothing was made. Call again without a key. Given the key a `CreateUncertain` carried, it is that create's earlier try having landed. |
| `ValueError` | A setting or an argument that could not work, refused where it is given and before anything is dialed, stored or spent: a port, a host, a timeout, a retry budget, a response limit, a lifetime, a profile's name, an expiry, a key password, a `dial` or an `on_wait`. The message names it. |
| `AttributeError` | Something this client never read: a listed entry's `username`, `password`, `notes`, `protected`, `expires` or `custom()`, a listed group's `notes`, a listed field's `value`, a listed attachment's `content`, a listed group's or entry's `etag`. Read it first. Also the `etag` of an answer the gate gave no tag for, because this client holds no `read` on the node, which the message names. Never raised for a withheld value. |
| `KeyError` | A name `entry.fields` or `entry.custom()` does not hold, as from any mapping. |
| `TypeError` | A `dial` that handed back something other than a connected stream socket, such as a datagram socket, which is a mistake in the program's own `dial`; what it handed back is closed first, if it can be. A socket it handed back already closed or never connected is a `TransportError`, whose message is that the socket could not be used rather than that a handshake failed. Also an `on_wait` that handed back a coroutine, a generator, an async generator or another awaitable, which this client never awaits or iterates, in place of the wait it was called for, with the refusal as its `__context__`: a coroutine or a generator that has not started is closed first, and nothing is slept. While a renewal gives the old certificate up, it is `stopped_by` on the `Renewal` instead. |

**The `503`s are the only refusals this client will wait out**, with the lock read off the
certificate only a locked database answers the handshake with, which is waited out as `503 locked`
is, and only when a budget is given for its word. Each `503` carries a `Retry-After` giving when to
come back, the lock two seconds, and each of the three budgets, a budget for each word, is how long
to go on doing that. All three are off by default, so a refusal is raised exactly where it happened,
and a word none of them names is raised at once whatever they are set to. Nothing else is retried
but a create whose answer was lost, as [Use](#use) explains, because waiting fixes none of the rest.
`on_wait=`, on `GateClient.open` and on `pair`, is called before each wait with the refusal, or the
`CreateUncertain` a create sent again would end with, and the seconds about to be waited, and what
it raises ends the waiting and reaches the caller in place of the wait, so a program can log that it
is waiting or stop at a deadline of its own. While a renewal gives the old certificate up, an
`Exception` it raises is `stopped_by` on the `Renewal` instead, since the renewal is made by then,
and a `KeyboardInterrupt` or a `SystemExit` leaves `renew` as it came. `docs/` has the whole of it.

**`pair`, `renew` and `revoke_certificate` can meet `StoreLost`, `StoreSplit`, `StoreOutdated`,
`StoreStopped` or `StoreFrozen` after the gate accepted the request**, where the store came to
hold the gate back or to have no room by the time of the write, and `AuthorityUndecided` where a
second authority arrived by then.
Nothing was issued or written, an invitation is not spent, and asking again asks the operator
again.

**A failed handshake says why.** `certificate has expired` is a database that has stayed locked
longer than ninety days, which unlocking it in KeePass mends.
[`docs/pykeepassgate.md`](https://github.com/mfrnd/KeePassGate/blob/master/docs/pykeepassgate.md)
gives the other reasons.

**A read's answer over 4096 kilobytes fails whole with `ProtocolError`** rather than arriving cut
short, and asking again reads the same answer to the same limit. The plugin serves a listing of
groups, of entries or of an entry's fields whole and an entry or an attachment at any size, so
an answer grows with the database, and a very large database or entry can need more, and so can
an attachment of 3 MiB or more, which arrives as base64, four thirds of its size:
`max_response_kilobytes=` on the read that needs it or on the client, or
`--max-response-kilobytes` on the command line, raises it, and the message names them. A
kilobyte is 1024 bytes. Pairing, a renewal, the status and the answer to a write have a bounded
shape and are read under a limit of their own, so no setting can stop them.

## Test a program built on it

`pykeepassgate.testing` is a scripted TLS stand-in for the gate: a certificate authority, a host
certificate under it, and a TLS 1.3 server on loopback that answers one request per connection, as
the plugin does, with whatever the test tells it to answer. It is not a model of the rules, so a
program tested against it has been tested against its script, and it imports no test framework.
[`docs/pykeepassgate.md`](https://github.com/mfrnd/KeePassGate/blob/master/docs/pykeepassgate.md)
shows a client pointed at one.

## What it does not do

**It does not open a `.kdbx`.** There is no file and no master password on this side of the API, by
design. What that means for anybody expecting a `pykeepass` object is measured on the
`spikes/pykeepass-compatibility` branch: 65 of the 122 public members of `PyKeePass`, `Entry`,
`Group` and `Attachment` are servable over the routes the gate already has, 24 of the 56 on
`PyKeePass` itself, and the object itself is not one of them.

**It defends nothing against local code execution as the user.** The client's key is on the disk,
because a client has to still be the same client tomorrow. The whole design concedes this
throughout, and so does this. The key can be stored under a password, with `pair --key-password`,
which asks at a terminal and takes the password no other way, or with `key_password=` from a
program, and that protects copies of the directory, such as backups and disk images, and nothing
against a process running as the user. How well it protects a copy is the password's to decide:
the key is encrypted with PBKDF2 at OpenSSL's default of 2048 iterations, which is little work per
guess, so a program should pass a long random one.
