# Getting started

Install the plugin, open a database, and give it a certificate authority. After that it can let
programs in; until then it can do nothing at all.

## Install the plugin

KeePassGate is a plain DLL, built against KeePass 2.62, and it needs that release or a later one:
an older KeePass cannot load it. Make a directory named `KeePassGate` inside the `plugins` directory
of the KeePass installation, copy `KeePassGate.dll` **and every DLL beside it** into that, with
`KeePassGate.pdb` where it is there too, then restart KeePass. KeePass looks for plugins in the
directories under `plugins` as well.

**Windows is the only platform the plugin is made for.** KeePass 2.x also runs under Mono, on Linux
and macOS, and the plugin does not: under Mono 6.8, as Ubuntu 24.04 ships it, the plugin does not
load, because it asks Windows itself for KeePass's thread as it starts.

Copying only `KeePassGate.dll` is the mistake worth naming. KeePass loads a plugin with
`Assembly.LoadFrom`, which looks for what that plugin needs in the plugin's own directory rather
than beside `KeePass.exe`. Without one of the DLLs `KeePassGate.dll` refers to directly, KeePass
refuses the plugin, in a box stating that the plugin cannot be loaded and naming the DLL it did not
find, at every start until the DLL is there. Without `SharpYaml.dll`, which only one of those needs,
the plugin gets far enough to refuse to start, and the same box names it. And KeePass checks what a
plugin needs once for each build of `KeePassGate.dll`, and remembers that the check passed, so a
DLL beside it that is removed or replaced later is left to the plugin to find: it loads every one
of them as it starts, and without one, or with one whose assembly version is not the one it was
built against, it refuses to start, the same box names the DLL, and so does
[its log](#the-plugins-log). In every case, copying the whole set again mends it.

**A directory of its own keeps those DLLs this plugin's by file name.** Other plugins ship some of
the same ones, `Newtonsoft.Json.dll` most of all, and in `plugins` itself there is room for one
copy of each. A plugin built against a different version from the copy that is there stops
working, and which plugin that is depends on nothing but the order they were installed in.
Installed in its own directory, each plugin finds its own file.

**No directory keeps this plugin apart from a DLL another plugin has already loaded.** .NET hands a
plugin a copy already loaded whenever its name and assembly version are the ones asked for,
whichever directory it came from, and every 2.x release of Bouncy Castle,
`BouncyCastle.Cryptography.dll`, carries the same assembly version. So when another plugin loaded
its own Bouncy Castle first, that copy is the one KeePassGate is given, and an older one may lack
something KeePassGate uses. The plugin compares the copy it was given with the one beside it as it
starts, and when the one it was given is older it refuses to start and names both, where it would
name a missing one. Updating the other plugin to a Bouncy Castle at least as new mends it, and so
does removing that plugin.

**From a release**, which is the way most installs go: every release of the plugin on
[the releases page](https://github.com/mfrnd/KeePassGate/releases) carries
`KeePassGate-<version>.zip` and a `SHA256SUMS`, and so does the release it marks the latest,
since a release of the client alone carries neither and is never marked so. The zip holds the
whole set under `KeePassGate`: the DLLs, `KeePassGate.pdb`, the license and
`THIRD-PARTY-NOTICES.md`. The sums name each file under `KeePassGate/` and the zip by its own name,
so they are checked where the zip lies: put both in one directory, extract the zip there, check the
sums in that directory, and only then copy the folder into `plugins`. In PowerShell, in that
directory, holding no other zip of KeePassGate, since the first line will not choose between two:

```powershell
Expand-Archive KeePassGate-*.zip -DestinationPath .
Get-Content SHA256SUMS | ForEach-Object {
    $hash, $name = $_ -split '  ', 2
    $found = (Get-FileHash -LiteralPath $name -Algorithm SHA256).Hash
    if ($found -eq $hash) { "OK      $name" } else { "FAILED  $name" }
}
```

Every line has to read `OK`. In Git Bash or WSL, `sha256sum -c SHA256SUMS` makes the same check.
Explorer's **Extract All** offers a folder named after the zip: take that last part off the path it
offers, or `KeePassGate` lands a level below the sums and none of its files is found.

**`KeePassGate.pdb` is the plugin's symbols.** The plugin runs without it, and with it beside
`KeePassGate.dll` a failure nobody foresaw is written into [the plugin's log](#the-plugins-log)
with the file and the line it happened at, which is what makes such a line worth reporting.

When building from source, `.\build.ps1 -Task Deploy` copies the whole set into
`plugins\KeePassGate` of the KeePass this repository pins, which the build fetches into
`.keepass\<version>`, or of the KeePass `-KeePassDir` names: never into another KeePass by itself.
`THIRD-PARTY-NOTICES.md`, which holds the licenses of the DLLs this project did not write, goes
beside the set. `.\run-debug.ps1` deploys and starts the KeePass this repository pins.
From a clone of the repository with no change left uncommitted, `.\build.ps1 -Task Package` puts
the same set and the license into one zip under `dist`, with a `SHA256SUMS` beside it to check every
file against; extracted into `plugins`, the zip makes `plugins\KeePassGate`. A source download has
no `.git`, and the package refuses it, because the build maps every source path to `/_/` from the
repository's own record and without one the plugin would name the directory it was built in. Its
sums are checked as a release's are.

To check that it loaded, open **Tools**, **KeePassGate (KPG)**.

![The window the Tools menu opens](images/plugin-status.png)

That window is about the plugin rather than about any one database, which is why it is reachable
with no database open at all:

| | |
| --- | --- |
| **Listening** | the address a client connects to, or that nothing is listening. |
| **Incidents** | only appears if something went wrong in a way nobody predicted, directly under the address. [The plugin's log](#the-plugins-log) states what. |
| **Listen on** | the addresses the gate binds. There is one, `127.0.0.1`, and it cannot be turned off: the gate takes no connection from another machine. A tunnel on this machine still passes such a connection on. |
| **Listen on port** | the port the next start of KeePass binds: the one chosen here, or while none has been, the one it is listening on. It is the only thing on this window that can be changed. The effect of OK is below. |

**The port is set here too**, and it is the only setting the plugin has. Type a port between 1024
and 65535 and press **OK**; a number outside that range is refused, and the window stays open to
show why. **It takes effect the next time KeePass starts**, not straight away:
the gate binds its port once, while KeePass is loading, and never moves it afterwards, so a client
that is connected cannot have the socket taken out from under it by somebody looking at a settings
window. Cancel leaves the port where it was.

Until then the window states, under the table, which port the gate moves to, and the box holds it.
**Typing back the port the gate is listening on takes the change back**: OK then states the gate
stays where it is, and no client has anything to change.

OK writes the port into KeePass's configuration file there and then, the way KeePass's own Options
dialog does, so it is kept however this KeePass is ended. A second KeePass running on the same
configuration file writes its own settings over it when it closes. A KeePass set not to save its
configuration cannot keep a port for the next start at all, and the window states so rather than
pretending to.

One thing follows from changing it. **Every client already paired is configured with the old
port.** Nothing the database holds names a port, so the certificate and the record are unaffected,
but PyKeePassGate stores the port with the identity it keeps from pairing and offers no way to
change it afterwards. So each of its clients pairs again against the new port, unless the program
makes its [own connection](pykeepassgate.md) to it, and the record it held before can then be
revoked on the [clients page](clients.md).

**If the port cannot be taken**, nothing listens for the whole of that run of KeePass. Another
program or a second KeePass holds the port, or Windows has reserved it. The plugin states so when it
starts and this window repeats it, with the reason. No client can connect until the port is freed or
another port is chosen on this window, and KeePass is started again. Access permissions as the
reason mean a port that Windows has reserved or that another program holds for itself, and another
port is the way out there. Everything else still works: settings, authorities and profiles can all
be changed.

**A port can come from the environment instead**, as `KEEPASSGATE_PORT`, which is read when KeePass
starts and only when no port has been chosen on this window. It has to name a port from 1024 to
65535. Set to anything else, nothing listens for that run either: KeePass states so in a box when it
starts, naming the variable and what it held, and this window states why nothing is listening. Fix
the variable or remove it, or choose a port on this window, which the next start takes over the
variable, then start KeePass again. The box offers 51776 then, and **OK** writes the port it holds
even when it was not moved, since the next start would take none.

**With neither, the gate listens on 51776.** The picture above was taken with it on 45678, which is
the port every example on these pages uses as well: read it as whatever **Listening** shows.

The port belongs to this KeePass rather than to a database. One KeePass runs one gate and serves
every database open in it, which is why this is here rather than on a database's own settings.

**Two copies of one database open at once are the exception**, a backup opened beside the original
for instance. They hold the same authority and answer to the same name, so the gate cannot tell
which one a client means and serves neither of them until one is closed. Nothing on screen states
so: a client is told that its handshake failed, and [the plugin's log](#the-plugins-log) names the
reason.

If the item is not in the menu at all, the plugin did not load, for one of four reasons: the DLL is
in the wrong place, KeePass is older than 2.62, a DLL it needs is missing, or the plugin refused
to start. When KeePass put up a box stating that the plugin cannot be loaded, the box names what it
could not find or why the plugin refused to start, and [the plugin's own log](#the-plugins-log)
has more. A refusal with no box is in that log alone. **Tools**, **Plugins** is KeePass's own list
and will not show it either.

## The plugin's log

The plugin states more in its log than a window has room for: why the gate is not listening, what an
incident was, why the plugin refused to start, which audit file it settled on, and why a change a
program asked for met a conflict, was answered `busy` or was not saved. It is a file, by default
under the Windows account KeePass runs as, beside [the audit file](audit.md):

```text
%LOCALAPPDATA%\KeePassGate\plugin.log
```

The directory is made the first time a line is written. **To put it somewhere else**, set
`KEEPASSGATE_LOG_FILE` to the full path of the file, for the account KeePass runs as, before KeePass
starts. At eight megabytes the file is set aside as `plugin.log.1` and a new file is started, and
the file before that is deleted, as the audit's are. The size is checked before the lines waiting
are written together, so a file set aside can be larger by those lines, up to 4096 of them, and by
the lines written with them counting any that were dropped or not written. Every line goes to
Windows's debug output as well, which a debugger or a viewer such as Sysinternals DebugView shows
while KeePass is running, and on an account with no local application data directory for the
plugin to find, that is the only place it goes. A `KEEPASSGATE_LOG_FILE` that is no path at all,
such as a value holding a `|`, leaves the log where it would have been, and the log's first line
names the value it refused.

**Nothing waits for the log.** Every line is handed to a writer of the plugin's own rather than
written where it was logged, so a log on slow or unreachable storage holds up neither KeePass nor
the programs it serves, and the lines still reach the file in the order they were logged. Up to
4096 lines wait for the file; past that, a line goes to the debug output alone, and once the file
is written again, a line in it states how many lines are missing and from when. Closing KeePass
waits two seconds at most for the lines still waiting. A line still waiting when KeePass ends is
lost however it ends, closed or crashed, by another plugin's fault as much as by this plugin's, so
the last lines before a crash can be missing from the file while the debug output had them. The
debug output is written at once, so a trace listener that another plugin or a configuration file
adds to KeePass can hold it up; KeePass itself adds none.

## Find the tab

Open the database to be served, then **File**, **Database Settings**. The plugin adds a tab
called **KPG**, with the plugin's icon on it, after the tabs KeePass brings. The tabs are short
because that strip is shared: KeePass puts five of its own on some of these dialogs and other
plugins may add more. The item under **Tools** states the name in full.

![The KPG tab on a database with no authority](images/authority-before-creating.png)

The tab has a page for each of the four subjects it covers, and a fifth that reads two of them
together. **Certificate Authority** is what this database can issue. **Profiles** is the names it
can issue for. **Clients** is who holds what it already issued, and **Assignments**, after it,
lists the profiles each of those clients holds. **Store** is where the records of all three are
kept, and how much room it has, [below](#compacting-the-store).

Everything here is about this one database. The plugin's own state, such as whether it is listening,
is on the window above, because it is the same whichever database is open.

## Create the authority

Press **Create authority**.

![The same tab once the authority exists](images/authority-after-creating.png)

The table is the whole state of it:

| | |
| --- | --- |
| **Fingerprint** | which authority this is. Written down somewhere, it is how a replaced authority is noticed: the one in the database is not the one that was made. |
| **Admission records** | how many records of programs let in the database holds and has not taken back out: a record for each certificate, so a record for each program, and two for a program that has [renewed](clients.md#expiry) until it gives the old certificate up. A record whose certificate has expired is counted until the certificate is taken away, its client is revoked or the authority is recreated or deleted. So is a record that cannot be read, and such a record that names neither a client nor a certificate stays counted, since nothing on the page takes it away: the [clients page](clients.md) lists every record and states which admit nobody. |

No date is in it. The authority and the certificate KeePass answers with are made together and good
for a hundred years, so there is nothing to count down to: see [`clients.md`](clients.md#expiry).

Anything wrong or about to be wrong appears as a sentence under the table: a client in the last
third of its certificate's life, which is thirty days at most, and anything unreadable.

**When the database keeps a recycle bin and has none yet, Create makes it**, a group named
Recycle Bin under the root, as KeePass's own first delete would, and the plugin records it, so
that every copy taken from then on deletes into the same bin and a merge keeps a
former bin out of every program's reach: [`access-control.md`](access-control.md) states what that
covers and what it leaves open. A copy taken earlier can hold a bin of its own, and a group that
stopped being the bin earlier is not recorded. So synchronize the copies before creating the
authority, and empty or delete every other group that was a bin.

**A paired database is a KDBX 4.0 file.** The authority, the programs let in, the profile names,
the rules and the standing answers to a renewal are entries of the plugin's group, which need
nothing above 4.0. Other programs open the file all the same, and
[Other programs](other-programs.md) lists which of them can save and merge it, what saving or
merging in the others costs, and what to check afterwards.

## OK, then save

**Nothing on this tab is changed until OK is pressed, and OK does not save.**

That is what the notice on the page states, and it is worth reading once carefully. There are two
steps, and skipping either one loses the work:

1. **OK** on the settings dialog puts the changes into the database KeePass is holding. Cancel
   discards them, on every page of this tab. An invitation is the one thing that does not wait:
   it works from the moment it is shown, so a program can pair while the dialog is still open, and
   an invitation a program has used stays used whichever button closes the dialog. Cancel takes
   back an invitation made on the dialog that nobody has used, and [`pairing.md`](pairing.md)
   describes taking an invitation back after OK.
2. **Saving** writes that database to disk. Until it is saved, the file does not have it, and closing
   KeePass without saving throws it away.

Both steps apply to everything here: creating an authority, naming a profile, taking a client's
admission away. They apply to the rules set on the **KPG** tab of a group or an entry as well,
with that dialog's own OK: [`access-control.md`](access-control.md#press-ok) has what is
different there.

**The authority cannot be created and a client paired in the same visit to this dialog.** A program
pairing talks to the gate, and the gate answers out of the database KeePass is holding, which has
not been told about anything still waiting for OK. So press OK, open the dialog again, and then
invite. The clients page states so itself while there is an authority change waiting.

Three things save the database without anybody pressing Save, and none is on this dialog. Pairing
saves it before handing a certificate over, and [`pairing.md`](pairing.md) states why. So does the
renewal dialog, for an approval, **Refuse until a date** and **Refuse forever**. And every
change a program makes through the gate is saved as it is made, along with anything else in that
database that had not been saved yet, an edit made in KeePass included:
[`architecture.md`](architecture.md#how-one-request-is-decided) states what else follows from that.

## Recreating and deleting

**Recreate authority** replaces the authority and revokes every client with it, once OK is pressed.
Every program let in has to pair again. It is the recovery from an authority no longer trusted, not a way
to remove one program: for that, see [`clients.md`](clients.md).

**Delete authority** stops this database being served at all, and the Certificate Authority page
then shows every authority this database has held as retired. When the Delete takes the last of the
store's room, described below, the page states as well that [the store is
full](#when-the-store-is-full), and what gives it room.

Both ask first, and both state how many clients are about to be cut off, because that is the
number nobody can work out unaided. Both retire the old authority rather than only removing it, so
a copy of the file from before, synchronized in later, cannot put it back into service.

**Create authority and Recreate authority are off where the change would leave the store full.** The
store is what the Certificate Authority page calls the entries of [the plugin's
group](#the-plugins-group). It has room for a number of changes, and the Certificate Authority page
states how full it is once it is 50% full. A store that has no room left takes no pairing, so an
authority made by the change that fills the store would have no program paired with it until the
store had room again. The same holds where the store would not take the change for another reason.
The Certificate Authority page then states why the button is off, in the place of the line of how
full the store is. A change over a store 50% full of names [compacts it
first](#compacting-the-store), so the store is left full only where it lacks room for an item, and
the page then names what makes room: beside **Recreate authority** over a single authority, whole or
damaged, **Start store again**, which leaves room, at the cost [Starting the store
again](#starting-the-store-again) names. Beside **Create authority**, and beside **Choose
authority** where several authorities stand, the page offers no start, and it states that nothing on
it makes room. The authority that stands and the clients it admits are served as before, until a
change from elsewhere, such as a pairing, takes the last of the room. **The question is asked when
the button is pressed, and not at OK**: a pairing that lands while the dialog is open can still
leave the store full once OK writes the change. **Delete authority is not held back this way**, and
neither is keeping an authority: either can take the last of the room, and [the store is then
full](#when-the-store-is-full).

## The plugin's group

The authority is an entry of the database, in a group of the plugin's own named
`KeePassGate (internal state)`, beside an entry for each certificate admitted, for each client
revoked, for each profile name added or removed and for each version of a rule set for a group or an
entry, and the entries that keep the group's own account of what is in it. They are there to be seen
and left alone. **An edit to what the plugin wrote in an entry of that group is undone at the
plugin's next write into the group**, with the edit kept in the entry's history; in a database that
keeps no history, such an edit ends the serving of the database. A title or notes changed on such an
entry are not put back.

**Deleting entries of that group is no way to stop a program or the gate.** Some deletions change
nothing that is served, and some end the serving of the database. To stop a program, revoke it on
the [clients page](clients.md#revoking); to stop serving the database, press **Delete
authority** and then OK.

**Keep this authority** is refused while an entry's dialog is open on an entry of that group that
the choice would delete or put back, the entry keeping the group's account among them, since every
choice replaces that entry, and the dialog's OK would write its own copy back over the choice. It is
refused as well while KeePass's OTP Generator Settings dialog is open on the database, which writes
back a copy of an entry too. The operator is told the choice was not kept: close the dialog, and
choose again.

## When a database holds more than one authority

Copies of one database that each created or recreated an authority, and were then synchronized, hold
every authority they made. The plugin will not guess which authority is trusted, so it serves none
of them: every program that connects is told the database is undecided, and nothing can pair.

KeePass then asks, in a window titled **KeePassGate (KPG): choose an authority** over its main
window, as soon as the plugin sees the database that way: when it is opened or unlocked, or when it
is saved, which is how a synchronize ends. The window lists every authority with its fingerprint,
when it was created and how many clients it admitted, and for the authority selected, its whole
fingerprint and every client it admitted, with the client's profiles, when it was admitted and when
it last made a request, if the audit file remembers one. A client is counted and listed only while
that authority would let it in: one whose certificate has expired, has not begun or is not for a
client to present is left out, as the clients page marks it, and so is a certificate that would
read `listed twice` or `not counted` on the clients page were that authority kept. Resting the
pointer on a client names it and its profiles whole, where a column cuts them. While KeePass is
part way through a synchronize, an import or a save, or shows its progress window, the window
waits and opens once that is over, since an answer given before then could not be written.

![The window asking which authority to keep](images/authority-chooser.png)

The window opens with no authority selected, and **Keep this authority** is grayed out until an
authority that can be kept is selected. It keeps the selected authority and retires every other
authority for good: the programs those admitted stop working and have to pair again, and their rows
leave the clients page, so note the clients the window lists for them first. The database is marked
changed and not saved, so save it to keep the choice. It takes a click, or Space on the button: no
letter presses it and Enter does nothing on this window, wherever the focus is.

**The answer is about the authorities the window lists, and no others.** A synchronize can run
while the window is open, started by a trigger on a timer for instance, and change which
authorities the database holds. **Keep this authority** then retires nothing, and the window opens
again listing the authorities the database holds now; it opens again in the same way after
**Cancel**. If the synchronize brought an answer given on another copy, the database is served as
that answer left it, and the window does not open again: a message names the authority the
database serves, unless that is the authority chosen.

**Cancel** serves nothing. The Certificate Authority page then states the database holds more than
one authority, and **Choose authority** there asks again; a choice made from there waits for OK
like everything else on that tab. KeePass locking closes the window as **Cancel** does, and
unlocking asks again.

**Copies that keep different authorities retire every authority.** Every copy synchronized before
anybody answered asks on its own, and the clients each copy lists are those that machine has seen,
so copies can easily keep different authorities. Once those copies are synchronized, every authority
is retired: nothing is served, the Certificate Authority page shows every authority this database
has held as retired, and nothing undoes that. Create a new authority, and pair every program again.
**So answer on one copy**, save it, and synchronize it into every other copy before answering there:
a copy that already holds the answer does not ask.

## When the store is stopped

**A store that is not whole serves nothing.** The Certificate Authority page then reads **The store
of this database is stopped.**, with why under it: no summary entry of the plugin's group in force,
a summary entry deleted that nothing replaces, an entry of the group edited until no version of it
passes, a record no summary entry restates, or the ledger of replaced entries deleted. Every client
is answered `503 stopped` until the stop is lifted, in this copy and in every copy the deletion or
the edit reaches. A store that has no room left is not stopped but [full](#when-the-store-is-full).

![The Certificate Authority page over a stopped store](images/store-stopped.png)

**Seal store again**, in the place of **Recreate authority**, lifts the stop. It opens a window that
names the reason and lists every entry known to be lost, with the group, entry or client it belongs
to and its state after sealing. The row's tooltip shows long names whole, and the identifiers of the
deletion records. A lost rule grants nothing until it is set again in the grant editor, and a lost
switch refuses every profile not named until it is set again there. Renewals whose answer was lost
are refused until they are allowed again on the Clients page. A group that was a recycle bin stays
hidden from clients until it is released on the Store page. A revocation, a retirement, a removal of
a profile or a certificate taken away stays in force, also where the client, the authority, the
profile or the certificate is **Not in this database** any more: a copy that brings it back finds it
refused. A damaged entry is deleted, and a deleted summary entry is replaced by a new one. The last
line counts everything the seal keeps.

![The window Seal store again opens](images/seal-again.png)

**Entries deleted without a deletion record are missing from the list**, and the window states it:
sealing accepts the current state, in this copy and in every copy synchronized with it. So the
Clients and Profiles pages, which read the store as the seal leaves it from the press on, and the
grant editor are worth reading before **OK**: a client back on the list that was revoked, or a name
back that was removed, is a decision that was lost with no record, and can be taken away again on
the same dialog. **Seal again** in the window holds the seal, like every other press on the tab, and
the settings dialog's **OK** writes it, with whatever else the dialog holds, in a single write, over
the store as it stands then, with anything a synchronize brought in since;
**Cancel** on either takes it away. The gate answers `stopped` until **OK**. The audit records the
seal, [Sealing the store again](audit.md#sealing-the-store-again).

**The seal writes a ledger of replaced entries**, as [**Compact store**](#compacting-the-store)
does, so a stopped store whose summary entry names more than its room holds is lifted all the
same, and a seal that takes the last of the room leaves the store full rather than stopped.
**When the seal could not be written or would not lift the stop, it is not offered**, and the page
states why: a store with no item left for its next write once the statements of certificates taken
away are moved, which the seal does not lift, and a store whose only entry left holding the store
key would be deleted by the seal's own write. **Start store again** is the way out there.

**The ledger of replaced entries is an entry of the plugin's group as well.** Deleted for good, it
stops the store in this copy and in every copy its deletion record reaches, and the seal's window
then lists it as **List of replaced entries**. Sealing takes every deleted summary entry as
replaced by the plugin, since a summary entry deleted by hand in another copy cannot be told apart
from those. **The ledger also names the earlier versions of every rule**, which keeps what each
later change of a rule writes short. Lost, it leaves the deletion records of those versions answered
by nothing, and every rule they tell of refuses, each with a row of its own in the window. Sealing
takes none of them as the plugin's own, since a version deleted by hand cannot be told from them,
and writes each of those rules as granting nothing. Each grants nothing from then on, until it is
set again in the grant editor, which puts it back in force at once. The ledger names earlier answers
to renewals and earlier records of recycle bins as well, and each of these has a row of its own too:
the renewals are refused until they are allowed again on the Clients page, and the group stays
hidden from clients until it is released on the Store page. A ledger deleted with no deletion record
has no row, and the rules it answered for are listed each as a rule of its own all the same.

## When the store is full

**A store with no room left for its next write is full.** It is whole, so every program is served as
before, reads and changes to the database's entries alike, except a removal that would make the
recycle bin, which the store has to record. **When it lacks room for the names of the summary
entries it replaced**, which is how a store fills, every change of the plugin's own [compacts it
first](#compacting-the-store) and is written, a pairing, a renewal and a certificate given up among
them, and so does a store whose items are the statements of certificates taken away, which a
compaction moves out of the summary entry. **When it lacks room for an item** that a compaction
keeps, a revocation's or a rule's, it takes no change that adds an item: a pairing, a renewal and a
certificate given up, each of which adds an item, are answered `503 frozen`. So there a program that
gives a certificate up keeps it admitted, and a program whose certificate expires is not renewed,
until the store has room again. There the Certificate Authority page reads, under the authority,
**The store is full, and takes no write that needs room. Start store again is the way out.**, where
it offers the start, and the Store page is headed **The store is full, and takes no write that needs
room.** A store full for want of names is headed by how full it is and what its next change does, as
**The store is 100% full; its next write compacts it first.**, until that change compacts it. The
plugin's log states it once, from the first request that finds the store full, and once when the
store has room again.

**A store full for want of names takes every press on the tab**, since its change at **OK**
[compacts the store first](#compacting-the-store), and so does every other change of the plugin's
own: a rule changed on a group's or an entry's KPG tab and a standing answer given on the renewal
dialog. **Over a store full for want of an item, a press whose change needs room is refused when
pressed**, with nothing held for **OK**: a revocation, a certificate taken away, a profile name
added, a Delete, which is refused before it asks. A press that replaces what the store already
holds, such as a changed rule or **Allow renewal**, is taken as over any store. The refusal names
what gives the store room and the page it is on, as **That client is still admitted: the store is
full. Start store again, on the Certificate Authority page, is the way out.** on the Clients page. A
rule changed on a group's or an entry's KPG tab, and a standing answer given on the renewal dialog,
that the store has no room for are told in the same words once their dialog has closed.

**Invite is off while the store is full for want of an item**, since a program pairing with the
code it hands out is answered `503 frozen` at its first request, and the Clients page states so over
it: **Invite is off: the store is full.** Over a store full for want of names it stays on, since the
pairing's own change compacts the store first.

**A compaction gives the store room** when it lacks room for the names its summary entry holds,
which is how a store fills in the ordinary course, or for the statements of
certificates taken away among its items: the next change of the plugin's own compacts first, and
[**Compact store**](#compacting-the-store) does the same at once. When it lacks room for the items a
compaction keeps, which every revocation and retirement adds, a compaction gives none back, the
Store page states so under its table, and the Certificate Authority
page names [**Start store again**](#starting-the-store-again) instead, at the cost that section
names, where it offers it. **Seal store again** is no press over a full store, which is not stopped.

## Compacting the store

**The store grows with every change**, since each summary entry names every summary entry it
replaced, and that is what fills it in the end. The **Store** page is a headline, a table and a
button. The headline states how full the store is, the fuller of the room for names and the room for
items, that it compacts itself at 50% and what a full store takes, as **The store is 34% full. It
compacts itself at 50%; a full store takes no write that needs room.** Once the names have reached
50%, or the items have and a compaction would bring them back under it by moving the statements of
certificates taken away among them, where the next change compacts the store first, it reads **The
store is 63% full; its next write compacts it first.** When the items are the fuller past 50% and
the items a compaction keeps are past 50% too, so that no change compacts the store for them,
it reads **The store is 63% full in items; compacting leaves it past 50%. A full store takes no
write that needs room.**, and over a store a compaction gives no room, **The store is full, and takes no write that
needs room.**, with what that costs. The Certificate Authority page states the same line, under the
authority, from 50% on. The table counts the changes left, the summary entries replaced, the
versions of rules and of answers replaced whose names no compaction moved yet, the items of the
summary entry of the most it has names for, the entries holding the store's strings, those passed
over included, and the deletion records of the database. Resting the pointer on the headline states
what whole means where the store is whole, and that its next change compacts it first where it does,
on a row what it counts, and on **Compact store** what it does.

![The Store page of a store at 50%](images/store-page.png)

**Former bins**, beside **Compact store**, appears only where the store records a group that was
this database's recycle bin and is no longer: a merge that kept another copy's bin leaves such a
group behind. Every such group stays out of every program's reach, with what it holds, until it is
released. The button opens a window listing each such group by its name and the first characters of
its identifier, and a group the database no longer holds as **Not in this database**; **Release**
holds the release of each group ticked for the settings dialog's **OK**, and **Cancel** on either
takes it away. The group the database names as its bin now is not listed:
[`access-control.md`](access-control.md) has the rest.

**Entries passed over are counted under the entries**, in a row **Passed over** that appears only
where there are any: entries that carry the plugin's strings and are not the store's, such as a
stranger's entry an import brought in, a copy of a record made by a duplicate or by an import that
gives new identifiers, and the entries of a store set aside. Such an entry grants nothing and takes
nothing away, and no program reaches it, wherever it sits. An entry of the operator's own is among
them where the entry, or an earlier version of it, has a field whose name begins `KPG.`;
[`access-control.md`](access-control.md) describes how to give it back to programs. Resting the
pointer on the row names the first 20 by the path of their group and their title, in the order of
KeePass's tree, and counts the rest.

**A database that keeps fewer history items than KeePass's own 10 is stated beside the table**, as
**This database keeps 5 history items per entry, so a record whose content is edited by hand stops
the store sooner.**, the database the picture was taken over being set so, and as **This database
keeps no history, so a record whose content is edited by hand stops the store at once.** where it
keeps none. The plugin reads a record whose content was changed in KeePass by the version it
wrote, which KeePass keeps in the entry's history; once that version leaves the history the store
stops, and the entry that holds the store's key loses the key. Resting the pointer on the note
names the edit that does it, the 11th under KeePass's own limit. The limit is under **Automatic
entry history maintenance** on the **Advanced** tab of this same dialog, and the note follows what
is typed there as soon as the KPG tab is brought back, before **OK**. It shows whatever state the
store is in, and where there is no table, under the headline.

**A lower limit takes effect at this dialog's OK, for every entry at once.** KeePass trims every
entry's history to the limits as **OK** writes them, so where a record of the store counts by a
version from its history that a lower limit would take out, the note reads **OK with these history
limits stops the store.**, and where that record holds the store's key, **OK with these history
limits loses the store key.** Raising the limits again before **OK** keeps the store as it is.

**The size limit beside the count is stated the same way, by the store's largest entry.** KeePass
also holds each entry's history to a size, 6 MB unless set otherwise, and a large summary entry
fills that with fewer than 10 versions: past about 614 KB a version, which a store reaches near
2,500 revocations, retirements and other decisions it restates. The note then reads, as **This
database's history size limit keeps 6 versions of the store's largest entry, so an edit by hand of
that entry's content stops the store sooner.**, and resting the pointer on it gives the limit, what
a version of that entry takes and the edit that stops the store. When both limits fall short, the
note names the one that keeps fewer versions, and the count where they keep as many.

**Compact store** gives the store its room back under the key it has, by moving the names of
replaced summary entries into a record of their own, a ledger of replaced entries, and with them
the names of the versions of rules and of answers replaced since the last compaction, which each
version written after it then leaves out, and the statements of certificates taken away, which the
summary entry held an item for each of. It opens a window stating the room before and after, how
many summary entries replaced and how many versions replaced have their names moved and how many
statements of certificates taken away move, and that nothing a client
reaches changes: a copy of the database that has not taken the
file in reads as before, and a copy that lost a summary entry stays stopped. **Compact** there holds
the compaction, like every other press on the tab, and the settings dialog's **OK** writes it first,
with whatever else the dialog holds, in a single write; **Cancel** on either takes it away. The
pages read the store as the compaction leaves it from the press on, so the changes left are those
**OK** leaves, and a press on another page after it is judged against that. A pairing that lands
while the dialog stands is named by the ledger **OK** writes, and a certificate given up while
it stands is carried by it. The audit records it,
[Compacting the store](audit.md#compacting-the-store).

**A compaction moves only the statement of a certificate taken away, never its record**: a
certificate given up or taken away keeps its record in the store for good, an entry of its own,
and the summary entry stops holding an item for it once a ledger carries it. So a ledger deleted by
hand loses none of them, and **Seal store again** carries them again. Nothing reads a clock: the
statement of a certificate that has expired moves as any other, and the admission of a certificate
that expired and was never taken away stays, listed as expired on the Clients page until it is
taken away there.

![The window Compact store opens](images/compact-store.png)

**The store compacts itself at 50%.** Once the names of the summary entries it replaced would fill
half of the room for them, or its items half of theirs with statements of certificates taken away
among them, every change of the plugin's own compacts the store first, in the same write: a pairing,
a renewal, a certificate given up, a standing answer given on the renewal dialog, the choice of an
authority, a rule set on a group's or an entry's KPG tab, the changes the settings dialog's **OK**
writes, and the record of a new recycle bin a program's change writes beside it. Nothing a client
reaches changes, and nothing is asked. The share is measured so that
two copies of the database that each go that far apart still meet with room. It is never made beside
**Seal store again** or **Start store again**, nor beside **Compact store** held, which is the
compaction of that write, and a change that is refused or writes nothing compacts nothing. The
plugin's log names it, and the audit records it with `automatic` `true`, [Compacting the
store](audit.md#compacting-the-store). **Compact store** stays for an operator who wants the room
back sooner; where a change on the dialog compacted already, or a change of a program did while the
dialog stood, nothing is left, and **OK** writes the other changes alone.

**Compact store is off** where there is nothing to compact, as right after a compaction or a seal,
where the compaction's own write would leave no entry holding the store's key, and where it would
leave the store full, as a store with no item left once the statements of certificates taken away
are moved; a line under the table then states which, and appears nowhere else, since a button that
is off shows no tooltip.
**Whether there is something to compact is asked of the store as it stands**, since **OK** writes
the compaction before anything else the dialog holds: a name added on the dialog does not make a
store written once worth compacting, though the table, which shows the store as **OK** would leave
it, counts a summary entry replaced. **The page offers it only over a whole store**, full or not:
over a store that holds the gate back the headline names the state as the Certificate Authority
page does, with
what it costs in its tooltip, and under a stopped store whose seal that page offers, a line names
**Seal store again**. A compaction gives back the room the names take, and the room the statements
of certificates taken away take among the items, which it moves into its ledger. It gives back none
of the room the other items take, an item for each revocation and each retirement among them, which
only **Start store again** gives back.

## Starting the store again

**Start store again** makes a new store under a new key and sets every earlier store of the database
aside. It takes the place of **Create authority** wherever the database holds a store key and an
authority stands, whole or damaged, the store full or not, and wherever the store holds the gate
back: stopped, held by more than one store key, or written by an earlier or a later plugin. It asks
first, with **No** as the default, and names the cost: every client has to be paired again, and
every profile name, every rule, every revocation, every certificate taken away and every standing
answer to a renewal has to be entered again, the rules that narrow among them. Nothing is carried
over. **Choose store** on the Store page can keep an earlier store again, unless that store is
stopped, outdated or full. The entries of the earlier store stay in the database, passed over, its
authority's private key among them, and the new store goes into a group of its own beside them. The
new store records the database's recycle bin, and makes the bin where the database uses a recycle
bin and has no bin yet, as Create does; a group that the earlier store recorded as a former bin is
served again, so empty or delete it.

**Yes** holds the start, like every other press on the tab: the pages read the new store from the
press on, its authority and no client, and no invitation is handed out until **OK**. Every other
change the dialog held for the earlier store is left out at **OK**, and the log names it; a profile
name added after the start is written into the new store with it. **Recreate
authority** pressed after it makes another authority in the place of the authority the start
makes, and the start is written with that; **Delete authority** is refused while the start waits,
since the new store is started with its authority, and **Cancel** takes the start back. A client
of the earlier store is refused at the handshake from the next connection on. The audit records
the start, [Starting the store again](audit.md#starting-the-store-again).

**The earlier store is stopped, not deleted.** Should the entry that holds the new store's key be
lost, deleted for good or edited until no version of it passes, the earlier store is not served
again: it reads **The store of this database is stopped.**, and **Seal store again** lists it as
**Record of a replaced store**, with the key that is gone. A store set aside by **Keep this store**
reads the same once the store kept is lost. Sealing it keeps the earlier store, with its clients and
its rules as they were before the start; should the new key come back by a merge, both stores stand
and nothing is served until a store is kept or started again.

## When a database holds more than one store

**Records of the plugin's store can stand under more than one store key**: a synchronize with a
copy that made a store of its own brings them together, and so does a merge that brings back the
key of a store set aside beside the key of a store started again. Nothing is served then, and every
client is answered `503 split`. At the next open, unlock or save, KeePass asks over its main window
which store to keep, as it asks which authority to keep, and the Certificate Authority page states
the store split until then.

![The Certificate Authority page over a split store](images/store-split.png)

![The window asking which store to keep](images/store-chooser.png)

The dialog lists each store by the first characters of its key, with its authority, when that was
made, how many clients it admits, how many profile names and rules it holds, how many records count
under it and, where it cannot be kept, why; more characters of the selected store's key, as the
audit writes them, its whole fingerprint and its clients follow below. A file from outside shows no
authority or an authority nobody here made, no
client and no name. The dialog opens with no store selected, and **Keep this store** is grayed out
until a store that can be kept is selected. It keeps the selected store: every other store is set
aside, its clients stop working and pair again, and its rules, names and revocations count for
nothing; its entries stay in the database, passed over, its authority's private key among them. The answer is
written into the open database and marks it, and the next save puts it in the file. A store stopped
for damage, written by an earlier or a later plugin or with no room is listed and cannot be kept;
**Start store again** is the way out there.

**Answer on a single copy**, and synchronize before answering on another: copies that keep different
stores are asked again once the copies meet. **Cancel** serves nothing, and the question comes back
at the next open, unlock or save of that database. When the store kept holds several authorities,
the question of which authority to keep follows. The audit records the answer, [Keeping a
store](audit.md#keeping-a-store).

**At 32 store keys no start is offered any more, and past 32 nothing is asked either**: the
Certificate Authority page counts the keys, and the entries that brought them have to be deleted
first.

**A store set aside can be kept again later.** The Store page of the KPG tab counts the store keys
found and those set aside wherever there is more than one, and **Choose store** opens the same
dialog over every key found. Keeping a store set aside sets the store that stands aside in its turn,
and is held for **OK** like every other press: no code is handed out until then, and **Start store
again** and **Seal store again** wait for **Cancel**. **Choose store** is refused while another
change made on the same dialog waits: a client revoked or a name removed belongs to the store it was
changed in, so press **OK** and open the dialog again first. A keep that another copy's answer made moot by
the time of **OK** is left out, and the log names it.

## Locking while a program writes

KeePass can lock itself when nobody has used it for a while, and it has two timeouts for that under
**Tools**, **Options**, **Security**. A program writing through the gate treats them differently.

**Lock workspace after KeePass inactivity** counts from the last thing KeePass did, and every change
a program makes is one: each ends in a save, and a save is activity to KeePass. A program that
writes more often than the timeout keeps the database open however long nobody is at the desk.
Reading does not count.

**Lock workspace after global user inactivity** counts from the last time Windows saw the keyboard
or the mouse, and nothing a program does through the gate moves that. It is the one lock writes
cannot postpone, so it is the one to set when the database has to lock once nobody is at the desk,
whatever the programs reaching it are doing. From the moment it falls due, every program is answered
that the database is locked, and KeePass locks within a second or so, or within a few seconds under
heavy reading. An operator who touches the keyboard or the mouse in that moment keeps the database
open, and the next request is served again. A lock that falls due during a save is applied when the
save is over, and one that falls due while KeePass is waiting for an answer to a question of its own
waits for the answer: [`architecture.md`](architecture.md) states when that happens. A program's
question is not one of those: a lock that falls due while a pairing or renewal dialog is up closes
the dialog as unanswered, and the program is told the database is locked. A locked database
answers every request that it is locked, until somebody unlocks it.

**Locking when Windows locks, when the user switches or when the computer is suspended** are under
the same tab, and all three are off until they are turned on. KeePass ignores such a lock while it
is saving, and a program's write is a save, so the plugin catches a lock that arrives during its
own save and has KeePass lock a second or two after that save, and programs are answered that the
database is locked from then on. Windows has locked the screen by then, so this happens behind it.

## Removing the plugin

**Delete each database's authority first, while the plugin is still there.** Taking the plugin out
takes nothing out of a database, so a database whose authority stays keeps the authority's private
key, the host's and the gate key inside it, in an entry of the plugin's group, which an XML export
writes out in the clear. **Delete authority**, followed by OK and a save, takes them out, with every
admission record that authority issued. A standing answer to a renewal stays, about a program that
is no longer let in. A copy of the authority's entry that an import with Create new IDs brought in
is an entry like any other, which the plugin neither reads nor deletes: delete it in KeePass. Then
close KeePass and delete `plugins\KeePassGate`.

**The parts that stay in the database grant nothing**, and hold no private key unless a store was
set aside, and KeePass's own dialogs remove them once the plugin is gone:

| | |
| --- | --- |
| **The plugin's group** | `KeePassGate (internal state)`, holding a retirement for each authority the database has held and serves no more, a revocation for each client that was revoked and a record for each certificate a program gave up or the operator took away, the standing answers to renewals, an entry for each profile name added and for each removed, the versions of the rules written on the **KPG** tabs of groups and entries, a record of each recycle bin and of each store kept or set aside, and the entries that keep the group's own account of what is in it. The retirements are what keeps a copy of the file from before, synchronized in later, from putting the old authority back into service, so delete the group only once the plugin is not coming back. The profile names and the rules go with the group. |

A database whose store was started again, or in which one of several stores was kept, holds a group
of that name for each store, and the authority of a store set aside still has its private keys
there. Delete every group of that name. A group is deleted into the recycle bin where the database
keeps a recycle bin enabled, to be emptied from there. Then save the database.

**Outside the databases** are the plugin's files, its port and what the programs it let in were
handed:

- `%LOCALAPPDATA%\KeePassGate`, holding [the plugin's log](#the-plugins-log) and
  [the audit file](audit.md), each with its `.1` beside it, or wherever `KEEPASSGATE_LOG_FILE` and
  `KEEPASSGATE_AUDIT_FILE` put them. The audit names every client by its key and every node by its
  identifier, never by a title. Delete them when they are no longer wanted.
- The port, where a port was chosen on the plugin's window, as `KPG.Port` in KeePass's configuration
  file, which nothing but the plugin reads, and `KEEPASSGATE_PORT` where it is set.
- The parts each paired program was handed, its private key among them, which stay where the program
  stored them. The reference client gives its identity up with `pykeepassgate revoke` while the gate
  still serves it, and [`pykeepassgate.md`](pykeepassgate.md#where-the-identity-is-kept) names the
  directory to delete once the gate is gone.

## Next

The database can now issue certificates and nobody holds one. [`pairing.md`](pairing.md) is how a
program gets one.
