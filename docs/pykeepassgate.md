# The client, from the other side

<!-- WSL's configuration file, named the way Microsoft names it. -->
<!-- cspell:ignore wslconfig -->
<!-- Four of Python's built-in functions, named the way Python names them. -->
<!-- cspell:ignore getattr hasattr isinstance repr -->
<!-- One of KeePass's own placeholders, named the way KeePass names it. -->
<!-- cspell:ignore NEWPASSWORD -->
<!-- The encryption scheme PKCS#5 names for a key under a password. -->
<!-- cspell:ignore PBES -->
<!-- The error a reset connection carries outside Windows, named the way POSIX names it. -->
<!-- cspell:ignore ECONNRESET -->
<!-- Python's names for the values an `on_wait` must not hand back. -->
<!-- cspell:ignore awaitable coroutine -->

PyKeePassGate is the reference client: a Python library and a command line over it. This page is
worked examples. [`../src/pykeepassgate/README.md`](../src/pykeepassgate/README.md) is the package's
own account of itself, and [`openapi.yaml`](../src/KeePassGate/Spec/openapi.yaml) is what the gate
serves.

Reference client means the code is the second copy of the specification. A route the gate serves
and this does not cover is a gap; a method here with no route behind it is a lie.

## Install

```shell
uv add pykeepassgate              # as a dependency of the project this is run in
uv tool install pykeepassgate     # or the command line on its own
```

`pip install pykeepassgate` takes the same path. The client is published on
[PyPI](https://pypi.org/project/pykeepassgate/), and the release to install is a release the plugin
it talks to is not behind: a client works with a plugin of its own major version whose major and
minor it does not lead, whatever the patch on either side, as [Check the gate](#check-the-gate)
describes. It needs Python 3.14 or later and one dependency, `cryptography`, because the gate hands
over a PKCS#12 and Python's `ssl` reads PEM. Everything else, the command line included, is the
standard library.

## Pair

The operator hands over an invitation from the **KPG** tab ([`pairing.md`](pairing.md)). Pairing
blocks while they read the dialog, which is the slow half and is meant to be.

```shell
pykeepassgate pair --name agent-invented --profile-name reader
```

The gate listens on 51776 unless its operator chose another port, and `pair` dials that without
being told. A different one goes in `--port`, or `port=` from a program, and the **Listening** row
of the operator's **Tools**, **KeePassGate (KPG)** window shows which it is.

Leave `--invitation` off and the code is read from standard input, so it stays out of the shell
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

print(credentials.profiles)
```

**Print the profiles the gate returned, not the profiles the program asked for.** The operator may
have cleared a profile, and `credentials.profiles` is what they approved. A client that assumes it
got what it asked for discovers otherwise as a refusal on some later request, a long way from the
cause.

**`pair` prints both keys.** The **client key** is the key the KPG tab knows this client by, which
every line of the operator's [audit file](audit.md) about it names as `clientKey` and which a
renewal keeps: the gate assigns it when the client pairs and hands it over with the identity, and
the client stores it as it came, as `credentials.client_key`. A program compares it and never
computes it. The **admission key** is SHA-256 over the certificate the client was issued, in hex,
which the audit names that certificate by, as `issued` on the line recording the approval and as
`admissionKey` from its first request onwards, and which a renewal changes. Between them they are
how the person running the client and the person at KeePass name the same program. `identity` prints
both again later without connecting. `renew` prints the new certificate's admission key. `revoke`
prints the admission key of the certificate it gave up. From a program the admission key is
`credentials.admission_key`, read off the stored certificate, and `whoami` asks the gate for both.

**Request a shorter certificate when a year is too long.** `--lifetime 30` on the command line, or
`lifetime=timedelta(days=30)` from a program, asks for one that lasts thirty days. Anything from a
day to a year will do, in whole days, and anything else is refused before anything is sent. The
operator picks, from a list with the one asked for chosen already, so the lifetime is another thing
to read off what came back: `pair` prints when the certificate expires, and so does
`credentials.expires`. Asking for nothing is offered a year.

## The stored identity

Pairing stores what it was handed, a private key among it, in one directory per profile:
`%LOCALAPPDATA%\pykeepassgate\<profile>` on Windows, and `pykeepassgate/<profile>` under
`$XDG_CONFIG_HOME` elsewhere, or under `~/.config` when that is not set or is not an absolute path,
which the XDG specification states to ignore. `--profile` picks the name, `default`
unless given, and `--directory` names the directory outright; every command takes one or the other,
never both. From a program, `api.pair` and `GateClient.open` take `profile=` and `directory=`.

**A profile is a name and not a path: ASCII letters, digits, hyphens and underscores**, and
anything else is refused, exit 2 or `ValueError`, rather than stored somewhere nobody named. That
keeps out a separator, a colon and `..`, what Windows would change or refuse in a directory's
name, a trailing dot or space among it, and a device name such as `CON` or `NUL`, on every
platform. **A dot above all**, because a dot names what this client keeps beside a profile, as a
renewal of `work` keeps `work.renewing` and `work.retired`.

**The directory is checked before the invitation is used**, because afterwards is too late: once the
gate has answered, the invitation is spent and the record is written, and an identity that could not
be stored cannot be asked for again. A directory that cannot be made or written to, or a file name
taken by a link or by anything but a regular file, is refused with `StorageError`, and nothing is
spent. A write that fails all the same, on a disk that filled meanwhile, is a `StorageError` naming
the certificate the gate then admits, for the operator to take away. An identity that was there
before is written back, and where that fails too, the message names its certificate as well. Ctrl+C
in the middle of the write has it written back too, and prints `interrupted` alone. A hard link at a
file's name is a link as well, and a file already there that another account owns is refused too,
where the platform has owners. A file already there is narrowed to its owner before the key goes
into it.

**An identity already in the directory is written over once the operator approves**, and the gate
may still admit its certificate, with nobody holding the key. `pair` names the admission key of the
certificate it replaced, for the operator to take it away on the Clients page. A program reads that
key before it pairs, `load(directory).admission_key`. A second program on the account pairs under a
profile of its own. `revoke` before pairing again leaves nothing behind.

**So is a directory another account can reach**, where the platform has file modes: one that already
existed and belongs to another account, or that another account may write to. That account could put
a file of its own where the key is about to go, or swap `authority.pem` afterwards for an authority
it holds the key to. On Windows the directory's ACL decides, and this client cannot read it, so
nothing is asked there: a directory this client makes is open to this account, SYSTEM and the
administrators alone, and a directory already there keeps its ACL. A directory that is shared on
purpose is allowed by a flag:

```shell
pykeepassgate pair --name agent-invented --directory /srv/agents/kpg --allow-shared-directory
```

`allow_shared_directory=True` does the same for `api.pair`. It waives that one question and no
other: every other check on the directory still applies, and a link is still not followed, whether
it stands where a file goes or where the directory itself is named. `renew`
takes the same flag, and `GateClient.renew` the same parameter, for the identity's own directory,
which a renewal writes the new identity into; the two directories it makes beside it are its own
and are never waived.

**One operation at a time changes a directory.** A pairing, a renewal, the command `revoke` and a
removal each hold it from the first look to the last write, the wait for the operator included, by a
lock on the file `<directory>.lock` beside it, or beside the directory a link leads to. A second
operation, in another program or on another thread, fails at once with `IdentityInUse`, exit 1,
before the gate is asked anything. The operating system frees the lock when the program ends,
however it ends, and the file stays: removing it while a program runs would let two operations hold
a lock each. Requests do not take part. Opening an identity waits only while the four files are
being written, which takes milliseconds.

The lock limits the place: this account has to be able to create a file beside the directory, and
the file system has to have locks, or the operation fails naming the lock file. An identity can be
given up all the same where no file can be created beside the directory: no pairing and no renewal
starts there, so `revoke` and a removal go on without the lock. A Windows share was
tried and works as a local disk does. No network file system was tried on Linux, so an identity
there is best changed by one program at a time.

**The key can be kept under a password.** `pair --key-password` asks for one at a terminal, twice
and without echo, before anything is sent, and stores the client's key encrypted under it. Every
command that uses the key afterwards asks for it at a terminal, once, and only when the key is
encrypted, which `identity` states without asking. **The command line has no other way to take it,
by design**: never as an argument, which the process list shows, and not from standard input
either, so with no terminal `pair --key-password` is refused, exit 2 with nothing spent, and a
command that needs the password fails with `StorageError`, exit 1. The terminal is where the
password is typed, `/dev/tty`, or the console on Windows, and not standard input, so a value or
an invitation piped in sits beside a password typed there. Standard input from the null device is
no terminal, on Windows as well, where it claims to be one: a command run with its input from
`NUL` is refused at once rather than left waiting on a console nobody is at. A program passes
`key_password=` instead, to `api.pair`, `GateClient` and `GateClient.open`: the password as text
or bytes, or a callable returning it, which is asked once, and only when the key turns out to be
encrypted.

```python
def key_password() -> str:
    ...     # from wherever this program keeps the secrets it is given

client = GateClient.open(key_password=key_password)
```

`renew` stores the new key under the password that opened the old one, and a key stored without one
renews to a key without one. An encrypted key with no password, or one the password given does not
open, is a `StorageError` naming `identity.pem`. **It protects a copy of the directory** taken
somewhere else, such as a backup, a disk image or the image of a virtual machine. It protects
nothing against a process running as the same user, which can read the password as the client is
given it, or wait for the client to open the key: the design concedes such a process throughout, and
this does not change that.

**The password decides how well a copy is protected.** The key is PKCS#8 under PBES2, with
AES-256-CBC keyed by PBKDF2-HMAC-SHA256 at 2048 iterations, which is OpenSSL's default and the only
work factor this path offers: `ssl` opens a key from PEM and nothing else, and `cryptography` writes
PEM PKCS#8 no other way. That is little work per guess, so a password a person types keeps a backup
from a casual reader rather than a determined one. A program should pass a long random
`key_password`.

## Check the gate

```shell
pykeepassgate status
pykeepassgate identity
pykeepassgate whoami
```

The two names follow the API's: `whoami` asks `GET /gate/whoami`, and `identity` reads the
identity this client stored.

`status` connects and asks. `identity` states what this client is without connecting, which is what
to run when nothing is answering, to find out which side the problem is on: the subject, the client
key, the admission key, the database, the profiles the operator approved at pairing or at the last
renewal, when the certificate expires and whether it has, read off the certificate itself, as every
command that dials reads it, rather than off `client.json`, whether the key is encrypted, the port,
and where the identity is stored. The expiry and the key are what stop every other command before it
dials, and `identity` reads both off the stored files without asking for a password. It reads the
four files as every command that dials reads them first, and fails naming a file that will not read
as those commands do, except that an encrypted key is read up to and not opened, since opening it
takes its password.

`whoami` asks the gate who this client is, as the database admitted it: the subject, the client key,
the admission key, when the certificate stops being admitted, and two lists of profiles. The
**client key** is the key the operator knows this client by, which the gate assigns when the client
pairs, which every renewal keeps and which the KPG tab counts and tells clients apart by, since a
name need not be unique. A program compares it and never computes it. The **admission key** is the
certificate this identity holds now, which a renewal changes. The gate hands the client key over at
pairing and again at every renewal, which copies it, and the client stores it beside the identity as
it came; `identity` prints the stored key. `profiles` are the profiles the rules are asked about
now, and `removed profiles` are the profiles its record holds that the database no longer names,
which grant nothing until the operator names them again, which [Naming
profiles](access-control.md#naming-profiles) is about. `identity` prints the profiles the operator
approved when this identity was issued, at pairing or at its last renewal, so the two differ once a
profile has been removed since then.

```python
from pykeepassgate import GateClient

client = GateClient.open()
state = client.status()

print(state.ok, state.database, state.version, state.revision)

me = client.identity()
print(me.client_key, me.admission_key, me.profiles, me.removed_profiles)
```

`version` is the plugin's release, which is the version of the API's contract, and `revision` is
the commit the plugin was built from, or empty for a build that carries none. Two machines
running the same version can be running different builds of it, and the revision names which.

**The client asks for the status before anything else**, and refuses a gate it does not work with: a
gate of another major version, or a gate whose major and minor it leads
([`../API.md`](../API.md) §411). The patch is never compared. A paired client asks once, before its
first request, and pairing reads the version the gate's hello carries, before the operator is asked
anything. Either raises `IncompatibleGate` naming both versions, and the command line exits `1` with
it. `pykeepassgate --version` names the client's own version, the other half of the comparison,
where `status` names the gate's.

`GateClient.open()` reads the credentials pairing stored, or the last renewal. Pass `profile=` where
more than one identity is kept on the machine. **Every setting is passed by name**: after the
identity, which is the credentials for `GateClient`, the directory and the profile for
`GateClient.open`, the port and the invitation for `Pairing`, and the invitation and the name for
`api.pair`, whose port is a setting like the rest, everything is keyword only, so a setting added
later never changes what an argument already written means.

## Give up an identity

```shell
pykeepassgate revoke
```

`revoke` asks the gate to take away the certificate this client presents, that certificate and no
other: a certificate renewed from it stays admitted, which is how `renew` lets go of the
certificate it renewed from. Once the gate states that this is saved, `revoke` removes what is
stored for the certificate, by pairing or the last renewal: the key, the certificate, the gate
key and `client.json`, and the directory as well if that empties it. Nothing can use them
afterwards, since the database refuses the certificate from the next connection on, and a
private key kept for a certificate nobody accepts protects nothing. Pairing again is the way
back, into the same place. Revoking a client on the Clients page is another act, the operator's:
it refuses every certificate the client holds.

When the gate does not confirm it, nothing is removed. `not saved` means the file is as it was, the
change was taken back out and this client is still admitted, so running `revoke` again is safe.
`not verified` means KeePass holds the change in memory and may not have it in the file, so the
certificate is already refused, `status` states so, and what the file keeps is the operator's to
settle.

**`revoke` removes the files once the gate confirms the revocation or answers that it refuses the
certificate already, or where the certificate has expired by this machine's clock, and after any
other answer it keeps them.** For an expired certificate the gate is not asked, and a clock running
ahead can be wrong about that: the operator then takes the certificate away on the Clients page, by
the admission key `revoke` prints.

A renewal can have kept a second identity in the directory ending `.retired` or `.renewing`, whose
certificate the gate may still admit. `revoke` leaves both alone, names each that holds an identity,
and prints the command that gives it up, since no later renewal does so once this identity is gone.

A file that will not go once the certificate is given up, such as a file held open on Windows,
leaves the revocation standing, and every other file of the four goes all the same, so that what is
left holds no certificate, or, where the file held is `identity.pem`, a certificate with nothing
naming whose it is. In the identity's own directory that is never read as an identity. In
`.renewing` or `.retired`, the next renewal names it as a certificate nothing can present, since
nothing tells it from the only key of a certificate the gate admits, and removing that directory
once the file is let go is all there is to do. `revoke` prints what it gave up and the admission key
all the same, and names on standard error the directory to remove by hand, with exit code 1.

From a program, `revoke_certificate` asks the gate, holds nothing and leaves the files alone, and
`forget` removes them. `exclusive` holds the directory for both, so that the files removed are those
of the certificate given up, and not of an identity another program stored in between:

```python
from pykeepassgate import api

directory = api.default_directory()
with api.exclusive(directory, "giving the identity up"):
    api.GateClient.open(directory).revoke_certificate()
    api.forget(directory, held=True)
```

## Renew a certificate

```shell
pykeepassgate renew --lifetime 30
```

`renew` asks the operator for a new certificate in place of the one this client holds, which they
approve on screen as they did the pairing, so it waits while they read: six minutes, as pairing
does, or longer when `--connection-timeout` states so, because the gate answers only once the
operator has and the approval is saved, and an answer hung up on is an approval lost. Once they
approve, it writes the four files of the new identity over those of the old identity, in the same
directory, and then gives the old certificate up by presenting it. `--lifetime` is a
proposal, as on `pair`, and `expires` is what the operator picked. If KeePass is still busy a moment
after they approve, nothing is issued yet and the gate holds the approval, stating until when:
`renew` asks again by itself, budget or none, and the renewal is written without the dialog. Only
once that moment has passed or is nearer than the pause before the next request is `GateBusy`
raised, with `held_until` stating when it ran out. A lock in between lets go of the approval, and
`renew` meets `DatabaseLocked`, as `pair` does. Asking again after either shows them the dialog
again.

The new identity is written into a directory ending `.renewing` and a copy of the old identity into
a directory ending `.retired`, both directories made before the operator is asked, so that a
directory that cannot be made costs nothing. Only then are the four files of the identity written
over with the new files: **anything else kept in the directory stays where it is**. `.renewing` is
then taken away, `identity.pem` first and `client.json` next, and every file of it that will go
goes, so that a crash between two of them leaves no certificate there, and a file in it that another
program holds open, an antivirus scanner on Windows among them, stays alone. Any file but
`identity.pem` then holds no certificate, which a renewal writes over. An `identity.pem` held open
in `.renewing` holds the certificate this client presents, which the next renewal forgets, since the
identity in place holds it too. Held open in `.retired`, it holds the certificate given up already,
which the next renewal names as a certificate nothing can present, since nothing tells it from the
only key of a certificate the gate admits, and removing `.retired` once the file is let go is then
all there is to do.

**The identity in place has to hold the certificate this client presents.** The renewal copies
that identity into `.retired` and gives its certificate up by presenting the copy, so where the
identity's own files no longer hold that certificate with the whole of its key, as pairing again or
a renewal in another program leaves them, `renew` refuses to start with nothing asked and names the
directory to open again. The certificate this client presents is the certificate it opened with, or
the new certificate once a renewal puts it in place.

**A renewal keeps the files of an identity as long as they may be the only identity the gate
admits.** The identity in `.renewing` is newer than the identity in place, and a copy of the
database from before that renewal refuses it, so its files stay after a `401` until
`revoke --directory` removes them. The identity in `.retired` is older than the identity in place.
Once the gate admits the identity in place, a `401` for the older certificate means that it is given
up, so its files go and the renewal goes on, with nobody asked.

**A renewal that stops once the new identity is stored, before it is in place, leaves it whole in
`.renewing`**, and the gate already admits it: `renew` states so, but for a renewal ended with
Ctrl+C there, which prints `interrupted` and leaves the telling to the next renewal. That renewal
presents the new identity to ask the gate about it first, and where the gate admits it, refuses to
start rather than write over the only key for it, and states how to finish: by copying its four
files over the identity's, or, where that leaves a whole identity in place, by giving it up with
`revoke --directory`. If the gate refuses it, `renew` refuses to start as well. If its
certificate has expired by this machine's clock, the renewal forgets it and goes on, but
only once the gate admits the certificate this client presents: a clock running ahead of the gate's
makes a certificate the gate admits look expired, and where the old certificate was given up
already, the new identity is the only identity of this client the gate admits. If the gate does not
admit this client, `renew` raises `NotAdmitted` naming `.renewing`, with nothing touched. If nothing
keeps a copy of the old identity, the steps give the old certificate up first, or have the operator
take it away alone, and copy the new identity in after that, since copying over the old identity
first would leave its certificate admitted with nobody holding its key. If the identity's own files
no longer hold that certificate either, the steps ask the operator to keep the new certificate, by
its admission key, and to take away alone the certificate it renewed from where the clients page
still lists it, usually the client's earlier row. A row whose certificate a program on another
machine presents, as a copy of this identity renewed there leaves it, is that program's, and stays.
Each certificate is named by its admission key, which the tooltip of its row shows, since the order
of the rows follows the gate's clock.

**A new certificate in `.renewing` that nothing can present stops the renewal too**, with nothing
asked: a key cut short, or files beside it that do not load as an identity, as a crash while the new
identity is stored leaves them. A key stored under a password that PyKeePassGate is not given, or
that does not open it, is no such certificate: that refusal comes out as it came, since nothing
tells it from damage inside the encryption, and the key may be whole. The gate may admit that
certificate until it expires, so the renewal names it by its admission key for the operator to take
away alone, and removing `.renewing` then lets the renewal go on. This reverses writing over such a
directory, which took the new identity for held in memory alone until all four of its files were
stored: a crash after its certificate and key were written left the only key of a certificate the
gate admits there, and the next renewal wrote over it with nothing named. **Until its certificate is
written, the new identity is held in memory alone**: a crash or a power loss loses it, and so does a
failure of the write that stores it, which `renew` reports as a certificate the gate admits and
nothing here holds, naming its admission key, or an answer that does not read, raised as
`ProtocolError` after the operator approved. The gate admits that certificate all the same, until it
expires or the operator takes it away alone, as after a renewal
[ended with Ctrl+C](#parse-the-output-of-a-command).

**A file in `.renewing`, `.retired` or the identity's own directory that will not be read stops the
renewal** with nothing asked, since what it holds may be the only key, and so does a key there in a
form PyKeePassGate cannot read. A directory without a certificate that reads is written over, since
no key is there to keep.

**A crash or a power loss while the four files are written over can leave a file of the four cut
short.** If the file left reads, as a file missing only its last line break can, the identity still
opens, and the next renewal refuses to start over the new identity in `.renewing`, stating how to
finish. If it does not, nothing opens the identity, so no renewal starts to state anything: a
command that reads it, `identity` among them, fails, and where every file is as `.renewing` or
`.retired` holds it, whole or cut short, with a file of them cut short, it leads with `.renewing`
and how to finish by copying its four files over the identity's, unless its certificate has expired,
and names the file that will not read after that. A power loss can also leave a file at its full
length with zeros in it. No command recognizes that, and the same four files in `.renewing` mend it.
Nothing asks the gate then, since nothing opens, so the steps hold unless the new identity was given
up since, which `whoami --directory` on `.renewing` asks the gate.

**The files in either directory are taken for this client's only when they trust the authority this
client trusts and hold this client's certificate or carry this client's key**, as everything a
renewal leaves there does. The authority is compared as the certificates each `authority.pem` holds,
so a file a crash left missing its last line break, which still opens, trusts what the whole file
trusts, while a file holding a second certificate after the first trusts another authority, and a
file gone or holding none that reads tells nothing either way. Another client's identity kept in
either directory, by a `--directory` naming that path, stops the renewal with nothing asked and
nothing there touched, since presenting it would revoke it on the gate and forgetting it would
remove its files.

**Renew before the certificate runs out.** The gate renews only a certificate it still admits, and
one that has expired by the gate's clock is refused as it refuses a stranger. So this client asks
nothing with one that has expired by this machine's clock: once that clock is five minutes past the
moment, it raises `NotAdmitted` naming it, before anything is dialed, and the way back is pairing
again. The moment is read off the certificate this client presents, as the gate reads it, and not
off `client.json`, which a crash while a renewal writes the four files over can leave beside the new
certificate. The five minutes are for a clock running ahead of the gate's, which would otherwise
give up on a renewal the gate still grants; a clock running behind dials and meets the gate's `401`.
Beyond that the two clocks are taken to agree, which on loopback, one machine, they do.

When giving the old certificate up does not happen, the renewal has still worked, and this client is
the new identity. The old identity is then kept beside it, in a directory ending `.retired`, because
giving a certificate up takes presenting it: `revoke --directory` on that directory gives it up and
removes it, and `renew` states so, with exit code 1. A later renewal tries first, once the gate
admits the certificate this client presents, which it asks with `GET /gate/whoami`: where the gate
refuses that certificate, the kept identity may be the identity of this client the gate still
admits, so `renew` raises `NotAdmitted` naming `whoami --directory` on `.retired`, with nothing
given up. It then gives the kept certificate up itself, and forgets it once the gate takes it back
or already refuses it, or, without presenting it, where it has expired by the certificate's own
dates. The renewal refuses to start while giving the kept certificate up does not happen, and while
a kept certificate that nothing can present has not expired: a key cut short, files that do not load
or open as an identity, or an `identity.pem` alone, as a removal that could not take it away leaves
it. Nothing can give that certificate up, so the renewal names it by its admission key, for the
operator to take away alone with **Take certificate away** in the menu of its row on the
[clients page](clients.md#taking-a-single-certificate-away), and removing `.retired`
then lets the renewal go on; for an `identity.pem` alone, a certificate given up already, removing
`.retired` once the file is let go is all there is to do. Revoking the client there would revoke the
certificate in place as well. A key under a password PyKeePassGate is not given, or that does not
open it, comes out as that refusal instead.

From a program:

```python
from datetime import timedelta

renewal = client.renew(lifetime=timedelta(days=30))

print(renewal.credentials.expires)
if renewal.retired is not None:
    ...     # the old identity is still kept there, for a reason below
```

The client carries on as the new identity, so every call after `renew` presents the new certificate.
**`renewal.retired` is where the old identity is still kept**, or `None` when it is gone, and
`renewal.unrevoked` is the refusal that giving the old certificate up met. A `RouteRefused` whose
`.error` is `not verified` is a certificate the gate already refuses, whose file the operator
settles. A `GateUnavailable`, and a `RouteRefused` whose `.error` is `not saved`, leave the old
certificate admitted. After anything else, a lost answer or `internal error` among it, the gate may
have taken it away already. `unrevoked` is `None` when the gate took the certificate back and only
removing its files failed. In each case `revoke --directory` on `renewal.retired` tries again, and
so does the next renewal before it asks for anything. An
[`on_wait`](#wait-out-a-refusal-instead-of-reporting-it) that raises while the old
certificate is given up stops giving it up there, and `renew` returns all the same:
`renewal.stopped_by` is what the callback raised, or the `TypeError` for what it handed back,
`unrevoked` the refusal it was called to wait out, and `retired` where the old identity is kept.
`stopped_by` is `None` otherwise. A `dial` of the program's own that raises there is reported the
same way, with a `TransportError` as `unrevoked`. Only an `Exception` is carried that way: a
`KeyboardInterrupt` or a `SystemExit` the callback raises leaves `renew` as it came, with the
renewal made all the same.

## Reach a KeePass on another machine

The gate binds to loopback and nothing changes that. A gate is reached from somewhere else through a
tunnel set up separately, and a tunnel has a local end: give that end to `--host`, and to `host=` in
a program. Everything else is unchanged, because the tunnel moves bytes and the gate still sees the
same client certificate and the same name.

```shell
# On the calling machine, forwarding to the one KeePass runs on. The local end is loopback and
# keeps the port, which is the arrangement that needs nothing said.
ssh -N -L 51776:127.0.0.1:51776 the-machine-keepass-runs-on
pykeepassgate status

# And when the local end is not on loopback: a container reaching a tunnel on the machine it
# runs on, whose end listens on the container bridge's address.
pykeepassgate status --host 172.17.0.1
```

```python
client = GateClient.open(host="172.17.0.1")
```

**WSL is not a container here.** Under WSL 2's default networking, `127.0.0.1` inside WSL is WSL's
own, and the gate listens only on the loopback of Windows, which no address inside WSL reaches.
Three arrangements work. A tunnel whose local end is inside WSL, a reverse tunnel opened from
Windows into WSL for instance, used with the default host. Mirrored networking,
`networkingMode=mirrored` in `.wslconfig`, under which `127.0.0.1` inside WSL reaches the loopback
of Windows, so the gate needs nothing stated at all. Or a forwarder on Windows that listens on the
address WSL reaches Windows by, the gateway of WSL's default route, and passes on to `127.0.0.1` and
the port, with that address given to `--host`: listening on that address alone rather than on every
one, and with an inbound rule wherever the Windows firewall asks for one.

**Keep the port.** The port is part of what pairing stored, so a tunnel that forwards 51776 to
51776 works without another word; one that lands somewhere else needs pairing again against that
port. Pass `host=` to `api.pair` too if the pairing itself is going down the tunnel.

**It is not stored with the identity.** The credentials state which KeePass this client is, and
where that KeePass is reachable from is a fact about the machine calling. Move the client and the
identity still works; only the host changes.

**A program can make the connection itself.** `dial=`, on `GateClient`, `GateClient.open`,
`Pairing` and `api.pair`, is a callable taking the host, the port and the timeout and returning a
connected socket, and it is `socket.create_connection` unless one is given. A renewal dials with
the client's own, for the renewal and for giving the old certificate up. TLS, the rotating name and
everything else are layered over whatever it returns, unchanged, and each wait on that socket is
bounded by `connection_timeout` as on any other. It is how a program reaches a gate through
something of its own: a relay that bridges a socket pair to its standard input and output, a socket
the process that started it handed over, or a proxy that answers with a connected one. The host is
the dial's to read, so it can name anything the dial understands. An `OSError` it raises becomes a
`TransportError`, and anything else reaches the caller as it was raised. The command line has no
such option, because a callable is not something an argument can carry.

```python
import socket

def dial(host: str, port: int, timeout: float) -> socket.socket:
    ...     # connect however this program reaches the machine KeePass runs on

client = GateClient.open(dial=dial)
```

## Read

```python
from pykeepassgate import GateClient

client = GateClient.open()

for group in client.groups():
    print(group.uuid, group.name)

for entry in client.entries():
    print(entry.uuid, entry.title, entry.url)
```

A listing gives what a listing gives: identifier, title, URL. Reading one gives the rest. A listed
group likewise has no `notes` until `client.group()` reads it, which needs `R`.

```python
entry = client.entry("...")

print(entry.username)
print(entry.password)
print(entry.expires, entry.expired)
```

**Absent is not empty.** An entry that was listed rather than read has `fields` set to `None`, and
asking it for a username raises `AttributeError` rather than handing back an empty string, as
asking which of its strings are `protected` does rather than naming none, and asking a listed
attachment for its `content` rather than answering `None`. Check `entry.is_read` when it is not
clear which one is in hand, and `attachment.is_read` likewise.

**Withheld is not empty either.** A value the database protects reaches this client only when the
rule that lets it read the entry grants `P`, and otherwise the gate withholds it. A protected
title or URL reaches it where a rule it holds on the entry grants `P` beside `list` or beside
`read`, and a listing and a read of the entry then show it the same of both. Reading a
withheld value raises `Withheld`, by every path there is: `entry.password` or `entry.title`, a
listed entry's title or URL, `entry.fields["Deploy key"]` and `get()` with a default, `values()`,
`items()` and `dict()` over `entry.fields` or `entry.custom()`, and `field.value` from the field
route. Nothing hands back `None` or an empty string in its place, because either would read as a
value, and `Withheld` is not an `AttributeError`, which `getattr` with a default and `hasattr`
would swallow. The message names the field, and the operator opens it by adding `P` to that rule.

The names all stay, so `in`, `len` and the keys of `entry.fields` state truthfully what the entry
holds, and `entry.withheld` and `field.withheld` state which values are kept back without a `try`:

```python
entry = client.entry(uuid)
assert entry.fields is not None  # for a type checker: only a listed entry has none

readable = {name: entry.fields[name] for name in entry.fields if name not in entry.withheld}
print("withheld:", ", ".join(entry.withheld) or "nothing")
```

**Printing an object shows what it is and none of what it holds.** The `repr` and the `str` of an
entry, of its `fields`, of a field, an attachment, a group, a `refs.Resolved` or a
`transport.Response` state what each is, by its names, its size or its status, and print no string
an entry holds, no group's notes, no attachment's bytes and no answer's body, because a repr is what
a log line, a traceback or an agent's transcript carries. A value is printed only by reading it,
which is a decision somebody made in the code that reads it.

**A standard field the entry does not carry reads as `""`, and is `NoField` on its own route.**
`entry.username` and the rest of the five read a string the entry does not hold as empty, which is
how KeePass reads one. `client.field(uuid, "UserName")` asks the gate for that one string, and the
gate answers as it does for any name the entry does not carry: `404 no field`, which this client
raises as `NoField`, a `RouteRefused` with `404`. Only an entry neither KeePass nor the gate made
can lack a standard field, since both give every entry all five, KeePass's entry dialog writes all
five back on OK, and the gate empties a standard field rather than taking it off. An entry written
by other software, or brought in by an import from another program's format and not edited in
KeePass since, is where a standard field can be missing.

**A value is the string the entry stores.** A field reference such as `{REF:P@I:...}` or a
placeholder such as `{USERNAME}` comes back as that text, not as what KeePass would show or type,
because the gate resolving one would read another entry, or the machine, past the rules that decide
what this client may see. This client resolves the ones it can on its own side instead, when asked,
which the next section is about.

**An expired entry is listed and read like any other**, as KeePass shows one, struck through.
`entry.expires` is when a read entry expires, in UTC, or `None` when it does not, and
`entry.expired` is whether that moment has passed on this machine's clock; a listed entry has
neither, since a listing does not carry the expiry. `client.entries(include_expired=False)` leaves
the expired ones out, judged by the gate as KeePass judges one.

**`entry.icon` is the icon of a read entry**: `"0"` to `"68"` for one of KeePass's built-in icons,
or the identifier of a custom icon, in upper case. The gate takes an identifier in either case, so a
program compares it without case. `entry.icon_name` is the custom icon's name, or `None` for an icon
without a name, and `entry.icon_sha256` the SHA-256 of its picture in hex, or `None` for a built-in
icon. The gate does not serve the picture, and the digest is enough to compare it with a picture at
hand. An icon added in KeePass itself was encoded again by KeePass, so its digest is not that of the
file it was made from. A listed entry has none of the three.

```shell
pykeepassgate groups
pykeepassgate groups --under <uuid>
pykeepassgate group <uuid>
pykeepassgate entries --group <uuid>
pykeepassgate entries --no-include-expired
pykeepassgate show <uuid>
```

`groups` lists every group and needs `L` on the root group, and `groups --under` lists the groups
directly inside one group and needs `L` on that group. No listing holds the recycle bin, a group
that was the bin, or the plugin's own group. `group` reads one group, its notes included, which
needs `R` on it. `show` prints when the entry expires, its icon and every string it holds, one to a
line: notes written over several lines print on one, with `\n` where each break was. The protected
strings arrive only when the rule grants `protected`. It and `field`, below, are the two commands
that put a password on a terminal.

## Follow a reference as KeePass would

```python
from pykeepassgate import refs

entry = client.entry(uuid)
password = refs.resolve(client, entry, entry.password)
```

```shell
pykeepassgate show <uuid> --resolve
```

`show --resolve` prints every string the entry holds resolved this way, a withheld one still as
`(withheld)`, and fails with exit code 1, printing nothing, when any value cannot be resolved.
A string a protected value went into, a password a URL borrows by reference among them, is marked
`(protected)` and listed under `protected` with `-o json`, as a string stored protected is.
Without `--resolve`, `show` prints every value as it is stored.

`refs.resolve` gives what KeePass would give for a value of an entry. It follows a reference by
identifier, `{REF:P@I:<uuid>}` and the same for `T`, `U`, `A`, `N` and `I`, by reading the entry it
names through the gate, and the placeholders for the entry's own strings, `{TITLE}`, `{USERNAME}`,
`{PASSWORD}`, `{URL}`, `{NOTES}` and `{S:<name>}`, in any case. The value one stands for is compiled
again in the entry it came from, as KeePass does, so a reference to a reference is followed as far
as KeePass follows it. **Each entry a reference names is a read of its own**, so the rules on that
entry decide whether this client may follow it, and the operator's audit records the read. The entry
the value came from is not read again: a reference to it is answered out of the read the caller
holds, so a value never mixes two versions of that entry.

`refs.resolve_entry(client, entry)` resolves every string of an entry together, which is what
`show --resolve` uses: each entry they name is read once for all of them, and each string comes
back as a `refs.Resolved`, its `value` and whether it is `protected`, which is true for a string
the database protects and for a string a protected value went into. A withheld string is left
out, as `entry.withheld` names it.

**A resolved value can hold a password of another entry.** References are followed under the rules
of the client that resolves them, and whoever may change the entry chooses the reference: a URL can
hold `{REF:P@I:<uuid>}` for any entry this client may read. Opening, sending or logging the resolved
URL then gives that password away. `refs.resolve` hands back the bare text. For an entry others may
change, `resolve_entry` is the call to use, since its `protected` is true for such a URL.

**It refuses rather than guess**, with `Unresolved`, whose message states why:

- a reference that searches by anything but a whole identifier, such as `{REF:P@T:...}`, because
  KeePass takes the first match in the whole database and a search through the gate sees only what
  this client may list, so the two could answer with different secrets;
- a reference whose identifier a placeholder or another reference completes, such as
  `{REF:T@I:{PASSWORD}}`, because the value would be sent to the gate as the name of an entry and
  recorded in the audit file;
- a reference to an entry this client cannot read, since the gate answers one that is not there,
  one in the recycle bin or in a group that was the bin, which the API does not serve though
  KeePass follows a reference into both, and one it may not reach alike;
- any other placeholder KeePass replaces, from `{UUID}` and `{URL:HOST}` to `{CMD:...}` and
  `{NEWPASSWORD}`, which `refs.REFUSED` lists, whether the value held it or an earlier replacement
  made it. The start of a placeholder that takes parameters is enough, so `{C:` left open is
  refused although KeePass leaves it as text;
- references that go round in a circle, or twelve deep, where KeePass gives up at the deepest level
  and answers that value as empty, keeping the text around it, which this refuses whole;
- a call that takes more than five seconds of processor time, `refs.SECONDS`, or goes through more
  than 4,194,304 characters, `refs.CHARACTERS`, counting a string again each time another one names
  it. KeePass would go on with both: strings that name each other in wide layers are compiled once
  for every path through them, so a few hundred characters anybody who may change the entry can
  write would otherwise hold this client for hours. Every string `resolve_entry` resolves counts
  towards the same two limits, and `max_response_kilobytes` raises neither.

**And it refuses a name only KeePass can match**, with `AmbiguousName`: a placeholder that names a
field only when letters beyond ASCII are compared without their case, and a standard string the
entry holds under no name spelled exactly so, while it holds a name beyond ASCII or with a null in
it, because KeePass reads the five standard strings through the culture's collation, under which a
name with a soft hyphen or a null in it can be the password, and empty could stand for a value. An
entry's `title`, `username`, `password`, `url` and `notes` refuse that second case the same way.

A value behind a reference or a placeholder that the rule withholds raises `Withheld`, naming the
reference or the placeholder that stood for it.

**KeePass leaves as text what the resolver leaves as text**: braces that name nothing KeePass knows,
which are ordinary in a generated password, and a reference too malformed for KeePass to read.
**`%NAME%` is the exception.** KeePass replaces it with the environment variable of that name on the
machine it runs on, which is a fact about that machine rather than about the database, so it stays
as text here. A placeholder another KeePass plugin adds is unknown here, and stays as text too.

**It is pinned against KeePass's own compiler.** `tests/Shared/ReferenceVectors.json` holds what the
placeholder engine of the KeePass this repository pins makes of every value in it, and the file is
regenerated from KeePass, never from this client. Not everything the resolver is tested on is in it.
A placeholder that acts when KeePass compiles it, running a command, generating a password or
showing a dialog, is kept out of a test that compiles, and so is a placeholder whose answer is the
machine's, a time, a path or the clipboard, and so is what only the gate decides, a value the rule
withholds among it. The resolver's answers to those are held to this repository's reading of KeePass
rather than to KeePass's compiler.

## Write

```python
import pathlib

uuid = client.create_entry(
    group=api.ROOT,
    title="Invented Service",
    username="agent-invented",
    password="...",
    url="https://invented.invalid",
    expires="auto",
    fields={
        "Environment": api.NewField("staging"),
        "Deploy key": api.NewField("...", protected=True),
    },
)

client.update_entry(uuid, notes="Made by the build agent.")
client.update_entry(uuid, password="...", expires=False)
picture = pathlib.Path("icon.png").read_bytes()
client.update_entry(uuid, icon_name="Invented Service", icon_picture=picture)
client.delete_entry(uuid)
```

```shell
pykeepassgate add --title "Invented Service" --username agent-invented --password --expires auto
pykeepassgate add --title "Invented Service" --field Environment=staging --protected-field "Deploy key"
pykeepassgate update <uuid> --url https://invented.invalid
pykeepassgate update <uuid> --password --expires never
pykeepassgate update <uuid> --icon-name "Invented Service" --icon-picture icon.png
pykeepassgate remove <uuid>
```

`update` changes only what it names, and refuses to run with nothing named; `--expires never` takes
an expiry off. `--password` reads from standard input rather than taking a value, so the secret
stays out of the process list. At a terminal it is asked for, and each character typed or pasted
shows as a `*`; piped in, it is the one line as sent, spaces and all, read as UTF-8 whatever the
code page, with a byte order mark at its start dropped, or in the encoding `PYTHONIOENCODING`
names, and its line ending taken off, a carriage return before the line feed as well on every
platform. Input that does not decode is refused, exit 2,
rather than stored as other text, and so is input that ends before a line, piped or typed: an
empty value is an empty line, which a pipe sends as a line break and a person as Enter on its own.
Input holding more than a line is refused too, exit 2 with nothing sent, rather than cut to its
first: [a value over several lines](#texts-the-gate-refuses), such as a key in PEM, is a program's
to send. A prompt on Windows refuses a paste of several lines the same way, along with an arrow or
an editing key, which would add two characters to the value. On Linux and macOS the terminal hands
over the first line alone, so check the length `add` and the other commands report on standard
error for a value typed or pasted. **A value piped in is read to the end of input**, and whatever
sends it must close the pipe: a producer that sends its line and holds the pipe open holds the
command with it. The same holds for every value read this way, an invitation and a field's value
among them.

**`expires` is when the entry expires**: a moment with its time zone, `"auto"` on a create for
whatever KeePass's options give every new entry, or `False` for none, which on an update takes an
expiry off, as rotating an expired password wants. Left out, a new entry does not expire and an
update leaves the expiry as it is. A moment is sent in UTC to the second, and one with no time zone
is refused with `ValueError` before anything is sent, because which instant it names would be a
guess.

**The icon is chosen in one of three ways**, on a create and on an update alike. Left out, a new
entry has KeePass's built-in icon `0`, and an update leaves the icon as it is.

- `icon` is `0` to `68` for a built-in icon, as a number or as text, or the identifier of a custom
  icon the database holds, as `entry.icon` gives either. It is given alone.
- `icon_name` is the exact name of a custom icon the database holds.
- `icon_picture` is the bytes of a picture, and `icon_name` beside it the name to store it under. An
  icon the database holds with the same picture and the same name is used again. No icon is ever
  changed or removed.

**The picture is a PNG or an ICO such as a favicon**, at most 524288 bytes and 1024 by 1024 pixels.
The gate stores a PNG of at most 128 by 128 pixels, and of at most 65536 bytes without what is left
out, as it is sent, less a color profile, EXIF data and all else but the picture and short facts
about it. It makes a PNG of any other picture, scaled down to those pixels where it is larger, and
`icon_sha256` is then the SHA-256 of that PNG. Sending the same file again changes nothing. Of a
favicon that holds several sizes, the gate takes the picture closest to 32 pixels, and scales it
only where it is over 128. Any other format, a damaged PNG and a picture over 1024 pixels are
`RouteRefused`, `400 malformed`: convert a JPEG, a GIF, an SVG or a WebP to a PNG first.

**To find out without writing whether an entry has a picture**, compare `icon_sha256` with the
SHA-256 of a PNG prepared for it: at most 128 by 128 pixels and 65536 bytes, and without metadata.
The gate stores such a file byte for byte. The digest of any other picture is that of the PNG the
gate makes of it, which the client cannot know beforehand. The name is not compared: in a KDBX 4.0
database `icon_name` is always `None`.

An identifier no custom icon has, and a name that none has or several have, is `NoIcon`, and nothing
is written. A changed picture under the same name is a second icon of that name, and `icon_name`
alone is then `NoIcon`. `icon` beside another of the three, any other `icon`, an empty name and a
picture that is empty or too large are a `ValueError` before anything is sent.

**The gate stores the name of an icon only where KeePass saves the database as KDBX 4.1**, since an
icon with a name would raise a KDBX 4.0 file to 4.1. Elsewhere the picture is stored without the
name, and the write succeeds. `on_icon_name` is a function called with whether the name was stored,
once, when the answer to a picture with a name arrives:

```python
def told(stored: bool) -> None:
    print("the icon has its name" if stored else "the icon was stored without its name")

client.update_entry(uuid, icon_name="Invented Service", icon_picture=picture, on_icon_name=told)
```

It is not called when `create_entry` finds the entry made by a try whose answer was lost, because
the answer it finds that by does not have it; `client.entry(uuid).icon_name` does. The entry is
written by the time it is called, so an exception it raises leaves the call as it is, and nothing is
sent again.

`add` and `update` take the three as `--icon`, `--icon-name` and `--icon-picture FILE`. A choice
the library refuses with `ValueError`, and a file that does not read, is exit 2 with nothing sent.
Whether a name was stored is no failure either way, so the exit code is `0`: `update` prints it as
`icon name: stored` or `icon name: not stored` with the reason, `add` prints the same line on
standard error, since its output is the identifier alone, and `-o json` has it as `iconNameStored`.

**KeePass does not auto-type an entry a program made**, and stops where a program changes the title
or the URL, until the operator switches auto-type on again for that entry, since KeePass picks the
entry for a window by those two. A new password or user name changes nothing about it.
[`access-control.md`](access-control.md) has what the operator does then.

**Custom fields come with the entry**, as `fields`, each a `NewField` holding the value and whether
it is protected, as `create_field` takes them, and at most 32 of them, which share the 1 MiB of the
request. The entry is made with every field or with none, in one write, so a program making an entry
for a secret is never left with the entry and not the secret, as making the entry and then adding
each field could leave it. A field is held to what `create_field` holds a field to, and a protected
field needs `P` beside `C`, as the password does if the database protects it. A name
that is one of the five standard fields, or that the database cannot tell from one of them or from
another name in `fields`, is `RouteRefused` with `409`, and a name beginning `KPG.` is
`RouteRefused` with `400`, as from `create_field`, which
[Fields and attachments](#fields-and-attachments) describes.

`add` takes them as `--field NAME=VALUE` and `--protected-field`, each given again for each field,
the name ending at the first `=`; a name given twice is exit 2, with nothing sent.
`--protected-field` takes either form, and the two mix in one command. `NAME=VALUE` takes the value
from the command line, which puts it in the process list, and is how several protected values go in
one command. `NAME` alone reads the value as `--password` reads the password, asked for at a
terminal and read from standard input otherwise. Text with no `=` is a name, so a value given
without `=` by mistake becomes the field's name, which nothing protects: check the command before
running it. Standard input holds one value, so without a terminal only one of `--password` and a
`--protected-field NAME` may read it, and a second is exit 2 before anything is sent; at a terminal
each is asked for in turn, the password first.

**A create is sent again when its answer is lost.** `create_entry` sends every create under a create
key, a random value made fresh for that one create and never used for another: it is not a name and
not something to reuse. It makes a key for each call unless given a key as `create_key`,
and the gate makes the entry under an identifier derived from the key and this client's client key.
A `201` returns the identifier the gate answered, which from a correct gate is that identifier. So
when the connection fails once the request may have reached the gate, `create_entry` sends the
same create again under the same key, and a try that finds the identifier taken is an earlier try
having landed: the call returns the identifier the key gives, and one entry is made.

The repeats go on for `retry_create_timeout`, thirty seconds unless the client or the call gives
another, from the first failure that may have reached the gate, with two seconds between tries
after a connection that failed and what the gate asks for after a `503`. **It is read off a clock,
unlike the `503` budgets**: no try starts once it has passed and no wait runs past it, a try's own
`503` waits included, so the call ends at most that long after the failure, and the connection
timeouts of a single try still under way. `None` or `0` sends the create once.
[`on_wait`](#wait-out-a-refusal-instead-of-reporting-it) is told of each repeat, with the
`CreateUncertain` the call would end with, and what it raises ends the call with that
`CreateUncertain` in its chain. A create nothing could be sent for, because nothing is listening,
the dial failed or the handshake did, is `TransportError` as from any call, since nothing was made,
and the `503` budgets wait out a `503` inside each try as they do for every request. The gate
refuses no certificate once this client has sent its own `Finished` and written the request, so a
handshake that fails after the write is a defect on one side or the other, and leaves the create
uncertain as any failure after the write does. Once a try may have reached the gate, whatever ends
a later try leaves the create uncertain, a dial that fails included: a `503` and a connection that
failed are tried again, and a handshake TLS refuses or any other answer of the gate's ends the
call at once. **An answer that will not read, a `201`'s among them, and a `500` other than
`not saved` leave the create uncertain on any try**, the first included, since the write may have
landed, and end the call at once. `500 not saved` is a write whose save failed and left the file as
it was, which the gate took back out, and is `RouteRefused` as from any write.

**When the repeats run out, the call raises `CreateUncertain`**, a `TransportError`, carrying
`create_key` and `uuid` and never a value of the entry. Whether the entry was made is not known, and
settling it is the program's: read the entry by `uuid`, where its rules let it read, or call
`create_entry` again with `create_key=` that key, which makes the entry if no try did and raises
`UuidTaken` if a try did. A create made with `send` is never sent again, and carries a key only as a
`createKey` in its body.

```python
try:
    uuid = client.create_entry(group=api.ROOT, title="Invented Service")
except api.CreateUncertain as uncertain:
    # Later, once the gate can be reached again: made by this call, or by a try before it.
    try:
        uuid = client.create_entry(
            group=api.ROOT, title="Invented Service", create_key=uncertain.create_key
        )
    except api.UuidTaken as taken:
        uuid = taken.uuid
```

**`UuidTaken` on the first try means the identifier the key gives is already taken**, which is all
the gate knows, and nothing is made: call again without a key, which makes a new key, and the entry
is made. That holds for a key the caller gave as well, since only the caller knows whether it used
that key before; a program settling an uncertain create is the caller that knows, and there it means
its own earlier try landed. The gate answers from the database KeePass holds, so after
`500 not verified` the file may still lack the entry. It answers `409 already created`, a word of
its own beside `conflict`, which is a name in `fields` that is taken.

**A program that has to survive its own crash makes the key first**: `api.new_create_key()` makes
a key, `client.entry_uuid(key)` gives the identifier the entry is made under with nothing asked, and
the program stores both before it calls `create_entry` with `create_key=key`. After a crash it
settles the create as above. A key given is text of 1 to 512 characters, holds no character below
`U+0020` but tab and line breaks, neither `U+FFFE` nor `U+FFFF`, and is more than whitespace. A
renewal changes nothing about the identifier, since the client key is kept across renewals.

Four limits come with it. A key settles a create only under the pairing that sent it: after pairing
again the key gives another identifier, so where `client.entry_uuid(key)` is not the identifier
stored, a create under the key can make a second entry. An entry deleted for good keeps its
identifier taken only while the database keeps its record of deleted nodes, which KeePass's Database
Maintenance can empty. A key that is used up stops only its own create, so a client holding `C`
can make the entry again under a new key. And a gate serving another copy of the database makes the
entry again if that copy has not met the entry or its deletion, and the next synchronize keeps the
later of the two. [`../API.md`](../API.md) §413 has the argument.

`add` prints the identifier whichever try made the entry. It makes the create key itself, so it
can name the key whatever stops it: when the create is left uncertain it exits with 3, writing
the sentence on standard error and then `create key: KEY` and `uuid: UUID`, and Ctrl+C while the
create is being sent writes the same two lines after `interrupted`, exit 130. The same `add`
given that key as `--create-key` settles it. **`UuidTaken` is exit 4**, with `uuid: UUID` on
standard error after the sentence, whether a key was given or not, and claims nothing beyond the
identifier being taken: only the script knows whether it used that key before, so a script
settling an uncertain create reads it as its earlier try having landed, and any other calls
again without a key. A settling `add` whose own answer is lost, and whose repeat then finds the
identifier taken, prints the identifier and exits 0, as the library returns it.
`--retry-create-timeout` takes the budget, and `0` sends the create once.

```shell
pykeepassgate add --title "Invented Service" --create-key 0f1e2d3c4b5a69788796a5b4c3d2e1f0
```

Groups are written the same way:

```python
inner = client.create_group("Automation", parent=api.ROOT, notes="For the build agent.")
client.update_group(inner, name="Build agents")
client.delete_group(inner)
```

```shell
pykeepassgate add-group --name Automation --notes "For the build agent."
pykeepassgate update-group <uuid> --name "Build agents"
pykeepassgate remove-group <uuid>
```

`add-group` puts the group under `--parent`, the root unless told another, and prints its
identifier, as `add` does. `update-group` renames a group or changes its notes, and refuses to run
with neither named. A group that still holds anything is refused rather than removed with what is
in it.

Each of these needs the matching verb on the node it touches: `C` to create, `U` to update, `D` to
delete. See [`access-control.md`](access-control.md).

**Each of these saves the whole database before it answers**, as KeePass's own Save does, so an
answer is a change on the disk rather than one in memory. An update naming only what the database
holds already saves nothing. On a large database that save takes
seconds, during which KeePass does not respond, and writes take their turn: one kept waiting more
than 20 seconds behind others is `GateBusy`.
[`architecture.md`](architecture.md#the-path-of-a-request) states what else a save carries with it.

## Texts the gate refuses

**The gate refuses a text KeePass would do something with**, in every call that writes a text: a
field of an entry or its name, a group's name and notes, the name of an attachment or an icon. The
call raises `RouteRefused` with `.status` `400`, nothing is written, and `.error` names the reason:

- **`placeholder`**: KeePass would evaluate the text rather than keep it. It holds a placeholder
  such as `{USERNAME}`, a reference to another entry, or a name between two percent signs that looks
  like an environment variable's, such as `%API_KEY%`. Everything else is ordinary text and is
  stored, `${HOME}`, `{id}` and a web address encoded in UTF-8 among it; an older encoding can be
  refused. In Chinese, Japanese and Russian texts a drive letter `C:` or `S:` directly behind
  certain characters is refused too, because KeePass may show such a character as a brace; a space
  between them is enough. Of generated passwords of 20 characters about 1 in 650 is refused:
  generate another, or leave `{` and `%` out of what is generated. A password somebody else chose
  goes into an attachment, or the operator enters it in KeePass. [Limits on a program's
  writes](access-control.md#limits-on-a-programs-writes) lists what else an honest
  program is refused.
- **`control character`**: the text holds a character it has no use for. A title, a user name, a
  password, a URL and the name of a group or an icon are one line: no tab, no line break, none at
  the end either, so take off the line break that reading a file or the output of another program
  often leaves there, and none of the characters that embed, override or isolate a direction, which
  can come along when text is copied. Notes and custom fields take all of these, so a value over
  several lines, such as a key in PEM, goes there or into an attachment. No text holds a character
  from `U+007F` to `U+009F` or of a symbol font, `U+F020` to `U+F0FF`, such as a bullet copied out
  of Word.

The name of a field or an attachment takes none of these characters either, and a field's name no
brace: the answer is `malformed` or `control character`. **A text the entry already holds is refused
all the same**: a program that reads an entry and writes all of it back is refused over a reference
the operator put there, so give an update only what is to change.

## Fields and attachments

```python
for field in client.fields(uuid):
    print(field.name, field.protected)

client.create_field(uuid, "Deploy key", "...", protected=True)

for attachment in client.attachments(uuid):
    print(attachment.name, attachment.size)

content = client.attachment(uuid, "key.pem").content
```

```shell
pykeepassgate fields <uuid>
pykeepassgate field <uuid> Password
pykeepassgate add-field <uuid> Environment --value staging
pykeepassgate add-field <uuid> "Deploy key" --protected
pykeepassgate update-field <uuid> Environment --value production
pykeepassgate strip-field <uuid> Environment
```

`fields` lists the names and states which are protected, and no value. `field` prints one value and
nothing else, for a script, so `"$(pykeepassgate field <uuid> Password)"` is the password: a line
break or another control character inside it is written as its escape, as everywhere in `plain`,
and `-o json` gives the value exactly. A value the rule withholds fails `field` with `Withheld` and
exit code 1 rather than printing anything, since a script would take any word printed in its place
for the value. **In PowerShell that holds once the console decodes UTF-8**, as
[reading what a command prints](#parse-the-output-of-a-command) sets out.

`add-field` and `update-field` take the value as `--value`, or read it from standard input when it
is left off, as `--password` is read, which is the way to give a secret. `--protected` stores the
value protected whatever its name, however the value was given. Without it, the database protects
the value if it protects that name, as it does `Password`, and `update-field` never changes whether
a field is protected. `strip-field` takes a string off the entry, which needs `S`; the five
standard ones are refused, and `update` empties one instead.

If a name begins with a hyphen, `--` goes before the identifier, right after the command, such as
`pykeepassgate field`. A value beginning with a hyphen is joined to its option, as in
`--value=-old`.

**A field whose name begins `KPG.` is the plugin's own, and no client can make it.**
`create_field`, and `create_entry` for each of its `fields`, refuse such a name as they refuse any
other name the gate will not take: `RouteRefused`, with `.status` `400` and `.error` `malformed`,
the same answer from both. An entry that already holds such a field is out of reach,
`404 no such route`. An entry or a group this client may not reach is `RouteRefused` with
`404 no such route` from both instead, whatever the body names, since the rules are asked first. On
the routes naming one field such a name is `NoField`, as a name the entry does not hold is.

**A read of an entry is never refused for its size.** The gate writes the answer to a read of an
entry, and of a single field, as it is sent, a value at a time and a long value a piece at a time,
so reading a large entry costs KeePass the piece being written and little more. A read is bounded by
the client's own limit on an answer, 4096 kilobytes of 1024 bytes unless `max_response_kilobytes`
raises it for that read or for the client, [below](#read-a-larger-answer): an entry whose answer is
larger raises `ProtocolError`, and is read with the limit raised or a field at a time, `fields` and
then `field`. A value the client is withheld raises `Withheld` whatever its length.

**The names are listed whatever they come to.** `fields` lists every name of an entry's strings
in a single answer, as `pykeepassgate fields` prints it, and the gate writes that answer as it
is sent, so what bounds it is the client's own limit on an answer,
[below](#read-a-larger-answer). Listing the names needs `list`, and a client holding `read` is
handed the entry's tag with the listing.

**No write is refused for what an entry's strings come to**, so a create, an update or a new
field can make an entry as large as its program likes, a request at a time. That replaces a
ceiling under which such a write was refused with `413` and changed nothing: the refusal named
the entry's whole size, which told a client that may write how long the values it may not read
were. Stripping a field is how an entry is made smaller.

**Each string has a ceiling of its own as well**, which a write is held to: 65536 characters for a
password, notes, a group's notes and the value of a field of the entry's own, 8192 for a URL, and
512 for a title, a user name, a group's name and the name of a field or an attachment. A value over
its ceiling is refused as `400 malformed`, like any body the routing table does not allow, well
before a body comes near the 1 MiB that is answered `413`. A name whose route would run past 2048
characters once percent-encoded is refused the same way.

Attachments need the `A` switch on the rule as well as the verb, which is what makes "read this
entry" and "read the files inside it" two separate decisions.

**A read of an attachment is held to no size by the gate.** It writes the answer as it is sent, a
piece of the attachment at a time, so an attachment added in KeePass is fetched at any size, a size
that cannot be written through the gate included. A fetch is bounded by the client's own limit on an
answer, 4096 kilobytes unless `max_response_kilobytes` raises it for that read or for the client,
[below](#read-a-larger-answer), and the client holds the whole answer in memory before `fetch`
writes the file. An attachment arrives as base64, four thirds of its size, so the default takes an
attachment of a little under 3 MiB, and a larger attachment raises `ProtocolError` until the limit
is raised. The gate closes a connection whose answer is not read within 90 seconds, which is a
`TransportError`: asking again over the same slow link does not mend it. A limit of 65536
kilobytes takes an attachment of a little under 48 MiB:

```shell
pykeepassgate fetch <uuid> big.iso --to ./big.iso --max-response-kilobytes 65536
```

**512 KiB is the largest attachment a write takes**, since a write carries the attachment in the
request's body. A larger attachment is refused as `400 malformed`, like any body the routing
table does not allow, and a body over 1 MiB as `413` before any route sees it.

```shell
pykeepassgate attachments <uuid>
pykeepassgate fetch <uuid> key.pem --to ./key.pem
pykeepassgate add-attachment <uuid> key.pem --from ./key.pem
pykeepassgate update-attachment <uuid> key.pem --from ./rotated.pem
pykeepassgate strip-attachment <uuid> key.pem
```

`add-attachment` and `update-attachment` read the whole file before anything is dialed, so a file
that is not there or will not read is exit code 2 with nothing sent, as a place `fetch` cannot
write to is. Adding needs `C` and replacing `U`, each with `A`; stripping needs `S` alone, as
stripping a field does.

**`fetch` writes the file as the identity's own files are written**: only its owner may read it,
`0600`, a file already there is narrowed before the attachment goes in, and a link at the name is
refused, exit 2, rather than followed. An attachment is as often a key as anything. On Windows the
file takes its directory's ACL, as the identity's do. A write that fails, as on a full disk, leaves
no file where there was none, and has already emptied a file that was there.

## Write against what was read

A program that reads an entry, works on it, and writes it back carries what it read over whatever
changed in the meantime: an edit the operator made in KeePass, another client's write, a merge.
Every read of a group or an entry hands back the tag of what it read, and every write can be made
on the condition that the node still holds exactly that:

```python
entry = client.entry(uuid)
rotated = rotate(entry.password)

try:
    client.update_entry(uuid, password=rotated, if_match=entry.etag)
except api.PreconditionFailed:
    ...     # it changed since it was read: read it again, and decide again
```

**`etag` is the tag the read was answered with**, on a group, an entry, a field and an attachment
read on their own, and on each field and attachment an entry's listings name, which are about
that one entry. It is absent on a group or an entry only listed, which carries none, and
`AttributeError` states how to get one. It is opaque and kept exactly as the gate sent it, quotes
and all, to be handed back unchanged. An entry has one tag for itself and everything in it, so a
field or an attachment carries its entry's, and a write to one field under it is refused if
anything this client may read in the entry changed, not only that field. Two reads of a node
compare equal whatever tag each came with, since the tag is not part of what the node holds.

**The gate hands a tag to every client holding `read`, taken over what that client may read.** A
group's tag covers the group. An entry's covers the entry as the client's rules open it: its
protected values only where the rule holding `read` holds `P` too, a protected title or URL also
where a rule lets it list with `P`, its attachments only where it holds `A`, and their names and
sizes where `A` stands beside `list` and not beside `read`. A value the client may not read is in
its tag as a mark that a value is there, the same mark whatever the value is. A tag is a digest of
content, so a tag covering a value its holder may not read would let that holder test guesses at the
value by writing them where it may write; a tag over what the holder reads holds nothing of the
value, so it moves the same whether a guess was right, with the entry's `modified` and nothing else.
This replaces an earlier rule, under which a tag covered the whole entry and went only to a client
whose one rule read all of it, so that a client without `P` had no `etag` for any entry holding a
password. The rule as it stands has these consequences:

- **Two clients that see different things of an entry hold different tags for it**, and two that
  see the same hold the same, so a tag one program hands another works only between programs
  with the same view.
- **A client's tag for an entry changes when the operator widens or narrows its rules so that it
  sees more of the entry or less.** Its next `if_match` is `PreconditionFailed` once, and it
  reads again. Rules widened where nothing new comes into sight, `A` granted over an entry with
  no attachments, leave the tag as it was, since nothing about the rules themselves is in a tag.
- **A client writing a value it may not read is not told that the value changed in between**,
  unless the change moved the entry's `modified`, which is in every tag. It never read the old
  value, so nothing it read is carried over the change.

A client without `read` on a node, which can still list an entry's fields and attachments under
`list`, is answered with no `etag`, where `AttributeError` states why, its writes return `None`,
and any `if_match` it sends is `PreconditionFailed`, since it cannot know what it would be asking.

**`if_match` is on every write about one group or one entry**: `update_group`, `delete_group`,
`update_entry`, `delete_entry`, `create_field`, `update_field`, `strip_field`,
`create_attachment`, `update_attachment` and `strip_attachment`. A node that no longer holds what
it names is `PreconditionFailed`, `412`, with nothing changed. A refusal that does not depend on
the tag comes first: a node that is not there, or not reachable, is the `404` it always is, a field
or an attachment the entry does not carry is `NoField` or `NoAttachment`, a protected value this
client may not set with `update_field` or take away with `strip_field` is `NoField` as well, a name
taken or a group still holding something is `409`, and a dialog open on the node is `503 busy`.
Left out, nothing is asked, and the write goes ahead whatever changed. `"*"` asks only that the
node is there. An `if_match` that could not be sent as a header is refused with `ProtocolError`
before anything is dialed, and so is an `if_match` the gate could not read: a tag without its
quotes, which the gate would answer `412` as though the node had changed, or a weak tag, `W/`
before it, which the gate never hands out and never matches.

**A read can be made on the same condition.** The typed reads, `group`, `entry`, `fields`, `field`,
`attachments` and `attachment`, take `if_match` as the writes do, and so do `get`, `head` and
`send`, on the six paths that declare it, which are the paths those reads ask: a tag that no longer
matches is `PreconditionFailed` with nothing read, so `client.entry(uuid, if_match=entry.etag)`
reads the entry only if it is unchanged. `head` answers with the tag the route carries, which is a
way to ask whether a tag is still current without reading anything.

**A write answers with the tag it left**, so a second write can name it without reading in
between. The gate puts it in the body of its answer, as `etag`, and each method returns it: every
update, `create_field` and `create_attachment`, and `strip_field` and `strip_attachment`, since
the entry is still there. `delete_group` and `delete_entry` return `None`, since what they were
about is gone, and `create_group` and `create_entry` return what addresses the new node, which a
read then tags.

**A tag states nothing about what it was made from.** It is a keyed digest the plugin makes with a
secret derived from the database's own host key, which no client holds, so a client
cannot compute a tag for a guess. The same content keeps the same tag across a lock, a KeePass
restart and a reload, and any change of the certificate authority the database is served under
changes every tag, which costs a `412` and never an overwrite. A new version of the plugin can
change every tag once as well, so a tag kept across an upgrade is read again when it is refused.

From the command line, `-o json` prints a read's tag as `etag`, and every write about one group or
one entry takes it back as `--if-match`, exactly as printed, quotes and all, and so does every read
of a group or an entry, `group`, `show`, `fields`, `field`, `attachments` and `fetch`.
**`head` asks any route a read command asks, with HEAD**, reading nothing, and prints the tag it
answered with, alone on a line, or nothing where the gate gives none, and as `etag` under `-o
json`; with `--if-match` it is the way to ask whether a tag is still current. So the command line
has a command for every route the gate serves, heads included:

```shell
etag=$(pykeepassgate show <uuid> -o json | jq -er .etag)
pykeepassgate head entry <uuid> --if-match "$etag"
pykeepassgate update <uuid> --password --if-match "$etag"
```

Windows PowerShell 5.1 drops the double quotes inside an argument it gives a program, so there the
tag is given as `--if-match ($etag -replace '"', '\"')`, and a `--notes` or a `--value` holding a
double quote is given the same way. PowerShell 7 passes `$etag` as it is.

`jq -e` fails when the document has no `etag`. `show` and `group` always print a tag, since
reading an entry or a group takes `read`; `fields` and `attachments` print none for a client that
lists without `read`. Plain `jq -r` prints `null` there. A tag that could not be sent, `null` among
them, is refused as an argument, with exit `2`, before anything is asked for or dialed. A write
refused by the gate prints its `412` on standard error and exits `1` with nothing changed. Under
`-o json` a write prints the tag it left as `etag` as well, where the gate gave one, and so do
`fields` and `attachments` beside each name, so a script can chain writes without reading between
them. In `plain`, `head` alone prints a tag.

## Check the permissions first

```shell
pykeepassgate access --group root
pykeepassgate access --entry <uuid>
```

`access` asks the gate what the rules grant this client at one group or entry, and prints a mask
for each profile it holds, in the notation the **KPG** tab shows a rule in: `CRUSDLAP`, with a dot
for each verb or switch that profile is not granted there, and eight dots for a profile granted
nothing there. A mask is what the rules grant at the node rather than which operations would
succeed there, as the paragraph after the example has it. The last line is `sealed` where the
node refuses every profile its own rules do not name, and `not sealed` otherwise; `-o json` gives
the same as `"sealed": true` or `false` beside `grants`. A node where no profile
may do anything is refused with the `404` an absent one gets, so this tells a program about what it
can reach and nothing about what it cannot, and the audit records the question like any other.

```python
access = client.entry_access(uuid)

if access.allows("RP"):
    ...     # one profile's rule here reads the protected values too
```

**Check one rule at a time.** `A` and `P` state how far the verbs of the same rule reach, so a
profile granting `R` and another granting `P` do not let this client read a protected value,
apart from an entry's title and URL, which the gate also serves where one mask holds `R` and
another `L` with `P`, as a listing shows them. So
`allows` asks each profile's mask on its own: `"RP"` is whether this client may read the protected
values here, `"CA"` whether it may add an attachment to this entry, and `"C"` whether it may add to
this group. A switch states nothing about removing, which shows nobody anything, so beside only `S`
or `D` it is not asked: `"SA"`, whether this client may strip an attachment here, is answered by
`S`. **Removing the node itself is the one question a single answer does not settle**: it needs `D`
from one profile both here and in the group the node would leave, which is that group's answer.
`client.group_access()` asks about a group, the root unless told another, and `access.grants` holds
the masks by profile. [`access-control.md`](access-control.md) states what each letter is worth.

**Check that a group keeps everybody else out.** A client is told only its own masks, so a group
that lets through whatever a rule above comes to grant some other profile and a group that refuses
it look the same in them. `access.sealed` is true where the node's own rules refuse every profile
they do not name, which is **Refuse any profile not named here** ticked on that group or entry on
the **KPG** tab, and the box in its third mark or standing for a setting whose record is missing
or unreadable counts as ticked, since the gate refuses then too. A program given a group to keep
its secrets in can refuse to use a group that is not sealed:

```python
if not client.group_access(group).sealed:
    raise RuntimeError("the group lets in profiles it does not name")
```

It is about that node's own rules alone. A group above that refuses is not reported at what is under
it, and a node below a sealed group that names a profile itself still grants what its own rule
grants. The answer names no profile the client does not hold, and nothing about what the rules grant
such a profile. If `sealed` is true, a profile the client holds that is granted anything there is
named by the node's own rules, since nothing from above reaches any other profile. An `Access` a
program makes for itself is not sealed unless it is given `sealed=True`.

## Parse the output of a command

```shell
pykeepassgate entries -o json | jq -r '.[] | select(.title == "Invented Service") | .uuid'
pykeepassgate show <uuid> --output json | jq -r '.fields.UserName'
```

Every command takes `-o` or `--output`. `plain`, the default, is the lines shown everywhere else on
this page, written for a person: one item to a line, with a line break or another control
character written as its escape wherever it is, in a name, a value, an identifier or a directory,
so that no name and no value can add a line or hide one. A name or a value can still read like
another row's text, which `json` keeps apart. `json` prints one document for a program, an array for
a listing and an object for anything else, with every value exactly as stored, and only ASCII, so a
console whose code page holds less than the database does still prints it. **Both are written as
UTF-8** to a file or a pipe, whatever the code page, as Python 3.15 writes by default, or in the
encoding `PYTHONIOENCODING` names. A program that reads the output has to read it the same way. A
console shows every character whichever is set, since on Windows Python leaves the variable's
encoding out there.

**PowerShell does not, until it is told to.** Windows PowerShell and PowerShell decode what a
program prints with the console's code page, 437 on an English Windows, so
`$value = pykeepassgate field <uuid> Password` holds other text for a value beyond ASCII, and
nothing fails. Setting the console to UTF-8 first makes the two agree:

```powershell
[Console]::OutputEncoding = [Text.UTF8Encoding]::new()
```

`PYTHONIOENCODING` set to the console's code page makes them agree too, at a cost: a character the
code page lacks is written as its escape, `\u20ac` for `€`, and a script would take that for the
value. **While they disagree, plain output holding a character beyond ASCII is warned about**,
once, on standard error, as `OutputEncodingWarning`, and printed as it would have been. A file the
shell writes as it receives it, as `cmd` and PowerShell 7.6 do with `>`, cannot be told from a
capture, so it is warned about too. The warning is raised through Python's `warnings`, so a program
calling `cli.main` decides with its own filters whether it is shown. `json` is only ASCII and
reads the same in every code page, which makes it the safer form for a script.

**The same rules hold in both.** A value the rule withholds is never printed as empty: `show` and
`entries` leave it out and name it in `withheld`, as `entry.withheld` does in the library, beside
`protected` for the values the database protects. A member the gate did not send is left out rather
than printed as nothing, so a listed entry carries no `expires`, and `show` prints `null` when the
entry never expires, and for the name or the SHA-256 an icon does not have. Members are named as the
gate names them, so `whoami -o json` prints what `GET /gate/whoami` answered. A write prints what it
addressed, such as `{"uuid": "..."}` from `add`. A read of one group, entry, field or attachment
prints its tag as `etag`, and a write the tag it left, where the gate gave one, for
[`--if-match`](#write-against-what-was-read).

**A refusal is never a document.** It is the sentence on standard error and the exit code, `1` or
`2`, or from `add` `3` for a create left uncertain and `4` for an identifier taken, whichever
format was asked for, so a pipe into `jq` reads nothing rather than half an answer. A command that
found something and failed all the same prints what it found as well, and the sentence and exit
code 1 beside it: `renew` that kept the certificate before, whose document names it, `revoke` whose
files would not all go, whose document names no `removed`, and `status` answered `ok: false`, which
prints `not serving` in place of `serving`.

**A refused argument is named by its option and never repeated**, since it may be a secret typed
in the wrong place. An option is given by its whole name.

Ctrl+C, the way out of the wait `pair` and `renew` spend on the operator, ends a command with the
line `interrupted` and exit code 130, as a shell has it, and a reader that stops reading, as
`head -1` does, ends it with exit code 1 and nothing more on standard error. Standard output that
cannot be written for another reason, such as a full disk, is a sentence and exit code 1. After
`add` and `add-group` the entry or the group is made by then, so both name it on standard error in
either case, on the line `uuid: UUID`, and `add` on `create key: KEY` as well.

**Ctrl+C ends only this side of that wait.** The request still stands at KeePass, and approving it
after the client has gone spends the invitation, or grants the renewal, all the same: the
[clients page](clients.md) then lists a certificate this client never received. Ask the operator
to refuse it instead. A pairing approved that way leaves a client on the list that the operator
can revoke. After `renew`, the certificate this client already holds goes on working, and the
certificate it never received is the row of this client whose admission key, which the tooltip
of the row shows, is neither the key `identity` prints nor, where a `.retired` directory is kept
beside the identity, the key `identity --directory` prints for that directory, and usually the
first row of this client on the list: **Take certificate away** in that row's menu
[takes it away alone](clients.md#taking-a-single-certificate-away), where revoking there
revokes the client with both.

## Errors to catch

Every exception states what to do next rather than what went wrong, because that is the part a
caller has to decide. Everything in the table but its last four rows derives from `GateError`, so
`except GateError` catches whatever this client raises of its own and nothing the standard library
raises. The last four are the standard library's, each for a mistake in the calling program, and
none of them answers anything sent: each is raised before a request is made, or by reading what the
client already holds, but for the `TypeError` of an `on_wait`, which is raised in place of a wait.

```python
from pykeepassgate import api

try:
    client.update_field(uuid, "deploy token", text, if_match=tag)
except api.DatabaseLocked:
    ...     # wait, and try again
except api.GateBusy:
    ...     # KeePass is busy, for a write or for a read: try again shortly
except api.GateUnavailable:
    ...     # any other 503, which `.error` names: not now, and nothing was done
except api.NotAdmitted:
    ...     # never admitted, revoked, or expired. Pair again.
except api.PreconditionFailed:
    ...     # changed since the tag was read: read it again and decide again
except api.NoField:
    ...     # the entry is there, and no field of that name is there for this call
except api.RouteRefused:
    ...     # the rules do not allow this. Ask the operator, not the gate.
```

| Exception | Meaning and remedy |
| --- | --- |
| `DatabaseLocked` | The database is locked, or KeePass is due to lock it. Wait, and try again. Raised two ways. Before the request is sent, when the certificate the handshake was answered with is the one only a locked database has, so nothing is handed over first. And as the gate's `503 locked`, which it answers to every request while the database is locked, and from the moment KeePass's own deadline to lock it has passed: the nodes are still there, and nothing was done. A request under way as the database locks usually meets `TransportError` instead, because the gate closes its connection. |
| `GateBusy` | The gate cannot serve this right now. A write meets it while a dialog is open on what the write would change, the OTP Generator Settings dialog counting for every entry, while [a dialog that holds every change back](access-control.md#dialogs-that-hold-changes-back) is open, while KeePass waits for an answer to a message box or another window of Windows' own, when KeePass is still part way through something of its own, such as saving, importing, exporting or running XML Replace, after the 30 seconds a write waits for it, when its save would stop to ask the operator something, such as a database file changed on disk, or when other writes kept it waiting more than 20 seconds. A read meets it, and so does a write as it is first asked about, when KeePass's own thread could not be held still for it within ten seconds, which is KeePass busy with something it does not pause in, such as deriving a key, or part way through a merge, which a synchronize, an import and XML Replace run. A read that holds that thread for more than five seconds meets it as well, and can meet it again each time it is asked. Retry. From `pair` or `renew`, `held_until` set means the operator approved and the gate held the approval until that moment, which has passed or is nearer than the pause before the next request: asking again after it shows the dialog again. |
| `AuthorityUndecided` | The database holds more than one certificate authority, because copies of it that each made an authority of their own met in a synchronize, and the operator has not yet kept any of them. The gate answers this to every request until somebody chooses at KeePass, which asks on its own screen, so it waits on a person rather than ending on its own. It is answered to a client whose own authority is among them. A client whose authority is gone cannot connect to the database any more, and a request of its own that was already under way meets `NotAdmitted`, or `PairingError` on an invitation made under that authority; it pairs again on a new invitation. A client of an authority that is not kept stops reaching the database once another authority is kept, and pairs again. |
| `StoreLost` | The database's file holds no store key any more, as the entry that carried it, deleted for good in KeePass or by a synchronize, leaves it. Only a gate that was serving the database when the key went answers this, with the host certificate it served with, and only until the database is locked or closed; after that nothing answers. It ends when the operator creates an authority again at KeePass, after which this client pairs again, so nothing here waits it out. |
| `StoreSplit` | The database holds the plugin's store under more than one store key, because a copy that made a store of its own met this one in a synchronize, and the operator has not yet kept one. The gate answers this to every request, pairing included, until somebody keeps one or starts the store again at KeePass. Nothing here waits it out. A client of a store that is not kept reaches nothing afterwards and pairs again, and so does every client once the store is started again. |
| `StoreOutdated` | The plugin serving the database does not read its store: a later release raised the store or wrote a record of a kind this release does not know, or the store was written before this release's format. The gate answers this to every request until the plugin on that machine is updated, or the operator starts the store again, after which this client pairs again. Nothing here waits it out. |
| `StoreStopped` | The database's store is not whole, as a record of the plugin's edited or deleted by hand, or a merge that lost part of it, leaves it. The gate answers this to every request until the operator at KeePass seals the store again, or starts it again, after which this client pairs again. Nothing here waits it out. |
| `StoreFrozen` | The database's store has no room for its next write, and compacting it would give none, so the gate writes nothing into it, and answers this to pairing, to a renewal and to giving a certificate up, and to a change to the operator's entries only where the change leaves the database's recycle bin with no record and the store has no room for that record, the change taken back: every other route is served as before. A certificate given up meeting it stays admitted, and a renewing client's certificate still works. It ends when the operator starts the store again at KeePass, after which this client pairs again. Nothing here waits it out. |
| `GateUnavailable` | The base of every class above, so catching it catches every `503`, and raised on its own for a `503` whose word this client does not know, or that names none. A `503` to a `head` names its word as well, in `KPG-Unavailable`, since its answer carries no body, so it raises the class a `get` would. `.error` is the word, and `.retry_after` the delay the gate asked for. No budget waits out a word this client does not know, because nothing on this side knows what ends it. |
| `NotAdmitted` | The gate does not admit this certificate: it was never admitted, it was revoked, given up or taken away, or it has expired. One that has expired by this machine's clock, by more than the five minutes a clock running ahead of the gate's is allowed, is named as expired, with the moment, before anything is dialed, rather than left for the gate to refuse as it refuses a stranger. To go on reaching the gate, pair again: a renewal needs a certificate that has not expired. To give the identity up, `revoke` removes what is stored for it, and `forget` from a program. A client kept open while another program renewed or paired into its directory is told to open the identity again, which is all it takes. |
| `PreconditionFailed` | A request made with `if_match` that the gate did not serve, so nothing was read or changed: `412`. Most often the node no longer holds what the tag states: another client, the operator in KeePass, a merge or a plugin changed it after the tag was taken, and what mends it is reading the node again, which hands back its tag as it is now, and deciding again whether the change still makes sense. A tag is taken over what this client may read of the node, so rules widened or narrowed over what it sees answer the same once. The same `412` answers any `if_match` from a client the gate hands no tag to, which holds no `read` on the node; what mends that is sending none. An `if_match` the gate could not read, a tag without its quotes or a weak tag, would be answered the same, and this client refuses it with `ProtocolError` before it is sent. Not retried, since asking again asks the same question of the same node. It is a `RouteRefused` with `.status` `412`, so a caller catching that already catches this. |
| `NoField` | From `field`, `update_field` and `strip_field`: the entry is there and this client reached it, and no field of that name is there for it, `404 no field`. It is raised for a name the entry does not hold, a standard field it lacks among them, and for a name beginning `KPG.`, which the plugin keeps for itself. From `update_field` and `strip_field` the field may also be there and protected, where this client's rules do not let it set the value or take the field away, answered as an absence so that the refusal and the absence read alike. The entry need not be read again to learn that the entry is there. If the entry holds no such name, which a read of the entry shows, add the field with `create_field` or go on without it, except under a name beginning `KPG.`, which no client can create, as [Fields and attachments](#fields-and-attachments) describes. A protected field this client may not change is the operator's to open, and `create_field` is refused for it. An entry that is not there or not reachable is still `RouteRefused` with `404 no such route`. It is a `RouteRefused` with `.status` `404`, so a caller catching that already catches this. |
| `NoAttachment` | The same, from `attachment`, `update_attachment` and `strip_attachment`, for an attachment the entry does not hold, `404 no attachment`: add the attachment with `create_attachment`, or go on without it. It is a `RouteRefused` with `.status` `404`. |
| `NoIcon` | From `create_entry` and `update_entry`: the database holds no custom icon with the identifier given as `icon`, or none or several with the name given as `icon_name` without a picture, `409 no icon`, and nothing was written. Choose an icon the database holds, or send the picture as `icon_picture`. It is a `RouteRefused` with `.status` `409`. |
| `RouteRefused` | The gate refused it. `.status` tells which: a `404` other than `NoField` and `NoAttachment` is absent or not reachable and nothing can be done, while `400` and `409` are about the request itself, `400 placeholder` and `400 control character` about [what a text may hold](#texts-the-gate-refuses), and `413` is a request whose body is over the 1 MiB the gate takes, which `.error` tells in a sentence. `500` is none of those: the gate failed, and the operator's KeePass is where to look. After `500 not saved` nothing was left written that sending it again would duplicate. `500 internal error` is usually a write never attempted, but a defect once the change is saved answers it too, with the change left in place, so read what it changed before sending it again. After `500 not verified` the change may be on the disk, so look first, and where the file holds something else, every write to the database is `GateBusy` until the operator saves it in KeePass, as [Wait out a refusal](#wait-out-a-refusal-instead-of-reporting-it) explains. `500 not recorded` is told only to `pair` and `renew`: the operator approved, the gate could not confirm that the file holds the record, and nothing was handed over, so asking again puts the dialog in front of the operator again; a renewing client's certificate still works, and a pairing's invitation is spent. `500 internal error` to either hands nothing over as well, though the database may then hold a record of a certificate nobody has. |
| `Withheld` | A protected value this client may not read, from every way of reading one: the database protects it, and the rule that lets this client read or list the entry does not grant `P`. The message names the field; the operator can add `P` to that rule. The rest of the answer stands, and `entry.withheld` or `field.withheld` states the same without a `try`: `{name: entry.fields[name] for name in entry.fields if name not in entry.withheld}` reads every value this client may read. |
| `Unresolved` | From `refs.resolve` and `refs.resolve_entry` alone: a value they will not give as KeePass would, and the message tells why. A reference searching by anything but a whole identifier, a reference to an entry this client cannot read, a placeholder KeePass replaces and the resolver does not, references going round in a circle or deeper than KeePass follows, or a value that takes more work than `refs.SECONDS` and `refs.CHARACTERS` allow. Use the value as stored, refer by identifier, or ask the operator to let this client read the entry referred to. |
| `AmbiguousName` | A name only KeePass's own comparison can match, which this client will not guess at: an entry's `title`, `username`, `password`, `url` or `notes`, or a placeholder or a reference standing for such a string, when the entry holds the string under no name spelled exactly so beside a name beyond ASCII or with a null in it, and from `refs.resolve` and `refs.resolve_entry` a placeholder that names a field only in another case beyond ASCII. The message names the string or the placeholder. Rename the field in KeePass to the name spelled exactly, in ASCII. |
| `ProofRefused` | While pairing: the code is wrong, or whatever answered is not the KeePass whose operator holds it. Stop. |
| `PairingRefused` | The operator refused. The invitation is spent, so ask for another. |
| `PairingUnanswered` | Nobody answered the dialog. The invitation is **not** spent, so this can be tried again. |
| `PairingError` | The base of the three above, and raised on its own for the rest of what stops a pairing, with a message stating which. A name or a profile the gate would refuse, or more profiles than the 32 it takes, is caught before the request is sent: correct it and pair again. An invitation that is gone ran out, was spent or was made under an authority the database no longer serves: ask for another. An exchange the gate no longer holds leaves the invitation good: pair again with it. |
| `RenewalRefused` | The operator refused this renewal. On the dialog's own turn every refusal reads so, including one for this session, until a date or forever, which the next request is answered with at once, without the dialog. The certificate this client holds still works until it expires: ask again later, or pair again before then. |
| `RenewalRefusedThisSession` | The operator refused every renewal by this client until KeePass exits, and the gate keeps that answer in memory only. Ask again after KeePass has been restarted or once the operator has allowed renewal again on the KPG tab's clients page, or pair again before the one this client holds expires. |
| `RenewalTooEarly` | The operator refused the renewals of this client until `.not_before`, and asking before then is answered without anybody being asked. Ask again from then, or once the operator has allowed renewal again on the KPG tab's clients page. |
| `RenewalRefusedForever` | The operator refused every renewal by this client. Ask again once the operator has allowed renewal again on the KPG tab's clients page, or pair again, with an invitation from the operator, before the one this client holds expires. |
| `RenewalUnanswered` | Nobody answered the renewal dialog, and nothing changed. Ask again when somebody is at the screen. |
| `RenewalError` | The base of the five above, for a caller that only wants to know whether the operator let the renewal happen. Never raised on its own: whatever else stops a renewal is the exception any route would raise for it. |
| `IncompatibleGate` | This client does not work with the gate's version: another major version, or a minor version this client is ahead of ([`../API.md`](../API.md) §411). Raised before anything else is sent, from the pairing hello and before a paired client's first request, naming both versions, which are `.client` and `.gate` as well. Update whichever half is behind: asking again gets the same answer. |
| `MalformedToken` | The text handed over is not an invitation, so nothing was sent. Check what was pasted. |
| `ProtocolError` | Something on the wire is not what the protocol allows: an answer this client cannot read, or a request it will not send, such as an `if_match` that could not be one header line or that the gate could not read, which is refused before anything is dialed. Do not retry an answer it cannot read: the two halves disagree about the wire, which `tests/pykeepassgate/test_protocol.py` exists to stop. An answer longer than the limit it was read under is refused this way too. For a read under `max_response_kilobytes` the message names the setting: raise it, for that read or for the client, rather than retry. An answer of a bounded shape, a pairing's or a write's among them, is read under a limit no setting raises, and its message names none: asking again reads the same answer. |
| `NotPaired` | Nothing is stored for a paired client where this looked: nothing has paired under that profile, its identity was given up, or the directory named is not the one the pairing used. Pair, or name the profile or the directory it used. A `StorageError`, so catching that catches this as well. |
| `IdentityInUse` | Another pairing, renewal, revocation or removal holds the identity's directory, in another program or on another thread. Nothing was asked of the gate and nothing was changed: try again once it has ended. A `StorageError`, so catching that catches this as well. |
| `StorageError` | From `pair`, before anything is sent: the directory cannot hold credentials, and the message states why. Nothing is spent, so fix that and pair again. Afterwards: what is stored for this client will not read, or could not be written, and the message names the file or the directory to look at. A key stored under a password is one of these when no password was given, or the one given does not open it, and the message names `identity.pem`. |
| `TransportError` | No whole answer arrived: nothing is listening, the socket a `dial` handed back could not be used, closed or never connected, the handshake failed, which a paragraph below explains, or the connection broke or timed out once the request was on its way. After a read, send it again. After a write, the change may have landed, so look before sending it again: read or list what it changed, where the rules allow that, or ask the operator. A create of an entry is sent again by `create_entry` itself, and is `CreateUncertain` once it may have landed. |
| `CreateUncertain` | From `create_entry`: a try of the create may have reached the gate and its answer was lost, and the repeats `retry_create_timeout` allows ran out, or its answer would not read, or was a `500` other than `not saved`, so whether the entry was made is not known. A `TransportError`, carrying `.create_key` and `.uuid` and no value of the entry, with how the last try failed as its `__cause__`. Read the entry by `.uuid` where the rules allow, or call `create_entry` again with `create_key=` that key: the entry is made if no try made it, and `UuidTaken` is an earlier try having made it, as [Write](#write) explains. |
| `UuidTaken` | From `create_entry`, on the first try of a create: the identifier its create key gives is already taken, which is all the gate knows, `409 already created`, and nothing was made. `.uuid` is that identifier. Call again without a key, which makes a new key. Given the key a `CreateUncertain` carried, it is that create's earlier try having made the entry, under `.uuid`. `send` raises the same answer as `RouteRefused`. |
| `ValueError` | A setting or an argument that could not work, refused where it is given and before anything is dialed, stored or spent: a port, a host, a timeout, a retry budget, a response limit, a lifetime, a profile's name, an expiry, an icon, a key password, a create key, a `dial`, an `on_wait` or the verbs `Access.allows` is asked about. The message names it, and never repeats a password. Correct it in the calling program. |
| `AttributeError` | Something this client never read, which is absence and not emptiness: a listed entry's `username`, `password`, `notes`, `protected`, `expires`, `icon`, `icon_name`, `icon_sha256` or `custom()`, a listed group's `notes`, a listed field's `value`, a listed attachment's `content`, or the `etag` of a group or an entry only listed. Read the node first. The `etag` of an answer the gate gave no tag for is this as well, and asking again does not change it: the gate hands a tag to every client holding `read` on the node and to no other, which the message states. A withheld value is never this, so `getattr` with a default and `hasattr` cannot turn one into a default. |
| `KeyError` | A name `entry.fields` or `entry.custom()` does not hold, as from any mapping. `get` answers its default for that, and for nothing else. |
| `TypeError` | A `dial` that handed back something other than a connected stream socket, such as a datagram socket, which is a mistake in the program's own `dial`; what it handed back is closed first, if it can be. A socket it handed back already closed or never connected is a `TransportError`, whose message is that the socket could not be used rather than that a handshake failed, and is closed as well. Also an `on_wait` that handed back a coroutine, a generator, an async generator or another awaitable, which this client never awaits or iterates, in place of the wait it was called for, with the refusal as its `__context__`: a coroutine or a generator that has not started is closed first, and nothing is slept. While a renewal gives the old certificate up, it is `stopped_by` on the `Renewal` instead. |

**A refusal worth waiting out is marked in the answer itself.** `GateUnavailable` and the classes
beneath it are the gate answering `503`, and every `503` it sends carries `Retry-After: 2`. The same
number whichever refusal it is, because how long a lock, an import or a choice between two
authorities lasts is the operator's business rather than the gate's. Nothing waits unless asked to:
with no budget the refusal is raised, and the number is there for a program that decides to come
back on its own. Each is raised before the gate has done anything, which is what makes asking again
safe for the database. On `pair` and `renew` a `GateBusy` can come after the operator approved, when
KeePass was still busy a moment later: then nothing was issued yet, the gate holds the approval for
exactly that request, and `held_until` states until when. Both ask again by themselves until then,
every `Retry-After`, whatever the busy budget states and within the six minutes the gate gives them,
and the approval is written without the dialog. A lock before then lets go of the approval, and
either call meets `DatabaseLocked`. A `GateBusy` with `held_until` that reaches a caller
is one whose moment has passed or is nearer than that pause: asking again puts the dialog in front
of the operator a second time.

**`pair`, `renew` and `revoke_certificate` can meet a store's refusal after the gate accepted the
request.** Each writes into the database, and the gate looks at the plugin's store again as it
writes. If the store came to hold the gate back meanwhile, as while the operator was reading the
dialog, the call raises `StoreLost`, `StoreSplit`, `StoreOutdated` or `StoreStopped` there,
`StoreFrozen` where the store came to have no room for its next write, and `AuthorityUndecided`
where a second authority arrived in the database meanwhile: nothing was issued or written, an
invitation is not spent, and the operator's approval is used up, so once the operator has put the
store right or kept an authority, asking again raises the dialog again. `renew` meets the same
before its dialog and after it. `NotAdmitted` from `renew` is left for a certificate the database no
longer admits, as after its authority was recreated or deleted.

**A node that may not be reached and a node that is not there answer the same way**, so an absent
entry and a forbidden one are not distinguishable from here. That is deliberate: telling them apart
would let a client map a database by asking. **A name a reached entry does not carry is told
apart**, as `NoField` and `NoAttachment`, since a client that reaches the entry learns that the
entry is there in any case, and a client that may read it is shown the names it carries.

**A failed handshake states why, in the TLS library's words**, and the reasons want different things
done. `certificate has expired` is a database that has stayed locked longer than the ninety days the
certificate a locked database answers with lasts: unlocking it in KeePass mends it. The authority
and the certificate an unlocked database answers with are good for a hundred years, as
[`clients.md`](clients.md#expiry) states, so it is not them. Any other `certificate verify failed`
is something other than the gate answering the port, another program serving TLS there: the gate
answers a client only under the authority that client paired with.

`EOF occurred in violation of protocol` is the gate closing the connection before any certificate,
because nothing it serves answers to the name this client sent. The usual causes:

- the database is not open in KeePass, or has not been unlocked since KeePass started: open or
  unlock it;
- two copies of the database are open and the gate cannot tell them apart: close one;
- **the authority this client paired with has been recreated or deleted since**, which takes away
  the key every name this client sends is built from: pair again;
- **while pairing, the gate no longer holds the invitation**: it ran out, was spent or withdrawn,
  was mistyped, or KeePass was restarted since it was made. Ask the operator for another;
- KeePass stayed busy for more than ten seconds with something it does not pause in, such as
  deriving a key or merging, so that the gate could not read which databases are open: ask again
  once KeePass is free.

**A connection reset before any certificate**, `[WinError 10054]` or `[WinError 10053]` on Windows
and `ECONNRESET` elsewhere, can be the gate already serving the 32 connections it takes at once: it
closes the next connection as it arrives rather than queuing it, and the plugin's log has a line
for the refusal. That clears as those connections end, so asking again shortly mends it. It is a
`TransportError` all the same, which no budget waits out.

## Wait out a refusal instead of reporting it

Three budgets, in seconds, one for each refusal this client waits out, and all three are off
unless they are given. Each states how long this client will go on asking again, waiting what the
gate asked for between tries: `retry_busy_timeout` for `GateBusy`, `retry_locked_timeout` for
`DatabaseLocked` and `retry_undecided_timeout` for `AuthorityUndecided`, and on the command line
`--retry-busy-timeout`, `--retry-locked-timeout` and `--retry-undecided-timeout`.

```shell
pykeepassgate status --retry-busy-timeout 30
pykeepassgate pair --name agent-invented --retry-locked-timeout 300
```

```python
client = GateClient.open(retry_busy_timeout=30)

# Or for one call, which overrides what the client was built with: `send`, `get` and `head`
# take the three budgets and `connection_timeout`, and so does every method that reads or
# writes one group or entry with its tag, its fields and attachments included. Every other
# method waits with the client's own, `renew` and `refs.resolve` included. `on_wait` is set
# for the client and has no per-call override.
client.send("POST", "/groups/root/entries", {"Title": "Nightly"}, retry_busy_timeout=120)
client.update_entry(uuid, password=rotated, if_match=tag, retry_locked_timeout=300)
client.attachment(uuid, "backup.tar", connection_timeout=60)
```

Each of these defaults to `api.KEEP`, which stands for the setting the client was built with, so a
function that passes them on can take the same default.

**`send` and `get` hand back the body alone.** A read's tag travels in a header beside the body,
so a group, an entry, a field or an attachment read through them carries no `etag`: a read whose
tag is wanted for a later `if_match` is made with its own method, which takes the three budgets
and `connection_timeout` as `send` does, so no call needs a second client for a budget of its
own. A write is not affected, since the gate puts the tag it leaves in the body.

**The three budgets are separate because the three refusals end differently.** A busy KeePass is
in the middle of something, mostly something of its own that will finish, saving or importing, and
sometimes something only the operator ends: a dialog open on what the write would change, or a
database file changed on disk, which KeePass asks about at the next save. **That last busy is what
a `500 not verified` leaves behind**, where the file is not as KeePass last read or wrote it. Until
the operator saves the database in KeePass and answers what it asks, every write to that database is
`GateBusy`, from whichever client, a write that would otherwise have been a `404` or a `409`
included, and no busy budget outlasts that. If the file only could not be read back, the next write
goes through, so a write answered so is looked for before it is sent again. A locked KeePass is
waiting for a person to come back to their desk, and the lock can have arrived on
its own from an idle timeout, a minimize, a Windows lock or a suspend. An undecided database is
waiting for a person to keep one of several authorities, which is rare, and can end with this
client's authority not kept, after which nothing it waits for will come. An agent willing to wait
thirty seconds for the first may want to wait an hour for the second, and not at all for the third.

**Nothing else is retried.** A `404`, a `409`, a `400`, a `500` or a `TransportError` is raised the
moment it arrives: waiting cannot fix any of them, and after two of them a write may have landed,
a `500 not verified` or `internal error` and a `TransportError` once the request was on its way,
so sending it again is a decision for the caller rather than for this client. Nor is any other
`503`: the store's wait on the operator, and nothing on this side knows what ends a word this client
does not know. **`create_entry` is the exception**: it sends a create again under a budget of its
own, `retry_create_timeout`, which waits unless told not to, since its create key makes every try of
it the same create, and left `CreateUncertain` where it may have landed: [Write](#write) has it.

**Pairing repeats the whole exchange, never half of it.** `api.pair` starts again from the hello,
because a `503` on the pairing routes is answered before the invitation is spent, so the invitation
is still good. It never sends the approval request a second time: that message is the one whose own
completion issues a certificate and writes a record, and a client that resent it could not know
whether the first one had already been approved.

**The budget bounds the waiting, not the calling.** `connection_timeout` is a separate number for a
separate thing, and it bounds each wait on the socket rather than a whole attempt: the dial, the
handshake and each read of the answer, each on its own. So a gate that stops answering is given up
on, and one that goes on answering, however slowly, is not: a program that needs a bound on a
whole call puts one around the call. Given for one call, it bounds that call's waits, and the
status route a client asks before its first request waits the client's own, since it waits on
nothing. **A refusal is not always quick either**: a pairing's or a renewal's `503 busy` comes
after the gate waited up to two and a quarter minutes for the screen and for KeePass to put the
dialog up, both together, and a write's after up to fifty seconds for its turn, so a busy budget of
ten seconds can hold a pairing for six attempts of up to two and a quarter minutes each, the first
and five more; the budget counts only the pauses between them, two seconds each. A create's
`retry_create_timeout` alone is read off a clock, as [Write](#write) explains. **A renewal gives
each of its exchanges the whole budget**: the renewal itself, giving the old certificate up, and any
check of a certificate an earlier renewal left.

**A program can be told of each wait, and end it there.** `on_wait`, given to `GateClient.open` or
to `api.pair`, is called before every wait the client makes on a refusal, as `on_wait(error,
delay)`. `error` is the refusal, a `GateBusy`, a `DatabaseLocked` or an `AuthorityUndecided`: raised
by a `503`, or, for a `DatabaseLocked`, read before anything is sent off the certificate only a
locked database answers the handshake with. Before `create_entry` sends a create again, it is the
`CreateUncertain` the call would end with, which has no `retry_after` and no `error`, with whatever
ended the try as its `__cause__`. `delay` is the seconds about to be waited. Given to `open`, it
covers every request made through the client it opens: every method, the status route asked before
the first request, a renewal's waits on an approval the gate holds, and the revocation of the
certificate a renewal replaced. Given to `pair`, it covers every exchange started again and every
wait on an approval the gate holds, which is made with no budget given, so a program that gave none
still hears of it. A refusal no budget waits out is raised without a call, so each call is a wait
about to happen. **The callback may make no request on the client it was given to**, which would
call it again before anything is slept, and it should return promptly: the time it takes counts
toward no budget but a create's deadline, which is read off a clock, and an approval the gate holds
can run out while it runs. The callback's return value is not used and changes nothing, unless it is
a coroutine, a generator, an async generator or another awaitable, which is refused below. **An
exception it raises ends the waiting**: nothing is slept, nothing more is asked, and the exception
reaches the caller as it was raised, but for the one case below where a renewal has renewed already.
An exception the callback raises directly has the refusal as its `__context__`, unless it is the
refusal itself; an exception raised inside an `except` of the callback's own has the exception that
`except` caught instead, with the refusal further down the chain. The refusal raised again keeps the
traceback it came with, without the callback's frame or the frames between the callback and the
wait, since each of them holds the refusal and would otherwise stay alive with it until Python's
cyclic garbage collector ran, and the client with them. A traceback the callback gives it, as
`error.with_traceback(tb)` does, is not kept either: the refusal reaches the caller with the
traceback it came with. **Inside a create that may have reached the gate**, what the callback raises
ends the call as well, in a try's own waits too, and is never taken for a failure of the gate's and
sent again, and the `CreateUncertain` the call would end with is in its chain all the same: the
refusal the callback was handed, where that is the `CreateUncertain`, and otherwise in the refusal's
place, with the refusal as its `__cause__`. A callback that raises the refusal it was handed ends
such a call with that `CreateUncertain`. Only an `Exception` is treated so, and Ctrl+C and
`sys.exit` go through as they are. A pairing ended that way keeps nothing and leaves the invitation
good, and a renewal ended while an approval is held leaves the identity as it was. Neither loses the
approval: the gate keeps it until `held_until` or until KeePass locks, and the same request asked
again before then is written without the dialog. **A renewal is not ended by an `Exception` raised
while the certificate it replaced is given up**, since it has renewed already: what the callback
raised there, or the `TypeError` below, stops only giving it up, and `renew` returns the `Renewal`
with it as `stopped_by`, the refusal it was called for as `unrevoked`, the client the new identity
and the old identity kept at `<dir>.retired` for the next renewal to give up first. Only an
`Exception` is carried that way, and a `KeyboardInterrupt` or a `SystemExit` leaves `renew` as it
came. That next renewal, ended while it presents the identity kept there, stops before anything is
asked for it, with what the callback raised or with that `TypeError`, and leaves that identity where
it was. `None`, the default, calls nothing, and every wait is made as it was without it.

```python
import sys
import time

from pykeepassgate.api import CreateUncertain, GateClient, GateUnavailable


class GaveUp(Exception):
    """This program's own, which it turns into an exit code of its own."""


deadline = time.monotonic() + 600
told: set[str] = set()


def waiting(error: GateUnavailable | CreateUncertain, delay: float) -> None:
    if isinstance(error, CreateUncertain):
        what = "the answer to a create was lost"
    else:
        what = f"the gate answered {error.error}"
    if time.monotonic() + delay > deadline:
        raise GaveUp(f"{what}, and waiting again would pass ten minutes")
    if what not in told:
        print(f"{what}, waiting", file=sys.stderr)
        told.add(what)


client = GateClient.open(retry_busy_timeout=3600, retry_locked_timeout=3600, on_wait=waiting)
try:
    entry = client.entry(uuid)
except GaveUp as stopped:
    print(stopped, file=sys.stderr)
    sys.exit(75)
```

The deadline here is read off the clock, so the attempts' own time counts toward it, which no
`503` budget does. It is looked at only before a wait, so an attempt already under way runs to its
end.
The command line takes no such callback and prints nothing while it waits, so what it writes on
standard error stays the one sentence of a refusal.

**A setting that cannot work is refused where it is given**, with a `ValueError` naming it, before
anything is dialed or stored: a budget that is neither `None` nor a finite number of seconds from
zero, a `connection_timeout` that is not a number of seconds above zero and at most 2147483, close
to 25 days, and a port outside 1 to 65535. The command line refuses the same settings as wrong
arguments, exit 2. A budget of NaN, for example, would never run out, and the client would ask again
for as long as the gate refused. A `key_password` that is empty or is neither text, bytes nor a
callable is refused the same way, by a message that does not repeat it, and so is a password longer
than 1023 bytes, text counted as UTF-8, which is the most a key can be stored and opened under, or
text UTF-8 cannot encode. An `on_wait` that cannot be called is refused the same way, where it is
given rather than at the first wait, which can come minutes later, and so is a coroutine function, a
generator function, an async generator function, or an object with any of those as its `__call__`:
the client calls it and never awaits or iterates what it hands back, so its body would never run. A
callable that hands back a coroutine, a generator, an async generator or another awaitable all the
same, such as a lambda calling a coroutine function, is found out only when it is called, and is a
`TypeError` in place of that wait, with the refusal as its `__context__` and nothing slept.

## Read a larger answer

A read takes at most 4096 kilobytes of its answer, `api.MAX_RESPONSE_KILOBYTES`, so that nothing
answering the socket can make the client hold as much memory as it likes. A kilobyte here is
1024 bytes, so the default is 4 MiB. An answer over the limit fails whole with `ProtocolError`,
whose message names the setting below; nothing is cut short, because a listing missing its tail
would read as a complete listing. It is not a `TransportError`: the connection worked, and
asking again reads the same answer to the same limit.

The plugin serves a listing of groups or of entries whole ([`../API.md`](../API.md) §407), so
that listing grows with the database, and a very large database can outgrow the default. So can
an entry, and the listing of its fields with it, and so can an attachment: the plugin hands out
an entry and an attachment of any size ([`../API.md`](../API.md) §412). An attachment arrives as
base64, four thirds of its size, so the default takes an attachment of a little under 3 MiB and a
limit of 65536 takes an attachment of a little under 48 MiB.

**Raise it for the read that needs it.** `max_response_kilobytes` is taken by every read whose
answer grows with what the database holds: `groups`, `subgroups`, `group`, `entries`, `entry`,
`fields`, `field`, `attachments` and `attachment`, by `get` and `send`, and by `refs.resolve` and
`refs.resolve_entry` for the entries a reference leads to. It holds for that call alone, so a
program that knows which attachment is large raises the limit there and leaves every other read
at a limit that suits it:

```python
backup = client.attachment(uuid, "backup.tar", max_response_kilobytes=65536)
entry = client.entry(uuid, max_response_kilobytes=16384)
```

**Or set the limit on the client**, for every read that is given none of its own:

```python
client = GateClient.open(max_response_kilobytes=16384)
```

**On the command line the option sets the client's own for that invocation**, on the commands
that make such a read: `groups`, `group`, `entries`, `show`, `fields`, `field`, `attachments` and
`fetch`.

```shell
pykeepassgate groups --max-response-kilobytes 16384
pykeepassgate fetch <uuid> big.iso --to ./big.iso --max-response-kilobytes 65536
```

**Everything else is outside the setting.** A pairing, a renewal, the status, the identity, what
a client may do at a group or an entry, a `head`, and the answer to a write or to a revocation,
each asked through its own method, have a bounded shape, so each is read under a limit of its
own, `api.BOUNDED_RESPONSE_KILOBYTES`, which is 4096 kilobytes whatever the client was given. A
limit lowered to hold the reads down therefore cannot stop a client pairing or renewing, whose
answers carry a certificate and its key, and `api.pair` and the commands that make no such read
take no limit at all. An answer over that limit is a `ProtocolError` too, and its message names
no setting, since none raises it. **Whatever is asked through `get` or `send` is under the
setting**, the call's or the client's, a write and a route about the gate included, since
neither can know what a route answers with.

A refusal is read under whichever limit its request had, and the smallest of them is enough:
the largest refusal the gate sends was measured at 270 bytes on the wire, and the plugin's
tests hold the largest refusal of each kind to a kilobyte ([`../FINDINGS.md`](../FINDINGS.md)
section 16).

**A limit is a whole number of kilobytes, 1 or more**, and anything else is refused with
`ValueError` before anything is dialed, given to `GateClient`, to `GateClient.open` or to one
read. The command line refuses the same as a wrong argument, exit 2.

## Test a program against a stand-in gate

`pykeepassgate.testing` is a scripted TLS stand-in for the gate, for testing a program built on this
client without a KeePass: a certificate authority, a host certificate under it, and a TLS 1.3 server
on loopback that answers one request per connection and then closes, as the plugin does. **It
answers whatever the test tells it to answer, and it is not a model of the rules.** It knows nothing
of grants, of what a database holds or of how a pairing is approved, so a program tested against it
has been tested against its own script and against nothing else. It is good for what a script can
state: that the program sends what it means to, and does the right thing with each answer and with
each refusal this client raises.

```python
from cryptography.x509.oid import ExtendedKeyUsageOID

from pykeepassgate import api
from pykeepassgate.testing import Authority, FakeGate, written

authority = Authority(directory)            # writes authority.pem into it
host = authority.issue("host", ExtendedKeyUsageOID.SERVER_AUTH, "host.pem")
authority.issue("agent-invented", ExtendedKeyUsageOID.CLIENT_AUTH, "identity.pem")
(directory / "gate.key").write_bytes(bytes(32))

with FakeGate(host, authority.pem) as gate:
    gate.handler = lambda path, body, client: (503, '{"error":"busy"}')
    client_key = "3a" * 32                  # which create_entry makes an identifier from
    credentials = api.Credentials(directory, gate.port, "CN=agent-invented", "", (), "", client_key)
    client = api.GateClient(credentials)
    ...     # whatever the program does, which here meets `GateBusy`
```

**One route the stand-in answers itself**: `GET /gate/status`, which the client asks before its
first request to compare the gate's version with its own. It answers with `gate.version`, this
client's own version unless a test sets another, so a script need not answer for it, and a test of
what a program does with a gate the client refuses sets a version the client does not work with,
which meets `IncompatibleGate`. With `gate.version = None` the route goes to the handler like any
other, for a test that scripts what the status route answers. The answers the stand-in gives by
itself are not in `gate.requests`.

A handler is called with the path, the body as text, and the client certificate as DER, or `None`
when none was offered, and answers with the status and the body. `gate.method()`, asked from inside
it, is the request's method, so one path can be answered differently for `GET` and `DELETE`:

```python
def entry(path: str, body: str, client: bytes | None) -> tuple[int, str]:
    if gate.method() == "DELETE":
        return 200, '{"ok":true}'
    return 200, '{"uuid":"..."}'
```

The path arrives as it was sent, with its query, which is how a script tells a listing of
entries asked for without the expired entries, `/entries?includeExpired=false`, from the
listing asked for with them, `/entries`.

`gate.if_match()` is the request's `If-Match`, as its value arrived, or `None`. `gate.tag(etag)`
puts an `ETag` on the read being answered, as the plugin tags a read, and `written(etag)` is the
answer to a write that landed, with the tag it left in the body as `etag`, which is where the plugin
puts a write's. Each takes any entity tag, visible ASCII between two quotes and no quote inside,
though the plugin's own are 32 hex digits, and refuses anything else with `ValueError`. So a test
can play an entry that changes under a program holding its tag. The handler decides which tag
matches and whether the program is one the plugin would hand a tag to at all, since this gate holds
no node and no rule: a test of one it would not answers without `tag` and answers every `If-Match`
with `412`.

```python
def entry(path: str, body: str, client: bytes | None) -> tuple[int, str]:
    if gate.method() == "PUT":
        if gate.if_match() != '"read"':
            return 412, '{"error":"precondition failed"}'
        return written('"next"')
    gate.tag('"read"')
    return 200, ENTRY  # an entry's read, as the plugin answers one
```

`gate.requests` and `gate.names` record what arrived, and `retry_after`, `declare`, `truncate` and
`linger` make the answers a gate in trouble gives. `held(until)` is the answer the plugin gives a
pairing or a renewal whose approval it holds until a moment, `503 busy` with `heldUntil`, for a
handler to return while a test watches `pair` or `renew` ask again. `renew` asks only where the
directory holds a `client.json` as well, and one holding `{}` is enough here. The answer to
`whoami` is
`identified(subject, admission_key, expires, profiles=(), removed_profiles=(), *, client_key)`:
`client_key` is a required keyword, since no admission key stands for it, and `removed_profiles` are
the names its record holds that the database does not name. `granted(grants, sealed=...)` is its
answer to what the client may do at a group or an entry, from the masks by profile, and not sealed
unless `sealed=True`, so a test can play a group that lets other profiles in under a program that
refuses such a group. `no_field()` and `no_attachment()` are its `404` to a route naming a field or
an attachment that an entry reached does not hold, which this client raises as `NoField` and
`NoAttachment`, where a gate nobody scripted answers every path `404 no such route`, as the plugin
answers an entry that is not there. `no_icon()` is its `409` to a write choosing a custom icon the
database does not hold, which is `NoIcon`, and `written(icon_name_stored=...)` has the
`iconNameStored` that the answer to a picture with a name always has. `already_created()` is its
`409 already created` to a create whose key gives an identifier already taken, which this client
raises as `UuidTaken` on a create's first try.
**And it loses answers when told to**: `gate.lose_answers` is how many answers to throw away once
the handler has answered, closing the connection with nothing written, which a client meets as a
connection that broke once its request was sent, and which a create is sent again for. A script
answers the try after with `already_created()`, and the call returns the identifier, or loses
every answer, which the repeats wait out as they would against the plugin until `CreateUncertain`,
and `retry_create_timeout=0` makes `CreateUncertain` of the first lost answer.
**It frames an answer as the plugin does**: a `GET` answered `200` goes out in chunks wherever
the plugin writes the answer as it is sent, which is every listing and a read of an entry, of a
single field or of an attachment, whatever query the path carries, and every other answer under
a `Content-Length`, which `declare` puts back on any answer.
**Its answers carry the head the plugin's do**:
the reason phrase, `Content-Type: application/json; charset=utf-8`, `Cache-Control: no-store`,
`X-Content-Type-Options: nosniff`, and on a `503` `Retry-After: 2`, which `retry_after` changes,
or takes away when it is `None`, and `KPG-Unavailable` naming the body's word, and an `ETag`
wherever `tag` put one. The one header it cannot
give is the `Allow` the plugin puts on a `405`. **And it refuses what the plugin refuses before any
route sees it**, with the plugin's status and reason, and the handler is never asked: a head over
8 KiB is `431`, a target over 2048 characters `414`, a target that is no path the plugin
accepts, a `..` segment or a character RFC 3986 escapes, `400`, a version other than HTTP/1.1
`505`, a request without a `Host`, a header sent twice or a header value holding a control
character `400`, and a body over 1 MiB `413`, among others, and a refused `HEAD` has no content.
`Expect` is not modeled, since this client never sends it.
So a name of `..`, or an attachment whose encoding is over the body's limit, is refused here as
the gate refuses it.
A handler that raises, `tag` or `written` refusing what is no entity tag among the causes, is
answered `500 internal error`, as the plugin
answers a defect of its own, and what it raised is kept in `gate.failures`. To a create, that
`500` is a write that may have landed, which `create_entry` raises as `CreateUncertain`, so a
program under test that meets `CreateUncertain` where its script failed has the script's own
failure in `gate.failures`, an assertion comparing a create's body whole that meets
`createKey` among them. It imports no test framework, and the client's own tests build it
through fixtures of their own.

**It waits a minute on a peer that sends nothing**, `gate.quiet`, in seconds, before the thread
answering it gives up and closes the connection. A peer stalled with the test's process is no peer
gone quiet: the stand-in answers from threads of that process, so a stall on a loaded machine holds
back the program and the stand-in together, and a minute rides it out while staying under the
client's default `connection_timeout`, so a client left waiting reads the closed connection first.
A test of what a program does when the gate goes quiet sets a short `quiet` of its own, such as
`gate.quiet = 0.5`.

**One refusal it makes on its own, and differently from the plugin.** A client certificate that is
offered is verified in the handshake, its chain and its dates, because `ssl` cannot ask for one
without: an expired, not yet valid or foreign one ends the handshake, and the client raises
`TransportError`, where the plugin completes the handshake and answers `401`, which the client
raises as `NotAdmitted`. To test what a program does with `NotAdmitted`, script the `401` with a
current certificate.

## Limits of the client

**It does not open a `.kdbx`.** There is no file and no master password on this side, by design. For
a program that expects a `pykeepass` object, the `spikes/pykeepass-compatibility` branch measures
exactly how far the two can be reconciled: 65 of the 122 public members of `PyKeePass`, `Entry`,
`Group` and `Attachment` are servable over the routes the gate already has, 24 of the 56 on
`PyKeePass` itself, and the object itself is not one of them.

**It has no `save`.** The gate writes when told to, and there is no local copy to flush. A
method that looked like `pykeepass`'s and did something else would be worse than no method.
