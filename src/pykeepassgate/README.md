# PyKeePassGate

<!-- One of Python's built-in functions, named the way Python names it. -->
<!-- cspell:ignore repr -->
<!-- Python's names for the values an `on_wait` must not hand back. -->
<!-- cspell:ignore awaitable coroutine -->

The reference client for [KeePassGate](https://github.com/mfrnd/KeePassGate), a KeePass 2.x plugin
that serves a small specification-defined API over mutual TLS so that automation and AI agents can
each be given a narrow, revocable, audited slice of a database.

**Reference implementation** means the code here is the second copy of the specification. If the
plugin and this disagree, one of them is wrong and a test should already have failed. It also means
what is missing is a statement: a route with no method here is a route the gate does not serve.

## Install

```shell
uv add pykeepassgate              # as a dependency of the project this is run in
uv tool install pykeepassgate     # or the command line on its own
```

`pip install pykeepassgate` takes the same path. A client works with a plugin of its own major
version whose major and minor it does not lead, whatever the patch on either side, and it refuses
any other before it sends anything else, as
[`API.md`](https://github.com/mfrnd/KeePassGate/blob/master/API.md) §411 has it. It needs Python
3.14 or later and one dependency, `cryptography`, because the gate hands over a PKCS#12 and Python's
`ssl` reads PEM. Everything else, the command line included, is the standard library.

## Pair

The operator presses **Invite** on the **KPG** tab of the database's settings dialog and sends the
invitation over a second channel. The operator's side of it is in
[`docs/pairing.md`](https://github.com/mfrnd/KeePassGate/blob/master/docs/pairing.md), and worked
examples of everything below are in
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

**A client can ask what it may do at a node before trying.** `client.entry_access(uuid)` and
`client.group_access(uuid)` answer one mask per profile, in the notation the operator's tab shows a
rule in, and `.allows("RP")` asks whether one of those masks reads the protected values there;
`pykeepassgate access --entry <uuid>` prints them. A mask is what the rules grant at the node rather
than which operations would succeed there: removing the node asks the group above it for `D` as
well. `.sealed` is whether the node's own rules refuse every profile they do not name, which a
program given a group checks to know that a rule added above the group reaches no profile the group
does not name. A node where it may do nothing is refused as a node that is not there.

An entry KeePass shows as expired is listed and read like any other, because an expiry is advice
rather than a control. `client.entries(include_expired=False)` leaves the expired ones out, a read
entry's `expires` gives the time it expires, and `client.update_entry(uuid, expires=False)` takes
the mark off a password that has just been rotated.

KeePass does not auto-type an entry a program made, and stops where a program changes the title or
the URL, until the operator switches auto-type on again for that entry. Rotating a password changes
nothing about it.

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

## Errors to catch

Every exception describes what to do next rather than what went wrong, because that is the part a
caller has to decide. Everything this client raises of its own derives from `GateError`, which
catches nothing the standard library raises.

[`docs/pykeepassgate.md`](https://github.com/mfrnd/KeePassGate/blob/master/docs/pykeepassgate.md#errors-to-catch)
lists every one with its remedy.

**The `503`s are the only refusals this client will wait out**, with the lock read off the
certificate only a locked database answers the handshake with, which is waited out as `503 locked`
is, and only when a budget is given for its word. Each `503` carries a `Retry-After` giving when to
come back, the lock two seconds, and each of the three budgets, for a busy KeePass, a locked
database and an undecided one, is how long to go on doing that. All three are off by default, so a
refusal is raised exactly where it happened, and any other `503` is raised at once whatever they are
set to. Nothing else is retried but a create whose answer was lost, as [Use](#use) explains, because
waiting fixes none of the rest. `on_wait=`, on `GateClient.open` and on `pair`, is called before
each wait with the refusal, or the `CreateUncertain` a create sent again would end with, and the
seconds about to be waited, and what it raises ends the waiting and reaches the caller in place of
the wait, so a program can log that it is waiting or stop at a deadline of its own. While a renewal
gives the old certificate up, an `Exception` it raises is `stopped_by` on the `Renewal` instead,
since the renewal is made by then, and a `KeyboardInterrupt` or a `SystemExit` leaves `renew` as it
came. `docs/` has the whole of it.

**`pair`, `renew` and `revoke_certificate` can meet `StoreLost`, `StoreSplit`, `StoreOutdated`,
`StoreStopped` or `StoreFrozen` after the gate accepted the request**, where the store came to
hold the gate back or to have no room by the time of the write, and `AuthorityUndecided` where a
second authority arrived by then.
Nothing was issued or written, an invitation is not spent, and asking again asks the operator
again.

**A failed handshake names the reason.** `certificate has expired` is a database that has stayed
locked longer than ninety days, which unlocking it in KeePass mends.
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

## Limits of the client

**It does not open a `.kdbx`.** There is no file and no master password on this side of the API, by
design. The difference to a `pykeepass` object is measured on the `spikes/pykeepass-compatibility`
branch: 65 of the 122 public members of `PyKeePass`, `Entry`, `Group` and `Attachment` are servable
over the routes the gate already has, 24 of the 56 on `PyKeePass` itself, and the object itself is
not one of them.

**It defends nothing against local code execution as the user.** The client's key is on the disk,
because a client has to still be the same client tomorrow. The whole design concedes this
throughout, and so does this. The key can be stored under a password, with `pair --key-password`,
which asks at a terminal and takes the password no other way, or with `key_password=` from a
program, and that protects copies of the directory, such as backups and disk images, and nothing
against a process running as the user. The password decides how well a copy is protected: the key is
encrypted with PBKDF2 at OpenSSL's default of 2048 iterations, which is little work per guess, so a
program should pass a long random one.
