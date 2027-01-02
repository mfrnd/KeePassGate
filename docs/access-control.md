# Access control

<!-- The field KeePassRPC keeps in an entry, named the way that plugin names it. -->
<!-- cspell:ignore KPRPC -->

A profile is a name the database keeps. On its own it grants nothing. The rules that give it
meaning are set for groups and entries, on the **KPG** tab of the group and entry dialogs.

Profiles are managed on the **Profiles** page of the database settings, and approving a pairing can
create one. See [Naming profiles](#naming-profiles).

## Naming profiles

Open **File**, **Database Settings**, pick the **KPG** tab, then the **Profiles** page.

![The profiles page](images/profiles.png)

| | |
| --- | --- |
| **Profile** | the name, which is what a rule and a certificate both carry |
| **Rules** | the number of groups and entries that have a rule for it, whatever the rule grants, even an empty rule: removing the profile leaves that many rules without effect. A rule that was removed or is shown as **Missing** or **Unreadable** does not count, and nothing in the recycle bin counts, since no rule there decides anything |
| **Clients** | the number of admitted clients that hold it, counting only clients the gate lets in: the clients page marks the others. Double-clicking the count, or Space on it, opens the [Assignments](clients.md#assignments) page at the profile, with each of those clients |
| **X** | removes it |

**The database needs its certificate authority before a profile is named.** On a database with no
authority the page refuses a name, and the line under the list reads "This database has no
certificate authority yet. Create it on the Certificate Authority page first." Once
[**Create authority**](getting-started.md#create-the-authority) has been pressed, a name can be
added on the same visit to the dialog, and **OK** writes the authority and the name.

Type a name and press **Add**. A name is ASCII letters, digits, hyphens and underscores, up to 64
of them, so the letters are A to Z without accents, and it is not `default` in any mix of capitals,
a name the plugin keeps for itself. It grants nothing until a rule names it.
A database holds as many names as are added, and past the rows the page has room for the list
scrolls down.

The other way a name arrives is pairing: a program asks for profiles by name, and the approval
dialog shows, under **Approve also**, what approving does for each name this database does not
name now: **restores the profile** where this database knows a removal of it or other clients still
hold it, and **adds the profile** otherwise. Approving either puts the name on the list, and every
rule already naming it applies at once. [Answer the request](pairing.md#answer-the-request) has what each state means.

A pairing writes that name straight to the database, where every other change on this tab waits for
**OK**, because the name is written by the same operation as the record it belongs to. A name
created that way while this page is holding an edit is kept. **OK** writes the last press made here
for each name, held against the list as it stands when **OK** is pressed: a name added
here goes on the list, a name removed here goes off it, and a name a pairing added in the meantime
stays. A name added here and removed again before **OK**, or removed and added again, writes
nothing. The invite button is dead for as long as an edit is waiting all the same, because a
program approved for a profile that is part way through being removed would be admitted to a name
**OK** takes off the list, where it grants nothing.

**A name removed in another copy of the database is not added over that removal.** Copies can be
synchronized while this dialog is open, by a trigger on a timer for instance, and a synchronize
can bring in a removal of a name that was added on this page a moment before. A removal counts
against every addition made without knowing of it, so **OK** does not write that name. Once the
page shows the name gone, the line under the list reads "The profile reader was removed in another
copy of this database while this dialog was open, so OK will not add it." Everything else on the
tab is written at **OK** all the same, and the plugin's log names the name that was left out. To
have the name after all, add it on this page again: that is adding a profile back, below, where
the page asks first.

A name added here that will not be added for any other reason gets a line of its own, "The profile
reader cannot be added to the store as it stands now, so OK will not add it."

**When the plugin cannot write into its own group in this session, the page shows neither the row
that adds a name nor the X**, and neither while the gate answers `503 split` or `503 outdated` for
the database: the plugin's group then holds the records of more than a single store, or records in a
form this release does not read. The Certificate Authority page states why.

**Removing a profile takes it off this list and touches nothing else**, and from then on it grants
nothing. A program is given only the profiles its record holds that this list still names, so a
rule naming a removed profile stays where it is, inert, and the **KPG** tab of its group or entry
shows it struck through, with **No profile** as its state. The page states how many rules still
name it and how many clients still hold it.

That holds wherever the rule comes from: a rule set on a group or entry dialog that was open while
the profile was removed and is then accepted, or a copy of the database synchronized in. Neither
can bring a removed profile back into force through its rules, so nothing has to be closed or
checked first.

**Copies of the database that each changed their profiles keep every change once they are
synchronized.** Each name added and each name removed is an entry of its own in the plugin's
group, and a synchronize in KeePass brings each copy the entries it lacks. A name added in a copy
is on the list in every copy it is synchronized with. A name removed in a copy is off the list in
each, including where another copy still named it, or had removed it and added it again without
knowing of this removal: a removal counts against every addition made without knowing of it.
Adding the name again after the synchronize puts it back, and the clients page shows it as removed
on every client holding it until then. After synchronizing copies that each changed their
profiles, check this page.

**The names are entries of the plugin's own group**, `KeePassGate (internal state)`, and this page
is where they are added and removed: [The plugin's group](getting-started.md#the-plugins-group)
covers what editing or deleting an entry there by hand does.

**Adding a profile back is a full undo.** Every rule still naming it applies again, and every client
still holding it regains it, so the page asks first: it states how many rules come back into force
and names every client that regains the profile, each once by its client key, the key the gate
assigned when it paired: a program that renewed and has not given the older certificate up is one
client, and two programs that chose the same name are two, each named with the start of its key,
"agent (3f2a9c1e)". A client whose certificate has expired is not named, since it regains
nothing: the gate refuses it before its record is read. The one exception is a client that
[renewed](clients.md#expiry) its certificate while the profile was off the list: the certificate it
renewed to was recorded without the profile and does not regain it, while the older one, until the
client gives it up, still holds it and does, which is why the warning still names that client.

**The rules that come back are the rules as every copy of the database left them.** While a name
is off the list, a change to a rule for it shows no effect, so another copy of the database may
have widened such a rule without anybody noticing. After adding a name back in a database that is
synchronized with other copies, look at the rules that name it:
[Copies of a database](#copies-of-a-database) has the rest.

As everywhere else on this tab, nothing is changed until **OK** is pressed on the settings dialog,
and **saving the database** is what puts it on disk. Cancel discards it.

## The place of the rules

Open a group with **Group**, **Edit Group**, or an entry with **Entry**, **Edit Entry**, and pick
the **KPG** tab.

![The KPG tab on a group, with a rule on it](images/group-access.png)

The table has a row for each profile with a rule here or a rule arriving from a group above: the
**Profile**, its **Permissions** as a mask, a **State**, and in the last column an **X**. Under the
table is the check box **Refuse any profile not named here**.

The line at the top states the same thing on both dialogs: "Rules are inherited from parent groups
and can be overwritten." On a group a rule reaches every entry in it and in the groups inside it; on
an entry it reaches that entry, with whatever the groups above grant shown among its own rules. On
the root group, which has nothing above it, the line reads "Rules set at the root group reach every
group and entry below."

**The database needs its certificate authority before a rule is set.** Until then the tab takes no
change and reads "No certificate authority yet. The KPG tab of the database settings creates the
authority." in place of the line at the top:
[create the authority](getting-started.md#create-the-authority) first.

**And it needs a profile.** On a database that names no profile the tab reads "This database names
no profile. Profiles are named on the Profiles page of the KPG tab in the database settings." in
place of the line at the top, and the table offers no line to choose a profile on. The check box
still takes a press.

## Writing a rule

A rule is a profile and an eight character mask. **Neither is typed.** Click the empty line at the
bottom of the table, which reads "Click to choose a profile", and pick a profile from the list,
then pick what it may do from the list the **Permissions** column opens.

The profiles offered are those this database names, less any the table already shows a row for.
A profile a group above grants is already on the table in gray, and the way to change what that
profile may do here is to pick a rule on the row that is already there. A list of profiles too long
to show whole scrolls down, and so does the table once a group or entry holds more rules than the
tab has room for: a group or an entry holds a rule for as many profiles as are chosen.

Nothing here can be typed because both halves are exact. A mask spelled by hand is a rule nobody
meant, and a profile spelled by hand is a rule for a name that may not exist, which grants nobody
anything and reads exactly like a rule that works.

The keyboard opens both lists with **F2** or **Alt+Down** on the cell. Inside a list, **Enter**
accepts and **Escape** leaves things as they were. With no list open, **Enter** and **Escape** are
the dialog's **OK** and **Cancel**, as on the dialog's other tabs.

**Nothing chosen here is written before the dialog's OK.** A row changed on the tab stands on a
light yellow until the dialog closes, and the tooltips of its cells end with "Changed on this tab.
OK writes the change, and Cancel discards the change." [Press OK](#press-ok) has the rest.

**Permissions is unavailable on the empty line**, because a rule is a profile first. It opens by
itself once a profile is chosen.

**The profile of a row is settled once the row exists.** To use a different one, remove the rule
with the **X** and choose again. Changing it in place would take the rule from the old profile and
give it to the new one without showing either.

The eight characters are always in the same order, and a dot means "not this one":

| | | |
| --- | --- | --- |
| `C` | create | make a new group or entry here, or add a field or an attachment to an entry |
| `R` | read | read a group's notes, or what an entry holds |
| `U` | update | rename a group or change its notes, or change what an entry holds |
| `S` | strip | take fields and attachments off an entry, though not the five every entry has: emptying one of those is a change, which takes `U` |
| `D` | delete | **removals are allowed here**: see below, because this one is asked twice |
| `L` | list | see what a listing shows: the name of a group, the title and the address of an entry unless the database protects them, the names of its fields, the dates of both, and whether an entry has expired |
| `A` | attachments | **and the attachments too**, for whichever of the above this rule grants |
| `P` | protected | **and the protected values too**, for whichever of the above this rule grants |

So `.R...L..` is read and list, and nothing else. `.R...LA.` is the same over entries and over the
attachments inside them. `C.......` is create and nothing else, which is what an append-only program
wants. It still learns two things about what is there. Adding a field under a name the entry already
holds is refused as taken, so such a program can find out, one guess at a time, which names an entry
holds, and with `A` in the rule the names of its attachments. And sending a create again under the
same create key tells whether the entry it made is still in the database or recorded as deleted. It
never learns a value either way.

**A program that may change or strip a part of an entry it is not shown learns the same and
changes nothing doing so.** A tag is the token a program names to change an entry only if nothing
changed since it read it, and a tag that does not match is refused. But a field or an attachment
the entry does not hold is refused as missing before that, so naming a tag that cannot match tells
the program whether a name is there: one guess at a time again, and never a value. That is open to
a program without `R` on the entry, which is handed no tag at all, and to a program with `R` and
`S` and no `A`, which is shown nothing of the attachments and may still strip them. A protected
field the program may not write or strip is refused as missing before the tag as well, so its name
is not learned this way.

**A program holding `R` is handed a tag of what its rules let it read, and of nothing else.**
With `P` in the same rule the protected values are in its tag, with `A` in the same rule the
attachments are, and with `A` beside `L` alone their names and sizes are, since that is what
listing them shows. A value a program may not read is in its tag as a mark that something is
there, the same mark whatever the value is, so its tag holds nothing of the value: when such a
program writes a guess at a value it may not read, its tag moves the same whether the guess was
right, with the entry's modification time and with nothing else. A protected title or address
that a listing shows the program, under `L` with `P`, is shown to it by a read as well once it
holds `R`, and is in its tag: a program is shown the same parts of an entry whichever way it asks.
Two programs that see different things of an entry hold different tags for it, so a tag passed from
one program to another works only between programs that see the same. A rule widened or narrowed so
that a program sees more of an entry or less makes the tag it holds stale, so its next write under
that tag is refused once and it reads again; a rule widened where nothing new comes into sight, `A`
granted over an entry with no attachments, leaves the tag as it was. And a program that writes a
value it may not read, a password it rotates without `P` beside its `R`, is told that somebody else
changed that value in between only when the change moved the entry's modification time, to the
second, which every edit made in KeePass does.

**Writing a value does not reveal the earlier value to such a program either.** An update naming
only what an entry, an attachment or a group already holds writes nothing for a program that may
read those values. For a program that may not, it is written like any change, so sending a guess at
a value costs the same and looks the same whether the guess was right. A program may read here only
what reading the entry would show it, a protected title or address under `L` with `P` included.

**The length of a value a program may not read stays hidden as well.** No read and no write is
refused for an entry's size, so no refusal moves with a value: an entry is read whole whatever it
holds, with a value the program is withheld left out, and reading that value's field alone answers
that it is withheld, however long it is.

**`L` sits below `R` on purpose.** Knowing that an entry exists is not knowing what is in it.

**`S` and `D` are two sizes of removal.** `S` takes parts off a node: an entry's fields and its
attachments. `D` states removals are allowed here, and removing a group or an entry asks for it
**twice**, from the group the thing is leaving and from the thing itself, and one profile has to
grant both.

That is what allows the grant most people want. Put `D` on one group and a program may
create and remove entries and subgroups inside it, including ones it makes later, while **the group
itself stays**, because nothing above it allows removals. Put a rule without `D` on a single entry
and that entry cannot be removed while its siblings still can.

So put `D` on the group whose contents may come and go, rather than at the top of the database. A
`D` at the top is what makes everything below it removable, and then holding one thing back means
writing a rule for it.

**A group is removed only once it is empty**, and a group that still holds something is refused as
such. So a program holding `D` without `L` can find out whether a group it knows of holds anything,
though never what.

**A removed group can still be the target of a command in KeePass.** Move to Group lists the groups
that were there as its menu opened, and Generate Password List and the Duplicate commands take the
selected group before their dialogs. A program that may delete can remove that group in the seconds
in between, if it is empty, and the entries then go into the removed group: into the recycle bin
with it, or, **with the recycle bin off, nowhere, and the next save loses them**. Keeping the
recycle bin on is the way to get them back.

**A removed entry goes out of the program's reach.** KeePass moves it to the recycle bin
when the database keeps one, and this API cannot see the bin at all: it is not listed, not
readable, and not addressable. So a program cannot read something by removing it first, and
getting a removed entry back is done in KeePass, where it is visible.

**A group the plugin recorded as the recycle bin stays out of reach, wherever it ends up.** A
database names a single recycle bin, so when two copies of it each made a bin, a synchronize keeps
one copy's choice and the other bin stays in the tree as an ordinary group, holding what was deleted
into it. The plugin records the bin so that such a group stays out of reach. Every write of its own
records the group the database names as its bin at that moment, with the recycle bin switched on or
off, and a program's removal that made the bin is such a write. Creating the authority, or starting
the store again, makes the bin where the database uses a recycle bin and has no bin yet, so that
every copy taken from then on deletes into the same recorded bin. A recorded group stays out of
reach, with everything in it, until it is released on the Store page. Its record is kept when the
group is deleted for good, so a merge that brings the group back finds it recorded still. Keeping
one of several stores takes over every former bin the others hold, unless the store kept has
released that group.

**A bin no write of the plugin recorded is served** once it is no longer the database's bin. A
program then reaches it, and everything deleted into it, under the rules that reach it where it
sits. Examples are:

- a group that stopped being the bin before **Create authority**;
- the bin of a copy taken before **Create authority**, once the copies are merged;
- a bin chosen in **File**, **Database Settings** and replaced before the plugin's next write;
- a bin made after the recycle bin was turned on, or after the recorded bin was deleted for good,
  where a merge comes before the plugin's next write;
- the bin of another database, brought in by a synchronize or an import;
- the copy of a bin that **File**, **Import** with **Create new IDs** makes under a new identifier;
- a former bin recorded in a store that **Start store again** set aside;
- a former bin recorded in a store shown as `outdated`, once another store is kept;
- a former bin recorded in a store that was set aside before, in a copy that still used that store,
  until one of the stores is kept again.

The plugin does not close these cases. Bring all copies of a database together before pressing
**Create authority**. After creating the authority, after starting the store again, after choosing
another recycle bin, and after every synchronize or import in any program, check which group
**File**, **Database Settings**, **Recycle Bin** names as the recycle bin, and empty or delete every
other group that was a bin.

**A former bin is released on the Store page** of the database's **KPG** tab: **Former bins**, there
only where the store records such a group, lists every recorded group that is no longer the bin, by
its name and the first characters of its identifier, and a group the database no longer holds as
**Not in this database**. **Release** serves each group ticked again under the rules that reach it
where it sits, once the settings dialog's **OK** writes the release; **Cancel** on either writes
nothing. The group the database names as its bin now is not listed: it stays out of reach as long as
it is the bin. A group chosen as the recycle bin on the same dialog's **Recycle Bin** tab is not
released at **OK** either, and the log gives the reason.

**Synchronize every copy of the database before a release.** A release reaches the other copies with
the next synchronize and serves the group there as well, with everything in it by then. A copy that
still uses the group as its recycle bin goes on deleting into it until that synchronize, and the
programs then reach what it deleted.

**An entry with a field whose name begins `KPG.` is taken for the plugin's own**, whole and wherever
it sits, and is out of a program's reach as the bin is: no read and no listing shows the entry, and
its KPG tab takes no rule. An earlier version of the entry that has such a field counts as well. No
program can add such a field, and a field meant for programs needs another name.

**To give such an entry back to programs**, open it twice. First rename or delete the field and press
**OK**, which keeps the entry as it was among its earlier versions. Then open the entry again, delete
every earlier version that has the field on the **History** tab, and press **OK**.

**`A` and `P` are switches, not verbs.** Neither means "may read attachments" or "may read
passwords". Each means "and those too", for whatever else the same rule grants, so a rule holding
switches and no verb grants nothing at all.

**`P` is the difference between recognizing an entry and signing in as it.** Without it, a rule that
grants `R` still answers with the title, the address, the names of every field and the values of the
ones nothing protects; the answer holds `null` in place of a protected value. `.R...L.P` is the
same rule with the passwords in it.

**`P` beside `L` shows a protected title and address, and nothing else that is protected.** A
database can protect titles and addresses as it protects passwords. A program is then shown them
when a rule it holds on the entry carries `P` beside `L` or beside `R`, and it is shown them the
same way by a listing and by reading the entry, whichever of the two its rules let it do: a program
is shown the same parts of an entry whichever way it asks. So a program that lists under
`L` with `P` and reads under `R` reads the title it was listed, and a program that reads under `R`
with `P` and lists under `L` is listed the title it reads. The password and every other protected
field still need `R` and `P` in one rule. Without `R` a rule holding `L` with `P` shows the title
in listings and nothing by reading, since reading is not something it grants.

`.R...L..` is the grant to give a program that has to work out which entry it is looking at. `L`
alone falls short of that where the database protects titles and addresses.

**It governs changing them too.** A rule with `U` and without `P` can correct an address and cannot
overwrite a password; a rule with `C` and without `P` can add a field and not a protected field, to
an entry that is there or with an entry it makes, and naming the password there counts whatever
its value. This is worth more than it looks: a program that
quietly replaces a password with a password somebody else chose has taken the account, and nothing
in a log of "an entry was updated" states which happened.

**KeePass decides whether a value counts as protected**, and this plugin follows it. KeePass keeps
some fields encrypted in memory, the password by default, and an operator can mark any field or
unmark one. A field nobody protected is not a secret here however secret it reads, so a program
given `R` and not `P` will still be told what is in the notes if nothing protects them.

## Limits on a program's writes

**A write verb reaches further than the entry it is written on.** KeePass evaluates what a field
holds rather than using it as it stands, whoever wrote it. It replaces placeholders such as
`{USERNAME}`, references to other entries and environment variables such as `%TEMP%`, and some
placeholders act, to make a new password for instance, or to start a program, which KeePass asks
about first while that question is switched on. It does so when an entry is selected, copied, typed,
opened, printed or exported, and over the whole open database, without regard to these rules. So a
program that may change one entry could have the operator's own click read, change or send away what
the rules never let that program reach.

**So the gate refuses a text KeePass would evaluate**, wherever a program writes it: a field of an
entry or its name, a group's name and notes, the name of an attachment or an icon. The program is
answered `placeholder` and nothing is stored. That covers KeePass's own placeholders and references,
the placeholders other plugins have announced to KeePass, and any name of three characters or more
between two percent signs that looks like a variable's, such as `%API_KEY%`, since a computer the
database is opened on may have it. It does not cover the placeholders of a plugin that announces
none, nor those of another program that opens the database. A link in the pane under KeePass's entry
list is evaluated as it is shown there, which is not always as it is stored, so the gate searches
the text as that pane may show it. Everything else is ordinary text and is stored: a brace, a
percent sign, `${HOME}`, `{id}`, and a web address encoded in UTF-8.

**An honest program is refused such a text as well, with no exemption:**

- notes that describe placeholders, a text such as `${PASSWORD}` or `{{password}}` from a template,
  and the route of an API such as `/entries/{uuid}`
- a path such as `%APPDATA%\Invented`, `LIKE '%name%'` in SQL, and a web address in an encoding
  older than UTF-8
- `{s:` and `{c:`, as serialized PHP and short maps in YAML hold them
- in Chinese, Japanese and Russian texts, a drive letter `C:` or `S:` directly behind certain
  characters, because KeePass may show such a character as a brace; a space between them is enough
- the field `KPRPC JSON`, in which the browser extension Kee keeps its older configuration of an
  entry through its KeePass plugin KeePassRPC, with `{USERNAME}` and `{PASSWORD}` in it; reading
  that field, and changing other fields of such an entry, is not affected
- about 1 in 650 generated passwords of 20 characters, so the program generates another, or leaves
  `{` and `%` out; a password somebody else chose goes into an attachment, or the operator enters it
  in KeePass

**It refuses the characters KeePass would press keys for as well.** KeePass types a line break as
Enter, a tab as Tab and one invisible character as Delete, so a user name holding a line break would
move the password typed after it into whatever has the focus by then. A title, a user name, a
password, a URL and the name of a group or an icon are therefore one line each, as in KeePass's own
dialogs, and hold none of the characters that embed, override or isolate a text direction either,
which can make an address look like another. Notes and custom fields keep line breaks and tabs, so a
value over several lines, such as a key in PEM, belongs there or in an attachment. No text holds a
character of Windows' symbol fonts, such as a bullet copied out of Word, since KeePass shows it as
another character. The program is answered `control character`.

**The operator answers for what is built on a program's values.** A text of the operator's own that
takes in what a program may write puts the program's value beside something else, and two harmless
pieces can make a placeholder together. That goes for a URL or a field with placeholders in it, a
URL override, KeePass's ready-made overrides for `ssh` among them, a trigger, and a reference from
another entry. So such a text is to take in only what is written by programs trusted with the whole
database. That means every program with a rule granting `C` or `U` on the entry the value comes
from, or on the group whose name or notes it takes in. The KPG tab there lists those rules, but not
a program whose rule has been taken away since, and what that program wrote is still there. So give
`U` and `C` as carefully as `R`. Three things are easy to miss:

- **A reference that searches, such as `{REF:P@T:Bank}`, takes the first match in the whole
  database**, so a program allowed to make or rename any entry in it can become what the reference
  finds. A reference by identifier, which KeePass's own dialog proposes, always finds the same
  entry.
- **A reference by identifier that stands alone in its field joins nothing**, so what a program
  wrote makes no placeholder there. The value it brings is the program's all the same: in a URL it
  decides where the URL leads, and in a title which window auto-type picks.
- **An auto-type sequence naming whole fields is safe from placeholders**, since KeePass escapes
  what it types, but a line break in a custom field it names is typed as Enter.

**The gate does not look at what is in the database already**: it checks what a program sends, and
nothing that was typed in KeePass or came with a merge.

**The gate does not check where a URL points.** KeePass hands a path, a network share or any scheme
Windows has a program for to that program, with nothing asked, and asks before it runs a command
line, `cmd://`, only while that question is switched on. And with a URL override switched on, under
**Tools**, **Options**, **Integration**, it puts the URL into a command line, with the entry's user
name or password where the override names them. So don't open a URL a program may have written.

**A link in an entry's notes is opened the same way, and by a single click.** The entry view, the
pane under the entry list, makes a link of a web address in the notes, the title, the user name or
a field of the entry's own, and clicking it hands it to the browser as opening the URL does, with
nothing asked. So a link in an entry a program may have written is to be left alone as its URL is.

**A link in an attachment can do what the gate refuses everywhere else.** The content of an
attachment is not checked, and a click on a link in KeePass's own attachment editor or viewer
evaluates the link's address, with the placeholders and the references to other entries in it, but
not the placeholders about the entry itself, such as `{USERNAME}`. In an `.rtf` file that address
can differ from the address shown. So don't click a link in an attachment a program may have
written.

**Global auto-type chooses an entry by its title, so the gate switches auto-type off where a program
chose the title.** When the operator presses KeePass's global auto-type hot key, an entry matches if
its title is contained in the title of the window in front, and when only one entry matches, KeePass
types its user name and password into that window without asking. A program with `U` on an entry
could rename it after a window of its own, such as a web page it serves, and be typed a password the
rules never let it read. So auto-type is off for an entry a program makes, and goes off for an entry
whose title or URL a program changes, since KeePass can be set to match on the URL as well. A new
password, user name, note, custom field or attachment leaves it alone, so a program that rotates
passwords does not get in the way.

**Only the operator switches it on again.** KeePass shows the auto-type commands of such an entry in
gray, its hot key passes the entry over, and neither gives a reason. The column **Auto-Type -
Enabled** does, which **View**, **Configure Columns** adds to the entry list: it reads `No (entry)`
where the entry's own switch is off. Look at the title and the URL first: a short or common title
such as `Login` fits many windows, and a web page can have any title. Then open the entry with **Edit
Entry**, go to **Auto-Type** and tick **Enable auto-type for this entry**. A double click in that
column opens the entry there, and **Edit Entries** ticks it for all selected entries at once.
It stays on until a program changes the title or the URL again. An entry a program made or renamed
under an earlier release still has it on.

**KeePass types without asking wherever a single entry matches**, and an entry with auto-type off no
longer counts. So of two entries for one site, the second is typed at once after a program changed
the first, where KeePass asked before. To see which entry is about to be typed, turn on **Always show
global auto-type entry selection dialog** under **Tools**, **Options**, **Advanced**.

**Titles can be left out of the choice altogether, with the windows of each entry named by hand.**
Add them on the entry's **Auto-Type** tab, under **Use custom sequences for specific windows**, and
switch off **An entry matches if its title is contained in the target window title**, also under
**Tools**, **Options**, **Advanced**. The hot key then finds an entry only by those windows, so a
title a program wrote no longer counts, whichever release it was written under. The options below
it, for the URL, its host and the tags, are off by default. KeePass keeps these options in its own
settings and not in the database, so set them on every computer the database is opened on. An entry
with auto-type off is passed over all the same, its windows included, until it is switched on again.

**A browser extension chooses an entry by its URL, and asks nothing about auto-type.** An extension
that fills in passwords picks the entry for a page by the entry's URL, so a program that may change
the URL also chooses the page the password is filled in on, and the gate does not prevent it. For
Kee, the field `KPRPC JSON` holds further addresses as well, and the setting for filling in and
submitting without asking. Kee sees only what is inside its Home group, so keep the entries a
program may change outside that group: **Set as Kee Home group** is on the **Kee** tab of a group's
dialog. That was read in KeePassRPC's public source and not tested.

**A write verb can also push an entry's older versions out of its history.** Every change the gate
makes to an entry first keeps the entry as it was, as an edit in KeePass does, and KeePass keeps
only as many of those versions as **Database Settings**, **Advanced**, allows, so a program that
changes an entry more times than that has pushed out every version from before it started, and the
audit names each of those writes. A program that may change a value and not read it does so even
by writing the value that is already there, since for that program every update is a change.

**A write verb can also make an entry as large as its program likes.** A request carries at most
65536 characters in a value and 1 MiB in all, and nothing limits how many requests add to an
entry, so a program holding `U` or `C` on an entry can grow it, and the database file and the
time every save takes with it, a request at a time; the audit names each of those writes.
Reading such an entry is not refused: the gate writes the answer as it is sent, so a large
entry costs KeePass little memory, and costs time on the connection that reads it. A program
holding `S` makes the entry smaller by stripping fields.

**An attachment is opened by its name.** A program holding `C` with `A` chooses what an attachment
is called, and KeePass hands an attachment it cannot show itself to whatever Windows starts for its
name's ending, a program included, when the operator double-clicks it. The gate refuses a name
holding the characters that reorder how text is displayed, so a program cannot show the operator a
document's name on something that ends in `.exe`, but a name that states `.exe` plainly is still one
it may choose. The operator's KeePass may open anything a program may create.

**A field is filled in by its name too.** The gate refuses a field or attachment name holding a
character drawn as nothing at all, a zero-width space, a joiner, a soft hyphen, a byte order mark,
a variation selector or a Hangul filler among them, so a program holding `C` cannot add a second
field drawn exactly as `Password`, beside the real `Password` and holding what the program chose,
for the operator to type a credential into or copy from. A name is not checked for looking like
another in any other way: a letter from another script, or a space at the end, still makes a name
of its own, which the entry's **Advanced** tab shows beside the others. A field's name holds no
brace, as in KeePass's own dialog.

**A removal can answer "busy" for a moment.** If the database uses a recycle bin and holds none, the
next removal makes one, and while the Database Settings dialog is open it holds its own copy of that
choice: making the bin underneath it would be undone by its OK. So the removal is refused until that
dialog is closed, which is worth retrying rather than an error.

**A change waits while KeePass is busy with something of its own.** A change and the save that keeps
it happen together on KeePass's own thread, and the things KeePass takes a moment over, saving,
importing, synchronizing, exporting, and anything it shows its progress window for, such as **XML
Replace**, all use that thread while they run. A change made in the middle of one of them would be
made against a database that is being written, which ends with half of somebody's import on the disk
or a change a program was told had been saved not being there. So a change waits for KeePass to
finish, for up to half a minute, and answers "busy" when KeePass is still at it after that. While
KeePass is waiting for an answer to a message box, a change answers "busy" at once, since nothing
happens on that thread until the box is closed.

### Dialogs that hold changes back

**Every change to a database answers "busy" while one of these is open on it**, since the save that
keeps a change would meet what the dialog does or write something KeePass may take back:

- **Add Group**, whose Cancel takes the new group out again.
- **Edit Entries**, for several entries at once, which keeps an icon of its own in the database.
- **TAN Wizard** and **XML Replace**, which change entries while their OK is handled.
- **Entropy Collection**, which **Generate Password** and the creation of a key file open where
  mouse and keyboard input is collected. It holds back changes to every open database.

Pairing, a renewal and giving up a certificate are changes too. While **OTP Generator Settings** is
open on the database, every change to an entry answers "busy", since its OK puts back a copy of an
entry and nothing tells which entry that is. Each refusal tells the program to come back in two
seconds, so such a dialog is best not left open.

### Removals and the switches

**Neither switch applies to `S` or `D`.** Removing something shows nobody anything, and a rule
that may remove an entry already takes everything in it. So `...S....` removes an attachment on its
own, and asking for a switch first would forbid the smaller act while allowing the larger.

**With one exception, and it is about `C` rather than `S`.** A rule holding both `S` and `C` could
take a protected field away and put another back under the same name, which ends with a protected
field holding a value the program chose. That is writing a secret, which is what `P` governs, so a
program is refused the strip of a protected field while any of its profiles holds `C` there without
`P`, whichever profile holds the `S`. A program whose profiles hold no `C` there, or hold it only
with `P`, is unaffected: it has nowhere to put an unprotected value back.

## Inherited rules

Rules from the groups above are shown among the rules set here, in gray, with **Inherited** as
their state and nothing in the last column:

![The same tab on an entry, showing what the group above grants](images/entry-access.png)

Gray means the rule is not set at this group or entry; a group above sets it. There is nothing to
remove here, which is why the last column is empty on those rows.

This is deliberate. A table listing only what is set here would report nothing for an entry that a
group above already opens wide, and somebody reading that would be invited to grant more.

**A rule chosen on an inherited row replaces the inherited rule here and below.** The tooltip of
the new rule's mask states which way: "Narrows", "Widens", "Replaces" or "The same as", then the
inherited mask.

**A line through the mask, with Refused as the state, is a rule that stops at this group or
entry.** That is what an inherited rule looks like once **Refuse any profile not named here** is
ticked here: the rule still stands above, and nothing of it is let through. The row stays on the
table because seeing what the check box refuses is the reason for ticking it. To let such a profile
in, click its mask, choose what it may do here and press **Enter**, which puts a rule of this group
or entry's own on the row. **Enter** keeps the check marks even when they are the same as the rule
above already had; clicking away from them does not, so looking at a refused rule never lets it
through.

**A line through the mask, with No profile as the state, is a rule for a name that is off the
database's list**, set here or arriving from above. It grants nothing until the profile is added
back on the **Profiles** page, and its tooltip states as much. A rule from above that the ticked
box refuses stays refused once the name is back, and its tooltip states that too. Hovering over the
profile shows its whole name, which the column cuts where the name is long.

## Nearest wins

For any one profile, the nearest rule wins.

- A rule on the entry beats every group above it.
- A rule on a group beats the groups above that one.
- A profile that no rule names is answered by whatever the groups above state.
- The search ends after 64 levels, the group or entry itself among them. A rule further up is not
  found, which refuses, and the **KPG** tab there states **Deeper in the tree than the gate reads**.

Different profiles do not interfere: they are worked out separately and combined, so a program
holding two profiles may reach what either of them reaches. A change has to be allowed by one
profile, though: removing an entry needs `D` from one profile in both places, and two profiles
holding one `D` each do not add up to it. Listings are where profiles work together: a listing can
be taken from a group one profile may list, and shows every item in it that any profile the program
holds may list, with a protected title where a profile it holds carries `P` beside `L` or `R` there.

An empty mask is a rule too. `........` on a group grants that profile nothing from there down,
until a nearer rule below names the profile again, which is how a subtree is closed off for one
profile while leaving the rest alone. A rule further down that names the profile still grants what
it states, so look below before relying on the closing. A profile just
picked arrives with exactly that, so a new rule starts by granting nothing and is opened
deliberately.

## Refusing everything not named

The check box at the bottom, **Refuse any profile not named here**, is stronger than any rule and
worth understanding before using.

Without it, a profile with no rule here keeps whatever the groups above grant it. With it, this node
refuses every profile it does not name, and a grant from a group above stops reaching here or
anything under it.

It closes the way in from above, not the way in from below: a group or entry under this one that
names a profile itself still grants what its own rule states, because the nearest rule about a
profile is the one that answers.

Use it on a group holding things no program should reach.

**Clearing the box lets through every profile the table then shows as inherited**, each as far as
its grant from above reaches at that press. A profile whose rule here was removed while the box was
ticked is among them. To keep such a profile out, give it a rule on the same tab before **OK**: an
empty mask keeps it out altogether.

**The box can show a third mark, neither ticked nor clear.** Copies of the database set the box
differently, and until it is set again the gate refuses every profile not named here, as a ticked
box does. The first press ticks it and the next clears it; [Copies of a
database](#copies-of-a-database) has how it comes about.

![The check box in its third mark, and the inherited rule it refuses](images/rule-box-mixed.png)

## Removing a rule

The **X** in the last column removes the rule of its row at this group or entry, also while
**Refuse any profile not named here** is ticked. Until the dialog closes, the row shows what the
profile is left with: the rule a group above grants, as **Inherited**; the same rule struck
through, as **Refused**, where the box is ticked; or a row with no letter where no rule arrives
from above.

**A removed rule is not an empty rule.** An empty mask is a rule: it keeps the profile out here and
below whatever a group above grants. A removed rule leaves the profile to the groups above.

**A profile whose rule was removed is given what the groups above grant, and at most what they
granted when the rule was removed.** A rule widened above later, in this copy of the database,
carries this group or entry along: the **OK** that widens the rule above lets the wider grant
through here as well. When that **OK** could not, since the rules below were changed while its
dialog was open, [the plugin's log](getting-started.md#the-plugins-log) names the group or entry
it left. A widening that arrives from another copy of the database carries nothing along. Either
shows here as an **At most** row, which [Copies of a database](#copies-of-a-database) describes.
The same holds where the box was cleared: every profile it let through is given at most what
reached this group or entry at that press.

**A rule removed while the box was ticked lets nothing through**, since nothing was let through
when it was removed, and it stays so where another copy of the database clears the box. Clearing
the box on this tab lets that profile through with the rest, as above.

## Reading the State column

The State cell of a row holds a word, or nothing for a rule set here that stands alone and is in
force as shown. Hovering over the cell shows a tooltip that explains the word for that row: what
happened, what the gate grants the profile here, and what a press on the row does.

| State | The row | The grant for the profile here |
| --- | --- | --- |
| *(empty)* | a rule set here | the permissions shown |
| **Inherited** | gray: no rule here, so the rule of a group above applies | the permissions shown, or, with an **At most** row under it, what both rows share |
| **Refused** | gray and struck through: **Refuse any profile not named here** is ticked, so the rule from above stops here | nothing |
| **At most** | under an inherited row, bound to it by a bracket: the rule here was removed when less arrived than arrives now, and this row shows what arrived then | the permissions this row and the inherited row share; the **X** lets the whole rule through |
| **Unmerged** | a row of several bound by a bracket: copies of the database set the rule differently before they were synchronized, and each row is the rule of a copy | the permissions all the rows share, until a single rule is left; the **X** removes this row |
| **Removed** | a row among such rows: in this copy the rule was removed | as for **Unmerged** |
| **Missing** | no letter: the rule's record was deleted by something other than the plugin, and its content is gone | nothing, until a rule is chosen on the row |
| **Unreadable** | no letter: the rule's record is there and cannot be read | nothing, until a rule is chosen on the row |
| **No profile** | struck through: the database's list does not hold the name | nothing, until the name is added back |

When several states hold for a row, the cell shows the first of **No profile**, **Missing**,
**Unreadable**, **Unmerged**, **Removed**, **At most**, **Refused** and **Inherited**, and the
tooltip has a line for each. **At most**, **Unmerged** and **Removed** arise where copies of a
database are synchronized, and [Copies of a database](#copies-of-a-database) describes what to do
about each. An **At most** row with the inherited row above it, and the rows of an **Unmerged**
rule, stand on a light red, and the letters in which their masks differ are bold.

**A Missing or Unreadable rule is refused rather than skipped.** Nobody can tell what the rule
was taking away, so the profile is granted nothing at that group or entry, and nothing under it
unless a nearer rule answers. A rule chosen on the row replaces the record at **OK**, and the
**X** takes the rule off. A **Refuse any profile not named here** setting whose record is missing
or unreadable shows the box ticked, with a tooltip stating so, and refuses every profile not named
there until the box is set again. Such a rule on a group above refuses below as well, and is
replaced on the group that holds it. A rule goes **Missing** where the entries that held it in
[the plugin's group](getting-started.md#the-plugins-group) were deleted, by hand or by a program
other than KeePass; some such deletions end the serving of the whole database, as that section
describes.

## A read-only tab

**The tab shows the rules and takes no change** in these cases. The table then has no **X** and
opens no list, the check box is gray, and a line over the table gives the reason, in place of the
line that states where rules come from:

- **No certificate authority yet**, as [The place of the rules](#the-place-of-the-rules) has it.
- **The plugin's data cannot be used.** "The data of KeePassGate in this database cannot be used,
  so no rule can be written." The gate then serves nothing of the database either, and the
  Certificate Authority page of the database settings states why.
- **KeePass's dialogs could not be watched.** "The dialogs of KeePass could not be watched in this
  session, so no rule can be written." [The plugin's log](getting-started.md#the-plugins-log) names
  what was missing, and nothing is written into the plugin's group until KeePass is started again.
- **A group or an entry of the plugin's own.** "Data of KeePassGate. No client reaches the data, so
  no rule applies here." An entry of the operator's own is taken for the plugin's where it, or an
  earlier version of it, has a field whose name begins `KPG.`. [Writing a rule](#writing-a-rule)
  describes how to give it back to programs.
- **Several entries edited together.** "Several entries at once. Rules are shown and changed for a
  single entry." Open an entry by itself to change its rules.
- **An earlier version of an entry**, opened from its **History** tab. "An earlier version of the
  entry. The rules shown are the rules of the entry as the rules stand now." A rule belongs to the
  entry and to no version of it, so the tab shows every row the entry's own tab shows.
- **A KeePass that does not tell the plugin which database, group or entry the dialog is about.**
  The line names which, and [the plugin's log](getting-started.md#the-plugins-log) what was
  missing.

## Press OK

**The rules changed on the tab are written by the dialog's OK, all of them together, and discarded
by Cancel, Escape and the close box.** Nothing is written while the dialog is open. KeePass asks
whether to keep an entry's changes only where the entry itself changed, so **Escape** after changing
rules alone discards them without a question. **Yes** to that question keeps the rules with the
entry's changes, and **No** discards both.

**OK puts the rules in force at once and marks the database as changed.** The gate decides its
next request by them. KeePass's title shows the database as changed, also where nothing else on
the dialog was touched, and KeePass treats the rules as any unsaved change when it closes, locks
or exits.
**Saving the database** is what puts them in the file, as for any edit. A change of rules alone
gives the group or entry no new modification time and an entry no new version in its history.

**A change that OK did not keep is told in a message once the dialog has closed**, titled
"KeePassGate (KPG)". When a part of the changes was written, it begins "Not every change made
on the KPG tab was kept." and ends "The KPG tab of the group or entry shows the rules as kept.",
so open the tab again to see which rules stand. When nothing was written, it begins "No change
made on the KPG tab was kept." Between them is a line for each cause:

| The line | The cause | The remedy |
| --- | --- | --- |
| "The new version of a rule no longer fits the room the store gives." | the rule was changed more often than its record has room for | the rule stands as it was; the plugin's log names it |
| "The rules of the group or entry changed in the database while the dialog was open." | the rules there were changed between the press and **OK**, by a synchronize for instance | open the tab again and make the change against what it shows |
| "The data of KeePassGate in this database cannot be used as the data stands." | the plugin's group stopped being usable while the dialog was open | the Certificate Authority page of the database settings states why |
| "A change was not in a form the store takes." | the change was none the tab offers, or the entry gained a field whose name begins `KPG.` while the dialog was open | remove such a field as above; the plugin's log has the details |

![The message after an OK that left a change out](images/rule-not-kept.png)

A message that begins "No change made on the KPG tab was kept:" gives the cause after the colon:
KeePass was part way through something of its own, a dialog was open that would have undone the
write, the database stopped taking rules while the dialog was open, or the plugin's group has no
room left for the change. Close what is open, open the tab and make the change again. A [full
store](getting-started.md#a-full-store) has a section of its own. A message that begins "A
defect stopped the write" is a fault of the plugin's own, and the rules may or may not have been
kept: open the tab to see. [The plugin's log](getting-started.md#the-plugins-log) names the group or
entry by the first eight characters of its identifier, never by its title, with every rule that was
not written.

The **KPG** tab in the database settings dialog works the same way: both tabs hold every change
until OK, and OK and Cancel do what they promise.

## The storage of a rule

In the plugin's own group in the database, `KeePassGate (internal state)`, beside the certificate
authority and the clients, under the identifier of the group or entry it is about. It travels with
the database, it is covered by the database's encryption, and nothing is written on the group or
entry itself.

**A rule stays with its group or entry and with nothing else.** A group or an entry moved elsewhere
keeps its rule. A copy is a group or an entry of its own, with an identifier of its own, so
**Duplicate Entry** and **Duplicate Group**, copying entries or a group into another group or
another database, and making an entry from a template give the copy no rule: the copy grants what
reaches it from the groups above. So a copy of an entry that a rule of its own kept narrow is as
open as the group it lands in: look at the **KPG** tab of the copy, and set its rule, before
relying on it. An earlier version of an entry, restored from its history, changes no rule.

## Copies of a database

Rules can be changed in two copies of a database before the copies are synchronized in KeePass,
on two machines for instance. Each change is an entry of its own in the plugin's group, so a
synchronize brings each copy the changes it lacks, and the gate never grants more at a group or
entry than the rules standing there allow together. [Other programs](other-programs.md) lists the
programs besides KeePass that can bring the copies together.

**Different profiles changed at the same group or entry do not meet.** Both changes hold, and
nothing is left to settle.

**The same profile's rule changed in both copies stands in both versions.** The tab shows a row
for each copy's rule, bound by a bracket, with **Unmerged** as the state, or **Removed** for a
copy in which the rule was removed. Until a single rule is left, the gate grants what all the
rows share, which the tooltip of each row states. To choose among them, remove the rows that are
not wanted with their **X**: the row that is left is a rule like any other, and can be changed on
the same tab before **OK**. A row of such a group offers its **X** and no list, so no single press
grants more than some copy's rule held. When each copy removes a different row before the copies
meet again, every row is back afterwards, and the choice is made again in a copy that holds them
all.

![The rule for reader in three rows, Unmerged, with a Removed row among them](images/rule-versions.png)

**The check box set differently in two copies shows its third mark**, and the gate refuses every
profile not named there until the box is pressed: [Refusing everything not
named](#refusing-everything-not-named).

**An At most row is a grant from above held back to what it was.** When a rule was removed, or the
box cleared, in a copy, and a rule above was widened in another, the group or entry gives the
profile what the first copy gave: the inherited row shows the wider rule that arrives, and the
**At most** row under it the permissions that arrived when the rule here was removed or the box
cleared. The gate grants what both rows share. To let the whole grant through, press the **X** on
the **At most** row and then **OK**: the inherited row then stands alone. An **At most** row with
no letter is a rule that was removed while the box was ticked, and grants nothing until its **X**
is pressed. A group or entry whose rule was removed keeps what it recorded where it is moved, so
under a group that grants more than its former place it shows an **At most** row the same way.

![An At most row under the inherited rule it cuts](images/rule-limit.png)

**The plugin cannot settle these cases between copies**, each because the database then holds
exactly what a single careful operator could have made on purpose:

- **A rule above narrowed in a copy and widened again in another that never saw the removal
  below.** A group or entry whose rule was removed gives again what it gave when the rule was
  removed, and never more. Synchronize both ways before changing a rule above a group or entry
  that another copy changed.
- **Two rules removed in two copies, the upper of which granted exactly what arrived at it
  anyway.** Nothing marks either place, and the next widening above both reaches the lower. Before
  widening a rule, look at the tabs of the groups and entries below it that have no rule of their
  own.
- **A group or entry with no rule of its own, moved in a copy while a rule above its new place was
  changed in another.** A group or entry that has to stay closed wherever it is moved needs a rule
  of its own.
- **A group moved into a group that was inside it.** A synchronize can leave the moved group at its
  old place in the other copy for good, and a program is then answered by that place there. After
  reorganizing groups, synchronize and compare the trees of the copies. A group that has to stay
  closed needs a rule of its own.
- **An At most row that stopped holding anything back is forgotten.** Once a rule above is
  narrowed, in the copy that holds the row, to what the row allowed, the **At most** row goes,
  and a later widening above in that copy carries the group or entry along.
- **A name added back in a copy while a rule for it was widened in another**, as [Naming
  profiles](#naming-profiles) has it.

After synchronizing copies that each changed rules, open the **KPG** tabs of the groups and
entries that were changed and read their State columns.

## The access of a program

Two answers, and both have to allow it:

1. **The admission record**, which lists the profiles approved for that certificate. Only the ones
   this database still names count.
2. **The rules**, which state what those profiles reach.

The record is read from the open database on every request, so removing it takes effect at once.
A node a program may not reach and a node that does not exist answer the same way, so a refused
program cannot map the database by asking.

**An entry or group a program may see still names the group it is in**, by identifier, even where
the rules hide that group. So a program shown an entry inside a group it may not reach learns that
the group is there and which of what it is shown share it, though never the group's name or anything
else in it.

**A program can ask what it may do at a group or an entry** before it tries. It is told one mask for
each profile it holds, written as this tab writes them, and nothing about a profile it does not
hold. Each mask is what the gate grants that profile at that group or entry. When this tab shows an
**At most** row or **Unmerged** rows there, the mask is what those leave, and for a **Missing** or
**Unreadable** rule it holds no letter. It is about that group or entry alone, so a `D` on an entry
can still be refused by the group it is in, which removing it asks as well. A switch beside nothing
but `S` or `D` is left out, since it reaches nothing removing does not already take. A group or an
entry where none of its profiles may do anything is answered as one that does not exist, and the
audit records the question as it records any other.

**It is told whether Refuse any profile not named here is ticked there**, as well, so a program
given a group can check that a grant made above the group reaches no profile the group does not
name. The box counts as ticked in its third mark and where a record of the setting is missing or
unreadable, since the gate refuses then as it does for a ticked box. Only the box on that group
or entry is reported, not a box on a group above it. It is told no profile it does not hold, nor
what the rules there grant such a profile. When the box is ticked, it does learn that each of
its own profiles granted anything there is named by the rules there, since nothing from above
reaches any other profile.

Nothing else is asked. An entry KeePass shows as expired, by its date or after **Expire Now**, is
still served, because expiry is KeePass's advice to whoever uses the entry rather than a control.
A program holding `R` is told when an entry expires, one holding `L` may ask a listing to leave the
expired ones out, and one holding `U` may move the date or take it off, as it would after rotating
the password. To take a retired credential out of a program's reach, take it out of the rules.

**A program may change the icon of an entry with `U`, set it with `C` and see it with `R`.** It can
take one of KeePass's own icons, a picture it sends, such as the favicon of a website, which KeePass
then lists among the custom icons, or a custom icon already there, by its identifier or its name. It
changes and removes no icon, since other entries may use it. KeePass removes the icons that no entry
and no earlier version of an entry uses, under **Tools**, **Database Tools**, **Delete Unused Custom
Icons**. A program with `C` or `U` can find out whether an icon has a name it guesses, so an icon's
name is no place for anything confidential. It can also store another picture under a name that is
there, and choosing an icon by that name is then refused, since two have it. The identifier of an
icon stays its own. A program's name for a picture is kept only where the database is saved as a
KDBX 4.1 file already, which KeePass does once an icon has a name or a group has a tag, among other
things.

**A program reads the values as the entry stores them.** A field reference such as `{REF:P@I:...}`
or a placeholder such as `{USERNAME}` reaches it as that text, not as the value KeePass would show
or type, because resolving one reads another entry, or the machine, without asking the rules. An
entry that borrows its password from another by reference gives a program the reference, and the
program needs the rules on the other entry to read what it points at. The reference client follows
such a reference when it is asked to by reading the other entry through the gate, so the rules on
that entry decide, and the audit has a line for the read.

**A program's new entry expires only when the program asks it to.** KeePass can give every new
entry an expiry, under **Tools**, **Options**, **Security**. An entry a program creates gets that
expiry when the program asks for it, and none when it does not, so a rotation policy set there
reaches what a program makes only where the program asked for it.
