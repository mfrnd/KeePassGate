# The plugin

Traps in KeePass, .NET Framework and Windows that the code here depends on, and the rules that
follow from them. `FINDINGS.md` section 28 has the measured facts with the tests that hold them, and
`DECISIONS.md` the decisions, under "The transport and defects", "The API" and "Decisions by
component". `Ui/AGENTS.md` has the traps of the dialogs.

## KeePass's thread

- **KeePass's data is read while its thread is held still, and changed in a turn on that thread.** A
  read at any other time misses nodes while KeePass moves the tree, and nothing shows it.
- **Work for that thread goes through the one queue, `ControlUiThread`, never `Invoke`**, with a
  bounded wait for its start. It starts on `Application.Idle`, since a posted message overtakes the
  operator's input and every timer.
- **Nothing left for after a hold reads the database**: no lookup, no rule, no node's name. Values
  are read after the hold, from the objects the view kept, because KeePass replaces those and never
  changes them in place.
- **KeePass's save, merge, export and XML Replace pump messages.** A handler can run inside them, so
  a write is refused there. An open dialog raises neither of KeePass's two busy signals:
  `GroupDialogs` is the check for dialogs.
- **KeePass's thread never waits for the audit's file or the log's**, but for two seconds at exit.

## Writing and saving

- **`DatabaseWriter` is the only place a request writes.**
- **`MainForm.SaveDatabase` reports nothing.** A write counts only when `PwDatabase.Modified` is
  false and the file's hash matches afterwards. `500 not saved` was taken back out; `500 not
  verified` was not.
- **A dialog that holds a copy puts it back as it closes** and undoes a write made meanwhile: the
  group dialog and the entry dialog at OK, Database Maintenance however it is closed. Test such a
  write by pressing OK, saving and opening the file again.
- **A merge never removes a key and never reads a value** in the database's custom data, and other
  programs replace or delete custom data. This is why nothing of the plugin's is kept there.
- **KeePass's modification time is not a version**: changes share it, a file keeps whole seconds,
  and a merge can change a node without moving it.
- **A locked document closes with an empty path.** `PwDocument.LockedIoc` still has it.

## Values

- **`ProtectedString.ReadString` ends the protection of the value in memory**, and a protected
  string made from text never has any. `StoredStrings` and `StoredBinaries` are the ways to read. A
  comparison uses `ProtectedString.Equals`, which leaves the object as it was.
- **KeePass can change the way it keeps an attachment at any read**, so the way is checked at every
  piece and never remembered.
- **KeePass's dictionaries sort by the culture of KeePass's thread.** A lookup under another culture
  misses keys that are there, so every connection runs in the culture of that thread. Paths are
  compared with `KeePassPaths`, never with `OrdinalIgnoreCase`.

## Certificates and TLS

- **`X509Chain` pins nothing** and downloads from addresses a peer wrote into its certificate.
  `AnchorPin` builds no chain.
- **`new X509Certificate2(byte[])` also takes a PKCS#12** with a private key. Take the digest of
  `RawData` after parsing and refuse a difference.
- **`Thumbprint` is SHA-1.** An admission is keyed by SHA-256 over `RawData`.
- **`NotAfter` cannot hold the year 9999** in a time zone ahead of UTC. The authority and its host
  certificate last a hundred years for that reason. A client's certificate lasts the days the
  operator picks, and a responder's ninety.
- **Names in a certificate are never read with `Format` or `GetNameInfo`.** Read the ASN.1 tags.
- **Bouncy Castle turns an exception of a server callback into a TLS alert**, so a defect here looks
  like a failure of the peer. `GateTlsServer.Failure` keeps the first.
- **An `EphemeralKeySet` key does not work with SChannel.** A key given a file to make it work would
  reach the disk.
- **Every connection has a thread of its own**, never a pool thread: KeePass's Argon2 waits for the
  pool on KeePass's thread.
- **A connection's deadline is dropped before the write**, since no sum of timeouts bounds a save.

## Routes

- **The router asks the rules, before the body is checked**: for a read inside its hold, for a
  change on arrival and again inside its turn. A handler that takes or hands out a value asks about
  `protected` through the one helper, which records a refusal. `VaultHandlers.Sight` asks how far
  the caller may read and records nothing. A listing also asks for each item it shows.
- **`x-kpg-verb` is required on every operation.** `none` is a decision and not a missing value.
- **A decision's audit line is composed where the decision is made** and written once KeePass's
  thread is free.

## The package

- **`ProductName` has to be exactly `KeePass Plugin`**, or KeePass skips the DLL without a message.
- **Every DLL the build puts out ships**, those a dependency needs included, in a folder of the
  plugin's own. A new dependency needs a license that MIT code can ship with, which rules out LGPL,
  and its assemblies are counted against the comparison in `DECISIONS.md` under "The API".
