# Changelog

<!-- What Python calls what an `on_wait` must not hand back, named the way Python names it. -->
<!-- cspell:ignore awaitable coroutine -->

What each version of KeePassGate changes. The plugin, PyKeePassGate and the routing document carry
one version and move together. Which number a change moves is the API's contract, [`API.md`](API.md)
§411, and what each kind of release publishes is [`CONVENTIONS.md`](CONVENTIONS.md#versions).

Newest first. A version is written here before it is released, under its own heading, and says
**unreleased** until it is. A patch releases only what it fixes, so its heading names the halves
it releases, as `0.1.1, the plugin and the client, unreleased` would, and a minor version names
none, since it releases both.

## 0.6.0, unreleased

### Upgrading from 0.5

Install the plugin first, on every machine that serves the database. A 0.5 PyKeePassGate goes on
working with it, and a 0.6 PyKeePassGate refuses a 0.5 gate, `API.md` §411.

### Breaking for programs and client authors

- **The answer to reading an entry gains three members**, `icon`, `iconName` and `iconSha256`. The
  0.5 routing document declared `Entry` with `additionalProperties: false`, so a program that holds
  the answer to that schema refuses the 0.6 answer.
- **Every entry's `ETag` changes once with the update**, because the icon is part of it now. A
  program that kept a tag from before is answered `412` and reads the entry again.
- **PyKeePassGate raises `ProtocolError` for an entry read without the three members**, so a
  program's own `FakeGate` script that answers a read entry has to carry them.
- **Two entries that differ in their icon alone are no longer equal** in PyKeePassGate, since a read
  `Entry` holds the icon.
- **`pykeepassgate show` prints the icon**, in one to three lines, and `show -o json` has the three
  members.

### Added

- **Icons of entries.** `createEntry` and `updateEntry` take one of KeePass's built-in icons, a
  picture, or a custom icon the database holds, by its identifier or its name. `readEntry` answers
  the icon, its name and the SHA-256 of its picture. No right is added: `create`, `update` and `read`
  cover it. An icon that is not there, and a name several icons have, is `409 no icon`.
- **The picture of an icon is a PNG or an ICO such as a favicon**, of at most 512 KiB and 1024 by
  1024 pixels. It is stored as a PNG of at most 128 by 128 pixels, and a PNG within that size and 64
  KiB as it came, less a color profile, EXIF data and all else but the picture and short facts about
  it. Of a favicon that holds several sizes, the picture closest to 32 pixels is taken.
- **The name of a picture is stored only in a KDBX 4.1 database**, since a named icon would take a
  KDBX 4.0 file to 4.1. `iconNameStored` in the answer tells whether it was. `DESIGN.md` §148.
- **PyKeePassGate** takes `icon`, `icon_name` and `icon_picture` in `create_entry` and
  `update_entry`, and a read `Entry` has `icon`, `icon_name` and `icon_sha256`. `on_icon_name` is
  told whether a name was stored, and `409 no icon` is raised as `NoIcon`. The command line has
  `--icon`, `--icon-name` and `--icon-picture`.

### Changed

- **Messages of the plugin are reworded**, on the KPG tab, in its dialogs, in the window under Tools
  and in the plugin's log. "The gate is not listening. The log says why." is now "The gate is not
  listening. The log has the reason.", for example. The rewording adds and removes no message and
  changes no answer of the API. A script that searches the log for a sentence of an earlier release
  has to be compared with the new text.
- **Help texts and error messages of PyKeePassGate are reworded** in the same way. The rewording
  changes no class of an exception, no attribute and no exit code.

### Fixed

- **Nothing is written to a database while KeePass may still take back what it added there**, and a
  write or a pairing answers `503 busy` until the dialog closes: **Edit Entries**, **Add Group** and
  the **Entropy Collection** window that Generate Password opens, the last for every open database.
  A save in between wrote an icon of KeePass's own, which turned a KDBX 4.0 file into KDBX 4.1, an
  empty "New Group" or an entry without its password, and each stayed where the database was closed
  without another save. `DESIGN.md` §124.

## 0.5.0, 2026-12-28

### Upgrading from 0.4

1. **Install the 0.5 plugin first**, on every machine that serves the database. A client paired
   before goes on working with it, and a 0.5 PyKeePassGate refuses a 0.4 gate, `API.md` §411.
2. **Then move each program to PyKeePassGate 0.5.** Nothing stored needs changing by hand. A client
   that a 0.4 PyKeePassGate paired at a 0.5 gate stores a client key its record does not carry, and
   has to renew or pair again under 0.5.

### Breaking for programs and client authors

- **The answer to what a client may do at a group or an entry gains a member**, `sealed`, beside
  `grants`. The 0.4 routing document declared `Access` with `additionalProperties: false`, so a
  program that holds the answer to that schema refuses the 0.5 answer.
- **`Access.of`, `group_access()` and `entry_access()` raise `ProtocolError` for an answer
  without `sealed`**, so a program's own `FakeGate` script that answers `{"grants": ...}` alone
  now fails. `testing.granted` answers as the plugin does.
- **`Access` equality and hash include `sealed`, and so does its printed form**: two answers
  with the same masks and a different seal are not equal, and the printed form ends with
  `sealed=True` or `sealed=False`.
- **`pykeepassgate access` prints a last line**, `sealed` or `not sealed`, after the masks, so a
  script that reads every plain line as a mask and a profile meets a line that is neither.
- **`Renewal` gains `stopped_by`**, last and `None` by default, so a `Renewal` a program builds
  with three arguments still works, but its printed form now ends with `stopped_by=None`, and two
  renewals that differ only there are not equal.
- **A pairing makes a client key that is never an admission key.** Up to 0.4 the client key was
  the admission key of the certificate the client paired with, so the two were equal until the
  client's first renewal, and code that took one key for the other worked until then.
  `GET /gate/whoami` answers the client key as `clientKey`, and the audit file names it under
  `clientKey` from the pairing's own line on. A record a 0.4 gate wrote keeps the key it was
  written with, and so does the identity a 0.4 client stored at a 0.4 gate, so a client paired
  before this release is still named by its first certificate's admission key and needs nothing
  done. In `pykeepassgate.testing`, `identified` takes `client_key` as a required keyword, since no
  admission key stands for it any more.
- **The pairing and renewal answers carry the client key, and PyKeePassGate stores it rather than
  computing it.** Both answers gain a required `clientKey`, the key the admission record carries,
  read from the record written: at a renewal, the key copied from the record that asked, which the
  client holds once the renewal has landed. The 0.4 routing document declared both answers with
  `additionalProperties: false`, so a program that holds an answer to that schema refuses the 0.5
  answer. PyKeePassGate stores the key it is handed as it came, and refuses an answer without a
  well formed key with `ProtocolError`, as it refuses an answer missing its identity. `save` and
  `Prepared.save` no longer take `client_key`, since the bundle carries it. A program's own
  `FakeGate` script that answers `/pair/request` or `/gate/renew` now carries `clientKey` as well,
  64 lowercase hex characters.
- **A renewal refuses an identity beside the identity in place under another authority**: an
  identity in `<dir>.renewing` or `<dir>.retired` trusting an authority other than the authority
  the identity in place trusts, compared as the certificates each `authority.pem` holds, stops the
  renewal with `StorageError`, with nothing asked and nothing there touched, whatever key it
  carries, while an `authority.pem` gone or holding no certificate that reads tells nothing either
  way.
- **`Credentials.expired`, `Credentials.expired_by` and `Credentials.expiry` are gone.** They judged
  the certificate's expiry by the `expires` that `client.json` stores, which a crash or a power loss
  while a renewal writes the four files over can leave beside the new certificate, so that they
  called a certificate the gate admits expired, and nothing in PyKeePassGate read them any more.
  Every request and `pykeepassgate identity` judge by the certificate in `identity.pem`, and a
  program reads that expiry the same way, with `cryptography`:
  `x509.load_pem_x509_certificate(credentials.identity.read_bytes()).not_valid_after_utc` reads the
  certificate and leaves the key after it alone, so an encrypted key needs no password.
  `GateClient.identity()` asks the gate instead, and its `expires` is when the gate stops admitting
  the certificate. `Credentials.expires`, the moment `client.json` stores, as text, stays.
- **A 0.4 client stores a key its record does not carry when it pairs with this gate**, and has to
  renew or pair again under 0.5, either of which stores the right key. It takes this gate for a gate
  it works with, by the comparison `API.md` §411 sets out, ignores `clientKey` and makes its own
  key, the admission key of the certificate it pairs with. Its `identity` then prints a key that
  `whoami`, the Clients page and the audit file do not. PyKeePassGate 0.5 refuses a 0.4 gate, at the
  pairing's hello and before a paired client's first request, so it never stores a key a 0.4 gate
  made.
- **`pykeepassgate pair` prints the client key**, as `client key` on the line above
  `admission key`, the two values lined up, so the person running the client can read out the key
  the audit file names the client by.
- **A field or an attachment the entry does not carry is `404 no field` or `404 no attachment`**
  on the routes naming the part, where it was `404 no such route`, the answer an entry that is not
  there gets. The new word is answered once the rules let the caller reach the entry for the
  operation; an entry that is not there, or that the caller may not reach, is still
  `no such route`. On those routes a name beginning `KPG.` is `no field`, and so is a protected
  value the caller may not write or strip, which was `no such route` as well. A `head` still answers
  the status alone, and a create's refusals by the rules are unchanged.
- **A name beginning `KPG.` sent to `createField` is `400 malformed`**, where it was
  `404 no such route`, which told a program that had reached the entry that the entry was not
  there. It is now the answer `createEntry` gives such a name under `fields`, the same word from
  the same check. A program the rules do not let reach the entry is still answered
  `no such route`, whatever the body names.
- **Every create of an entry carries `createKey`**, so a stand-in gate's script that compares a
  create's body whole sees a member it did not expect.
- **A create whose answer is lost is sent again by default**: a program that sent it again itself,
  or that read the `TransportError` as the entry possibly made, sets `retry_create_timeout=None` to
  keep the answer it had.
- **`create_entry` raises `CreateUncertain` for `500 not verified` and `500 internal error`**,
  where it raised `RouteRefused` with `.status` `500`, since the write may have landed, and for a
  `201` that will not read, where it raised `ProtocolError`. `CreateUncertain` is a
  `TransportError`, which `except RouteRefused` and `except ProtocolError` do not catch.
- **A text KeePass would evaluate is refused with `400 placeholder`**, wherever a client writes it:
  a field of an entry or its name, a group's name and notes, the name of an attachment. KeePass
  replaces placeholders such as `{USERNAME}`, references to other entries and environment variables
  as the operator selects, copies, types, opens or prints an entry, whoever wrote them, and some
  placeholders act. So through the operator's own click a client that may change a single entry
  could reach what its rules keep from it, and every release before this stored such a text. A
  reference to another entry or a template is now the operator's to put there, in KeePass, and a
  program that writes back all it read of an entry names only what it changes. Of generated
  passwords of 20 characters about 1 in 650 is refused: generate another, or leave `{` and `%` out
  of what is generated. A password somebody else chose goes into an attachment, or the operator
  enters it in KeePass. [What a program may write](docs/access-control.md#limits-on-a-programs-writes)
  lists what else an honest program is refused, and `openapi.yaml` has the rule, under `UnfitText`.
- **A title, a user name, a password, a URL and the name of a group are one line**, and a line break
  or a tab in any of them is `400 control character`, since KeePass types them as Enter and Tab. A
  program that sends a password with the line break a file or a command ended it with takes that
  off, and a value over several lines, such as a key in PEM, goes into a custom field, the notes or
  an attachment. Those five, and the name of a field or an attachment, hold neither `U+2028` nor
  `U+2029` nor a character that embeds, overrides or isolates a direction, and no text holds
  `U+007F` to `U+009F` or a character of Windows' symbol fonts, `U+F020` to `U+F0FF`, such as a
  bullet copied out of Word.
- **The name of a custom field holds no brace**, as in KeePass's own dialog: `400 malformed`.
- **`refs.SECONDS`, five seconds of processor time, replaces `refs.COMPILES`.** It and
  `refs.CHARACTERS` hold for all strings of an entry together.
- **A reference whose identifier came out of another replacement is refused by the resolver**, and
  so is `{S:KPG.name}`.
- **A `404` to a pairing is `RouteRefused`**, where it was `PairingError`.
- **An option of the command line is given by its whole name**, and no longer by the start of it.
- **`alreadyRefused` in `revoke -o json` is `false` for a certificate that has expired.** The gate
  is not asked about it, and the new member `expired` is `true`.

### Breaking for operators

- **What is stored already is left as it is.** The gate now refuses the texts above where a program
  writes them, and changes none that an earlier release stored. A copy of the database served by an
  earlier release still takes them, and a synchronization brings them along.
- **Auto-type is off for an entry a program makes, and goes off for an entry whose title or URL a
  program changes**, until the operator switches it on again on the **Auto-Type** tab of the entry's
  dialog. KeePass picks the entry it types into a window by the title, so a program that may rename
  an entry and not read its password could have the password typed into a window of its own. A new
  password, user name, note, custom field or attachment leaves the switch alone. An entry a program
  made or renamed under an earlier release still has auto-type on, so look through those once: the
  column **Auto-Type - Enabled** of KeePass's entry list shows it for each entry. `DESIGN.md` §147,
  and `docs/access-control.md` has where the switch and the column are.
- **A client paired from this release on has a client key that differs from its certificate's
  admission key.** The tooltip on its row of the Clients page shows two different keys, where a
  client paired before shows the same key twice until it renews, and the audit file's `clientKey`
  for it differs from the admission key the approval's line names as `issued`. A client paired
  before keeps the key it was paired with.
- **An entry with a field whose name begins `KPG.`, now or in an earlier version of the entry, is
  taken for the plugin's own**: no program reaches the entry, and its KPG tab takes no rule. In 0.4
  a program was served such an entry without the field. `docs/access-control.md` describes how to
  give the entry back to programs.

### New

- **`createEntry` takes custom fields with the entry**, under `fields`, keyed by name, each a
  `value` and an optional `protected` marker, as `createField` takes them, and at most 32 of them:
  `{"Title": "db", "fields": {"api key": {"value": "secret", "protected": "true"}}}`. The entry is
  made with every field or not at all, so a failure no longer leaves an entry missing a field it was
  made for. Each field is held to what `createField` holds its body to and asks what it asks,
  `protected` beside `create` in one rule for a protected value. A name that is one of the five
  standard fields, or that the database cannot tell from one of them or from another name in
  `fields`, is `409`; a name beginning `KPG.` is `400 malformed`. This reverses the rule that a
  request body is flat, for this one member: `API.md` §409.
- **`create_entry` takes custom fields** as `fields`, a mapping of each name to a `NewField`, at
  most 32, which holds the value and whether it is protected as `create_field` takes them, and sends
  them in the request that makes the entry.
- **`pykeepassgate add` takes custom fields** as `--field NAME=VALUE` and `--protected-field`, given
  again for each field, the name ending at the first `=`. `--protected-field` takes either form:
  `NAME=VALUE` takes the value from the command line, which puts it in the process list, and gives
  several protected values in one command; `NAME` alone reads the value as `--password` reads the
  password, asked for at a terminal and read from standard input otherwise. Standard input holds one
  value, so without a terminal only one of `--password` and a `--protected-field NAME` may read it,
  and a second is exit 2 with nothing sent. The two forms mix in one command.
- **A create can be sent again until it is answered, under a `createKey`**: a random value the
  client makes fresh for a single create, sends with every try of it and never uses for another
  create. It is not a name and not something to reuse. The gate makes the entry under an
  identifier derived from the key and the client's client key, which the client computes before
  the first try, and a try that finds that identifier taken is `409 already created` and makes
  nothing. On a try after the first, an earlier try landed; on the first try, the identifier is
  taken and nothing more is known, so the program makes a new random key and creates again. The
  word is not `conflict`, which stays the answer for a name in `fields` that is taken. An entry
  deleted for good keeps its identifier taken only while the database keeps its record of deleted
  nodes, and a key that is used up does not stop a client holding `create` from making the entry
  again under another key. Without a key, a create sent again makes another entry, as before:
  `API.md` §413.
- **`create_entry` sends every create under a create key**, `create_key` or a fresh random key
  made for the call, and **`UuidTaken`** is `409 already created`: the identifier the key gives is
  taken, which is all the gate knows, and a call without a key makes a new key. A `201` returns
  the identifier the gate answered, which from a correct gate is the identifier the key gives.
- **`api.new_create_key()` makes a create key and `client.entry_uuid(key)` gives the identifier**
  the entry is made under, with nothing asked, so a program that has to survive its own crash
  stores both before it creates; `api.entry_uuid` takes the client key as well.
- **`already_created()` in `pykeepassgate.testing`** is the answer a stand-in gate's script gives a
  create whose identifier is taken.
- **`create_entry` sends a create again when its answer is lost.** Once a try may have reached the
  gate, a failure after it sends the same create again under the same key, for
  `retry_create_timeout`, thirty seconds by default, on the client and on the call. It is read off
  a clock from that first failure: no try starts once it has passed and no wait runs past it, so
  the call ends within it and the connection timeouts of a single try. `already created` on a try
  after the first returns the identifier the key gives, so `UuidTaken` is the first try's alone. A
  create nothing could be sent for is `TransportError` as before.
- **`CreateUncertain`, a `TransportError`, is raised when the repeats run out**, and at once for
  an answer that will not read, a `201`'s among them, or a `500` other than `not saved`, after
  which the write may have landed. It carries `create_key` and `uuid` and no value of the entry,
  and `create_entry` called again with that key settles it.
- **`FakeGate.lose_answers`** lets a program's tests script a create whose write lands and whose
  answer is lost, once or every time.
- **`pykeepassgate add` takes `--create-key` and `--retry-create-timeout`**, and exits with 3 when
  the create is left uncertain, writing the create key and the identifier on standard error, as it
  does after `interrupted` for Ctrl+C while the create is being sent. `UuidTaken` is exit 4, with
  the identifier on standard error.
- **What a client may do at a group or an entry is answered with `sealed`** beside the masks:
  `true` where the node's own rules refuse every profile they do not name, which is the KPG tab's
  **Refuse any profile not named here** on that node, the box's third mark and a setting whose
  record is missing or unreadable counted as ticked, and `false` where it is cleared. A program
  given a group can check by it that a grant made above the group reaches no profile the group
  does not name, which its own masks cannot show. It is about that node alone, not a group above
  it, and names no profile.
- **`Access.sealed` holds it in the client**, and `pykeepassgate access` prints it as its last
  line, `sealed` or `not sealed`, and as `sealed` beside `grants` under `-o json`.
  `testing.granted(grants, sealed=...)` is the stand-in gate's answer to the same question. An
  `Access` a program makes for itself is not sealed unless it is given `sealed=True`.
- **PyKeePassGate tells a program of each wait it makes on a refusal, and stops waiting when the
  program raises.** `GateClient.open`, `GateClient` and `api.pair` take `on_wait`, and so does
  `Pairing` for each hello it waits out: a callable called before each wait as
  `on_wait(error, delay)`. `error` is the `GateBusy`, `DatabaseLocked` or `AuthorityUndecided` a
  `503` raised, or the `DatabaseLocked` read before anything is sent off the certificate only a
  locked database answers with, and `delay` is the seconds about to be waited. Before a repeat of
  a create, `error` is the `CreateUncertain` `create_entry` would raise there. That includes the
  waits on an approval the gate holds, which `pair` and `renew` make with no budget given. Given to
  `open`, it covers every request the client makes, the status route asked before the first, a
  renewal and the revocation of the certificate a renewal replaced among them. It should return
  promptly, since the time it takes counts toward no budget but a create's deadline. What it
  returns changes nothing, but for the `TypeError` below. What it raises ends the waiting and
  reaches the caller in place of the wait, with nothing slept and nothing more asked, so a program
  can log once that it is waiting, or turn a deadline of its own into an exit code of its own,
  without turning the budgets off and running the loops itself. Inside a create that may have
  reached the gate, what it raises ends the call as well, in a try's own waits too, with the
  `CreateUncertain` in its chain, so the key and the identifier are never lost.
  What it raises, or the `TypeError` below, while a renewal gives the old
  certificate up stops only that, since the renewal is made by then: `renew` returns the `Renewal`,
  with what was raised as its new `stopped_by`, the refusal it was called for as `unrevoked` and the
  old identity kept at `retired`, and only a `KeyboardInterrupt`, a `SystemExit` or another
  exception that is no `Exception` leaves `renew` as it came. `None`, the default, waits as before.
  An `on_wait` that cannot be called is a `ValueError` where it is given, and so is a coroutine
  function, a generator function, an async generator function or an object with any of those as its
  `__call__`, whose body would never run, and a callable handing back a coroutine, a generator, an
  async generator or another awaitable all the same is a `TypeError` in place of the wait, with the
  refusal as its `__context__`. `api.OnWait` is its type. The command line takes none and prints
  nothing while it waits. `docs/pykeepassgate.md`.
- **The client raises `NoField` and `NoAttachment` for `404 no field` and `404 no attachment`**,
  from the calls naming a field or an attachment. Both are a `RouteRefused` with `status` `404`, so
  a program catching that still catches them, and the command line names the class and exits as it
  does for any refusal. `pykeepassgate.testing` has `no_field()` and `no_attachment()`, the
  plugin's answers, for a handler to return.
- **An identity directory is used by one pairing, renewal, revocation or removal at a time.** A
  second one fails at once with `IdentityInUse`, a `StorageError`, before the gate is asked
  anything. `api.exclusive` holds the directory for a program that does several of them in a row,
  and `forget` inside it takes `held=True`. The lock is a file beside the directory, `<dir>.lock`.
  Pairing and renewing need a parent directory that can be written, and revoking and removing work
  without one.
- **`pair` names the certificate of an identity it replaced**, by its admission key, and as
  `replaced` with `-o json`.
- **`revoke` names an identity a renewal kept**, with the command that gives it up, and tells an
  expired certificate from a refused one. `-o json` answers `kept` and `expired`.
- **`api.KEEP`, `api.Keep` and `api.Given`** are the default of a per-call setting and its types.
- **A private way to report a vulnerability**: [`SECURITY.md`](SECURITY.md) points to GitHub's own
  form for it.

### Changed

- **Every line of the audit is written by a writer of the plugin's own, and no answer waits for the
  file until a thousand lines are waiting for it.** 0.4 appended a request's lines to the file on
  its own connection before the answer went out, and handed to a writer only the lines recorded on
  KeePass's own thread, so every answer waited for the disk, and on slow or unreachable storage for
  every line ahead of it as well. A refused protected value's line, appended where a name the entry
  does not hold appended nothing, also left the two cases `updateField` and `stripField` answer
  alike a fraction of a millisecond apart. Each line still takes its turn on the program's
  connection, and is then handed over and written in the order it was handed over, so an answer can
  reach its program a few milliseconds before its line is in the file, a few tens of milliseconds
  where other programs keep the processors busy, and a crash in between loses the line. The writer
  writes every line waiting at once, up to the thousand, and a line being written counts among the
  thousand until it is in the file, so a file set aside at eight megabytes can be larger by the
  lines of a single write. A write that fails part way
  can leave some of its lines in the file though they are counted as unrecorded, and the next write
  then begins on a line of its own, as does the first write after KeePass starts where the file ends
  partway through a line. Closing KeePass still waits two seconds at most for the lines handed over,
  and a decision made once the plugin has stopped and written what it was given, by a request still
  being answered as KeePass closes, is never recorded, which the plugin's log states once, where 0.4
  appended it if KeePass lived long enough. On storage that has stopped answering, a thousand lines
  wait in memory, and past them a request's line, and its answer with it, waits for room rather than
  being dropped, so storage that stays stalled ends with every connection held: programs are locked
  out rather than their lines lost. Each further connection is refused, even where the plugin's log
  is on the same stalled storage, and the refusal reaches the log's file once that storage answers,
  or a count in its place where too much was logged meanwhile. KeePass itself still waits for
  nothing. A crash while the thousand wait loses them, each about a request already answered, and a
  line still waiting for room as the plugin stops is not recorded either.
- **The audit and the window that asks which store to keep name a store key by its first 16
  characters**, where they had all 64. A line of the audit names it so in `storeKey` and
  `setAside`. An audit file an earlier version wrote can still hold the whole name.
- **Approve on a pairing or renewal dialog is disabled for its first second**, and for a second
  after **Refresh**, and reads **Approve (cooldown...)** for as long. Refusing works from the first
  moment.
- **The dialog of Seal store again is reworded.** It lists each lost entry with its owner and its
  state after sealing.
- **The dialog of Compact store begins with the changes left** in the store, and about how many are
  left after compacting.
- **Choose store and Seal store again are refused while other changes wait for OK**, and a change
  made on the tab is only written into the store it was made over.
- **Over a store a newer version of the plugin wrote into, the KPG tab names updating the plugin
  first.** **Start store again** stays, for staying with the older plugin.
- **The question of Start store again names Choose store as the way back**, and the states in which
  an earlier store cannot be kept again.
- **The list of former recycle bins shows eight rows**, and several bins are released together or not
  at all.
- **The window that asks which store to keep** counts the clients of the stores set aside as well,
  and shows each store's authority and its age whole.
- **The windows that ask which store and which authority to keep open with nothing selected**, and
  Keep can be pressed once a store or an authority is chosen. The first of the list was selected
  before, which could be a store brought in by a merge from outside, or an authority no client uses.
- **The tooltips of the pages and dialogs stay for 32 seconds.**
- **The lists of the KPG tab are easier to use without a mouse.** The Tab key leaves
  them, Enter on them is the dialog's OK, Space on a count opens the Assignments page at what it
  counts, they follow the high contrast colors of Windows, and a screen reader is told more.
- **A database that KeePass is due to lock is answered `503 locked` at once.** Programs that write
  without a pause no longer hold off the lock after global user inactivity, nor the locks that
  Windows asks for. Every save still counts as activity for **Lock workspace after KeePass
  inactivity**.
- **A change is refused with `503 busy` while the XML Replace dialog of KeePass is open** on the
  database, and a change of an entry while the OTP Generator Settings dialog is open.
- **A create is refused where the new entry or group would be beyond the reach of the rule** that
  allows it.
- **A name holding an invisible formatting character is refused** also where Windows does not know
  the character.
- **The answer to a pairing and to a renewal lists the profiles in the order of
  `GET /gate/whoami`.**
- **The routing document declares `Transfer-Encoding` on every read answered in chunks.** The
  answers themselves are framed as before.
- **A request with a length too large for any number is answered `413`**, where it was `400`.
- **The audit names the group or entry whose rules refuse a request**, also where two copies of the
  database changed its rules apart, and `removedProfiles` names every removed profile that would
  have allowed a refused read or listing.
- **The log gives the reason a request was answered `503 busy`**, and names a database opened from a
  URL without the query, the fragment and the credentials of the URL.
- **An answer is read more strictly by PyKeePassGate.** An answer that states neither a
  length nor chunks is refused, but for the answer to a `HEAD`, and so is an answer longer than its
  `Content-Length`, with two of them, or with white space before the colon of a header, and an
  answer without a member the routing document requires.
- **The resolver names the string and the placeholder it refused**, as the value has them.
- **A prompt reports the length of the value it read.** A paste of several lines and an editing key
  are refused at a prompt on Windows.
- **`--help` and `--version` exit with 1 when their output is lost.**
- **The stand-in gate refuses a malformed request with the bytes the plugin answers**, and no longer
  models `Expect`.

### Fixed

- **An entry is no longer hidden from every program because its random identifier begins as the
  plugin's own do.** The plugin told its entries by the first three bytes of the identifier, which
  the identifier of an ordinary entry meets about once in 1.4 million entries, and whoever made a
  file could choose the meeting for an entry of a database the file was merged into. An entry is now
  the plugin's where it sits in the plugin's group or has a field whose name begins `KPG.`, and by
  nothing else.
- **An import with Create new IDs no longer stops the store by chance.** Each of the plugin's
  records it copies gets a random identifier, and an identifier that began as a record's own does,
  about once in 1.4 million copies, had the copy read as damage: the store stopped and asked for a
  seal with nothing damaged. A copy whose content is whole, now or in its history, is passed over
  whatever its identifier.
- **The KPG tab no longer takes a rule the store then leaves out.** On an entry with a field whose
  name begins `KPG.` the tab took presses, and **OK** left them out with "A change was not in a form
  the store takes." The tab now shows that no rule applies there.
- **An open database whose authority does not read no longer holds KeePass up at every
  connection.** Where the parts of the authority's record read but do not fit together, a key that
  is not its certificate's, a host certificate from another authority or a gate key of the wrong
  length, the gate read the whole record again for every connection that named any server at all,
  before comparing the name, with KeePass's thread held: about 6 ms each for a record damaged by
  hand and about 124 ms for a file crafted to the reader's limits, from any program able to reach
  the gate's port, with nothing logged, and the clients of every other open database waited behind
  it. What the record was found to be is now remembered until the record or the store holding it
  changes, or the database is locked, unlocked or closed, so it is read once for each change, as a
  whole authority always was, and is still not served. Every earlier release has the fault.
- **The gate goes on refusing connections past its ceiling, and answering the connections it serves,
  while the plugin's log is on storage that does not answer.** Each line of the log was written in
  place by the thread that logged it, under a lock of the log's, and the log is beside the audit by
  default, so a network share or a disk that stopped answering held every connection on the log as
  well as on the audit, and held the thread accepting connections as it logged the first connection
  refused at the ceiling: every connection after that waited without being accepted, and nothing was
  logged. Every line now goes to Windows's debug output at once and is handed to a writer of the
  log's own, which nothing waits for and which writes every line waiting at once, as the audit's
  writer does, with the same rules for a file set aside and for a write cut short. Past 4096 lines
  waiting, a line is dropped from the file and reaches the debug output alone, and once the file is
  written again, a line in it states how many lines are missing and from when. A line now reaches
  the file a moment after it is logged rather than before the thread that logged it goes on, so a
  crash, another plugin's included, loses the lines still waiting, and closing KeePass still waits
  two seconds at most for them. Every earlier release has the fault.
- **A renewal whose identity's own directory will not flush after its four files leaves the new
  identity in place**, on POSIX. Each file is flushed as it is written, over a name that was there
  already, so only the directory's own flush failed, and 0.4 wrote the old identity back over a
  renewal the gate had already recorded, leaving the new identity in `<dir>.renewing` to be
  finished by hand.
- **A renewed certificate that cannot be stored is a `StorageError` naming it**, by its admission
  key, which the tooltip of its row on the Clients page shows, as a certificate the gate admits and
  nothing here holds the key to, where 0.4 raised the error of the write alone.
- **A renewal stopped part way through writing the new identity over the old is still there to
  finish.** 0.4 took the identity staged in `<dir>.renewing` for a copy of the identity in place
  whenever the live directory presented the same certificate, which a renewal stopped after
  `identity.pem` leaves beside the `client.json` it renewed from, and removed it, so the only whole
  copy of the renewed identity was gone.
- **A copy a renewal could not take away whole is no longer read as an identity.** Once the new
  identity is in place, a renewal takes the copy in `<dir>.renewing` away, and `forget` took
  `client.json` last and stopped at the first file that would not go. A file there that another
  program held open, an antivirus scanner on Windows among them, so left `client.json` beside part
  of the files it describes, which the next renewal took for a renewed identity the gate admits,
  refusing to start with steps that do not apply, among them giving up the identity in place, while
  `revoke --directory` on it could not open it. Or it left the whole of an identity, a renewed
  identity given up with `revoke --directory` among them, which the next renewal advised putting in
  place. `forget` now takes `identity.pem` first and `client.json` next, and goes on past a file
  that will not go, so that a crash between two of them leaves no certificate, and a file held alone
  holds none either, which a renewal writes over, but for an `identity.pem` held alone. A renewal
  forgets such a file where it holds the certificate this client presents, and otherwise names it,
  in `<dir>.renewing` or `<dir>.retired`, as a certificate nothing can present, since nothing tells
  it from the only key of a certificate the gate admits: where it was given up already, removing
  that directory once the file is let go is all there is to do. A name that is a file rather than a
  directory holds none of the four, and `forget` no longer refuses it on Linux as files that would
  not go, which Windows never did. Every earlier release has the fault.
- **A renewal copies out only the identity this client presents.** A renewal copied whatever the
  identity's own directory held into `<dir>.retired`, as the identity it renewed from, and gave
  that certificate up, and it told a copy of this client's own certificate from another by the
  certificate the directory held at that moment. Where pairing again or a renewal in another
  program had changed the identity in between, or its `identity.pem` was gone, cut short or would
  not read, a renewal could give up a certificate this client never presented, after writing over
  its only key, or present a copy of this client's own certificate to give it up, which revoked
  this client. A renewal now reads the certificate this client presents once, as the client is
  built and again as it becomes the new identity, and refuses to start, with nothing asked, where
  the identity's own directory no longer holds that certificate with the whole of its key, naming
  the directory to open again. Every earlier release has the fault.
- **A renewal asks the gate before it calls a renewed identity admitted.** A renewed identity left
  in `<dir>.renewing` stopped every renewal as an identity the gate admits, with nothing asked, so a
  renewed identity given up since, by `revoke --directory`, by the operator or by a renewal
  elsewhere, or a renewed identity whose certificate had expired, stopped them for good. A renewal
  now presents it at `GET /gate/whoami` first: where the gate admits it, the renewal still refuses
  to start, stating how to finish, and where the gate refuses it, the renewal keeps it and refuses
  to start until `pykeepassgate revoke --directory` removes it, since an older copy of the database
  refuses the only identity the right copy admits. The renewal forgets it and goes on where its
  certificate has expired by this machine's clock, but only once the gate admits the certificate
  this client presents, since a clock running ahead of the gate's makes a certificate the gate
  admits look expired, and where the gate does not, `NotAdmitted` names the renewed identity, with
  nothing touched. Every earlier release has the fault.
- **A renewal gives up the certificate it kept only once the gate admits this client.** A later
  renewal gave up the certificate kept in `<dir>.retired` before it asked anything about the
  certificate this client presents, so where the gate refused that certificate, the kept identity,
  which could then be the identity of this client the gate admits, was revoked, and the renewal
  stopped at the refusal all the same. It now asks `GET /gate/whoami` first, and where the gate
  refuses this client, raises `NotAdmitted` naming `pykeepassgate whoami --directory` on the kept
  identity, with nothing given up. A kept certificate that has expired by this machine's clock is
  forgotten only once the gate admits this client too, where a clock running ahead of the gate's
  forgot it unasked. Where giving it up does not happen, the refusal no longer states that the gate
  still admits it, since a revocation answered `not verified` is refused already. What an `on_wait`
  raises while any of these questions waits, about a renewed identity, about this client or while
  the kept certificate is given up, is raised as it came, a `NotAdmitted` among it, and never read
  as the gate's answer. Every earlier release has the fault.
- **A renewed certificate nothing can present is named rather than written over.** A crash or a
  power loss while a renewal stores the new identity in `<dir>.renewing`, once its certificate and
  key are written and before `client.json` is, leaves the only key of a certificate the gate admits
  beside a `client.json` that does not load. The next renewal took that for no identity and wrote
  over it, leaving the certificate admitted with nothing to name it, and wrote over a certificate in
  `<dir>.retired` beside a `client.json` that does not load the same way. A crash while the key is
  written leaves the certificate beside part of its key, which the next renewal wrote over the same
  way. Where a certificate in either directory reads and nothing can present it, the renewal now
  refuses to start with nothing asked, naming it by its admission key for the operator to take away
  alone, until it expires, and removing that directory lets the renewal go on, while a key under a
  password PyKeePassGate is not given, or that does not open it, is refused as that. This reverses
  taking the new identity for held in memory alone until all four of its files were written: it is
  held in memory alone until its certificate is. Every earlier release has the fault.
- **A file beside the identity that will not be read stops a renewal.** A file in `<dir>.renewing`
  or `<dir>.retired` that will not be read at that moment, held open by another program, now stops
  the renewal with nothing asked: a `client.json` that would not read was taken for no identity,
  and written over by a renewal that could open it, which could destroy the only key of a
  certificate the gate admits. Every earlier release has the fault.
- **A kept certificate that cannot be presented no longer sends the operator to revoke the
  client.** Where the copy of the old identity in `<dir>.retired` could not be presented to give
  it up, the renewal refused to start, with steps that had the operator revoke it on the Clients
  page, where Revoke and the X revoke the client with every certificate it holds, the identity in
  place among them. It now names that certificate by its admission key, which the tooltip of its
  row shows, and **Take certificate away** in the menu of its row, which takes that certificate
  away alone. 0.4.0 and 0.3.0 have the fault.
- **Where no copy of the identity a renewal renewed from is kept, finishing it gives that
  certificate up first.** A renewal that stopped before it kept the copy in `<dir>.retired`, or that
  put the identity it renewed from back in place and took the copy away, stated how to finish by
  copying the new identity over the identity in place, which left the certificate it renewed from
  admitted with nothing holding its key until it expired. The steps now give that certificate up
  first, with `pykeepassgate revoke --directory` on the identity's own directory or by having the
  operator take it away alone, and then copy the new identity in, which makes the directory again
  where the revocation took it away. A renewal that puts the identity it renewed from back in place
  now keeps the copy, which the steps give up once the new identity is in place, as a renewal
  stopped before the write over leaves it. This reverses taking the copy away there: the steps then
  had to give up the identity in place by hand, before copying the new identity over it. Where no
  copy is kept and the identity in place holds neither certificate, the steps name the new
  certificate to keep by its admission key, and no longer call every other row of its client
  disposable, which a copy of the identity renewed on another machine leaves for that program. Every
  earlier release has the fault.
- **Expiry is judged by the certificate this client presents.** A command refused a certificate that
  had expired before dialing, judged by the expiry `client.json` stores, and a crash or a power loss
  while a renewal writes the four files over can leave the new `identity.pem` beside the
  `client.json` it renewed from. Once the old expiry passed, every command but `renew` refused the
  certificate as expired and advised pairing again, while the gate admitted it, and `revoke` forgot
  its only key. The moment is now read off the certificate itself, as the gate reads it, and so are
  the expiry a renewal judges what it kept by and the expiry `pykeepassgate identity` shows, which
  showed the old moment as expired while requests were served, so that `expired` in its `-o json`
  document is never `null` now. Every earlier release has the fault.
- **An identity a renewal stopped while writing it over names that renewal when it will not open.**
  A crash or a power loss while a renewal writes the identity's four files over can leave a file
  there cut short, and then, unless no more than its last line break went, nothing opens the
  identity, so no renewal ran to state how to finish: what failed named that file alone, and a
  `gate.key` cut short was called damage to pair again over, while the new identity was whole in
  `<dir>.renewing` and the gate admitted it. `GateClient.open`, which every command that reaches the
  gate opens the identity with, and `pykeepassgate identity` now lead with `<dir>.renewing` and how
  to put the new identity in place, and name what will not open after them, wherever every file in
  the identity's directory is as `<dir>.renewing` or the copy of the old identity in `<dir>.retired`
  holds it, whole or cut short, with a file of them cut short, which takes in whatever that renewal
  leaves and never an identity paired again in its place, unless the new certificate has expired.
  Nothing asks the gate then, since nothing opens, so the steps hold unless the new identity was
  given up since, which `pykeepassgate whoami --directory` on `<dir>.renewing` asks. Every earlier
  release has the fault.
- **`pykeepassgate identity` reads all four stored files.** It read `client.json` and the
  certificate in `identity.pem` alone, so beside a `gate.key` or an `authority.pem` cut short or
  damaged, or a key that will not read, it printed the identity as though it were sound, while every
  command that dials failed on that file. It now reads the four as those commands read them, and
  fails naming the file as they do, without asking for a password: an encrypted key is read up to
  and not opened. Every earlier release has the fault.
- **A change of a string an entry does not hold is paced as a change of a protected value
  refused.** The two are answered with the same `404` so that a program cannot tell which of an
  entry's custom names hold secrets, and only the refusal is written down as a second line. Once a
  program had spent its allowance of lines, each line waited for its turn, so a refused protected
  value was answered a tenth of a second later, and a program that may change an entry could find
  its protected names by timing `updateField` or `stripField`. The absent name now waits the same
  turn wherever the rules would refuse a protected value on that entry, and nothing is written for
  it. The turn is spent from the allowance inside the burst as well, so such a change counts as two
  of the thousand, as the refusal does. 0.4.1 and every earlier release have the fault.
- **`500 internal error` is no longer documented as a write that left nothing behind.** The routing
  document's `Internal` answer, the `500` of `DELETE /gate/certificate` and the client's table of
  refusals told a program that nothing was left written that sending a change again would
  duplicate, and the client's account of what it does not retry named only `not verified` among
  the `500`s after which a write may have landed. A defect once the change is saved, in the plugin
  or in what KeePass runs after its save, is answered `internal error` as well, with the change
  left in place, so a program reads what a write changed before sending it again. Every earlier
  release has the wording.
- **The package carries the notices of the code inside Bouncy Castle**, in
  `THIRD-PARTY-NOTICES.md`: the zlib port of JCraft, the bzip2 library of Apache Ant with the Apache
  License, the code of the Falcon Project and a set of Serpent's S boxes. Every earlier release
  names Bouncy Castle's own license alone.
- **A renewal's error no longer keeps the identity in memory once a program lets it go.** The
  `StorageError` of a renewal the gate refused to give the kept certificate up for left the clients
  presenting both identities, and what the renewal had read of their files, the keys among it, in
  memory until Python's cyclic collector ran. Every earlier release has the fault.
- **The private keys of a new authority no longer stand as text in the memory of KeePass** from
  **Create authority** until the database is locked. 0.4.1 and every earlier release have the
  fault.
- **A certificate taken away stays taken away after Seal store again and Compact store**, also
  where nothing else in the database names it any more.
- **Seal store again is no longer refused** after a merge that brought the record of a certificate
  back beside a compaction.
- **A compaction leaves the rules of other groups and entries alone** where a version names them.
- **The recycle bin stays out of reach of clients in more cases.** The plugin records it with the
  bin switched off as well, and keeping one of several stores takes over the recycle bins the
  others recorded.
- **Keeping one of several stores writes into the group of that store**, and a choice made on the
  settings dialog is left out at OK where a synchronize brought the choice of another copy
  meanwhile.
- **Start store again is not offered in a database that already holds 32 store keys**, the most the
  plugin reads.
- **A file made with thousands of ledgers no longer freezes KeePass.**
- **The clients of a retired authority are no longer answered** while the store of that authority
  holds the gate back.
- **A removal that fails after a synchronize inside its save no longer leaves an entry or a group
  twice.**
- **An entry of the plugin held twice and edited by hand no longer turns off the buttons of the KPG
  tab.**
- **A listing that took too long no longer slows down the read after it.**
- **A client's read is no longer answered from a database that was locked or changed while it was
  read.**
- **A program no longer waits for the operator because of a press on the KPG tab** inside a save made
  for it, and other programs' changes go on. The press is refused, with a line that asks for it
  again.
- **A client revoked before Choose store on the same dialog is revoked in its own store.** The
  revocation went into the store chosen, and its own store went on admitting the client.
- **A renewal that waits for the screen is no longer answered `503 locked`** while its database is
  open, and a renewal that can no longer be written is no longer shown to the operator.
- **A long read that meets a change of the database is answered `503 busy`**, where it was answered
  `500`, or an admitted client was taken for an unknown client.
- **KeePass asks which store to keep whatever date a merged authority carries.** The database stayed
  unserved without that question.
- **A press on a heading of the Profiles page no longer sorts the rows.** The X of a row removed the
  wrong profile after such a press.
- **Revoking a client takes back an Allow renewal** pressed on the same dialog.
- **A change to the authority takes back the pairing code made on the same dialog**, and no code is
  made while the gate is not listening.
- **A pairing or renewal dialog that Windows closes at the end of the session counts as
  unanswered** and no longer as refused, and the log records a dialog as unanswered only where nobody
  answered it.
- **The main window of KeePass stays disabled under the dialogs of the plugin**, also when it comes
  back from the notification area.
- **The KPG tab is drawn again once a synchronize under the dialog has ended.** Its lists keep their
  place when they are drawn again.
- **The window under Tools closes only once OK took the port**, and saves the port it shows. It names
  another port as a way out where the port cannot be taken.
- **The tooltip of a store or a client with many profiles is no longer cut off**, and
  no longer ends in stray characters. It counts the lines it leaves out.
- **Heavy reading by clients no longer holds back the timers and saves of KeePass.**
- **Enter and Escape work in the group and entry dialogs again** after a list of the access table
  failed to open.
- **The Tab key leaves the access table of a group or an entry**, and a digit of the numeric keypad
  moves its profile picker.
- **Clearing the box over a rule held in several versions marks only the rows it changes.**
- **The line over the invite button no longer promises a pairing** where no authority is left, and
  the pairing dialog's line on revoking names the client in place of the certificate.
- **A lock that Windows asks for while the plugin saves is made within two seconds of the save**,
  however many programs are connected.
- **A change made in KeePass while a change of a program is being saved is shown as unsaved.** It
  was in memory only, with nothing marked.
- **A trigger that synchronizes to a second place, or that changes the database once it is saved, no
  longer turns a saved change into `500 not saved` or `500 not verified`.**
- **A save that failed and changed the file all the same is answered `500 not verified`**, and a
  save that fails before it writes anything no longer leaves the database marked as changed. Where a
  program giving its certificate up is answered `500 not verified`, its audit line adds to its reason
  that the file was not verified to hold it.
- **A change KeePass could not save no longer takes back the version a synchronize brought into the
  same entry.**
- **A change that fails part way with `500 internal error` is taken back out.** It stayed in the open
  database, neither marked as changed nor saved.
- **A program's read no longer freezes KeePass** where another plugin or an import left an entry with
  the identifier of a group above it.
- **The question of which authority or store to keep no longer shows the moment the operator revoked
  a client as that client's last request.**
- **Two KeePass processes of one account write the audit and the log without losing lines of each
  other.**
- **A program is no longer answered `401 unpaired` while its admission stands**: after a
  synchronize, or when the store of the plugin stops, splits or falls behind as the request arrives.
- **A program connected as its database opened no longer loses its first request.**
- **A listing by a client that holds many profiles, in a deep tree, is no longer answered
  `503 busy`.**
- **A database whose store holds the entry of its authority twice is served**, and so is a database
  whose root group is named as its recycle bin.
- **The question of which authority or store to keep no longer comes up over an approval dialog or
  another question**, and is asked again after a lock that left its database open. An answer another
  copy gave while the question stood is no longer replaced.
- **A message of the plugin waits until a merge another plugin started is over.**
- **A lock lets go of held approvals** also when closing a dialog fails.
- **A renewal overtaken by a lock at its write is answered `503 locked`**, and so is a client that
  gives up its certificate as its database closes.
- **A pairing or a renewal refused at once no longer keeps its connection for minutes**, and an
  approved pairing reads the file of the database less often while it waits for KeePass.
- **Closing or locking one of two databases opened from the same path leaves the other as it was.**
- **Protected titles stay protected in the memory of KeePass when the store is sealed.**
- **A change to an entry or a group removed meanwhile is written to the audit as refused.**
- **A listing shows an entry without a title or URL as empty** where the database protects these
  fields.
- **A read waits for the end of an export that takes the parent groups along**, and no longer
  reports the store as lost.
- **A name that no gate uses, `localhost` from a browser among them, is dropped without reading a
  database.**
- **A malformed `HEAD` request is refused without content.**
- **The plugin loads from a directory whose path holds a `#`.**
- **A pairing whose identity cannot be stored names the certificate the gate admits**, and writes
  back the identity that was there before.
- **`renew`, `revoke` and a pairing no longer remove or write over an identity another program
  stored meanwhile**, and no request reads an identity half written.
- **A client left open past a renewal by another program is told to open the identity again**, where
  it was told to pair again.
- **A renewal that has landed is reported as done** where a file will not read back afterwards or
  the program's own `dial` raises.
- **The old certificate is called admitted only where the gate's answer proves it.**
- **An identity directory that holds only the empty files of a killed pairing is `NotPaired`**, and
  a directory the account may not look into is a `StorageError`.
- **A key that `openssl ec` encrypted is recognized.**
- **The command line reports output that cannot be written**, and `add` and `add-group` name what
  they made on standard error then.
- **The command line runs without a standard output or a standard error**, and keeps the encoding of
  a terminal and an encoding that `PYTHONIOENCODING` names.
- **A usage error no longer repeats text it could not place**, a password or an invitation among it,
  and a failure's sentence escapes control characters.
- **An empty `--directory` is refused**, and so is a connection timeout too long for a socket. It
  ended in a traceback.
- **A command that names `--directory` works in an account without a home directory.**
- **`fetch` removes a file it could not write whole.**
- **Ctrl+C ends the wait for a handshake on Windows.**
- **`refs.Resolved` prints without its value.**
- **A resolution no longer runs for minutes** over an entry with thousands of names.
- **A handler of the stand-in gate that returns no text is recorded in `failures`.**
- **The documentation names limits it left out**:
  - The gate takes no connection from another machine, but a tunnel on this machine passes such a
    connection on, and a web page open in a browser on this machine can connect as well.
  - After **Start store again**, or once one of several stores is kept, the group of a store set
    aside still holds private keys, which **Delete authority** leaves there.
    [`docs/getting-started.md`](docs/getting-started.md) has how to remove them.
  - The clients of an authority that is not kept leave the Clients page at once, so the dialog that
    asks which to keep is the last place that lists them.
  - A program that may add to an entry or strip it, as well as change it, can learn which of the
    entry's custom names hold a protected value.
  - A create key does not protect an entry across two copies of a database that are both served: a
    program that sends the create again to the copy that has not met the change can bring back, at
    the next synchronize, an entry the operator moved, changed or deleted.
  - The recycle bins that stay within reach of a client, and the places to check after a merge, are
    one list in [`docs/access-control.md`](docs/access-control.md).
- **The pages under `docs/` on access control, the audit, clients and getting started are corrected
  against the plugin**, among them what `L` shows, which grant recognizes an entry, what the log
  has of a refused change, what stops the store and when a removal makes a recycle bin.

## 0.4.1, the plugin, 2026-12-18

### New

- **The Assignments page**, after **Clients** on the KPG tab, lists each profile each admitted
  client holds, a line for each pair, read only. It is grouped by client, and a click on the
  **Profile** heading groups it by profile; a click on the heading that already groups reverses
  the order of the groups. The group's client or profile is on its first line, a line is drawn
  under each group, and every line's tooltip and its name to a screen reader carry both halves of
  the pair. Shift and F10 or the menu key on the list opens a menu grouping it from the keyboard.
  Two clients under one name are two groups, each named with the start of its client key. A
  profile the database no longer names is dimmed and marked "(removed)". Only the clients the gate
  lets in are listed, the clients the Profiles page counts, and the page shows what OK would
  apply. A double-click on a count of profiles on the Clients page opens it at that client, and a
  double-click on a count of clients on the Profiles page opens it at that profile.

### Changed

- **The Clients page counts each certificate's profiles** where it listed them a line at a time:
  the profiles that grant, then in parentheses how many more the certificate holds that the
  database no longer names, as `2 (+1)`, the parentheses left out where there are none. The column
  is as wide as its count and the name takes the room it leaves. The row's tooltip names each
  profile as before, and the Assignments page lists them.
- **The plugin's group is named `KeePassGate (internal state)`**, and its notes ask that nothing
  in it be added, edited or deleted by hand, name the KPG tab as where it is managed, and give
  what deleting the entries that hold the store key costs. The entries that hold the key keep the
  line at the head of their notes and no longer end their titles in `(do not delete)`, so no
  title in the group carries a mark. A group made by an earlier release keeps the name and notes
  it was given, since the plugin never changes them, and nothing reads either, so renaming that
  group by hand changes nothing.
- **A row's tooltip on the Clients page names the certificate's fingerprint `Admission key`**,
  where it read `Certificate`, the name the audit file and `GET /gate/whoami` give it as
  `admissionKey`. Until a client renews, the line carries the same fingerprint as `Client key`
  above it, since the client key is the admission key of the certificate the client paired with.
- **The box for a new profile's name on the Profiles page fills its row**, between the label and
  the **Add** button, which now ends where the list under it ends. The box kept the width a text
  box is born with, less than half of what the row had for it.

## 0.4.0, 2026-12-13

0.4 records the database's recycle bin in the store, so that a group that was the bin stays out of
every program's reach when a merge keeps another copy's bin. The record is an object of a new type,
which moves the store's format to 2, and 0.4 reads no store that 0.3 wrote.

### Upgrading from 0.3

No code in 0.4 reads or converts a store of format 1. For such a database the gate answers
`503 outdated` to every request, and the KPG tab states the store's format and that this plugin
does not read it. A 0.3 plugin answers a store of format 2 the same way. The move is made by hand,
on each database:

1. **Install 0.4 on every machine that serves the database**, before the store is started again.
2. **Start store again** on the Certificate Authority page, then OK and save. The store 0.3 wrote
   is set aside, its entries stay in the database, passed over, and the new store records the
   recycle bin, making the bin where the database uses a recycle bin and has no bin yet.
3. **Pair every client again**, each on an invitation and an approval.
4. **Enter every rule again**: add the profile names on the Profiles page, then set each rule on
   the group or entry that carried it, a rule that narrowed a wider rule above it together with
   that wider rule. Revocations, certificates taken away and standing answers to a renewal need no
   carrying over: every certificate the earlier store admitted is refused under the new store.

### Breaking for programs and client authors

- **A group that was the database's recycle bin is out of every route, with what it holds**,
  wherever it sits, until the operator releases it: answered `404` as a node that is not there, in
  no listing and no sweep, and a group holding such a group cannot be removed. Under 0.3 a group
  that stopped being the bin at a merge was served under the rules that reach it.
- **`503 outdated` answers a store written before this release** as well as a store a later release
  raised, and `StoreOutdated` is raised for both.
- **`503 frozen` also answers a change to the operator's entries** where the store has no room
  for the record of the bin that change leaves: the change is taken back, and nothing is written.

### Breaking for operators

- **Create authority and Start store again make a recycle bin** where the database uses a recycle
  bin and has no bin yet, a group named Recycle Bin under the root, as KeePass's own first delete
  would.
- **A store of format 1 is not read**, above.

### New

- **Former bins, on the Store page**, appears where the store records a group that is no longer
  the bin, and lists each by its name and the first characters of its identifier. **Release**
  serves each group ticked again at the settings dialog's OK. What the record covers and the three
  cases it leaves open, each after a merge, are in
  [`docs/access-control.md`](docs/access-control.md).

## 0.3.0, 2026-12-05

0.3 keeps everything the plugin knows about a database in entries of a group of its own, the
**store**, in place of the custom data 0.2 wrote. Nothing 0.2 kept is read, so a database that
0.2 paired starts over: the authority, the profile names, every client and every rule.

### Upgrading from 0.2

No code in 0.3 reads, converts or removes what 0.2 left in a database. The move is made by hand,
in this order:

1. **Under 0.2, delete the authority on the KPG tab, and synchronize every copy.** 0.2's own
   Delete writes a retirement, which every merge carries, so afterwards no copy holds an
   authority that a 0.2 plugin would serve. An authority removed by hand in a single copy comes
   back from another copy.
2. **Install 0.3 on every machine that serves the database**, before a store is made.
3. **Start from scratch under 0.3.** Create the authority, add the profile names, pair every
   client again, each on an invitation and an approval, and enter every rule again on each group
   and entry that carried a rule. A rule that narrowed a wider rule above it is entered together
   with that wider rule, or the node is served as the wider rule gives. Revocations need no
   carrying over: every certificate 0.2 issued chains to an authority that 0.3 does not read.
4. **Clear what 0.2 left, in each copy**: the plugin data whose keys begin `KPG`, the database's
   own and that of each group and entry. A merge never removes plugin data, so a copy that still
   holds it hands it back at the next synchronize. While it is there the file stays a KDBX 4.1
   file; a database that holds the store and nothing of 0.2's is a KDBX 4.0 file.

**Grant on groups, not at the root.** A machine left on 0.2 serves the plugin's group,
`KeePassGate`, by the rule of the root: with `read` and the `protected` switch there, a 0.2
client is handed the authority's private key and the store's key, and with `update` it can damage
the store. With no rule at the root, a 0.2 gate serves nothing of that group.

**The plugin and the client move together.** A 0.3 client refuses a 0.2 gate, `API.md` §411,
and a 0.2 client fails against a 0.3 gate on the identity route, below.

### Breaking for programs and client authors

- **`GET /gate/whoami` answers no `profilesUnreadable`.** PyKeePassGate drops
  `Identity.profiles_unreadable`, the `profile list` line of `whoami` and its member under
  `-o json`, and the `profiles_unreadable` argument of `testing.identified`. A 0.2 client requires
  the member, so its `identity()` and `whoami` raise `ProtocolError` against a 0.3 gate. A
  damaged record of a name now stops the store instead.
- **A field whose name begins `KPG.` is out of every route**, on whichever entry it is: in no
  read, listing of fields or `ETag`, and answered `404` to a read, a change, a strip and
  `createField`. A program that named fields of its own that way renames them before the upgrade.
  The plugin's group and every entry of its store are left out of every route as the recycle bin
  is, and a group holding such an entry cannot be removed. An operator's entry is taken for an
  entry of the store only where its identifier begins with a tag the store's key gives, about once
  in one and a half million entries.
- **Five new words on a `503`, each with an exception of PyKeePassGate's, a subclass of
  `GateUnavailable`:**
  - `lost`, `StoreLost`: the file holds no store key any more; answered only by a gate that was
    serving the database when the key went, until the database is locked or closed.
  - `split`, `StoreSplit`: records under more than one store key, until the operator keeps a store.
  - `outdated`, `StoreOutdated`: a store a later release raised, or holding a record of a kind this
    release does not know, until the plugin is updated or the operator starts the store again.
  - `stopped`, `StoreStopped`: a store that is not whole, until the operator seals it again.
  - `frozen`, `StoreFrozen`: a store with no room, to a pairing, a renewal and a certificate given
    up alone.

  The first four answer every request before a route is chosen, in the body and in
  `KPG-Unavailable`, ahead of `undecided`. A pairing, a renewal or a certificate given up whose
  write meets any of the five is answered with it, nothing issued or written and the invitation
  unspent. The client waits out none of them, since each ends by an act of the operator's. A 0.2
  client takes each for the gate being unavailable.
- **The stand-in gate waits 60 seconds on a peer that sends nothing**, `FakeGate.quiet`, where it
  waited 10. A test that relied on the ten seconds sets `quiet` itself.
- **The audit's vocabulary changes.** The `reason` `profile list unreadable` is gone. The rules
  give three new reasons, `a limit here does not let it through`, `rules here made apart do not all
  grant it` and `a rule here was lost`, and `a rule here could not be read` for a record of a rule
  that cannot be read. New decisions, with `admissionKey`, `clientKey`, `operation`, `node` and
  `decidedAt` as `null` and members of their own: `sealed` (`stopped`, `written`, `deleted`),
  `started` and `kept` (`storeKey`, `setAside`, `clients`), `authority kept`, and `compacted`
  (`named`, `carried`, `moved`, `automatic`). The operator's revocation writes a `revoked` line for
  each certificate of the client, or a single line with `admissionKey` as `null` where the
  database admitted none, and a certificate taken away a single `revoked` line.
  [`docs/audit.md`](docs/audit.md) has every member.

### Breaking for operators

- **Nothing 0.2 kept is read**: no authority, admission, revocation, profile name, rule or
  standing answer to a renewal. A database 0.2 paired shows no authority and is served nothing
  until **Create authority** and OK. A renewal refused under 0.2, forever or until a date, is
  refused no more; that program pairs again like every other and is asked at its next renewal.
- **The plugin's group, `KeePassGate`, stands in KeePass's tree.** Its entries are the store's
  records, their content protected in memory as a password is. An edit to what the plugin wrote
  there is undone at the plugin's next write into the store, with the edit kept in the entry's
  history; in a database that keeps no history such an edit stops the store. Deleting entries
  there is no way to stop a program or the gate: some deletions change nothing, some stop the
  store, and losing the entry that holds the store's key ends the serving of the database. A
  client is stopped on the Clients page, the gate with **Delete authority**. KeePass's group tree
  and entry list are rebuilt after every write into the store, which puts the selected group's
  entries in place of search results being looked at.
- **A copy of a group or an entry carries no rule.** A rule belongs to its node by identifier, so
  **Duplicate Entry**, **Duplicate Group**, a copy into another group or database and an entry made
  from a template grant what reaches them from above. Under 0.2 a copy carried the rules of the
  original, so a copy of an entry that a rule of its own kept narrow is now as open as its new
  group until a rule is set on it. A moved node keeps its rule, and restoring an earlier version
  of an entry changes no rule.
- **A rule and a profile name need the authority first.** Without an authority the KPG tab of a
  group or an entry takes no change, reading "No certificate authority yet. The KPG tab of the
  database settings creates the authority.", and the Profiles page refuses a name. A name added
  after **Create authority** on the same visit to the dialog is written with the authority at OK.

### New

- **The store, and the Store page.** Every record is an entry written once, under a check keyed
  by the store's key, a secret the database holds, and whatever takes access away is a further
  entry. A fourth page of the KPG tab, **Store**, is headed by how full the store is, as "The store
  is 34% full. It compacts itself at 50%; a full store takes no write that needs room.", a line
  the Certificate Authority page shows as well from 50% on. Its table counts **Changes left**,
  **Replaced entries**, **Replaced versions**, **Items**, **Entries**, **Passed over** where there
  are any, **Deletion records**, and **Store keys** where more than one is found.
- **Seal store again**, on the Certificate Authority page in the place of **Recreate authority**,
  lifts a stopped store. Its window lists what the deletion records show as deleted and what
  sealing makes of each, and **Seal again** holds the seal for the settings dialog's OK. The seal
  writes a version granting nothing for each rule, switch or answer to a renewal whose version was
  lost, deletes every entry that no longer passes, and restates what is in force, so a revocation,
  a retirement or a removal of a name still refuses in a copy that brings its subject back.
- **Start store again**, on the Certificate Authority page in the place of **Create authority**,
  makes a new store under a new key and sets every earlier store aside, wherever an authority
  stands or the store holds the gate back. It asks first, **No** the default, naming everything to
  be entered again, and waits for OK. It deletes nothing: the earlier entries stay, passed over.
  Every client of the earlier store pairs again.
- **Compact store**, on the Store page, gives the store its room back under the key it has. It
  writes a ledger naming every summary entry and version the store names as replaced, and carrying
  the statement of every certificate taken away, so later writes name only what came after.
  Nothing a client reaches changes. It waits for OK, and is off where the store is not whole, has
  nothing to compact, or would be left with no entry holding its key or full. **Every write of the
  plugin's own compacts first** once the names reach half the store's room, or the items do and
  compacting brings them below half; the log names each compaction.
- **A full store is frozen.** A store with no room for its next write, where a compaction gives
  none back, serves every read and every change to the operator's entries, and answers a pairing,
  a renewal and a certificate given up `503 frozen`, until **Start store again**: a certificate
  given up stays admitted, and a client whose certificate expires is not renewed. **Invite** is
  off, a press whose write needs room is refused at the press, naming what makes room, and
  **Create authority** and **Recreate authority** are off where the change would leave the store
  full. The log warns past half, once the store is full, and once it has room again.
- **KeePass asks which store to keep where a database holds several**, as a synchronize with a copy
  that made a store of its own leaves it, and serves nothing until then. A dialog over KeePass's
  main window, at an open, an unlock or a save, lists each store with its authority, its clients,
  its names and rules, and why it cannot be kept where it cannot. **Keep this store** writes the
  answer, marks the database and saves nothing; the stores set aside count for nothing in every
  copy the answer reaches. Cancel serves nothing, and the question comes back at the next open,
  unlock or save. Where the store kept holds several authorities, the question of which authority
  to keep follows. **Choose store**, on the Store page, keeps a store set aside again at OK.
- **Two notices on the Store page.** A **Passed over** row counts the entries that carry the
  plugin's strings and are not the store's, as an import, a copy of a record or a store set aside
  leaves them; they grant nothing and take nothing away, and its tooltip names the first 20. A note
  beside the table states a database that keeps fewer history items than KeePass's default of 10,
  where a record edited by hand stops the store sooner, or at once with none. It follows the limits
  typed on the Advanced tab before OK, reading "OK with these history limits stops the store." or
  "OK with these history limits loses the store key." where they would, and names a history size
  limit that keeps fewer than 10 versions of the store's largest entry.
- **Other programs that open the database**, [`docs/other-programs.md`](docs/other-programs.md):
  which programs save and merge a database without losing what the plugin keeps, as measured,
  with their conditions, and what the others cost.

### Changed

- **The X on the Clients page revokes the client, with every certificate it holds**, where 0.2
  took away the certificate of the row alone. A client's certificates are a group of rows, the
  earlier ones indented as `earlier certificate`. A revoked client is refused whatever a copy from
  before the revocation holds, a certificate renewed on a machine that had not yet learned of it
  included, and pairs again as a new client. **Take certificate away**, in a row's menu, ends that
  certificate alone, such as a certificate a renewal issued that the program never received; a
  certificate that may have been stolen and renewed from is ended by revoking the client. A
  renewal made in a copy from a certificate taken away in another stops working once the copies
  meet. An expired certificate's row stays, reading `expired`, until it is taken away, its client
  revoked or the authority recreated or deleted, so the plugin's group grows with every pairing
  and renewal.
- **A standing answer to a renewal is about a program, every certificate it holds**, where 0.2
  kept it under a certificate; the red name, the answer and **Allow renewal** are on the program's
  own row. **Refuse until a date...** and **Refuse forever** save the database before the program
  is told `403 refused`; an answer that cannot be written holds for this session, answered
  `409 this session`, and a message names why at once. Of two answers given in two copies the
  stricter holds once they meet, where 0.2 kept the later. An answer whose entry was deleted, or
  that will not read, refuses forever until **Allow renewal**, which is written at the settings
  dialog's OK. A second renewal of a program is `503 busy` while its first is being answered.
- **Held approvals.** An approval KeePass was too busy to write belongs to its own request: another
  renewal of the same program raises the dialog again. Any refusal of a program, **Refuse once**
  included, or a standing answer refusing a renewal, lets go of every approval held for it; and
  **Start store again**, **Recreate authority** and **Delete authority** let go, at OK, of every
  approval held under the authorities they set aside. A retry is then put to the operator again,
  or answered `409 no invitation` for a pairing and `401 unpaired` for a renewal, nothing written.
- **The approval dialogs.** The profiles asked for are a table: **Grant**, **Profile**, **Approve
  also** ("adds the profile" or "restores the profile") and **Regained by**, the clients a restored
  name comes back to. The dialog reads the database as it comes up and every second; a change
  enables **Refresh** and holds **Approve** off until it is shown. Where Approve finds a row
  changed, a name's state or a client regaining a name the dialog did not show, nothing is written
  or spent and the dialog comes back reading "Shown again: the table changed."; where every row
  reads as before, the approval is written. The renewal dialog shows the client's profiles in the
  same table, a profile the database no longer names marked with a red X.
- **Profile names.** The list has no ceiling, where 0.2 held 32; a pairing still asks for 32 at
  most. Copies that each changed their names keep every change once synchronized in KeePass, where
  0.2 kept the list of the copy changed last, and a removal wins over an addition made without
  knowing of it, on the settings dialog as between copies.
- **Rules.** The changes on a group's or an entry's KPG tab are written at its OK, mark the
  database changed, and give the node no new modification time or history version; a change OK
  did not keep is reported once the dialog has closed. A **State** column reads **Inherited**,
  **Refused**, **No profile**, **At most**, **Unmerged**, **Removed**, **Missing** or
  **Unreadable**. A node takes rules for any number of profiles, where 0.2 held 31. The X removes
  a rule also while **Refuse any profile not named here** is ticked, and a node whose rule was
  removed, or whose check box was cleared, is given at most what reached it then. Copies that each
  changed rules keep every change and never grant more at a node than the rules standing there
  allow. A lost rule refuses its profile at its node; a damaged record of a rule stops the store,
  and **Discard** is gone.
- **A pairing, a renewal, a certificate given up and a renewal refused are written while Database
  Maintenance is open**, where 0.2 held them until it closed.

### Fixed

- **A press on a heading of the Clients page no longer reorders its rows.** The X and a row's
  menu acted on the row in that place before the press, so the X could take another client's
  admission away at OK and leave the client beside it admitted. 0.2.0 and 0.1.0 have the fault.
- **An accept loop that ends for a reason nobody chose is named in the log**, where only a socket
  error was. 0.2.0 and 0.1.0 have the fault.
- **The gate stopping as it takes a connection no longer ends KeePass.** `TcpListener.Stop` left
  the listener without a socket for a moment, and an accept in that moment threw on a thread with
  nothing to catch it; the gate now closes the socket in place. 0.2.0 and 0.1.0 have the fault.

How each dialog behaves, the store's states and what to check after a synchronize are in
[`docs/`](docs/README.md); the approval flow is [`PAIRING.md`](PAIRING.md) §303, §311 and §312,
and the store's design [`STORE.md`](STORE.md).

## 0.2.0, 2026-11-17

0.2 breaks programs written for 0.1, the single time the rule of `API.md` §411 is set aside, so what
makes a 0.1 client, a program built on PyKeePassGate, a script around its command line or an
operator's setup change comes first, each item marked **Breaking**. Upgrading means moving the
plugin and the client together: a 0.1 client cannot read the answers a 0.2 gate writes as it sends
them, and a 0.2 client refuses a 0.1 gate. The plugin needs KeePass 2.62 or later. A database a 0.1
plugin wrote is served as it stands, with nothing to migrate, as the items on the authority, on
revocations and on tags below state: every entry's `ETag` handed out by 0.1 fails its next
`If-Match` once. The audit and the plugin's log stay where they were. What other programs can do to
a paired database is under **Known limits** at the end.

- **Breaking: the plugin is built against KeePass 2.62 and needs that release or a later release.**
  It was built against 2.61.1. A plugin loads in the KeePass it was built against and in every later
  release, since a KeePass redirects every earlier version to itself, and in no earlier release:
  this build does not load in KeePass 2.61.1. Before the pin moved, the plugin as built against
  2.61.1 was run in KeePass 2.62, and the end to end tier passed there, so a 0.1 plugin goes on
  working in 2.62. Nothing the plugin reads of KeePass by name changed between the two releases.
  KeePass 2.62 writes the copy of a database's custom data that its Database Maintenance dialog
  holds back whichever way the dialog is closed, the close box included, which the plugin's refusal
  of a write while that dialog is open already covers. `FINDINGS.md` section 8.
- **Breaking: an answer that grows with what the database holds is written as it is sent and never
  refused for its size, and no write is refused for an entry's size.** Each listing goes out with
  `Transfer-Encoding: chunked` and no `Content-Length`, and so does a read of an entry or of a
  single field, `readEntry` and `readField`. Reading an entry built an answer of every string it
  held, at several times their size in memory inside KeePass, measured at 99 MB alive at once for
  two hundred protected fields of 65536 characters. Each value is now read as it is written, so what
  a read keeps alive is a piece of the value it is writing, whatever the entry holds. The listings
  of groups and of entries, which grow with the database, are written the same way: measured over
  invented entries, a listing of ten thousand kept 11 MB alive beside them while it went out, and
  keeps 0.03 MB. So are `listFields` and `listAttachments`, and the listing of an entry's fields is
  a single answer holding every name. An answer of a bounded size carries a `Content-Length` as
  before: a single group, a change, a refusal, and the routes about the gate and the caller. A
  request with `Transfer-Encoding` is still refused. No read of an entry or of a field is refused
  for its size. No write is refused for an entry's size, because a refusal that moves with what an
  entry's strings come to tells a client that may write and not read how long the values it is
  withheld are. So nothing bounds what a client holding `update` or `create` adds to an entry beyond
  what a request carries, and how much of an answer a client reads is the client's own setting:
  PyKeePassGate's `max_response_kilobytes`, 4096 kilobytes for a read unless raised. A client has to
  read a chunked answer. PyKeePassGate reads either framing, and raises `TransportError` for an
  answer cut short of its last chunk or of its length. The stand-in gate,
  `pykeepassgate.testing.FakeGate`, frames those answers in chunks as the plugin does. A 0.1 client
  does not read a chunked answer, and raises `ProtocolError` for every such answer of a 0.2 gate,
  `API.md` §411. `API.md` §412.
- **Breaking: a write meeting a lock is `503 locked` on every route.** A write whose database locked
  or closed once the rules had answered was `500 internal error` on the routes that looked nothing
  up before writing, and `503 locked` on the others. `500 internal error` is now a write KeePass
  answered with an error in a database still open, and `locked` is worth sending again once the
  database is open.
- **Breaking: only HTTP/1.1 is served**, and every other version is answered `505`, as the routing
  document already stated. HTTP/1.0 was read and served, and a 1.0 request carrying `Expect:
  100-continue` was sent an interim `100 Continue`, where RFC 9110 has a server ignore that
  expectation.
- **Breaking: a request without a `Host` header is refused with `400`**, as RFC 9112 requires of
  HTTP/1.1. It was served, so a request every other server refuses worked against this gate alone.
  The gate still routes by the name the TLS was made under and reads nothing in the header, and
  PyKeePassGate has always sent the header.
- **Breaking: a body sent to a path none of whose operations takes a body is refused as an
  undeclared target whatever the method**, as a query name nothing on the path declares already was.
  Sent with a method the path does not serve, it was answered `405` naming the methods the path does
  serve.
- **Breaking: the groups are listed depth first, as KeePass's tree shows them**: each group, then
  everything inside it, then the next. They came each group's own groups before the groups inside
  them, which is neither KeePass's tree nor one level at a time, where the document promised tree
  order. The entries already came group by group in that order.
- **Breaking: a new field or attachment name holding a Unicode format character or any default
  ignorable code point is `400 malformed`**, the zero-width spaces and joiners, the soft hyphen, the
  byte order mark, the Hangul fillers, the variation selectors, the combining grapheme joiner and
  the Khmer inherent vowels among them, beside the bidirectional controls already refused. A name
  holding such a character is drawn as the name without it, so a program holding `C` could add a
  second, unprotected `Password` beside the real `Password`: `Pass` and `word` around a Hangul
  filler were made with `201`.
- **Breaking: a new field or attachment name too long for its routes is `400 malformed`.**
  Percent-encoded, a name of a few hundred characters beyond ASCII, inside the 512 the body allows,
  took the route naming it past the 2048 characters of a target the transport reads, so it was made
  with `201` and could never be read, changed or stripped by name, every request for it answered
  `414`.
- **Breaking: a removal needs one profile to allow both sides of it.** Removing an entry or a group
  asks the group it leaves and the node itself, and a program holding two profiles that each allowed
  one side removed what neither of them may. One profile has to allow both now.
- **Breaking: a protected field is kept from a strip whenever any profile could put an unprotected
  value back.** The guard asked whether some profile could create there and whether some profile
  could create a protected value there, so a program holding one profile that could put an
  unprotected value back beside another reaching protected values stripped the field. Each profile
  is asked on its own now.
- **Breaking: an update naming what is already there is written, for a client that may not read
  it.** Such an update took no revision, moved no time and saved nothing, whoever sent it, so a
  client whose rule held `update` without `read` could send a guess at a field, a protected value, a
  group's notes or an attachment and learn from the `modified` a listing serves, or from how quickly
  the answer came, whether the guess was right. It is now skipped only for a client that may read
  every value it names, through any profile it holds, and written like any change for every other, a
  history revision included. A request naming nothing still writes nothing.
- **Breaking: every client holding `read` is handed an entry's `ETag`, taken over what that client
  may read.** A tag covered the whole entry and went only to a client whose one rule read all of it,
  attachments and protected values included, so a rule without `protected` was handed no tag for any
  entry holding a password, which is every entry KeePass makes, and every `If-Match` it sent was
  answered `412`. A tag now covers the entry as its client's rules open it: a protected value the
  client may not read enters as a mark beside its name, attachments enter by name and size for a
  client that may list them and by their bytes as well for a client that may read them, and not at
  all for any other. Nothing about the rule itself is in a tag, so a rule widened over an entry
  where nothing new comes into sight, `attachments` granted over an entry holding none, moves no
  tag. A listing and a read now show a client the same of an entry's protected title and URL, under
  one rule: `protected` beside `list` or beside `read` in one rule on the entry. A read serves them
  to a client holding `list` with `protected` beside `read`, where it withheld what the listing
  showed, a listing shows them to a client holding `read` with `protected` beside `list`, where it
  answered `null` for what the read served, and that client's tag covers both. An update naming a
  protected title or URL as it stands is skipped for a client either route shows it to, as for any
  value its client may read. Every route about an entry hands a client the same tag, and a write is
  asked against that tag and answers with it. Two clients that see different things of an entry hold
  different tags for it, and two that see the same hold the same. A client without `read` is still
  handed no tag, and its `If-Match` still fails. This reverses the earlier rule, and it moves the
  minor version by `API.md` §411, since a client that was handed no tag may now rely on being handed
  a tag. An entry's tag is also made differently, of a digest of each value kept for as long as
  KeePass keeps the value, so that it does not read every value for every request, and every entry's
  `ETag` handed out by an earlier version fails its next `If-Match` once. What it costs: a client
  writing a protected value it may not read is told the value changed in between only when the
  change moved the entry's `modified`, and a client whose rules are widened or narrowed over what it
  sees of an entry has its next `If-Match` fail once. Guessing a value by comparing tags stays
  closed, because a tag holds nothing derived from a value its client may not read: a guess written
  blind moves the tag the same whether the guess was right.
- **Breaking: PyKeePassGate's limit on an answer is given per read and in kilobytes, and an answer
  of a bounded shape is no longer under it.** `max_response_bytes` was a setting of the client and
  of a pairing, and every answer was read under it. It is `max_response_kilobytes` now, a whole
  number of kilobytes of 1024 bytes, 1 or more and 4096 unless given, with no alias for the name it
  replaces: `MAX_RESPONSE_BYTES` is `MAX_RESPONSE_KILOBYTES`, `api.response_limit` is gone, and
  `transport.response_limit` takes kilobytes. Each read whose answer grows with what the database
  holds takes it for that call alone: `groups`, `subgroups`, `group`, `entries`, `entry`, `fields`,
  `field`, `attachments`, `attachment`, `get` and `send`, and `refs.resolve` and
  `refs.resolve_entry` for the entries a reference leads to. Those two hand it to `client.entry` as
  a keyword, so a reader of a program's own given to them, `refs.Entries`, has to take a
  keyword-only `max_response_kilobytes`. `GateClient` takes it as what a read given none is under,
  so a program raises the limit for the attachment it knows is large and not for every answer. The
  command line's option is `--max-response-kilobytes`, on the commands that make such a read, and
  `transport.connect` takes the limit and `dial` by keyword only. A pairing, a renewal, the status,
  the identity, what a client may do at a node, a write and a revocation are read under a limit of
  their own, `BOUNDED_RESPONSE_KILOBYTES`, whatever the client was given, and `api.pair`, `Pairing`
  and the commands that make no such read take no limit: the answer to a pairing or a renewal was
  measured at 2399 bytes and grows with the profiles approved, so a limit lowered for the reads
  refused an identity the gate had already written and saved. An answer over that limit is a
  `ProtocolError` that names no setting, since none raises it. A refusal needs no room of its own:
  the largest refusal the gate sends was measured at 270 bytes on the wire, so a read under the
  smallest limit still reads a `404`, a `412` or a `503`, and the plugin's tests hold the largest
  refusal of each kind to that kilobyte. `FINDINGS.md` section 16 has the measurements.
  `docs/pykeepassgate.md`.
- **Breaking: a group read without its notes is an answer PyKeePassGate cannot read**,
  `ProtocolError`, as the document requires the member. `Group.of` told a read from a listing by
  whether the notes were there, so such a read came back as a listed group with its tag dropped, and
  `group` ended in an `AttributeError` traceback advising the call it had just made. `Group.of` is
  gone, and `Group.read` and `Group.listed` take its place.
- **Breaking: a listed entry has no `protected` and a listed attachment no `content`**: each raises
  `AttributeError`, as a listed entry's password does, where the entry answered `()`, naming nothing
  protected beside a withheld title, and the attachment `None`. A read carries both as before.
- **Breaking: an entry's standard strings refuse a look-alike name rather than read as empty**, as
  the reference resolver already did. `entry.password`, and the title, the user name, the URL and
  the notes likewise, answered `""` for an entry holding the string under no name spelled exactly so
  beside a name beyond ASCII, such as `Password` with a soft hyphen in it, which KeePass's collation
  reads as the password: empty where KeePass shows a value, and where the gate withheld a value.
  They now raise `AmbiguousName`, and an entry whose names are all ASCII reads a missing standard
  string as empty, as KeePass does. **`AmbiguousName` is new**, for a name only KeePass's own
  comparison can match, and the reference resolver raises it for the two cases of that kind it
  refused as `Unresolved`: a standard string held under a look-alike name, and a placeholder naming
  a field only in another case beyond ASCII. A program catching `Unresolved` for either catches
  `AmbiguousName` now. A standard string held under a name with a null in it is refused the same
  way, by the read model and by `refs.resolve`: .NET Framework's collation gives the null no weight,
  so KeePass reads such a name as `Password`, and the client answered empty, where KeePass has a
  value or the gate withheld a value.
- **Breaking: PyKeePassGate refuses an `If-Match` the gate could not match before sending it**: a
  tag without its quotes, a list the gate cannot read, or a list naming weak tags alone, which the
  gate compares strongly and never matches. Each went to the gate and came back as the `412` a node
  that changed gets, so a script that pasted a tag without its quotes read the node again, found the
  same tag and sent it the same way. The library raises `ProtocolError`, and `--if-match` exits 2.
- **Breaking: PyKeePassGate refuses a gate it does not work with, before it sends anything else**,
  with `IncompatibleGate` naming both versions, and the command line exits `1` with it. A client
  works with a gate of its own major version whose major and minor it does not lead, and the patch
  is never compared, as [`API.md`](API.md) §411 now states as part of the API's contract. The
  documents promised that the same major and minor make a pair, and neither half checked it. A
  paired client asks the status route once, before its first request, under the budgets of that
  request. A pairing is checked through the hello, which carries the gate's version beside its
  proof, as `version`, so that a client refuses a gate it does not work with before the request that
  puts it in front of the operator: a connection that arrived on an invitation reaches no other
  route, so the status route is out of its reach.
- **Breaking: a profile name is ASCII letters, digits, hyphens and underscores**, where it was
  anything but a separator, a colon or a null that did not end in a dot or a space. A dot is kept
  for what the client keeps beside a profile, as a renewal of `work` keeps `work.renewing` and
  `work.retired`, which a profile could otherwise be called. What else is refused failed only once
  the directory was made, or was a Windows device name such as `CON`. An identity paired under such
  a name by 0.1.0 is refused under it, exit 2 or `ValueError`, and is reached with `--directory`
  naming its directory.
- **Breaking: the command line reads and writes UTF-8 on every standard stream, whatever the code
  page, unless `PYTHONIOENCODING` names another encoding, and warns when its output is on its way to
  being misread.** On Windows, plain output written to a file or a pipe was encoded as cp1252 and
  ended in a traceback at the first name beyond it, part way through a listing, and a value piped to
  `--password`, `add-field` or `update-field` was decoded as cp1252 and stored as other text. A
  piped value that is not UTF-8 is now refused, exit 2, and a byte order mark at its start is
  dropped. `PYTHONIOENCODING` decides the encoding of all three streams, and of input and output the
  error handler, as Python reads it. On Windows, plain output holding a character beyond ASCII that
  goes to a file or a pipe while the console decodes another code page, which is how Windows
  PowerShell and PowerShell capture a program's output, is warned about once with
  `OutputEncodingWarning`: `$value = pykeepassgate field <uuid> Password` held other text for such a
  value, and nothing failed. The client's page stated that whatever read the output read UTF-8, and
  now gives the console setting that makes PowerShell do so.
- **Breaking: input that ends before a line is refused rather than sent as an empty value**, exit 2
  with nothing sent: a producer that printed nothing, a closed standard input or `< /dev/null` gave
  `update --password`, `add --password`, `add-field` and `update-field` an empty value, which they
  wrote and reported done, exit 0. An empty line is still the empty value it was sent as. `pair`
  given no invitation that way is refused the same way, where it was refused as a malformed token,
  exit 1.
- **Breaking: a value piped in over more than a line is refused**, exit 2 with nothing sent. It was
  cut to its first line and stored, so a key in PEM was stored as its `BEGIN` line and reported
  done. A value piped in is read to the end of input now, so whatever sends it must close the pipe,
  which the help of each command that reads a value names.
- **Breaking: `status` answered `ok: false` prints `not serving`** where it printed `serving`, and a
  sentence on standard error, where it printed nothing there and exited 1.
- **Breaking: Ctrl+C ends a command with exit code 130 and the line `interrupted`**, and a reader
  that stops reading, as `head -1` does, ends it with exit code 1 and nothing on standard error.
  Both ended in a traceback, and the second with exit code 120 besides. The wait `pair` and `renew`
  spend on the operator ends within half a second of Ctrl+C on Windows as well. PyKeePassGate waited
  for the gate's answer in a single wait on the socket, which Windows wakes for no Ctrl+C, so the
  interrupt took effect only once the operator had answered, and an approval went with it: the
  command kept nothing, while the gate had spent the invitation and saved a record for a key nobody
  held, and a renewal left a second record for the client the same way. Every read now waits on the
  socket half a second at a time, and still waits out its whole timeout. Ctrl+C still ends only the
  client's side: the request stands at KeePass until the operator answers it, which the client's
  page states, with what to ask the operator to do.
- **Breaking: plain output escapes a line break wherever it is**, in an identifier, a subject or a
  directory as well as a name or a value: each command escaped the values it named, and the rest
  went out as they were.
- **An attachment is read at any size, and a write still takes 512 KiB.** A read of an attachment
  over 512 KiB was refused with `413`, since its answer was built whole and kept about eight times
  the attachment alive at once, so a file attached in KeePass could not be fetched through the gate.
  `readAttachment` is now written as it is sent, and the attachment is read a piece at a time from
  where KeePass keeps it in memory, with no copy of the whole: the answer for 64 MiB was written in
  about a tenth of a second with a tenth of a megabyte alive, against a quarter of a second and 491
  MB, each measured into a stream that keeps none of it, with no TLS under it and no tag taken. An
  entry's tag covers every attachment its client may read, at any size. A write takes at most 512
  KiB as before, since it arrives in a request's body. A protected attachment that KeePass keeps
  through a cipher another KeePass plugin put in place of Windows' memory protection is read through
  KeePass's own read, a copy of the whole attachment for as long as the read takes, and so is every
  attachment on a KeePass that keeps an attachment otherwise and every protected attachment on a
  Windows the read in place does not fit, which the plugin checks as it loads and logs as a warning.
  PyKeePassGate holds a whole answer under `max_response_kilobytes`, so an attachment over about 3
  MiB needs it raised, and its stand-in gate frames an attachment as the plugin does. `API.md` §412.
- **A field's value is read and written a piece at a time, as an attachment is.** A read of a
  protected value decrypted a copy of the whole value and decoded it into a string, so a long
  protected value was alive as text for as long as its answer was sent, and its bytes beside that
  while it was decoded. It is now decrypted, decoded and written 16 KiB at a time from where KeePass
  keeps its bytes: a protected value of 64 MiB was read with 0.2 MB alive, against 128 MB, in the
  time it took. A value KeePass keeps as text is handed over as that text and escaped a step at a
  time, where a long value with nothing to escape ahead of a line break was copied whole to be
  written. Reading this way changes neither the answer nor the `ETag`. On a KeePass or a Windows
  where that cannot be done, the plugin reads through KeePass's own read, a copy of the whole value,
  and logs a warning as it loads. `DESIGN.md` §145.
- **A protected value read or written through the gate stays encrypted in KeePass's memory.**
  KeePass keeps a protected value encrypted in memory until something reads it as text, and from
  then on keeps the text. The gate read every value that way, and an entry's `ETag` reads every
  value its client may read, so a listing of an entry's fields left every protected value of the
  entry in the open in KeePass's memory until the database was locked, and a protected value written
  through the gate was in the open from the start. A protected value is now read from the encrypted
  bytes KeePass keeps for it, with every copy of those bytes overwritten once it has been digested
  or decoded, and written so that KeePass encrypts it at once, and a protected title or address is
  read only by a listing that shows it. A value a client is served is still in the plugin's memory,
  as text that cannot be overwritten, until that memory is reused.
- **A program reading the database while KeePass changes it reads one tree, a read is decided and
  served at one moment, and a change is decided as it is made.** A read ran beside KeePass's own
  work and could miss a group or an entry that was there, or meet a list KeePass was changing and be
  answered `500`, and the rules were asked before a request's handler ran, so KeePass could move in
  between. A rule taken away, a profile removed or a client revoked after the rules had answered was
  served regardless, from the database as it stood after the edit, so a value typed into an entry
  once its group was sealed went out to the client the seal was for. A change that waited behind a
  save wrote over a string marked protected in the meantime for a rule without `protected`, or
  removed an entry by the rule of the group the entry had just left. A request that changes nothing
  is now decided with KeePass's thread held still once, from the caller's admission record to what
  it is answered with, and a change is asked about again inside its own turn, where that answer is
  acted on and written to the audit in place of the earlier line. A read's `ETag` and its content
  are of one moment as well, where a tag could be older than what it arrived beside. A read waits
  first for whatever the operator is typing or clicking and for KeePass's own timers, and a read
  whose turn does not come within ten seconds, or whose hold would outlast five, is answered `503
  busy`. The longest such hold measured is about thirty milliseconds, listing ten thousand entries.
  An entry's values are read, its tag taken and a listing written once the hold has ended, from what
  the database held inside it, so a read holds KeePass no longer for how long an entry's values are
  or for the writing of a listing, only for how many strings the entry holds and how many entries
  are listed.
- **A client revoked while its request waited for KeePass is answered `401 unpaired`**, as its next
  request is, where the request was served as though still admitted. A database that came to hold
  two authorities in that wait answers `503 undecided` the same way.
- **A read asked for while KeePass merges waits for the merge to end.** A synchronize, an import and
  XML Replace let messages through between one step and the next, and a read was served there from a
  database part way between the two being merged: entries not yet arrived, not yet moved to where
  the merge puts them, or not yet deleted. Such a read is now answered from what the merge leaves,
  once it is over, or `503 busy` when the merge takes more than ten seconds, which the client waits
  out as it does any other `busy`. A read during a save is served as before.
- **A change to an entry that reached the disk is never answered `503 busy`.** Where the rules
  cannot be asked about the entry as the change left it, the change is answered without its tag,
  which a read hands back, rather than `busy`, which would have its client make the change again.
- **The routing document's `ETag` no longer claims that no listing carries a tag**: a listing of an
  entry's fields or attachments carries the entry's, as the routes already declared.
- **An entry's tag is the same whatever culture KeePass runs under.** Its strings and attachments
  entered the tag in the order KeePass keeps them, which is by the current culture as the file
  loaded, so a change of regional format or of Windows' collation between two sessions changed the
  tag of entries nobody had changed, and a write under the earlier tag was refused `412`. The names
  now enter in ordinal order.
- **A change whose answer cannot carry its tag is taken back out before the failure goes on.** A
  write answering with the tag it left took that tag after changing the node and before anything
  could undo the change, so a decryption that failed while the tag was taken left the change and its
  history revision in memory behind a `500`, unsaved and unmarked, for the next save to write.
- **An attachment that failed to decrypt once is tagged the next time a tag is asked for.** The
  failure was kept in place of its digest, so every tag of every entry holding that attachment
  failed again, answered `500` and counted under Tools, until KeePass let the attachment go.
- **A write digests its node only where something reads the digest**: an `If-Match` naming a tag,
  and an answer carrying a tag. Every write asked either took the node's tag on KeePass's thread,
  under the writer's lock, including a write under `*`, a condition naming no tag, and a change
  answering with the tag it leaves, which took a second.
- **The key a node's tag is made with is overwritten when its database stops being served**, as the
  rest of the host's material is. It is derived from the host's private key, and it was let go
  without being overwritten, along with the array it was derived into.
- **Every copy of a stored certificate and its key is overwritten once it has been read or
  written**, as the copy the authority keeps already was when a database locks. Each read of the
  authority or of the host certificate left copies of a private key in the clear until the memory
  was reused.
- **A protected value withheld is written down by the walk that withheld it**, and a strip of a
  protected field refused because some profile could put an unprotected value back is written down
  at all. A handler decided on its own and asked the rules again only to write the line, so a rule
  changed in between left a withheld value unrecorded, and that strip, decided profile by profile,
  was recorded by a walk pooling every profile, which permitted it and wrote nothing.
- **A write that loses sight of its entry or group before writing writes nothing.** Write routes
  asked whether the caller may reach protected values only when their own lookup found the node, and
  handed the write on when it did not, though the write looks the node up again. An operator moving
  the entry at that moment let a rule without `protected` write a protected value, or strip a
  protected field it could put back unprotected. Such a write is answered `404` now, as a read is,
  or `503 locked` when the database locked.
- **A write that loses sight of its entry while asking which strings are protected writes nothing
  either.** Changing an entry, writing a field and stripping a field ask a second lookup which of
  the entry's strings carry their own protection, and that lookup answered "none" when it missed, so
  the write went ahead: a rule without `protected` could overwrite, or strip, a string protected by
  its own flag rather than by the database. Such a write is answered `404` now, or `503 locked` when
  the database locked, as a miss of the first lookup is.
- **A write to an entry is refused `503 busy` while KeePass's own attachment editor is open on an
  attachment of that entry's.** The editor holds the attachment and not the entry, and KeePass
  writes the edited bytes back onto the entry as it closes, so a removal of the attachment answered
  as done came back, and an update was overwritten, with nothing to show for it. Since the editor
  does not tell which entry it came from, every entry holding an attachment of that name is refused
  while it is open.
- **Nothing is written to a database while KeePass's TAN wizard is open on it**, and a write answers
  `503 busy`, pairing and renewal included. The wizard adds its entries from inside its own OK, and
  KeePass's save handles messages as it goes, so an OK pressed during the save a write makes added
  to the list the save was walking: the save threw, KeePass showed its save warning, and the write
  was answered `500 not saved`.
- **A change waits for KeePass to finish what it is doing**, a save, an import, an export or XML
  Replace, where it was answered `503 busy` straight away, and is answered so only if KeePass is
  still at it half a minute later. Under a message box in KeePass it is answered `503 busy` at once,
  since nothing happens in KeePass until the box is closed.
- **A Windows lock, a user switch, a suspend or a change of remote control that arrives while a
  write's save is running locks KeePass once that write has been answered**, where KeePass is set to
  lock for it. KeePass drops such a lock while it is saving, so it was lost for good and the gate
  went on serving the database. The plugin now makes it through KeePass's own lock, which still
  keeps the workspace unlocked while a dialog of KeePass's is open.
- **A write whose database KeePass closed inside its save is no longer taken for saved and
  verified.** An operator's trigger on saving that closes the active database, or another plugin's
  save handler closing it, closes the database before the save returns, and the close cleared what
  the plugin reads to know that the file holds the change. The plugin now logs that whether the file
  holds the change is not known, leaves the change in place and keeps the standing answers owed. The
  write's connection is closed with its database, so the client is answered nothing and reads a
  connection that ended.
- **A database left marked unsaved after a failed write shows the unsaved mark**, in KeePass's title
  bar and on its save button. A save KeePass abandoned before writing, over a file another program
  rewrote, returned without redrawing the window, and the change taken back out left the flag up
  with nothing on screen to show it.
- **A removal whose save fails is put back where it was, and every change taken back out puts the
  usage count back too.** The undo put an entry or a group back at the end of its parent's list,
  below the recycle bin under the root, and left each node a failed change touched counting one more
  use, in a database then marked as holding nothing unsaved, for the next save to write.
- **The first recycle bin a removal makes is no decision about the bin.** The plugin stamped the bin
  setting's time when a removal through the API made the first bin, which KeePass's own first delete
  does not, so the next synchronize turned the bin back on over an operator who had turned it off on
  another copy to make removals final.
- **A removal through the API stamps what KeePass's own delete stamps.** It marked the removed entry
  or group as modified, and a group's parent too, where KeePass's delete moves no modification time.
  A merge reads that time as the newer edit, so the next synchronize took the parent whole from this
  copy, undoing a rule the operator had narrowed on it in another copy, and filed another copy's
  edit to a binned entry in the entry's history. A removal no longer changes its parent's tag
  either.
- **A group holding the recycle bin and nothing else is refused for the bin.** Every listing leaves
  the bin out, so such a group read as empty to the program refused `409` and was logged as a group
  still holding something. The log names the bin now, and the routing document states that a group
  holding the bin cannot be removed.
- **The plugin stores a URL as it is written**, as it stores every other value. It refused a URL
  holding `{` or beginning `cmd://` with `400`, and accepts both now. KeePass's Open URL does more
  with a URL than those two cases: it replaces an environment variable in it, hands a path or a
  network share to whatever Windows starts for it, and with an override switched on puts the entry's
  own values into a command line. Telling which URL is safe takes what KeePass is set to do as well
  as what the URL holds, so one check given both is to take the place of a refusal that covered two
  cases. Until then, [`docs/access-control.md`](docs/access-control.md) warns against opening a URL
  a program may have written.
- **A pairing or renewal dialog that comes up late is given only what is left of the six minutes its
  connection has, and is not shown with under thirty seconds left.** A dialog waits behind another
  on the screen and for KeePass to show it, and used to give the operator the whole of its two
  minutes however late it came up, which could take the exchange to about seven minutes. The gate
  closes the connection at six, so an approval given that late was written and saved, the invitation
  spent, with no certificate handed back. The countdown on the dialog now starts from the time left
  once the waits after it up to the save are allowed for, when that is under two minutes, so a
  client waiting six minutes is still waiting when the save begins, and a request with under thirty
  seconds left is answered `503 busy` with nothing spent, as a request that never got the screen is.
  `DESIGN.md` §119.
- **A pairing or a renewal whose save outlasts what is left of its six minutes is still answered.**
  The connection's deadline ran on through the write, and the save of a large database, or of a
  database on slow storage, could take the rest: the socket closed over a record that landed, with
  the invitation spent and the certificate handed to nobody. The deadline is dropped where the
  record is handed to the writer, as an ordinary request's is when it has been read, and the answer
  is given the ordinary budget to be written in. The reference client still waits six minutes for
  the answer unless `connection_timeout` asks for longer, which a client expecting a slow save
  gives.
- **A renewal or a pairing writes its record only from the list of profiles the dialog showed, read
  again under the writer's lock.** A renewal read the list a second time after the dialog, on the
  connection's thread, and dropped every approved profile that read did not find, so a lookup that
  missed the list wrote a record carrying none of them; a lookup that missed it as the dialog was
  built offered nothing and did the same. A pairing compared the write against a read taken after
  its dialog, so a name the dialog showed as new, put on the list meanwhile, was written as though
  it had been listed. Each is now answered `503 busy` with the approval used up and the operator
  asked again, and so is a renewal whose profile was taken off the list while the dialog stood,
  which used to renew without that profile.
- **An approval the operator gives just as KeePass locks or its database closes is let go and
  answered `503 locked`.** It reached the plugin's memory after the lock or the close had let go of
  what was there, so the client was told `503 busy` with `heldUntil`, and the same pairing or
  renewal asked again once the database was open again was written without the dialog.
- **A pairing whose held approval another exchange on the same invitation wrote first is told `409
  no invitation`**, and the log states that another request took the approval. It was logged as held
  until its time ran out and answered `503 busy`, inviting a retry on an invitation that was already
  spent.
- **A renewal held for a busy KeePass keeps its approval when the retry cannot read the operator's
  standing answers**, and is told `503 busy` with `heldUntil` again. A read that failed once let go
  of the approval, so the next retry put the same dialog in front of the operator again.
- **A pairing or a renewal answered `500 internal error` is put to the operator again when it is
  asked for again**, as [`PAIRING.md`](PAIRING.md) §311 states for a certificate that could not be
  issued. The approval was kept for the rest of the pairing budget with nothing telling the client
  so, and the same request asked again was issued without the dialog.
- **A pairing or a renewal that a lock kept off the screen gets no `unanswered` line in the audit**,
  since nobody was asked, and the log states that it was never shown. It was answered as a dialog
  the lock closed, so the audit recorded the operator leaving a question unanswered that never
  reached them, and the log a dialog closed that never stood.
- **An invitation, a hello's challenge and an approval held for a busy KeePass end by elapsed
  time**, so setting the system clock back or forward neither lengthens nor shortens them. Set back
  an hour, it kept an unused code alive for the hour, and kept an approval writable without the
  dialog past its pairing budget. What the tab shows and a client is told is still the wall-clock
  time read when each was made.
- **A lock that closes an approval dialog logs it once**, however many databases are open. KeePass
  locks each of them in turn while the dialog stands, and each logged again that the request in
  front of the operator was closed unanswered.
- **Closing a database closes the pairing or renewal dialog standing for it**, as unanswered, as a
  lock does, and the log states that its database closed. The dialog stayed up over the closed
  database, offering an Approve that could do nothing. Closing another database still leaves it
  where it is.
- **Closing a database spares the pairings and renewals waiting on its operator**, as a lock does,
  so a client whose dialog the close took away, or whose request was still waiting for the screen,
  is told `503 locked`. Its connection was ended with the database's others, and the client saw it
  close without an answer. Every other connection to that database is still ended.
- **A list of profiles in another shape is refused by pairing and renewal**, as a list that does not
  parse is. A `Profiles` spelled with a capital, a `profiles` that is a string, a member beside it
  or a name the list cannot hold read as fewer names than the list holds, or none, so a renewal
  wrote its client a record with no profiles and a pairing wrote its own names over the list. Only
  another program or a hand edit writes such a list.
- **A pairing, a renewal or a program's revocation of itself that reached the database is always
  written to the audit.** A defect in KeePass or in another plugin, raised while the database was
  saved or while KeePass's window was redrawn, ended the request with the change in force and no
  line for it. The line is written before the window is redrawn now, and a save that ends in such a
  defect is settled as the database leaves it before the request fails: a change the file received
  is written down, and a change it never received is taken back out, which also keeps an ordinary
  change answered `500` from being made twice by its retry.
- **A program's revocation of itself whose database closed inside the save before KeePass wrote the
  file is not written to the audit.** A trigger on saving that closes the database, answered by
  discarding the changes, left no database holding the revocation and a file still admitting the
  program, under an audit line recording that it had revoked itself; the next open admitted it
  again. The line is now written for such a database only when KeePass reported a save of it that
  landed.
- **A pairing or a renewal whose record the file did not keep leaves the database marked unsaved**
  whatever the file reads as afterwards. Taking the record back out read the file a second time, and
  a file part way through a copy at the first read and whole at the second cleared the mark, over a
  record memory no longer held and the file might.
- **A certificate the database admits, turned away on a connection that arrived on an invitation, is
  written to the audit**, with the reason `this connection arrived on an invitation`. It is refused
  as before, and was the line missing from the audit's account of every certificate this database
  issued that an operation turns away.
- **A request refused for its request line, its target, its version, a byte that is not ASCII or a
  header ahead of its length is answered with a status the client can read**, `400`, `414` or `505`,
  and so is a head over its ceiling, `431`, and a locked database's `503` to any of them. The body
  behind such a request was left unread, so closing the connection brought a reset that discarded
  the answer, and a client whose body did not arrive with its head saw the connection fail as though
  no gate were there.
- **Each connection is served on a thread of the gate's own, never a thread of KeePass's thread
  pool**, which KeePass waits on from its own thread: its managed Argon2, used without its native
  library, blocks a save or an unlock on lanes it queues there. Thirty-one writes at once froze the
  first save for seventeen to twenty-two seconds and answered some of them `503 busy`, and
  thirty-one connections that sent nothing, from a peer that proved nothing, held KeePass's own
  background work back for about ten seconds.
- **Closing or unlocking a database ends only that database's connections, and closing it lets go of
  only its own approvals.** Both ended every connection, so closing or unlocking a second database
  reset every request to the first, and closed the connection of a pairing or a renewal waiting on
  the first database's dialog, which the operator then approved into a closed socket: the record was
  written and the certificate never reached the client. A close also let go of every approval kept
  for a busy KeePass, so a pairing approved for a database still open was told that its database was
  locked.
- **A port the gate could not take, and a gate that stops, leave no socket open behind them.** On
  .NET Framework a refused listener kept the socket it was made with, and a stopped listener opened
  a new socket, each held by the password manager until a collection.
- **The gate closes every connection it is serving when the plugin stops, even after its accept loop
  failed.** A loop that ended for a reason nobody chose had already given the port up, and the stop
  that followed closed nothing, so connections accepted before the failure were served on past the
  plugin's teardown.
- **A run of connections naming nothing an open database answers to writes one log line a minute**,
  the first at once and the rest counted into the next, as refusals above the connection ceiling
  already were. Each wrote a line, and such a connection needs no key, certificate or invitation, so
  one loop of them pushed the plugin's log and the file kept before it out of existence in about two
  minutes. Each reason, no name, no match or two databases at once, is paced on its own.
- **A client that sends anything after its request still reads the answer.** A second request
  pipelined behind the first, a line break written on its own or a TLS half close was left unread,
  so the connection closed with a reset, which threw away an answer the client had not read yet, a
  landed write's `201` among them. The gate now shuts its sending half first and reads and drops
  what still arrives, for up to two seconds of quiet, before it closes. The two seconds are counted
  from the gate's last write, so a client still reading a large answer that sends anything after
  them meets a reset and loses what it had not read. `DESIGN.md` §110.
- **An answer its client reads too slowly is cut off at the connection budget**, counted from the
  moment it starts being written. Only the socket's send timeout bounded it, which covers one TLS
  record, so an admitted client reading a large answer a record at a time held a thread and a
  connection slot for minutes. A pairing or a renewal refused or answered `503` before its write
  keeps the longer deadline it had, and a pairing or a renewal answered after its write is given the
  connection budget for its answer as every other connection is.
- **A database is served as soon as KeePass has unlocked it**, while KeePass is still asking its own
  questions about it: a master key due for a change, weak key derivation, duplicate identifiers.
  Until those were answered, the database and the certificate answering for it while locked both
  answered to its name, so every connection was dropped and the log claimed two databases were open.
- **A translated KeePass is read the way it reads itself.** Where KeePass's language and Windows'
  regional format sort letters differently, Danish and English among them, the gate looked names up
  in the wrong order and missed what was there: an admitted client was refused `401`, a field was
  served empty and an attachment answered `404` though both were listed, a node's own seal was
  passed over for the grant above it, and two authorities with no retirement were served as a single
  authority. Every connection is now served in KeePass's own culture.
- **A program asking who it is as KeePass locks is told the database is locked**, as every other
  route tells it. A lock between the gate reading its record and reading the database's profiles
  left the list naming nothing, and `whoami` answered that the operator had taken every profile
  away.
- **A `503` names its word in a field as well as in its body**, `KPG-Unavailable: busy`, `locked` or
  `undecided`, which the routing document declares, and so does PyKeePassGate's stand-in gate. The
  answer to a `head` carries no body, so `GateClient.head` met every `503` as a `GateUnavailable`
  with no word and never spent the retry budgets it takes. It now reads the field and waits a `head`
  out as it does a `get`.
- **`GET /gate/whoami` answers `profilesUnreadable`**, always present and true only while the
  database's list of profiles will not read. A damaged list names fewer profiles than it held, so
  `removedProfiles` then held names nobody removed, and a program had no way to tell that from the
  operator taking them away.
- **A refusal that profiles a damaged list lost would have allowed is written down as `profile list
  unreadable`**, with `removedProfiles` naming them, where it was `profile removed`. A list of
  profiles that will not read names fewer than it held, and nobody had removed them, so the line
  sent the operator to name again profiles nobody took off.
- **The routing document and PAIRING.md name a list of profiles that will not read among the reasons
  for a pairing's or a renewal's `503 busy`**, which both answer before the operator is asked, since
  what either writes is taken from the list. Neither document named it.
- **The routing document states what an attachment write takes**: the bytes base64 encoded, at most
  524288 of them, and `400 malformed` for a string that does not decode or decodes to more. Only the
  read side stated the encoding.
- **The routing document's access routes describe a mask as what the rules grant at the node**,
  asked of the node alone, as the design documents and the `Access` schema already did. They
  described it as each operation's own answer, which a removal, asking the group above as well, is
  not.
- **The routing document no longer claims every audit line names both of a client's keys.** A
  refused certificate's line names its `admissionKey` alone and a pairing's line its `clientKey`
  alone, as `docs/audit.md` already stated, so a program revoked and still trying finds those lines
  by its admission key.
- **The routing document no longer promises a save behind every `200 ok`**: an update asking for
  nothing, or, from a caller that may read every value it names, for nothing the node does not
  already hold, changes and saves nothing and is answered the same. It states too that an `auto`
  expiry set since KeePass last opened the file is written once more, to the second, the first time
  a client writes back the moment it read.
- **The routing document states what the group and entry listings leave out and in what order the
  groups come.** The sweeps of every group and every entry, and a group's own groups, leave out the
  recycle bin and what it holds, which nothing on those routes stated.
- **The routing document states which characters a profile asked for at pairing may hold**: ASCII
  letters and digits, `-` and `_`, and never `default`. It gave only the length, so a client built
  from it learned the rule by being answered `400 profile`.
- **The routing document answers a field or attachment named in a path as the gate does**: a name
  the database cannot keep apart from a name the entry carries is `404` there, where the document
  promised `409`, which only a name in a body gets. A name that decodes into a climb, such as
  `a/../b`, is named among those a path cannot address, and is answered as an undeclared path.
- **The routing document's `Malformed` no longer promises a body naming which refusal it was**:
  every case is answered `malformed`. It no longer lists a surrogate without its pair, which never
  reaches it, and a field's value states that whitespace and nothing else is refused, where it
  stated only that line breaks and tabs are allowed.
- **The routing document names the error words worth matching on**, `not saved`, `not verified`,
  `not recorded` and `internal error` on a `500` among them, where it named a few and called the
  rest told apart by the status. It tells `409 no exchange`, after which the same invitation starts
  again from a hello, from `409 no invitation`, and a revocation's `500 internal error` covers a
  revocation that went wrong before anything was saved as well as a revocation never attempted.
- **The routing document names the transport's answers before routing as the transport gives them.**
  It promised a `501` for a method the gate does not implement, which the router answers instead,
  and named no `501` for a `Transfer-Encoding`, the only reason a `501` is sent; it called every
  such `error` a sentence, where the `417`'s is the one word `expectation`.
- **The plugin issues its certificates through Bouncy Castle, with names in UTF8String**, where
  Windows issued them with names in PrintableString, and no key of the plugin's passes through
  Windows any more. A database whose authority Windows issued keeps working as it was: the authority
  goes on issuing, the clients it admitted go on being served, and a certificate it issues now names
  it exactly as it names itself.
- **A stored authority somebody crafted costs the time of refusing it**, not the time it asks for.
  An authority over 64 KiB, asking for more than 10,000 iterations of its key derivation or holding
  more parts than a stored pair has is refused before any of that work is begun.
- **Another plugin's older Bouncy Castle stops the plugin starting**, naming both copies. Every 2.x
  release of Bouncy Castle is one assembly to .NET, so a copy another plugin loaded first was the
  copy this plugin ran on, whatever it lacked.
- **A database holding a crafted authority key stops only itself being served.** A key named
  `KPG.Authority.` with no digest, beside the database's own authority, made the gate drop every
  connection to every open database for as long as that database was open. It now waits for the
  operator to choose between its authorities, as a database synchronized from copies that each made
  an authority does, and every other open database is served. So is every other open database beside
  a database whose stored authorities or certificates will not read at all, which is left unserved
  alone.
- **A revocation names the authority that issued its certificate, and goes once that authority is
  retired or gone.** A merge with a copy from before a recreation brought revocations back that
  nothing took away until their certificates expired, with no row on the Clients page; the plugin's
  next write of its own takes them away now. A revocation written before this names no authority and
  still goes when its certificate expires.
- **The Clients page counts the revoked clients a merge brought back by client, not by record.** A
  renewed client whose certificates were both revoked and both brought back was counted as two
  revoked clients.
- **An answer to which authority to keep retires nothing its window did not list.** KeePass runs a
  periodic trigger under that window, so a synchronize could bring a third authority while the
  window listed two, and **Keep this authority** then retired the third as well, with every client
  it admitted, for good and with nobody having been shown either. An answer now carries the
  authorities its window listed and is not written to a database holding any other set, an authority
  more or an authority fewer: the window opens again, listing the authorities the database holds,
  and does so after **Cancel** as well. A database that an answer given on another copy decided
  meanwhile is served as that answer left it, and a message names the authority it serves, where it
  used to state that nothing is served. The question on the KPG tab is held to the same rule.
  `CA.md` §204.
- **The window asking which authority to keep waits for a synchronize to end.** A synchronize that a
  trigger starts as KeePass opens its first database is shown in KeePass's progress window, which
  pumps before KeePass blocks its own interaction, and the window was put up there: over a
  synchronize that had not merged, with no main window on the screen, for an answer the plugin then
  refused because of the progress window, and gave up on with a message when the synchronize went on
  for a few seconds more. The window now waits on the same answer about KeePass that the write of
  its answer is refused on, so it opens once the synchronize is over. That answer now covers a merge
  another KeePass plugin runs as well, which nothing of KeePass's announces: the window does not
  open inside such a merge, and no answer is written inside it. `CA.md` §204.
- **The message that an authority was not kept waits for KeePass to finish what it is doing.** An
  answer the plugin cannot write is tried again for a few seconds and then given up, with a message
  sending the operator back to the KPG tab. That message was raised the moment the seconds had
  passed, which could be in the middle of a save or a synchronize of KeePass's own, and KeePass then
  waited for it: a save was measured standing still until the message was closed. The answer is
  still given up after the same few seconds, and the message is shown once KeePass is no longer part
  way through an operation. `CA.md` §204.
- **The authority chooser asks about every database even when asking about one database fails.** A
  round marked every database it would ask about before the first question, so a defect asking about
  one database left the other databases unasked, and unserved, until each was locked and unlocked.
  They are asked a moment later now, and the failure is still counted on the plugin's window under
  Tools.
- **The chooser warns before it is answered**: answer on one copy of the database, and synchronize
  before answering on another. Its button is **Keep this authority** rather than **Keep this one**.
- **The KPG tab shows a database whose every authority is retired as retired**, rather than as
  having no authority yet. Copies that each kept a different authority in the chooser, before their
  answers were synchronized, retire every authority, and the tab then sent the operator looking for
  a step they had missed. A delete, which retires an authority too, is shown the same way.
- **The window asking which authority to keep reads no more than the last eight megabytes of each
  audit file** for when each client was last seen. An audit that could not be set aside grows past
  that, and was read whole while KeePass's window waited.
- **An authority the operator chose while another write held the plugin's writer is kept once that
  write is done**, however long its save takes. It was tried for three seconds, while a save of a
  large database takes a minute and more, and the operator was then told it was not kept and sent to
  the KPG tab to choose again. A refusal that does not end by itself, Database Maintenance left open
  or KeePass busy with an operation of its own, is still tried for a few seconds and then told.
- **A database opened from a URL holding a character Windows forbids in a path is named by its
  file**, as KeePass names it. Its name threw, so the authority chooser asking which authority to
  keep failed as an incident under Tools without asking, and Choose authority on the KPG tab failed
  with a path error.
- **A lock closes the window asking which authority to keep**, as it closes a pairing or a renewal
  dialog, and unlocking asks again. KeePass locked under it, and it went on listing every
  authority's clients over the locked KeePass, modal over the window the operator unlocks in; and a
  choice whose database locked while it was being kept sent the operator to the KPG tab for a
  question the unlock was about to put again.
- **A retry of keeping the authority the operator chose stops when the plugin is let go.** It ticked
  once more as KeePass closed, and told the operator the authority was not kept.
- **Recreating or deleting the authority that fails part way tells the operator what may be gone.**
  The authority is retired before the records are taken away, and a failure in between was refused
  as though nothing had been removed, from a database that already served nobody.
- **A plugin that fails to start names the reason in KeePass's own box**, as a DLL missing beside it
  already did. It answered KeePass that it had not loaded, so KeePass left it out without a word and
  the reason was in the plugin's log alone, where it is still written. The log is made before
  anything else as the plugin starts, so a start that fails early has its line there too, and each
  step of the plugin's teardown runs whatever the step before it threw.
- **KeePass's start goes on past a defect in making the plugin's menu item**, which is left out of
  the Tools menu instead, and a dialog the plugin put a tab on is no longer held open by a defect in
  taking the tab off as it closes without KeePass announcing it.
- **A KPG tab that fails to build in a way the plugin does not expect is counted as an incident** on
  the plugin's window under Tools, and what the tab had made by then is let go of. It was logged as
  another dialog the tab could not be put on and never counted, and the controls, fonts and timer of
  the half-built tab were left to the garbage collector each time the dialog opened.
- **Nothing the plugin's own windows do ends in WinForms' error dialog.** Every handler on the
  window under Tools, the approval dialogs, the authority chooser and the KPG pages records what it
  did not foresee, as the plugin's other catch-alls do. Let through, such a failure could reach that
  dialog in the middle of a save or a lock of KeePass's own, which KeePass handles messages inside,
  and while it stood KeePass refused every lock and the gate went on serving reads.
- **A debugger attached stops wherever the plugin records a failure it did not foresee**, with the
  exception in hand, and continuing carries on as it would with no debugger: every such failure is
  caught, so a debugger was told nothing.
- **An audit line the plugin fails to put together is counted on its window under Tools**, each
  time, as the plugin's other failures it did not foresee are. It was logged once, and every later
  decision such a defect lost went unsaid.
- **A lock lets go of a database's keys and connections whatever closing the approval question
  did.** A failure there kept the host key and the authority in memory after the lock, kept the
  connections open and went on putting pairing requests in front of the operator.
- **A dialog the plugin could not note holds every write back until it closes.** It was left
  unwatched, so a revocation could land under Database Maintenance and be put back by that dialog's
  close.
- **Revocations pressed on the KPG tab land at OK whatever else fails there.** A failure while the
  clients were named for the audit dropped everything the tab held, revocations included.
- **A rule the grant editor could not store is never stored later.** It redrew before it stored, and
  a redraw that failed left the rule on the sheet, so the next edit wrote it, after the tab had
  reported it as not applied. A grant picker that could not be closed is reported as not closed,
  rather than as a picker that could not be opened.
- **A refusal until a date can be chosen across midnight on the eve of a certificate's last day.**
  Tomorrow was read more than once, and a midnight between two readings threw, so the choice went
  without a word and the renewal dialog stayed unanswered.
- **The audit is set aside at its bound only where its access control lists let it, whatever
  privileges KeePass's account holds.** In a KeePass started from a shell that enables the backup
  and restore privileges, as Git Bash run elevated does, a directory sealed for an append-only audit
  let the file be set aside and the previous file deleted, and then refused the next, so no decision
  was recorded from then on. A directory that lets files be removed and not added keeps the previous
  file too, which was deleted before the rename it then refused.
- **The plugin's log is set aside the same way**, so it goes on being written in a directory sealed
  for an append-only audit, which it shares by default. With the backup and restore privileges
  enabled it was given up for the session at its first roll there, and wherever its own ACL let it
  be removed, its previous file was deleted for nothing.
- **A `KEEPASSGATE_LOG_FILE` that is no path at all leaves the plugin's log where it would have
  been**, and the log's first line names the value. The log went on with no file, and nothing told
  the operator why.
- **The plugin's log is written again once it can be**, as the audit is, beginning with a line
  naming how many lines went unwritten. A single write it could not make, such as a write made while
  a program held the file without letting anybody write to it, ended the file for the session.
- **KeePass's window never waits on the audit file.** The lines for a pairing, a renewal or a
  program's revocation of itself that lands, and for the operator's revocation at **OK**, are handed
  to a writer of the plugin's own and reach the file in order with every other line. An audit on
  slow or unreachable storage held KeePass's window for its own write and for every connection's
  line ahead of it.
- **Nor on the plugin's log.** A line KeePass's own thread writes there, a line logged while a read
  holds that thread still among them, is handed to a writer of the plugin's own and reaches the file
  in order with every other line, so a log on slow or unreachable storage no longer holds KeePass's
  window for each line.
- **Closing KeePass waits two seconds at most for the audit's and the log's last lines**, so what is
  recorded and logged as KeePass closes reaches the files, and storage that does not answer holds
  the exit no longer than that.
- **Every certificate the gate refuses for a database shares one allowance in the audit**, rather
  than each counting against its own. A client keeps the certificates it renewed out of, and each
  brought a whole burst and rate of its own once it was revoked or had expired, so a client that
  kept them could write as many times the pace as it had certificates. No record names the client a
  refused certificate belonged to, so that allowance is apart from every client's own: a program
  keeping the certificates it renewed out of has one more allowance between them, however many it
  kept, and is recorded at up to twice its own pace, as `docs/audit.md` now states where it stated
  that they gave it nothing more. A client flooding on both pushes a line out of both files in about
  a quarter of an hour rather than half an hour.
- **No client is paced where the audit has no file to write**, as on an account with no local
  application data and no `KEEPASSGATE_AUDIT_FILE`. The pace keeps a client from rolling the file
  away, and with no file a client past its first thousand decisions was still held to ten a second.
- **An audit line's `at` is when it was decided, for a paced client too.** It was read once the
  client's wait was over, so a client past its allowance had its decisions and refused renewals
  stamped up to seconds after the rules or the operator's earlier answer had decided them.
- **A write or a read refused `412` is logged with its cause**, as a warning: the node no longer
  holding the tag named, an `If-Match` that does not read, an `If-Match` naming no strong tag, or a
  program the gate hands no tags. A write's `412` was logged as a node that changed whatever the
  cause, which sent an operator looking for an edit nobody made, and a read's `412` was written
  nowhere, so a program refused on its reads over and over showed nowhere at all.
- **A program's revocation of itself and a standing answer to a renewal rebuild neither the group
  tree nor the entry list**, which show neither, and the rebuild replaced any search results the
  operator had on screen. A standing answer that lands tells the Clients page, which draws the
  client's name red from it and went on showing it black until something else redrew the page.
- **The message at exit names the standing answers it lets go, and gives no cause.** It counted them
  and blamed KeePass being busy whenever they were given and nothing being written after them, which
  was untrue after a save that failed or a save made since, and promised a dialog for clients it did
  not name. It now names each certificate by the key the log names it by, and the log line names the
  authority each was given under.
- **Every save of a database writes the standing answers KeePass could not take**, the operator's
  own included. They rode on the plugin's own writes alone, so keeping an authority or pressing the
  KPG tab's OK and then saving went to the file without them, and the message at exit told the
  operator nothing had been written since. An answer is no longer written while Database Maintenance
  is open on its database, whose close took it away after memory had let it go, nor let go after a
  write whose file did not read back as written.
- **A later standing answer about a certificate is the answer that counts.** An answer KeePass could
  not take was written with the plugin's next write whatever the database held by then, so it went
  over the operator's own later answer, in the very write that had just put that answer there, and
  over an answer a synchronize brought in; and an answer until a date whose day had begun was
  written to refuse nothing. **Allow renewal** on such an answer was lost when a write landed before
  the settings dialog's OK. The waiting answer now gives way to anything written since it was given,
  and Allow renewal holds it back from every write until OK or Cancel.
- **A renewal refused in this session stays refused when an older answer until a date has passed.**
  An answer until a date that KeePass could not take, and whose day had begun, stood in front of a
  later "Refuse in this session" for the same certificate: the renewal dialog came up again on every
  request, and the clients page showed the client as refused by nothing.
- **An answer to a renewal given while Allow renewal waits for OK survives the OK**, and the clients
  page shows it. Allow renewal on an answer until a day that has passed lets the renewal dialog come
  up again before OK, and a refusal for this session given there was taken back by the OK as well,
  which had never seen it.
- **A standing answer KeePass was too busy to take is written by the next save even when the
  database's answer changed while the renewal dialog stood**, Allow renewal accepted or a
  synchronize among the changes. It was compared with what the database held when the dialog came
  up, so that save took the change for a later answer and let the operator's go unwritten.
- **A standing answer KeePass could not take is let go once its authority is recreated or deleted.**
  Held in memory until a write could take it, an answer about a certificate whose authority was then
  recreated or deleted was never written and never let go: it stayed held for the session, and the
  message at exit told the operator its client would be asked about again, which a client of a
  retired authority never is.
- **A write, a pairing or a renewal still in progress as KeePass exits, or still waiting for
  KeePass's thread when it closes, is logged as KeePass closing**, and the write is answered as
  failed. Each was answered as a timeout: the write logged as KeePass not answering in time and told
  `503 busy`, and a pairing or a renewal logged and audited as a dialog nobody answered, though no
  dialog was shown.
- **A pairing or renewal dialog that KeePass's exit takes away is in the audit as `unanswered`.**
  The line was written once the dialog's answer reached the waiting connection, which at an exit
  comes after the plugin has unloaded and stopped waiting for the audit's writer, so most exits
  under a dialog left no line. It is now written as a lock, a close of its database or the exit
  takes the dialog away. The waiting client is still told nothing at an exit: stopping the gate
  closes its connection before the answer exists, which [`PAIRING.md`](PAIRING.md) §308 now states,
  where it read as though every dialog taken away were answered `503 locked`.
- **A Windows logoff or shutdown is no longer held up by the message about standing answers never
  written.** KeePass unloads the plugin inside the session's end, and the message box waited there
  for an answer nobody was at the desk to give, until Windows gave up on KeePass. At a logoff or a
  shutdown the answers go to the plugin's log alone; an exit the operator starts still shows the
  message, and shows it once however often the plugin is told to stop.
- **KeePass's main window is hidden before the plugin tells of a standing answer lost at exit.**
  File, Exit closes the databases without redrawing the window, and the box naming a refusal of a
  renewal that no save took went up over it, so the window went on listing the closed database's
  groups and entries, titles, user names and URLs among them, until somebody pressed OK. With no
  database open, no inactivity lock cleared it. KeePass hides the window itself right after its
  plugins unload, and the plugin now takes that step before the box goes up.
- **A clients list emptied by revoking reads "No clients once OK is pressed."**, rather than that no
  client has been admitted to the database, which every client revoked there still reaches until OK.
- **The renewal dialog reads in fewer words**: "Approving issues a new certificate and saves this
  database. The certificate it holds now stays valid until the client gives it up.", "Profiles for
  the new certificate; uncheck any it should lose. The certificate it holds now keeps every one
  until it is given up:", and the countdown as the pairing dialog's.
- **The pairing dialog reads in fewer words**: what approving does, "Approving issues a certificate
  and saves this database. Revoke it later on the KPG tab.", what the list is, "Profiles it asks
  for; uncheck any it should not get:", and the countdown, "Times out in 115 s; nothing is issued."
  That the admission is saved before the client is answered stays in `PAIRING.md`.
- **The note under the KPG tab's pages reads "Changes apply on OK, then save the database."**, the
  same two things as before in fewer words.
- **A revocation or an Allow renewal that went through puts no sentence under the clients list.**
  The rows show it: a revoked row goes at once and a lifted name stops being red, and the note under
  the pages states that changes apply on OK. Only a revocation or a lift that did not go through
  puts words there, which leaves the list up to two lines it used to lose.
- **The line over the invitation code shows the minutes left and the identifier and nothing else.**
  That the code lives in KeePass's memory, that the first client to use it spends it and that Renew
  invite replaces it read the same on every visit, so they are the code box's tooltip now, and the
  client list has the line back.
- **With no code out, the clients page shows it in the empty code box rather than on a line over
  it.** The line stated what the box beside it already showed, and the client list has that line
  back. The gray text is never the box's text, so the copy button stays dead over it and nothing can
  copy it.
- **A renewal refused for this session shows on an open clients page at once.** The page draws a
  client's name red from every answer that refuses its renewals, and an answer for this session, or
  an answer the database could not take when it was given, is held in the plugin's memory, which
  nothing told the page about: the name stayed black until the page was drawn again for some other
  reason.
- **The access editor offers a profile named while its dialog is open.** A pairing approved over a
  group or an entry dialog can name a profile the database did not, and the editor read the
  database's profiles once, as the dialog opened: the new name was missing from its pick list, and a
  rule for a name put back stayed struck through as granting nothing. It reads them again when its
  tab comes forward and when a record lands.
- **A screen reader names every X on the KPG tab and the access editor by what pressing it does.**
  The columns of Xs on the clients, the profiles and the rules are headed by a painted bin, over a
  heading left empty, and a table names a cell by its heading and its row, so each X was read out as
  a row number and an X. The headings now hold Revoke, Remove profile and Remove rule, which are
  never drawn and take no room. The access editor's rule and profile pickers, and the renewal
  dialog's menu of ways to refuse, carry a name of their own as well.
- **On a Windows without Consolas the invitation code goes under the Invite button rather than past
  the page.** The code falls back to Courier New there, and at 100 percent a whole code no longer
  fits beside the button once it reads Renew invite, so the row ran 12 pixels past the tab. The box
  now takes a line of its own wherever a whole code does not fit beside the button.
- **The KPG tab's facts and the access editor's masks take the font of the dialog they are on.**
  Both were drawn in fonts made once, at the size the tab was built at, so on a dialog whose font is
  not the system's the bold values were smaller than the names beside them, and the masks smaller
  than the profiles.
- **The authority chooser and the clients page name UTC in the headings of their moment columns**,
  Created, Admitted and Last request on the chooser and Admitted and Until on the clients page, as
  the renewal dialog now names it beside its two moments. Every moment on screen is printed in UTC,
  and a bare moment read as local time. The chooser's Created is when the authority was made, where
  it read five minutes earlier.
- **The access editor's tooltips tell the operator what the row can do.** A profile cut in its
  column is shown whole on hover; an inherited row is no longer told to remove and recreate a rule
  it does not hold; a tab that cannot be changed, a history revision among them, no longer offers a
  choice or a Discard that does nothing; a removed profile's rule from above on a sealed node no
  longer promises that adding the name back puts it in force; and a revision's rules from above are
  named as what the groups grant now. Whether a rule narrows or widens the rule it replaces is
  judged by what each grants rather than by its letters, and a node deeper than the rules are read
  is named as such rather than as a broken rule above.
- **The access editor writes a node's rules back as they were written when edits cancel out.**
  Turning the seal on and off, or adding a rule and removing it, left the rules respelled, which the
  entry dialog takes for a changed entry, with a revision in its history, and a stored empty value
  read as a change as the dialog opened.
- **Creating and deleting an authority on one settings dialog leaves the database as it was.** The
  delete retired the authority the create had made, and OK wrote that retirement for an authority
  the file never held, a key kept for good that made the database read as a database that had
  retired every authority it had. Two recreates on one dialog did the same to the authority between
  them.
- **The clients page names a revocation and a lifted answer as waiting for OK**, which they do. The
  line under the list stated that the client could no longer reach the database, or that its next
  renewal raised the dialog again, while the dialog had changed nothing yet, and the plugin's log
  wrote the revocation and the lift down as they were pressed, where a Cancel left the lines
  standing. The log now names each as the dialog's OK lands it.
- **The Profiles page shows a stored list that will not read, and writes over it only when told
  to.** It showed such a list as naming nothing, with no warning, and its first Add or Remove at OK
  replaced the damaged value and every name it held. Add and Remove now stay off under a line
  stating that the list will not read, until **Replace it with a new list** is pressed, and the
  tab's OK leaves a list that turned unreadable while the dialog was open as it is.
- **A profile edit on the KPG tab takes back the code made on the dialog**, as Cancel does. The edit
  killed the invite button, but a code made before it stayed on screen, copyable and good, so a
  program could still pair against a list OK was about to change. A code kept by an earlier OK is
  not taken back and still pairs, and the band over the invite button now states so, where it told
  the operator to press OK and reopen the dialog to pair.
- **What the KPG tab and the authority chooser call clients are the clients the gate lets in.** The
  Recreate and Delete confirmations, the Profiles page's counts and the chooser counted every
  readable record, among them records of another authority, not for client use, not yet valid or
  expired, which the clients page marks as refused. They now judge each record as that page does.
- **The clients page takes away a record stored with no certificate.** A value under `KPG.Client.`
  with nothing after it was listed as a record that will not read, with an X that could never remove
  it. Only a hand-written or foreign file holds such a record.
- **Deleting an authority whose records outlived it asks in the words of what is there**: records
  that admit nobody, and nothing else changing. A Delete waiting for OK no longer shows the notice
  written for a create, to press OK and reopen the dialog to pair.
- **The authority chooser opened from the KPG tab reads the audit the plugin writes.** A relative
  `KEEPASSGATE_AUDIT_FILE` was resolved again against KeePass's working directory, so once that
  directory moved, every client's last request read as unknown or as another file's.
- **No stray key keeps an authority on the chooser.** Keep carried an access key, so a bare K typed
  while either button had the focus kept the selected authority and retired every other for good,
  and Enter on a focused Keep kept as well. Keep now takes a click or Space, as Approve does, and a
  database name holding `&` no longer makes a hidden access key on the pairing and renewal dialogs
  and the chooser.
- **The renewal dialog marks its two moments as UTC, and its refuse-until range runs where the
  operator is.** The moments read as local time with nothing marking them. The calendar ran from a
  local tomorrow to the date of the certificate's end in UTC, so far east of Greenwich the choice
  was grayed out a day early, and far west it offered a day whose refusal began after the
  certificate had stopped.
- **The pairing, renewal and refuse-until dialogs and the authority chooser scale their insets and
  gaps with the display**, where at 150 and 200 percent their text and widths grew and the space
  between them did not.
- **The Profiles page counts no rule in the recycle bin.** Nothing in the bin is reached through the
  gate, so its rules decide nothing, and the page counted them among the rules removing a name
  leaves inert and offered to put them back in force when the name was added again.
- **A KeePass that keeps a dialog's copy of a node's settings, or its database, as another type
  leaves the KPG tab on the group and entry dialogs read only**, with its reason, as a KeePass that
  renamed either does. The tab looked editable and refused every rule chosen on it as a copy the
  dialog had not made yet.
- **A group or entry dialog closed by another program while a grant picker is open no longer ends
  KeePass.** WinForms closed the picker after the dialog had gone, and the plugin disposed it inside
  its own close, which KeePass answered with its fatal error box before ending, without unloading
  the plugin. The picker is now let go of a message later, and what it held is dropped, since the
  dialog it was for has closed. An operator's own ways of leaving the dialog, a press outside the
  picker or Alt and F4, close the picker first and never reached this.
- **The clients page, the pairing dialog and the renewal dialog show every profile, whatever the
  length of its name.** A profile name may be sixty-four characters with no space in it, and on the
  clients page a name wider than its column pushed every profile after it below the row, where
  nothing drew it: a client holding `ops` after a long name showed no `ops` to the operator deciding
  whether to revoke it. Each profile now keeps a line of its own, a name too long for the column
  ends in an ellipsis, the mark "(removed)" is never the part that is cut, and the row's tooltip
  names every profile whole, marked as the row marks it. On the pairing dialog a row of wide letters
  ran past the edge of the list, and the mark after the name, "(new)" or "(removed)", was the part
  cut off, so an operator could approve a name without being told that approving adds it or gives it
  back to other clients. The list is now as wide as its widest row, and the dialog grows with it for
  such a name. The renewal dialog's list of the profiles a client holds is widened the same way,
  where such a name ran past its edge and two names alike but for their ends looked the same. The
  authority chooser's list of clients names each client and its profiles whole in the row's tooltip,
  where it showed no tooltip and a name its columns cut was shown nowhere.
- **KeePass's main window stays disabled under the plugin's dialogs**, the authority chooser, the
  pairing and renewal dialogs and the window under Tools. None of them holds KeePass's periodic
  triggers off, so a trigger that synchronizes or saves ran inside such a dialog and ended by
  enabling the main window behind it, where the operator could open the database settings, edit
  entries or close the database while the plugin's question still stood.
- **The message after a port change tells the operator that clients pair again**, rather than that
  they have to be told the new port. PyKeePassGate keeps the port it paired against and offers no
  way to change it, as the getting started page already stated.
- **A port typed outside 1024 to 65535 on the Tools window is refused rather than moved into the
  range.** The box held itself to the range, so 80 was saved as 1024 and 70000 as 65535 without a
  word, and the refusal written for the number could never be shown.
- **OK on the Tools window writes the port in its box while `KEEPASSGATE_PORT` names no port.** The
  next start then takes nothing, and the box offers 51776, but OK on it untouched answered that
  nothing had changed and wrote nothing, so the default was the one port the window could not choose
  over the variable.
- **Tab on the Tools window reaches OK before Cancel**, as on every KeePass dialog.
- **Windows is the only platform the plugin is made for, and the documentation now states it.**
  KeePass 2.x also runs under Mono, on Linux and macOS, and under Mono 6.8 the plugin does not load,
  because it asks Windows itself for KeePass's thread as it starts. `docs/getting-started.md`.
- **The operator's pages name what a client's rules do not keep from it.** Global auto-type chooses
  an entry by its title, so a program holding `U` can rename an entry after a window it controls and
  have the password typed there, and a click in KeePass's entry view opens a web address in an
  entry's notes, title, user name or custom field as Open URL does, `docs/access-control.md`.
  KeePass's own **Policy** options govern the person at the keyboard and not the gate,
  `docs/architecture.md`. And a client learns some of what its rules hide: a group it may not reach
  is named by the identifier of what it is shown inside it, a group it may remove and not list is
  refused `409` while it holds something, and an `If-Match` that cannot hold tells it which names an
  entry carries, as the routing document's `Unreachable`, `Conflict` and `IfMatch` state.
- **`docs/getting-started.md` names what removing the plugin leaves behind**, and starts the install
  from a published release.
- **The client's messages and the documentation name the authority** wherever "one" stood for it,
  and no longer assume two copies or two authorities.
- **The documents no longer promise that a retired authority is retired in a backup, or that an
  empty mask closes a subtree whatever lies below it.** A retirement keeps a copy synchronized or
  merged in from serving the old authority, but a copy opened on its own still serves it and every
  client it admitted, so the recovery from an authority no longer trusted now names recreating or
  deleting the authority in such a copy as well. An empty mask grants a profile nothing from there
  down only until a nearer rule below names the profile again.
- **The documents no longer promise that the recycle bin stays out of a client's reach whatever
  happens to the database.** The bin the gate leaves out is the group the database names as its
  recycle bin when a request is served, and no other group. A synchronize or an import keeps one
  copy's choice of bin, so where both copies had a bin, the group that loses stays in the database
  as an ordinary group, and a client reaches it, with everything deleted into it, under the rules
  where it sits: for a bin KeePass made under the root, the root's. After a synchronize or an
  import, check which group Database Settings names as the recycle bin, and empty or delete every
  other group that was a bin. `DESIGN.md` §138.
- **Every method that reads or writes one group or entry with its tag takes the retry budgets and a
  `connection_timeout`**, keyword-only and for that call alone: the reads of a group, an entry, a
  field or an attachment and the listings of fields and attachments, `head`, and every update,
  removal, strip and field or attachment write. `send` and `get` take a `connection_timeout` for one
  call too. A program wanting its own budget for such a call needed a second client, or `send`,
  which hands back no read's tag.
- **The command line has a command for every route, heads included.** `pykeepassgate head` asks any
  route a read command asks, `head entry <uuid>` and the rest, with HEAD, reading nothing, and
  prints the tag it answered with, as `etag` under `-o json`. The reads of one group or one entry
  take `--if-match` as the writes do, and so do the library's typed reads, as `if_match=`, where
  only `get`, `head` and `send` took a condition.
- **`pykeepassgate --version` names the client's version**, the half of the comparison a client and
  a plugin are paired by that the command line could not show, beside the gate's that `status`
  prints.
- **`refs.resolve_entry` resolves every string of an entry together**, each entry they name read
  once and the entry itself not again, and names each string `protected` that a protected value went
  into. `show --resolve` uses it, so a password a URL borrows by reference is marked `(protected)`
  and listed under `protected`, where it printed unmarked, and an entry several strings borrow from
  is read once rather than for each. `refs.resolve` answers a reference to the entry a value came
  from out of that entry, where it read the entry again.
- **`refs.resolve` refuses a value that takes more work than it spends**, with `Unresolved`: more
  than a thousand compilations, `refs.COMPILES`, or more than 4 MiB, `refs.CHARACTERS`. Strings that
  name each other in wide layers are compiled once for every path through them, so 34 short strings
  took 37 seconds and a few more never finished, and nothing bounded it. Folding and replacing take
  a pass over the text where they took a pass per character and per occurrence, and a long string in
  an entry of many fields is compiled in time that grows with the string alone: each field's
  placeholder was looked for by folding the case out of the whole string again, so a string of a few
  hundred KiB beyond ASCII in an entry of a few hundred fields took 0.4 seconds a compilation and
  minutes inside the limit on compilations. What resolves to what is as before.
- **An entry read without `expires` is an answer PyKeePassGate cannot read**, `ProtocolError`, as
  the document requires the member on every read and the client refuses any other required member
  missing. It was read as a gate answering nothing about the expiry, an `AttributeError` from
  `entry.expires`, and `show` left the line out.
- **An expiry whose instant in UTC falls outside the years 1 to 9999 is refused as such**, a
  `ValueError` from the library and exit 2 from `--expires`. `9999-12-31T23:00:00-05:00` parsed, and
  moving it to UTC raised `OverflowError`, which the library's documents do not name and which left
  the command line as a traceback.
- **An identifier or a name that names nothing is refused before anything is dialed**: an empty
  identifier or name, and text UTF-8 cannot encode, such as a lone surrogate from argv. The library
  raises `ProtocolError`, and the command line refuses the argument, exit 2. `groups --under ""`
  listed the whole database, which is another question and another grant, `entries --group ""` asked
  for `/groups//entries`, and a surrogate left as a `UnicodeEncodeError` traceback.
- **A pairing waits at least six minutes for the operator's answer, whatever `connection_timeout`
  is**, as a renewal already did. `pair --connection-timeout 30` hung up on an operator who took
  longer, after the invitation was spent and the record written, leaving a record for a key nobody
  holds. The hello still keeps the timeout given.
- **A renewal opens a kept identity with the password it was given, and calls a kept identity it
  could not present what it is.** An identity at `<dir>.retired` under a password, beside an
  identity whose key needs none, was opened with no password at all, and every renewal was refused
  with the claim that the gate still admitted it, though the gate was asked nothing; so was a kept
  identity that would not load.
- **An identity opened by a relative path renews beside its own directory**, `.` and `..` among
  them. `.` raised a bare `ValueError` out of every renewal, after `pair --directory .` had been
  accepted, and `..` kept the two directories a renewal makes in the working directory, inside the
  identity's own. An identity at a root is refused a renewal with a `StorageError` naming what to do
  instead, which is keeping it in a directory of its own.
- **Every file PyKeePassGate stores is flushed to the disk before it is counted written.** A renewal
  takes the staging copy away and, once the gate takes the old certificate back, the retired copy
  too, and nothing was flushed: a power loss within seconds of a renewal that reported success could
  leave the identity's files empty, with no copy left and the old certificate revoked. On POSIX the
  directories that hold an identity are flushed as well, since a file's name is its directory's data
  there, and a power loss could take away the names a first pairing made, or the copies a renewal
  keeps beside the identity while its files are written over: each directory PyKeePassGate makes is
  flushed into the directory above, and each directory it writes an identity into once the files are
  in it, and a directory that cannot be flushed is a `StorageError`.
- **PyKeePassGate writes a key only into a regular file of its own, narrowed first.** A file already
  there was narrowed after the key went in, so a re-pair over a widened identity held the new key at
  the old mode until then, and a narrowing refused came with the key already written. A hard link at
  a file's name passed the check that holds the file to its name, and the key went into the file it
  named; a file another account owns, in a directory shared on purpose, received the key before the
  narrowing failed; and a FIFO swapped in after the look made `prepare` wait for a reader forever.
  Each is now refused before anything is written, and `fetch` writes the same way.
- **A renewal refusing a shared directory beside the identity names what mends it**: removing
  `<dir>.renewing` or `<dir>.retired`, or making it this account's alone. The refusal named
  `--allow-shared-directory` on `pair`, which never waives either, and under `renew` named only
  `pair` for the identity's own directory, where `renew` takes the flag as well.
- **A `gate.key` of the wrong length is a `StorageError` naming the file**, as `identity.pem` and
  `authority.pem` already are. HMAC takes a key of any length, so a gate key a re-pair cut short
  named every connection under the wrong key, and every call failed as an EOF in the handshake,
  which the client explains as a database not open or an authority recreated.
- **A pairing or a renewal refused `503 busy` names the database's list of profiles among the
  causes**, the cause that does not end until the operator repairs the list. The client gave only
  causes that end by themselves, and a renewal was told what any route is, that asking again shortly
  is safe, so a program waited out its whole budget for a list that would not read. An ordinary
  route's busy message names the busy that waits for the operator's save as well.
- **PyKeePassGate reads `profilesUnreadable` on the identity route**, as
  `Identity.profiles_unreadable`, and `pykeepassgate whoami` prints a `profile list` line when the
  database's list of profiles will not read, in which case every profile on the record is among the
  removed profiles until the operator repairs it. The stand-in gate's `identified(...)` answers the
  route as the plugin does, `profiles_unreadable=True` among it. An identity without the member is
  an answer the client cannot read, `ProtocolError`.
- **PyKeePassGate refuses a host nothing could dial where it is given**, with a `ValueError` naming
  `host`, and `--host` as an argument, exit 2: a host that is not text, or empty, and for the `dial`
  a client has unless given another, a name `socket` could not encode to resolve, such as a label
  over 63 characters or a lone surrogate. Each left the first call as `UnicodeError` or `TypeError`,
  naming nothing, and the command line printed a traceback.
- **Every exception PyKeePassGate raises survives being pickled as what it was**, which a process
  pool does with an exception raised in a worker. A copy of `RenewalTooEarly` or `IncompatibleGate`
  could not be made at all, and `Withheld` came back as a sentence built around its own message,
  with whether it was a listing's and what stood for it gone. `Withheld` keeps both now, as `listed`
  and `through`.
- **PyKeePassGate holds a path it sends to RFC 3986's grammar**, an absolute path and a query of the
  characters the gate takes as they stand and escapes of two hex digits, and refuses anything else
  with `ProtocolError` before dialing. Only a space, a line break, a tab and a null were refused, so
  a control, a quote, a hash, a brace or a stray `%` given to `send` or `get` spent a connection and
  came back as the gate's `400`.
- **PyKeePassGate refuses a body that is not UTF-8, or that is nested past the decoder's stack, as a
  body it cannot read**, with `ProtocolError`. A body that was not UTF-8 was decoded leniently, so a
  value came back holding U+FFFD where its bytes were, as though it were the value stored, and a
  hundred thousand bytes of `[` raised `RecursionError` out of every call, past `except GateError`.
  A `client.json` nested that deep is the `StorageError` any unreadable file is.
- **PyKeePassGate reads the numbers in an answer as digits and nothing else**: the status as three
  of them, and `Content-Length` and `Retry-After` as RFC 9110 writes them. Python's `int` took a
  sign, an underscore and digits of any script, so a negative `Content-Length` counted as met and a
  body cut short of it as whole, and a `Retry-After` of more digits than a `float` holds raised
  `OverflowError`, which is no `GateError`, from any peer of a pairing. A version part of more
  digits than `int` reads raised `ValueError` the same way, and is now a version the client cannot
  compare.
- **PyKeePassGate refuses a socket its `dial` hands back that TLS cannot use, and closes it**: a
  datagram socket is a `TypeError`, as anything but a connected stream socket is, and a socket never
  connected is a `TransportError`, as a closed socket is. The first raised `NotImplementedError` and
  the second a bare `OSError` once TLS had wrapped it, neither of them an error the client promises,
  and each left its socket open.
- **PyKeePassGate refuses to connect over a TLS context offering anything but TLS 1.3**, before it
  dials. Every context it makes already offered TLS 1.3 alone, so only a program handing
  `transport.connect` a context of its own that offers an earlier version is refused, with
  `ValueError`.
- **A renewal takes nothing beside a profile for its own but an identity of this client's.** It
  keeps the identity it renews from at `<directory>.retired` and the renewed identity at
  `<directory>.renewing`, and took whatever identity it found at either for an identity a renewal
  had left: renewing `work` revoked a separately paired profile `work.retired` on the gate and
  removed its files. Either is now this client's only when it carries this client's key, and
  anything else stops the renewal before anything is asked, untouched.
- **`fetch` writes an attachment only its owner may read**, `0600`, narrowing a file already there
  before writing into it and refusing a link at the name, exit 2, as the identity's own files are
  written. It wrote through `Path.write_bytes`, which created the file readable by every account
  under the usual umask, left a file already there as open as it was, and followed a link to
  wherever it pointed.
- **A value piped in loses its carriage return on every platform**, as it did on Windows alone:
  elsewhere a line a Windows program wrote reached the gate with the carriage return still on it,
  and a password was stored with it.
- **`revoke` whose files will not all go still reports the revocation**: what it gave up and the
  admission key, with the directory to remove named on standard error and exit code 1. It printed
  only the file's `StorageError`, so a revocation that landed read as refused.
- **A key password is asked for at the terminal whatever standard input is**, so a value or an
  invitation piped into a command sits beside a key password typed at the terminal, where every pipe
  was refused as no terminal. Input from the null device is still no terminal, and a process started
  with no standard input at all is refused as input that ended, where it raised `AttributeError`.
- **The stand-in's `tag` and `written` take an entity tag and nothing else**: visible ASCII between
  two quotes, with no quote inside. `tag` took a quote inside, and `written` took anything, though
  its tag is the tag a later `If-Match` sends back.
- **The stand-in gate refuses what the plugin refuses before any route**, with the plugin's status
  and reason: a head over 8 KiB, a target over 2048 characters or a target that is no path the
  plugin takes, `..` among them, a version other than HTTP/1.1, a request without a `Host`, and a
  body over 1 MiB, beside the repeated header and the control character it already refused, and a
  refused `HEAD` comes without content. It used to hand all of them to the handler, so a program
  that sent a name of `..` or an attachment too large passed its tests and met the refusal only
  against KeePass.
- **The stand-in gate answers the status route itself**, with `FakeGate.version`, the client's own
  version unless a test sets another, so a script need not answer the request the client now makes
  first. `None` hands the route to the handler as before.
- **The plugin is compiled at C# 13**, and the build needs the .NET SDK 9 or later. Nothing it does
  changes: the compiled plugin differs only in caching every delegate it makes from a static method,
  in a holder class the compiler nests inside each class making them, rather than making the
  delegate at every use, and in an attribute the compiler adds to the module.
- **Dependencies**:
  - Microsoft.OpenApi and Microsoft.OpenApi.Readers from 1.6.30 to 1.6.31
  - Newtonsoft.Json from 13.0.3 to 13.0.4
  - SharpYaml from 2.1.1 to 2.1.5

**Known limits.** What the plugin keeps in a database holds in KeePass 2.62 or later with the plugin
in it, and only there. Other programs open a paired database, KeePassXC, KeePass before 2.48 and
programs on Android among them, and nothing detects what they do to it. So a paired database is
saved and merged only in KeePass with the plugin in it, and after any change made anywhere else the
Clients page, the Profiles page and the Certificate Authority page are where to look, and after a
save in a program that deletes rules, the rules on every group and entry that had any.
[`CA.md`](CA.md) §204 has what was measured, and [`docs/clients.md`](docs/clients.md) the operator's
account.

- **A merge in another program can undo a revocation.** A revocation is a key that no KeePass merge
  takes away, but merging an older copy into the paired database in KeePassXC, from 2.4.2, takes
  away every revocation written since and puts back the record it emptied, so a revoked client is
  admitted again with everything it had. A Keepass2Android merge keeps every revocation and can give
  an admission record and the list of profiles the older copy's values. Saving in KeePassXC from
  2.4.1 to 2.8.0 or in KeePass 2.47 keeps every key the plugin wrote and its value, and usually
  drops the times they were written at, so a later synchronize in KeePass can bring back a removed
  profile or a standing answer to a renewal.
- **KeePassXC's merge can replace the plugin's data.** A KeePassXC merge, from 2.4.2, replaces the
  custom data of the database it merges into with the other copy's, whole, whenever the other copy
  was read in a later second, which a copy chosen to merge from nearly always is. Merging an older
  copy into the paired database takes away the retirements and admission records written since as
  well, and puts back the older value of every key changed since, the list of profiles among them,
  so a replaced authority and a removed profile come back. A merge either way keeps a group's access
  rules as they were in the database merged into, however the other copy narrowed them.
- **Android programs can delete the rules kept on groups and entries.** A save in KeePassDroid 2.7
  was measured to delete the access rules on every group and entry, and a save in KeePassDX 3.2.0 or
  3.3.0 the rules on every group, without moving the modification time of the group or entry, while
  a save in KeePassDX 4.5.8 or Keepass2Android 1.15-r6 keeps them. Releases not named here were not
  measured. A group or entry left without its rules answers each profile with the nearest rule above
  it, or refuses a profile no rule above names, and its **Refuse any profile not named here** check
  mark goes with the rules, so wherever they narrowed what a group above grants, a client reaches
  more. A KeePassDX merge, in 4.5.8 and 3.2.0, puts the arriving copy's rules on a group or an entry
  whichever copy is newer, so an older, wider rule can arrive.

## 0.1.0, 2026-10-25

The first version, so there is nothing earlier to describe a change from: everything in it is new.

- **The plugin**: a KeePass 2.x plugin serving an HTTP API over mutual TLS 1.3, with every database
  its own certificate authority, whose authority and host certificate are issued together for a
  hundred years.
- **Pairing**, by which a program holding an invitation from the operator becomes a client of one
  database, approved on KeePass's own screen, with a certificate lasting as long as the operator
  picks, a day to a year, from what the program asks for. Its dialog, and the renewal dialog below,
  come up in front without taking the keyboard, no key approves either, and a lock closes either as
  unanswered.
- **A client's certificate from start to end**: the **KPG** tab warns before one expires, a program
  renews its own on an approval dialog like the pairing one, which the operator can refuse once,
  in this session, until a date or forever, and the **Clients** page shows such an answer in red
  and takes it back from the row's menu, a program can give its own up, and the records of
  expired certificates go with the plugin's next write of its own: a pairing, a renewal, a
  revocation or a change to the authority.
- **Access rules** on groups and entries, written on the **KPG** tab, and an audit file of every
  decision they make, every pairing and renewal the operator answers, and every client revoked,
  which the plugin opens with the right to append and no other.
- **The API**, whose routes [`openapi.yaml`](src/KeePassGate/Spec/openapi.yaml) declares: a
  database's groups, entries, fields and attachments, who the caller is and what it may do at a
  group or an entry, and which version of the plugin is answering and the commit it was built from.
  An update naming only what a node holds already writes nothing, and a node that goes away under a
  request is answered as gone, or as locked, never as empty. A read of one group or one entry
  carries an `ETag` to a client whose rule may read all of it, the same across a restart, a change
  answers with the tag it left in its body, and a request carrying `If-Match` is answered `412` and
  changes nothing when the node no longer holds what the tag says.
- **PyKeePassGate**, the reference client, as a library and as a command line. Each refusal is an
  exception saying what to do next, and each word a `503` carries has a budget of its own to wait
  it out with; a value the rules withhold is raised as withheld rather than read as empty; nothing
  it hands back prints a value; its key can be kept under a password; a program can make the
  connection it goes over; field references are followed as KeePass follows them, under the
  client's own rules; `pykeepassgate.testing` is a stand-in gate for the tests of a program
  built on it; the command line has a command for every route, each printing lines for a person
  or, with `-o json`, one document for a program; and a write can be made against what was read,
  with the tag a read hands back. It is published on PyPI as `pykeepassgate`.
- **A package for the release**: `build.ps1 -Task Package` zips the plugin and everything it loads,
  with its license and notices, beside a `SHA256SUMS`.

[`docs/`](docs/README.md) says how to use all of it.
