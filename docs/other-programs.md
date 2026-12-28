# Other programs that open the database

<!-- cspell:ignore keepassdx KeePassium -->

A KeePassGate database is a single file, and everything the plugin knows about it is inside that
file: the authority, every program let in, every revocation, the profile names, the rules, the
answers to a renewal and the recycle bins, each an entry of the plugin's own group,
`KeePassGate (internal state)`, which is the **store**. KeePass with the plugin is not the only
program that writes the file. A second
computer, a phone or another password manager can save it and merge it too, and each save and each
merge either carries the plugin's entries through or loses some of them. This page lists what was
measured of each program.

## Criteria for a compatible program

**A program is compatible when measurement shows all three:**

1. **Its save keeps everything the plugin keeps**: every entry of the plugin's group, with its
   fields, their protection and the entry's history, and every deletion record, the note KeePass
   keeps of an entry deleted for good so that a merge does not bring it back.
2. **It merges, or asks, before it writes over a file that changed underneath it.** A program that
   saves its own older copy over a newer file throws away whatever was written since.
3. **Its merge keeps what KeePass's own Synchronize keeps**, in every place the plugin relies on.

Compatibility is measured and never chosen. A program that loses something only
when a question it asks is answered a certain way can be compatible, with that answer named as a
condition.

## Statuses

| Status | Meaning |
| --- | --- |
| **Compatible** | all three hold in every sequence measured, with nothing to keep to |
| **Compatible with conditions** | all three hold as long as every condition named is kept. A condition broken costs what an incompatible program costs, for that save |
| **Incompatible, as measured** | a criterion failed when measured, and no condition was found that makes it hold |
| **Not measured** | nothing is known either way, so the advice for an incompatible program applies |

### The cost of an incompatible program

**A program that writes its own older copy over the file** leaves the file as that copy plus the
change made in it. Everything any other program wrote since that program opened the file is gone,
KeePass with the plugin among them, and nothing in the file shows it:

- the changes made elsewhere meanwhile to the operator's own entries, added, changed or deleted;
- a client revoked meanwhile is admitted again;
- a certificate taken away meanwhile works again;
- a client paired meanwhile is refused, and has to pair again;
- a profile name added or removed, a rule and an answer to a renewal go back to what they were.

**A merge that keeps no deletion record** lets a copy that still holds a deleted entry bring it
back at a later merge: an entry of the operator's that was deleted, and an entry of the plugin's
group that was deleted by hand, which then counts again. An admission brought back that way admits
its client again.

**KeePass with the plugin goes on serving the copy it holds** until it loads the file again. While
it holds the database unlocked, its next save notices the changed file and asks, and Synchronize
there brings both copies' changes together again. Once it has loaded the overwritten file, at an
unlock for instance, the loss is its own as well.

**Reading alone is not known to be safe.** Whether opening and looking at a database writes the
file was not measured for either incompatible program, and both write without being asked in
ordinary use: KeePassDroid saves a delete at once, and its editor's Save writes even with nothing
changed; KeePassDX saves every edit at once by default, a confirmation with nothing changed
included. So a database KeePass with the plugin serves is best not opened in an incompatible
program at all.

## The programs

| Program | Release | Status | Conditions |
| --- | --- | --- | --- |
| KeePass | 2.62 | Compatible with conditions, and the reference the others are held against | Copies are brought together with Synchronize; Overwrite is never the answer to a changed file; Save As never goes over the open file |
| KeePassXC | 2.8.0 | Compatible with conditions | Overwrite is never the answer to a changed file, nor Ignore followed by a save; what another copy deleted comes back in its merge |
| Keepass2Android | 1.15-r6, 1.16-r2 | Compatible with conditions | "No, overwrite" is never the answer to "Merge changes?"; "Always merge on conflict" is a setting of each installation; changes saved while the server is out of reach wait until "Synchronize database..." |
| KeePassDX | 4.5.8 | Incompatible, as measured: criteria 2 and 3 | none found |
| KeePassDroid | 2.7 | Incompatible, as measured: criteria 2 and 3 | none found |
| Every other program and release | | Not measured | |

The measurements are on the branch `spikes/storage-survival`, each report under `papers/ground/`
by the name given below.

**KeePass 2.62.** The plugin's own end to end tests run it with the plugin: a save over a file
another copy replaced asks, Synchronize writes both copies' changes and Overwrite loses the other
copy's. Its window, run without the plugin as well, asked before every save over a changed file,
Save As alone excepted, which writes with no question about the change (`measured-desktop-windows`,
`measured-decided-store`). Beside the three conditions, its own commands that take away what the
plugin relies on: the deleted objects page and the history page of Database Maintenance, XML
Replace, and Delete Duplicate Entries after an import or a copy of the plugin's entries. Its File,
Import of a copy of the same database preselects Create new IDs, which brings none of the copy's
decisions over, as the advice below describes.

**KeePassXC 2.8.0.** Its window reloaded a changed file by itself or asked before writing, in
every sequence run (18 runs). Its merge, run through its command line in 2.4.2, 2.6.6, 2.7.12 and
2.8.0 as well, kept every entry of the plugin's group and carried no deletion record over: an
entry of the operator's deleted in a copy comes back, and an entry the plugin replaced comes back
and stays out of force (`measured-desktop-windows`, `measured-store-as-a-whole`,
`measured-decided-store`, `measured-rules-cut-parts`).

**Keepass2Android 1.15-r6 and 1.16-r2.** Run on an Android 11 emulator over two files the plugin
wrote, with 1,198 entries in its group and fields of up to 25,032 characters: every save and merge
kept every entry of the plugin's group with its protection and history, and every deletion record,
and so did an edit and a record edited by hand in its own code, compiled for the desktop. The plugin
read each result as it read the file opened, or as KeePass's own Synchronize of the same two files.
"Merge changes?" came before anything was written, on the phone's own storage and over WebDAV, in
every run that reached it: one WebDAV run ended first in a crash of the program's own, its
[issue #1936](https://github.com/PhilippC/keepass2android/issues/1936), and wrote nothing. "Yes,
merge" gave KeePass's result line for line. Its own code, compiled for the desktop, ran 1,050 saves
and 1,050 edits that kept every entry, and 2,400 merges with no difference from KeePass's
(`measured-k2a-store`). "No, overwrite" puts the
phone's older copy over the file (`measured-overwrite`, `measured-k2a-synchronize`). "Always merge
on conflict" takes the question away and merges every time, losing nothing measured, but it belongs
to the installation: a phone set up again, or another phone, starts with it off and asks again. A
change saved while the server is out of reach waits in the phone's cache with no message, and
nothing sends it by itself once the server is back (`measured-k2a-background`). Its Synchronize
keeps a single recycle bin, chosen as KeePass's own Synchronize chooses it, and in the 24 files it
wrote every entry of the plugin's group that either copy held and no deletion record names arrived
intact, the records of bins among them (`measured-bins`). 1.16-r2 ran through the same cases and
ended in each as 1.15-r6 did, the crash of issue #1936 included, which it still has
(`measured-k2a-1.16-r2`).

**KeePassDX 4.5.8.** It wrote its older copy over a replaced file at its next save in 22 runs of
22, its warning, where it appeared at all, offering OK alone. Its merge applies a deletion from the
other copy and keeps no record of it, so a third copy brings the entry back: entries of the
plugin's group deleted in a copy came back in 691 of 1,000 histories of three copies, run in its
own code. A merge can also never end. A save in it keeps every entry of the plugin's group
(`measured-keepassdx`, `measured-source-harness`). Its "Merge from", and its merge after a change
made outside it, keep a single recycle bin, chosen as KeePass's own Synchronize chooses it, and in
the 24 files they wrote every entry of the plugin's group that either copy held and no deletion
record names arrived intact, the records of bins among them. In 5 of its 18 merges by "Merge from"
an entry KeePass had deleted in the copy KeePassDX opened came back to its group, where the gate
serves it as any other entry (`measured-bins`).

**KeePassDroid 2.7.** It saved its older copy over a changed file without a question in 3 runs of
3, and it has no merge. A save in it keeps every entry of the plugin's group. Run on an Android 11
emulator (`measured-overwrite`, `measured-android`).

### Not measured

- **KeePass releases other than 2.62**, and two KeePass instances with the plugin writing a single
  synchronized file.
- **KeePassXC releases other than 2.8.0**: their merge was run through the command line, their
  window, where the second criterion is decided, was not. Nor, in 2.8.0, what its lock, close and
  Save As do over a changed file.
- **Keepass2Android on a real phone**, on an Android other than 11, with servers other than WebDAV
  and SFTP, and over long times with the screen off.
- **KeeWeb, KeePassium, Strongbox, MacPass, pykeepass**, and every program not named above.
- **Whether reading alone writes the file**, in KeePassDroid, in KeePassDX's default mode and in
  KeePassXC with its default of saving changes that are not data; and autofill, in any program.
- **A file synchronizer between two writers**, such as a cloud drive's client. Putting an older copy
  over the file has the cost of an overwrite, however it happens.

## Advice for every program

**Bring copies together by synchronizing, never by overwriting.** That is Synchronize in KeePass,
Merge in KeePassXC and "Yes, merge" in Keepass2Android. Every answer that overwrites costs what an
incompatible program costs.

**Never Import with new identifiers to bring a copy up to date.** Every entry of the other copy then
arrives a second time under a new identifier. The plugin reads none of those copies of its entries,
so nothing the other copy decided arrives, and the copies of the operator's entries are served as
the place they land allows.

**Grant on groups, not at the root.** The same import adds every group at the top of the other copy
again, as a new group at the root, and the plugin cannot tell a copied entry from a new entry: such
a copy is served as the root's rule allows.

**Leave the plugin's group to the plugin.** Deleting, editing, moving or copying its entries by
hand, emptying the recycle bin while it holds an entry of the plugin's, and making that group or a
group inside it the recycle bin are unsupported, in any program. Some of those change nothing, some
stop the gate until **Seal store again** on the Certificate Authority page, and losing the entry
that holds the store's key ends the serving of the database. Clients are managed on the
[Clients page](clients.md).

**Keep the database's history at KeePass's defaults or above**, 10 items and 6 MiB. An entry of the
plugin's edited by hand counts by the version the plugin wrote, which its history keeps; the Store
page notes a database that keeps fewer items.

**After bringing copies together, look**: at the [Clients page](clients.md), the Profiles page and
the Certificate Authority page, and at the State column on the
[**KPG** tab](access-control.md#reading-the-state-column) of the groups and entries that hold rules.
