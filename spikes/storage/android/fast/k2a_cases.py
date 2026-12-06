# cspell:ignore cachemark cachesaved cachestable davmark davpw davquick davrequest devsaved
# cspell:ignore openedsha serversaved sname srcsha textre devsha tmode
"""Keepass2Android's emulator cases, in the steps of `steps.py`: the k2a-store measurement's
(section 17), and below them the first measurement's and the overwrite measurement's on device
files (sections 5 and 11).

Each of section 17's is what the family's flow of the same name did on the screen, from the
snapshot's state (Keepass2Android at its start screen, the first-start notices gone, the system
file picker left in Download, preferences A), with three things changed and nothing else: the
screen is read through the live session instead of a dump per step; a fixed sleep that waited for
something is a wait for that thing (the file written, the server's file written, a request
reaching the server); and the accessibility events the old flows logged after a press are not
taken, since a second UiAutomation connection would end the session's (they logged window titles
only in the record). What the program was asked and answered, and the order of every press, are
the old flows'.

${NAME} is the file's name on the device, ${SRC} the arriving base, ${PW} the database password,
${DAVPW} the WebDAV password, ${K} the family's scripts, ${SNAME} the file's name on the server.
"""

# k2a-open.flow and picker.flow: Open file..., System file picker, the file (the picker is in
# Download already), the password, Unlock.
OPEN = [
    ('tap', 'rid:start_open_file'),
    ('tap', 'text:System file picker'),
    ('tap', 'text:${NAME}.kdbx', 30),
    ('typepw', 'rid:password_edit', '${PW}'),
    ('tap', 'rid:pass_ok'),
    ('waitfor', 'rid:fabAddNew', 120),
]

# k2a-add.flow up to the press on Save: an entry ${ENTRY} at the root.
ADD = [
    ('tap', 'rid:fabAddNew'),
    ('tap', 'text:Add entry'),
    ('maybe', 'text:No', 4),            # "Add templates?" on the first entry added
    ('type', 'rid:entry_title', '${ENTRY}'),
    ('tap', 'rid:menu_save'),
]

# k2a-merge.flow: open, the arriving copy pushed over the file, an entry added, saved, the
# question recorded and answered "Yes, merge", then the file written.
MERGE = OPEN + [
    ('adb', 'push', '${SRC}', '/sdcard/Download/${NAME}.kdbx'),
    ('adb', 'shell', 'sha256sum /sdcard/Download/${NAME}.kdbx'),
] + ADD + [
    ('waitfor', 'text:Merge changes?', 60),
    ('dialog',),
    ('tap', 'text:Yes, merge'),
    ('waitfor', 'rid:fabAddNew', 60),
    ('devsaved', '/sdcard/Download/${NAME}.kdbx', '${SRCSHA}', 60),
]

# k2a-A.flow: open, an entry added, saved, the file written.
SAVE = OPEN + ADD + [
    ('waitfor', 'rid:fabAddNew', 60),
    ('devsaved', '/sdcard/Download/${NAME}.kdbx', '${OPENEDSHA}', 60),
]

# k2a-dav-open.flow: Open file..., HTTP (WebDav), the address, user and password, OK, the file in
# the program's browser, the password, Unlock.
DAV_OPEN = [
    ('tap', 'rid:start_open_file'),
    ('tap', 'text:HTTP (WebDav)'),
    ('type', 'rid:http_url', '10.0.2.2:8080/'),
    ('type', 'rid:http_user', 'kpg'),
    ('typepw', 'rid:http_password', '${DAVPW}'),
    ('dialog',),
    ('tap', 'text:OK'),
    ('tap', 'text:${SNAME}', 30),
    ('typepw', 'rid:password_edit', '${PW}'),
    ('tap', 'rid:pass_ok'),
    ('waitfor', 'rid:fabAddNew', 120),
]

# k2a-dav-merge.flow: k2a-sy-offline.flow (More options, Work on internal cache only),
# k2a-ow-edit-offline.flow (an entry added and saved, to the cache only), the arriving copy put on
# the server, k2a-sy-online.flow (More options, Synchronize cache copy with source, the question
# answered "Yes, merge", the server's file written), k2a-sy-sync.flow (More options, Synchronize
# database..., a question answered if one comes; the request reaching the server and 5 s more).
DAV_MERGE = DAV_OPEN + [
    ('tap', 'desc:More options'),
    ('checkstate', 'Work on internal cache only'),
    ('tap', 'text:Work on internal cache only'),
    ('dialog',),
    ('cachemark',),
] + ADD + [
    ('maybe', 'text:OK', 3),
    ('waitfor', 'rid:fabAddNew', 60),
    ('cachesaved', 60),
    # The old flow's pauses before the synchronization, kept: started within about a second of
    # the save to the cache, the synchronization ended with the program back at its unlock screen
    # in 4 of 15 cases run without them, and its log showed a crash in PwGroupListAdapter.getView,
    # in a layout pass, where it was read (RUN.md 18.5).
    ('sleep', 4),
    ('dialog',),
    ('host', 'sh', '${K}/dav.sh', 'put', '${SNAME}', '${SRC}'),
    ('cachemark',),
    ('tap', 'desc:More options'),
    ('sleep', 2),
    ('tap', 'text:Synchronize cache copy with source'),
    ('ifthen', 'text:Merge changes?', 25, [('dialog',), ('tap', 'text:Yes, merge')]),
    ('serversaved', '${SNAME}', '${SRCSHA}', 60),
    ('cachesaved', 60),
    ('dialog',),
    ('davmark',),
    ('cachemark',),
    ('tap', 'desc:More options'),
    ('tap', 'textre:^Synchronize database.*'),
    ('davrequest', 30),
    ('ifthen', 'text:Merge changes?', 5, [('dialog',), ('tap', 'text:Yes, merge')]),
    ('cachestable', 30),
    ('dialog',),
]

# DAV_MERGE without those two pauses: the synchronization pressed as soon as the save to the
# cache is steady, the way that met the program's crash most often. For asking whether a
# release still has that crash (batches/k2a-crash.txt), not for the measurement.
DAV_QUICK = [s for s in DAV_MERGE if s[0] != 'sleep']

# ---- The first measurement (RUN.md 5) and the overwrite measurement (RUN.md 11), on device files.
# Each case is the legacy flow's presses in the legacy flow's order, as the recorded step logs
# have them, from the starting state `none` (nothing stored in the program's preferences, as those
# runs had it), with the changes section 17's cases made and four more: a `list` is the screen
# listed in k.py's format; a long press is held 2.5 s, past the starting state's touch and hold of
# 1.5 s; k.py's `append` of `-phone` to a field is the field typed whole, `G` becoming `G-phone`
# (the same value); and a `list` straight after a `dialog` waits as long as k.py's `dialog` took
# (DIALOG_LIST; RUN.md 18.8). ${OUT} is the case's work directory, ${ENTRY}, ${TMODE} and
# ${ANSWER} come from the batch line.
FILE = '/sdcard/Download/${NAME}.kdbx'

# k2a-rename-g.flow: G selected by a long press, Edit, the dialog listed, G renamed G-phone, OK.
RENAME_G = OPEN + [
    ('longpress', 'text:G'),
    ('tap', 'rid:menu_edit'),
    ('waitfor', 'rid:group_name', 20),
    ('list',),
    ('type', 'rid:group_name', 'G-phone'),
    ('tap', 'ui:new UiSelector().resourceIdMatches(".*:id/ok").text("OK")'),
    ('waitfor', 'text:G-phone', 60),
    ('devsaved', FILE, '${OPENEDSHA}', 60),
    ('list',),
]

# k2a-delete.flow: in G, E2 deleted and the question answered No (to the recycle bin), the file
# pulled then; in the recycle bin, E2 deleted again and the question answered Yes.
DELETE = OPEN + [
    ('tap', 'text:G'),
    ('longpress', 'text:E2'),
    ('tap', 'rid:menu_delete'),
    ('waitfor', 'textre:^Delete permanently.*', 20),
    ('list',),
    ('tap', 'text:No'),
    ('gone', 'text:E2', 60),
    ('devsaved', FILE, '${OPENEDSHA}', 60),
    ('adb', 'pull', FILE, '${OUT}/mid-recycled.kdbx'),
    ('tap', 'desc:Navigate up'),
    ('tap', 'text:Recycle Bin'),
    ('longpress', 'text:E2'),
    ('tap', 'rid:menu_delete'),
    ('waitfor', 'textre:^Delete permanently.*', 20),
    ('list',),
    ('tap', 'text:Yes'),
    ('gone', 'text:E2', 60),
    ('devsaved', FILE, '${DEVSHA}', 60),
    ('list',),
]

# k2a-merge.flow of the first measurement: the arriving copy pushed over the open file, an entry
# added, the question listed and answered "Yes, merge".
MERGE_FIRST = OPEN + [
    ('adb', 'push', '${SRC}', FILE),
    ('adb', 'shell', 'sha256sum ' + FILE),
    ('sleep', 3),
] + ADD + [
    ('waitfor', 'text:Merge changes?', 60),
    ('list',),
    ('tap', 'text:Yes, merge'),
    ('waitfor', 'rid:fabAddNew', 60),
    ('devsaved', FILE, '${SRCSHA}', 60),
    ('list',),
]

# x-k2a-menu.flow, the overwrite measurement's exploration: the group view's menu listed.
MENU = OPEN + [
    ('tap', 'desc:More options'),
    ('sleep', 2),
    ('list',),
    ('key', 'BACK'),
    ('sleep', 1),
]

# x-k2a-storages.flow: the storage types listed, from the start screen.
STORAGES = [
    ('tap', 'rid:start_open_file'),
    ('sleep', 2),
    ('list',),
]

# replace.sh, the overwrite measurement's: the arriving copy over the open file, its time by TMODE.
REPLACE = ('host', 'sh', '${K}/replace.sh', FILE, '${SRC}', '${TMODE}')

# The old flows' `dialog` followed by `list`. k.py's `dialog` was a screen dump of its own, 2.3 to
# 2.6 s (18.1), so the listing after it was taken that much later; the session's `dialog` takes a
# fraction of a second, and a listing taken at once saw what the old one came too late to see: on
# the program's restart, "Updated internal cache copy of database file." for a few seconds, in 2 of
# 4 listings taken 4.7 to 5.5 s after the launcher where the record's, 7.2 to 8.0 s after it,
# show it in none (RUN.md 18.8). The pause keeps the listing at the old one's moment.
DIALOG_LIST = [('dialog',), ('sleep', 2.5), ('list',)]

# k2a-look-kpg.flow: the KPG group listed, and back.
LOOK_KPG = [
    ('tap', 'text:KPG'),
    ('sleep', 3),
    ('log', 'entries listed in KPG follow'),
    ('list',),
    ('key', 'BACK'),
    ('sleep', 2),
    ('waitfor', 'rid:fabAddNew', 20),
]

# k2a-reopen.flow: the program started again from the launcher, the file chosen from the recent
# files if the start screen shows (k2a-tap-recent.flow), unlocked.
REOPEN = [
    ('adb', 'shell', 'monkey', '-p', 'keepass2android.keepass2android', '-c', 'android.intent.category.LAUNCHER', '1'),
    ('sleep', 4),
    *DIALOG_LIST,
    ('ifthen', 'rid:start_open_file', 3, [('tap', 'textre:.*${NAME}.*')]),
    ('waitfor', 'rid:password_edit', 30),
    ('typepw', 'rid:password_edit', '${PW}'),
    ('tap', 'rid:pass_ok'),
    ('waitfor', 'rid:fabAddNew', 60),
]

# k2a-ans-<ANSWER>.flow: what the question is answered with, if it comes.
ANSWERS = {
    'overwrite': [('dialog',), ('tap', 'text:No, overwrite')],
    'merge': [('dialog',), ('tap', 'text:Yes, merge')],
    'cancel': [('dialog',), ('tap', 'text:Cancel'), ('sleep', 4), *DIALOG_LIST,
               ('assert', 'ui:new UiSelector().resourceIdMatches(".*:id/entry_title").text("${ENTRY}")'),
               ('tap', 'rid:menu_cancel'), ('sleep', 2), ('dialog',), ('maybe', 'textre:^(Yes|Discard|OK)$', 4)],
    'none': [*DIALOG_LIST, ('fail', 'this case expected no question')],
}


def ow_edit(ctx):
    """k2a-ow-edit.flow: an entry added and saved, the question answered as ${ANSWER} has it, and
    the group view listed once the file is written (after Cancel nothing is written, and the old
    flow's 4 s stay)."""
    answer = ctx['ANSWER']
    written = [('sleep', 4)] if answer == 'cancel' else [('devsaved', FILE, '${SRCSHA}', 60)]
    return ADD + [
        ('ifthen', 'text:Merge changes?', 25, ANSWERS[answer]),
        ('sleep', 3),
        ('dialog',),
        ('waitfor', 'rid:fabAddNew', 60),
    ] + written + [('list',)]


def ow_fg(ctx):
    """k2a-ow-fg.flow: replaced while the program shows the open file, then the edit."""
    return OPEN + [('sleep', 2), REPLACE, ('sleep', 3), ('dialog',)] + ow_edit(ctx)


def ow_bg(ctx):
    """k2a-ow-bg.flow: replaced while the program is in the background, started again from the
    launcher, the screen listed, then the edit."""
    return OPEN + [
        ('sleep', 2),
        ('key', 'HOME'),
        ('sleep', 3),
        REPLACE,
        ('sleep', 2),
        REOPEN[0],
        ('sleep', 5),
        *DIALOG_LIST,
        ('waitfor', 'rid:fabAddNew', 30),
    ] + ow_edit(ctx)


def ow_close(ctx):
    """k2a-ow-close.flow: locked, the database closed, replaced, reopened, KPG listed, the edit."""
    return OPEN + [
        ('sleep', 2),
        ('tap', 'rid:menu_lock'),
        ('waitfor', 'rid:QuickUnlock_buttonLock', 20),
        ('tap', 'rid:QuickUnlock_buttonLock'),
        ('sleep', 3),
        REPLACE,
        ('sleep', 2),
    ] + REOPEN + LOOK_KPG + ow_edit(ctx)


def ow_openclose(ctx):
    """k2a-ow-openclose.flow: replaced while open, locked, the lock screen logged, the database
    closed, reopened, KPG listed, the edit."""
    return OPEN + [
        ('sleep', 2),
        REPLACE,
        ('sleep', 3),
        ('tap', 'rid:menu_lock'),
        ('waitfor', 'rid:QuickUnlock_buttonLock', 20),
        ('dialog',),
        ('tap', 'rid:QuickUnlock_buttonLock'),
        ('sleep', 3),
    ] + REOPEN + LOOK_KPG + ow_edit(ctx)


# k2a-ow-look.flow: replaced, G and E1 shown, back twice, KPG listed, locked and closed; no save.
OW_LOOK = OPEN + [
    ('sleep', 2),
    REPLACE,
    ('sleep', 3),
    ('tap', 'text:G'),
    ('sleep', 2),
    ('tap', 'text:E1'),
    ('sleep', 3),
    ('dialog',),
    ('key', 'BACK'),
    ('sleep', 2),
    ('key', 'BACK'),
    ('sleep', 2),
] + LOOK_KPG + [
    ('tap', 'rid:menu_lock'),
    ('waitfor', 'rid:QuickUnlock_buttonLock', 20),
    ('tap', 'rid:QuickUnlock_buttonLock'),
    ('sleep', 3),
    ('dialog',),
]


def ow_sync(ctx):
    """k2a-ow-sync.flow: replaced, "Synchronize database..." from the menu, the screen logged
    after 2 s and after 8 s more, the file's state logged (devstat.sh), KPG listed, the edit."""
    return OPEN + [
        ('sleep', 2),
        REPLACE,
        ('sleep', 3),
        ('tap', 'desc:More options'),
        ('tap', 'textre:^Synchronize database.*'),
        ('sleep', 2),
        ('dialog',),
        ('sleep', 8),
        *DIALOG_LIST,
        ('waitfor', 'rid:fabAddNew', 60),
        ('host', 'sh', '${K}/devstat.sh', FILE, 'after-sync'),
    ] + LOOK_KPG + ow_edit(ctx)


# <case>: (kind, starting state, steps or a function of the context giving them). The kind decides
# how the opened file is put in place and what is pulled after (run.py): `main` as section 17's
# run-m.sh, `op` as the first measurement's run-op.sh, `ow` as the overwrite measurement's run-ow.sh
# (the file's time set to the device's clock less 600 s), `explore` as its explore.sh (nothing
# pulled), `dav` as section 17's run-dav.sh. The state is run.STATES'.
CASES = {'save': ('main', 'a', SAVE), 'merge': ('main', 'a', MERGE), 'dav': ('dav', 'a', DAV_MERGE),
         'davquick': ('dav', 'a', DAV_QUICK),
         'rename-g': ('op', 'none', RENAME_G), 'delete': ('op', 'none', DELETE),
         'merge-first': ('op', 'none', MERGE_FIRST),
         'x-menu': ('explore', 'none', MENU), 'x-storages': ('explore', 'none', STORAGES),
         'ow-fg': ('ow', 'none', ow_fg), 'ow-bg': ('ow', 'none', ow_bg), 'ow-close': ('ow', 'none', ow_close),
         'ow-openclose': ('ow', 'none', ow_openclose), 'ow-look': ('ow', 'none', OW_LOOK),
         'ow-sync': ('ow', 'none', ow_sync)}
