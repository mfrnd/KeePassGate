# cspell:ignore cachemark cachesaved cachestable davmark davpw davquick davrequest devsaved
# cspell:ignore openedsha serversaved sname srcsha textre devsha tmode tapb appendpw typepwck cancelsync
"""Keepass2Android's emulator cases, in the steps of `steps.py`: the k2a-store measurement's
(section 17), and below them the first measurement's and the overwrite measurement's on device
files (sections 5 and 11), and the synchronize measurement's over WebDAV (section 12).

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
${DAVPW} the WebDAV password, ${K} the family's scripts, ${F} the fast harness's own, ${SNAME} the
file's name on the server, ${BASES} the staged bases, ${TAG} the case's tag.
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
# have them, every step under the line of the old flow it stands for (steps.py), from the starting
# state `none` (nothing stored in the program's preferences, as those runs had it, the program
# cleared and started by the flow), with the changes section 17's cases made and three more: a
# `list` is the screen listed in k.py's format; k.py's `append` of `-phone` to a field is the field
# typed whole, `G` becoming `G-phone` (the same value); and a `list` straight after a `dialog` waits
# as long as k.py's `dialog` took (PAUSE; RUN.md 18.8). The first measurement's last fixed sleep
# after a save is the wait for the write (`devsaved`), what it measures being the file written and
# not the moment; the overwrite measurement's stay fixed sleeps, when the program writes against
# the replacement being what it measures (RUN.md 18.14). ${OUT} is the case's work directory,
# ${ENTRY}, ${TMODE} and ${ANSWER} come from the batch line.
FILE = '/sdcard/Download/${NAME}.kdbx'


def rename_g(ctx):
    """k2a-rename-g.flow: G selected by a long press, Edit, the dialog listed, G renamed G-phone,
    OK."""
    r = 'k2a-rename-g.flow:'
    return open_file(r + '3') + [
        (r + '4 longpress ^G$', 'longpress', 'text:G'),
        (r + '5 tap menu_edit', 'tap', 'rid:menu_edit'),
        (r + '6 waitfor group_name 20', 'waitfor', 'rid:group_name', 20),
        (r + '7 list', 'list'),
        (r + '8 append group_name -phone', 'type', 'rid:group_name', 'G-phone'),
        (r + '9 tap ok@^OK$', 'tap', 'ui:new UiSelector().resourceIdMatches(".*:id/ok").text("OK")'),
        (r + '10 waitfor ^G-phone$ 60', 'waitfor', 'text:G-phone', 60),
        (r + '11 sleep 5', 'devsaved', FILE, '${OPENEDSHA}', 60),
        (r + '12 list', 'list'),
    ]


def delete(ctx):
    """k2a-delete.flow: in G, E2 deleted and the question answered No (to the recycle bin), the
    file pulled then; in the recycle bin, E2 deleted again and the question answered Yes."""
    d = 'k2a-delete.flow:'

    def one(at, answer, written):
        def ln(i, t):
            return f'{d}{at + i} {t}'
        return [(ln(0, 'longpress ^E2$'), 'longpress', 'text:E2'),
                (ln(1, 'tap menu_delete'), 'tap', 'rid:menu_delete'),
                (ln(2, 'waitfor ^Delete.permanently 20'), 'waitfor', 'textre:^Delete permanently.*', 20),
                (ln(3, 'list'), 'list'),
                (ln(4, f'tap ^{answer}$'), 'tap', 'text:' + answer),
                (ln(5, 'gone ^E2$ 60'), 'gone', 'text:E2', 60),
                (ln(6, 'sleep 5'), 'devsaved', FILE, written, 60)]
    return open_file(d + '4') + [(d + '5 tap ^G$', 'tap', 'text:G')] + one(6, 'No', '${OPENEDSHA}') + [
        (d + '13 adb pull ' + FILE + ' <work>/work/runs/k2a/delete/mid-recycled.kdbx', 'adb', 'pull', FILE,
         '${OUT}/mid-recycled.kdbx'),
        (d + '14 tap Navigate.up', 'tap', 'desc:Navigate up'),
        (d + '15 tap ^Recycle.Bin$', 'tap', 'text:Recycle Bin')] + one(16, 'Yes', '${DEVSHA}') + [
        (d + '23 list', 'list')]


def merge_first(ctx):
    """k2a-merge.flow of the first measurement: the arriving copy pushed over the open file, an
    entry added, the question listed and answered "Yes, merge"."""
    m = 'k2a-merge.flow:'
    return open_file(m + '4') + [
        (m + '5 adb push <work>/work/base/${ARRIVING}.kdbx ' + FILE, 'adb', 'push', '${SRC}', FILE),
        (m + '6 sh sha256sum ' + FILE, 'adb', 'shell', 'sha256sum ' + FILE),
        (m + '7 sleep 3', 'sleep', 3),
        (m + '8 tap fabAddNew', 'tap', 'rid:fabAddNew'),
        (m + '9 tap fabAddNewEntry', 'tap', 'text:Add entry'),
        (m + '10 maybe ^No$ 4', 'maybe', 'text:No', 4),
        (m + '11 waitfor entry_title 20', 'waitfor', 'rid:entry_title', 20),
        (m + '12 tap entry_title',),
        (m + '13 text ${ENTRY}', 'type', 'rid:entry_title', '${ENTRY}'),
        (m + '14 tap menu_save', 'tap', 'rid:menu_save'),
        (m + '15 waitfor Merge.changes 60', 'waitfor', 'text:Merge changes?', 60),
        (m + '16 list', 'list'),
        (m + '17 tap ^Yes,.merge$', 'tap', 'text:Yes, merge'),
        (m + '18 waitfor fabAddNew 60', 'waitfor', 'rid:fabAddNew', 60),
        (m + '19 sleep 5', 'devsaved', FILE, '${SRCSHA}', 60),
        (m + '20 list', 'list'),
    ]


def menu(ctx):
    """x-k2a-menu.flow, the overwrite measurement's exploration: the group view's menu listed."""
    x = 'x-k2a-menu.flow:'
    return open_file(x + '2') + [(x + '3 tap More.options', 'tap', 'desc:More options'), (x + '4 sleep 2', 'sleep', 2),
                                 (x + '5 list', 'list'), (x + '6 key BACK', 'key', 'BACK'), (x + '7 sleep 1', 'sleep', 1)]


def storages(ctx):
    """x-k2a-storages.flow: the program started, its change log answered, the storage types
    listed."""
    x = 'x-k2a-storages.flow:'
    return [(x + '2' + MONKEY_LINE, *MONKEY),
            (x + '3 clear ^OK$ start_open_file 40', 'clear', 'text:OK', 'rid:start_open_file', 40),
            (x + '4 tap start_open_file', 'tap', 'rid:start_open_file'), (x + '5 sleep 2', 'sleep', 2),
            (x + '6 list', 'list')]

# The old flows' `dialog` followed by `list`. k.py's `dialog` was a screen dump of its own, 2.3 to
# 2.6 s (18.1), so the listing after it was taken that much later; the session's `dialog` takes a
# fraction of a second, and a listing taken at once saw what the old one came too late to see: on
# the program's restart, "Updated internal cache copy of database file." for a few seconds, in 2 of
# 4 listings taken 4.7 to 5.5 s after the launcher where the record's, 7.2 to 8.0 s after it,
# show it in none (RUN.md 18.8). The pause keeps the listing at the old one's moment.
PAUSE = ('sleep', 2.5)


def dialog_list(at_dialog, at_list):
    """An old flow's `dialog` and `list` at their two lines, the pause between them."""
    return [(at_dialog + ' dialog', 'dialog'), PAUSE, (at_list + ' list', 'list')]


def open_file(at):
    """k2a-open.flow and picker.flow, included at the old flow's line `at`: the program started from
    the launcher and its change log answered, as the starting state leaves it never started, Open
    file..., the system file picker, the file, the password, Unlock."""
    o = 'k2a-open.flow:'
    return [
        (at + ' include k2a-open.flow',),
        (o + '4' + MONKEY_LINE, *MONKEY),
        (o + '5 clear ^OK$ start_open_file 40', 'clear', 'text:OK', 'rid:start_open_file', 40),
        (o + '6 tap start_open_file', 'tap', 'rid:start_open_file'),
        (o + '7 tap ^System.file.picker$', 'tap', 'text:System file picker'),
        (o + '8 waitfor Show.roots 20', 'waitfor', 'desc:Show roots', 20),
        (o + '9 include picker.flow',),
        ('picker.flow:4 pick ${NAME}.kdbx', 'pick', '${NAME}.kdbx'),
        (o + '10 waitfor password_edit 30', 'waitfor', 'rid:password_edit', 30),
        (o + '11 typepwck password_edit <the password>', 'typepw', 'rid:password_edit', '${PW}'),
        (o + '12 tap pass_ok', 'tap', 'rid:pass_ok'),
        (o + '13 waitfor fabAddNew 60', 'waitfor', 'rid:fabAddNew', 60),
    ]


def replace(at):
    """replace.sh, the overwrite measurement's: the arriving copy over the open file, its time by
    TMODE."""
    return (at + ' host sh <work>/scripts/replace.sh ' + FILE + ' <work>/work/base/${ARRIVING}.kdbx ${TMODE}',
            'host', 'sh', '${K}/replace.sh', FILE, '${SRC}', '${TMODE}')


def look_kpg(at):
    """k2a-look-kpg.flow: the KPG group listed, and back."""
    k = 'k2a-look-kpg.flow:'
    return [
        (at + ' include k2a-look-kpg.flow',),
        (k + '2 tap ^KPG$', 'tap', 'text:KPG'),
        (k + '3 sleep 3', 'sleep', 3),
        (k + '4 log entries listed in KPG follow', 'log', 'entries listed in KPG follow'),
        (k + '5 list', 'list'),
        (k + '6 key BACK', 'key', 'BACK'),
        (k + '7 sleep 2', 'sleep', 2),
        (k + '8 waitfor fabAddNew 20', 'waitfor', 'rid:fabAddNew', 20),
    ]


MONKEY = ('adb', 'shell', 'monkey', '-p', 'keepass2android.keepass2android', '-c', 'android.intent.category.LAUNCHER', '1')
MONKEY_LINE = ' sh monkey -p keepass2android.keepass2android -c android.intent.category.LAUNCHER 1'


def reopen(at):
    """k2a-reopen.flow: the program started again from the launcher, the file chosen from the
    recent files if the start screen shows (k2a-tap-recent.flow), unlocked."""
    r = 'k2a-reopen.flow:'
    return [
        (at + ' include k2a-reopen.flow',),
        (r + '3' + MONKEY_LINE, *MONKEY),
        (r + '4 sleep 4', 'sleep', 4),
        *dialog_list(r + '5', r + '6'),
        (r + '7 ifthen start_open_file 3 k2a-tap-recent.flow', 'ifthen', 'rid:start_open_file', 3,
         [('k2a-tap-recent.flow:2 tap ${NAME}', 'tap', 'textre:.*${NAME}.*')]),
        (r + '8 waitfor password_edit 30', 'waitfor', 'rid:password_edit', 30),
        (r + '9 typepwck password_edit <the password>', 'typepw', 'rid:password_edit', '${PW}'),
        (r + '10 tap pass_ok', 'tap', 'rid:pass_ok'),
        (r + '11 waitfor fabAddNew 60', 'waitfor', 'rid:fabAddNew', 60),
    ]


def after_qu(at):
    """k2a-after-qu.flow: after QuickUnlock!, the home screen listed, the program started again
    from the launcher and listed."""
    q = 'k2a-after-qu.flow:'
    return [(at + ' include k2a-after-qu.flow',), (q + '3 sleep 3', 'sleep', 3), *dialog_list(q + '4', q + '5'),
            (q + '6' + MONKEY_LINE, *MONKEY), (q + '7 sleep 5', 'sleep', 5), *dialog_list(q + '8', q + '9')]


# k2a-ans-<ANSWER>.flow: what the question is answered with, if it comes. `none` fails the case as
# the old flow's assert of a text no screen holds did, with its words.
def answers(answer):
    a = f'k2a-ans-{answer}.flow:'
    return {
        'overwrite': [(a + '2 dialog', 'dialog'), (a + '3 tap ^No,.overwrite$', 'tap', 'text:No, overwrite')],
        'merge': [(a + '2 dialog', 'dialog'), (a + '3 tap ^Yes,.merge$', 'tap', 'text:Yes, merge')],
        'cancel': [(a + '3 dialog', 'dialog'), (a + '4 tap ^Cancel$', 'tap', 'text:Cancel'), (a + '5 sleep 4', 'sleep', 4),
                   *dialog_list(a + '6', a + '7'),
                   (a + '8 assert entry_title@^${ENTRY}$', 'assert',
                    'ui:new UiSelector().resourceIdMatches(".*:id/entry_title").text("${ENTRY}")'),
                   (a + '9 tap menu_cancel', 'tap', 'rid:menu_cancel'), (a + '10 sleep 2', 'sleep', 2),
                   (a + '11 dialog', 'dialog'), (a + '12 maybe ^(Yes|Discard|OK)$ 4', 'maybe', 'textre:^(Yes|Discard|OK)$', 4)],
        'none': [*dialog_list(a + '2', a + '3'),
                 (a + '4 assert ^this-case-expected-no-question$', 'fail', 'assert failed: ^this-case-expected-no-question$')],
        # The background measurement's: a synchronization's question answered Cancel (RUN.md 16).
        'cancelsync': [(a + '2 dialog', 'dialog'), (a + '3 tap ^Cancel$', 'tap', 'text:Cancel'), (a + '4 sleep 4', 'sleep', 4),
                       *dialog_list(a + '5', a + '6')],
    }[answer]


def ow_edit(ctx, at):
    """k2a-ow-edit.flow, included at `at`: an entry added and saved, the question answered as
    ${ANSWER} has it, the old flow's fixed 4 s, and the group view listed: when the program writes
    against the replacement is what the measurement measures (the module's comment)."""
    answer = ctx['ANSWER']
    e = 'k2a-ow-edit.flow:'
    return [
        (at + ' include k2a-ow-edit.flow',),
        (e + '3 tap fabAddNew', 'tap', 'rid:fabAddNew'),
        (e + '4 tap fabAddNewEntry', 'tap', 'text:Add entry'),
        (e + '5 maybe ^No$ 4', 'maybe', 'text:No', 4),
        (e + '6 waitfor entry_title 20', 'waitfor', 'rid:entry_title', 20),
        (e + '7 tap entry_title',),
        (e + '8 text ${ENTRY}', 'type', 'rid:entry_title', '${ENTRY}'),
        (e + '9 tap menu_save', 'tap', 'rid:menu_save'),
        (e + f'10 ifthen Merge.changes 25 k2a-ans-{answer}.flow', 'ifthen', 'text:Merge changes?', 25, answers(answer)),
        (e + '11 sleep 3', 'sleep', 3),
        (e + '12 dialog', 'dialog'),
        (e + '13 waitfor fabAddNew 60', 'waitfor', 'rid:fabAddNew', 60),
        (e + '14 sleep 4', 'sleep', 4),
        (e + '15 list', 'list'),
    ]


def ow_fg(ctx):
    """k2a-ow-fg.flow: replaced while the program shows the open file, then the edit."""
    f = 'k2a-ow-fg.flow:'
    return open_file(f + '4') + [(f + '5 sleep 2', 'sleep', 2), replace(f + '6'), (f + '7 sleep 3', 'sleep', 3),
                                 (f + '8 dialog', 'dialog')] + ow_edit(ctx, f + '9')


def ow_bg(ctx):
    """k2a-ow-bg.flow: replaced while the program is in the background, started again from the
    launcher, the screen listed, then the edit."""
    b = 'k2a-ow-bg.flow:'
    return open_file(b + '5') + [
        (b + '6 sleep 2', 'sleep', 2),
        (b + '7 key HOME', 'key', 'HOME'),
        (b + '8 sleep 3', 'sleep', 3),
        replace(b + '9'),
        (b + '10 sleep 2', 'sleep', 2),
        (b + '11' + MONKEY_LINE, *MONKEY),
        (b + '12 sleep 5', 'sleep', 5),
        *dialog_list(b + '13', b + '14'),
        (b + '15 waitfor fabAddNew 30', 'waitfor', 'rid:fabAddNew', 30),
    ] + ow_edit(ctx, b + '16')


def ow_close(ctx):
    """k2a-ow-close.flow: locked, the database closed, replaced, reopened, KPG listed, the edit."""
    c = 'k2a-ow-close.flow:'
    return open_file(c + '6') + [
        (c + '7 sleep 2', 'sleep', 2),
        (c + '8 tap menu_lock', 'tap', 'rid:menu_lock'),
        (c + '9 waitfor QuickUnlock_buttonLock 20', 'waitfor', 'rid:QuickUnlock_buttonLock', 20),
        (c + '10 tap QuickUnlock_buttonLock', 'tap', 'rid:QuickUnlock_buttonLock'),
        (c + '11 sleep 3', 'sleep', 3),
        replace(c + '12'),
        (c + '13 sleep 2', 'sleep', 2),
    ] + reopen(c + '14') + look_kpg(c + '15') + ow_edit(ctx, c + '16')


def ow_openclose(ctx):
    """k2a-ow-openclose.flow: replaced while open, locked, the lock screen logged, the database
    closed, reopened, KPG listed, the edit."""
    o = 'k2a-ow-openclose.flow:'
    return open_file(o + '6') + [
        (o + '7 sleep 2', 'sleep', 2),
        replace(o + '8'),
        (o + '9 sleep 3', 'sleep', 3),
        (o + '10 tap menu_lock', 'tap', 'rid:menu_lock'),
        (o + '11 waitfor QuickUnlock_buttonLock 20', 'waitfor', 'rid:QuickUnlock_buttonLock', 20),
        (o + '12 dialog', 'dialog'),
        (o + '13 tap QuickUnlock_buttonLock', 'tap', 'rid:QuickUnlock_buttonLock'),
        (o + '14 sleep 3', 'sleep', 3),
    ] + reopen(o + '15') + look_kpg(o + '16') + ow_edit(ctx, o + '17')


def ow_look(ctx):
    """k2a-ow-look.flow: replaced, G and E1 shown, back twice, KPG listed, locked and closed; no
    save."""
    lk = 'k2a-ow-look.flow:'
    return open_file(lk + '4') + [
        (lk + '5 sleep 2', 'sleep', 2),
        replace(lk + '6'),
        (lk + '7 sleep 3', 'sleep', 3),
        (lk + '8 tap ^G$', 'tap', 'text:G'),
        (lk + '9 sleep 2', 'sleep', 2),
        (lk + '10 tap ^E1$', 'tap', 'text:E1'),
        (lk + '11 sleep 3', 'sleep', 3),
        (lk + '12 dialog', 'dialog'),
        (lk + '13 key BACK', 'key', 'BACK'),
        (lk + '14 sleep 2', 'sleep', 2),
        (lk + '15 key BACK', 'key', 'BACK'),
        (lk + '16 sleep 2', 'sleep', 2),
    ] + look_kpg(lk + '17') + [
        (lk + '18 tap menu_lock', 'tap', 'rid:menu_lock'),
        (lk + '19 waitfor QuickUnlock_buttonLock 20', 'waitfor', 'rid:QuickUnlock_buttonLock', 20),
        (lk + '20 tap QuickUnlock_buttonLock', 'tap', 'rid:QuickUnlock_buttonLock'),
        (lk + '21 sleep 3', 'sleep', 3),
        (lk + '22 dialog', 'dialog'),
    ]


def ow_sync(ctx):
    """k2a-ow-sync.flow: replaced, "Synchronize database..." from the menu, the screen logged
    after 2 s and after 8 s more, the file's state logged (devstat.sh), KPG listed, the edit."""
    s = 'k2a-ow-sync.flow:'
    return open_file(s + '5') + [
        (s + '6 sleep 2', 'sleep', 2),
        replace(s + '7'),
        (s + '8 sleep 3', 'sleep', 3),
        (s + '9 tap More.options', 'tap', 'desc:More options'),
        (s + '10 tap ^Synchronize.database', 'tap', 'textre:^Synchronize database.*'),
        (s + '11 sleep 2', 'sleep', 2),
        (s + '12 dialog', 'dialog'),
        (s + '13 sleep 8', 'sleep', 8),
        *dialog_list(s + '14', s + '15'),
        (s + '16 waitfor fabAddNew 60', 'waitfor', 'rid:fabAddNew', 60),
        (s + '17 host sh <work>/scripts/devstat.sh ' + FILE + ' after-sync', 'host', 'sh', '${K}/devstat.sh', FILE,
         'after-sync'),
    ] + look_kpg(s + '18') + ow_edit(ctx, s + '19')


def prefs(at, label):
    """prefs.sh, the stored file-handling preferences at a named point."""
    return (at + ' host sh <work>/scripts/prefs.sh ' + label, 'host', 'sh', '${K}/prefs.sh', label)


def to_file_handling(at, first):
    """The settings flows' way to the File handling screen from the group view, `first` being the
    old flow's line of its first step (prefs.sh before-settings): More options, Settings, App, File
    handling, the stored preferences logged before and on the screen."""
    def ln(i, text):
        return f'{at}{first + i} {text}'
    return [prefs(f'{at}{first}', 'before-settings'),
            (ln(1, 'tap More.options'), 'tap', 'desc:More options'),
            (ln(2, 'tap ^Settings$'), 'tap', 'text:Settings'),
            (ln(3, 'sleep 2'), 'sleep', 2),
            (ln(4, 'tap ^App$'), 'tap', 'text:App'),
            (ln(5, 'sleep 2'), 'sleep', 2),
            (ln(6, 'tap ^File.handling$'), 'tap', 'text:File handling'),
            (ln(7, 'sleep 3'), 'sleep', 3),
            prefs(f'{at}{first + 8}', 'on-file-handling-screen')]


def back_three(at, first):
    """BACK three times with 2 s after each, to the group view."""
    out = []
    for i in range(3):
        out += [(f'{at}{first + 2 * i} key BACK', 'key', 'BACK'), (f'{at}{first + 2 * i + 1} sleep 2', 'sleep', 2)]
    return out + [(f'{at}{first + 6} waitfor fabAddNew 30', 'waitfor', 'rid:fabAddNew', 30)]


def setting(at, first, name, listed):
    """The setting `name` found on the File handling screen the way k.py found it (its swipes, then
    the old flow's extra swipe), its state logged, the row pressed and its state logged again, as
    the settings flows from `first` (the scroll) on: k2a-ow-setting.flow's lines 17 to 25 when
    `listed` (the screen listed before the press), k2a-setting.flow's 12 to 19 otherwise."""
    rx = '^' + name.replace(' ', '.') + '$'
    out = [(f'{at}{first} scrollto {rx}', 'scrollto', 'text:' + name),
           (f'{at}{first + 1} sh input swipe 540 1500 540 1000 400', 'adb', 'shell', 'input', 'swipe', '540', '1500', '540',
            '1000', '400'),
           (f'{at}{first + 2} sleep 2', 'sleep', 2),
           (f'{at}{first + 3} checkstate {rx}', 'checkstate', name)]
    n = first + 4
    if listed:
        out.append((f'{at}{n} list', 'list'))
        n += 1
    return out + [(f'{at}{n} tapb {rx}', 'tap', 'text:' + name), (f'{at}{n + 1} sleep 2', 'sleep', 2),
                  (f'{at}{n + 2} checkstate {rx}', 'checkstate', name), prefs(f'{at}{n + 3}', 'after-tap')]


def ow_setting(ctx):
    """k2a-ow-setting.flow (overwrite 2.5, case 6a, and the two attempts that turned the setting
    off and stopped at the question, B-6c): "Check for modifications" turned off on the File
    handling screen, back, replaced, the edit, 3 s, the file's state."""
    s = 'k2a-ow-setting.flow:'
    return open_file(s + '6') + [(s + '7 sleep 2', 'sleep', 2)] + to_file_handling(s, 8) + \
        setting(s, 17, 'Check for modifications', True) + back_three(s, 26) + [
            replace(s + '33'), (s + '34 sleep 3', 'sleep', 3)] + ow_edit(ctx, s + '35') + [
            (s + '36 sleep 3', 'sleep', 3),
            (s + '37 host sh <work>/scripts/devstat.sh ' + FILE + ' after-wait', 'host', 'sh', '${K}/devstat.sh', FILE,
             'after-wait'),
            (s + '38 dialog', 'dialog')]


def ow_setting_shown(ctx):
    """k2a-ow-setting.flow as the two attempts that showed the screen and pressed no line ran it
    (B-6d): the screen shown, the setting's state logged twice with nothing pressed between, back,
    replaced, the edit with no answer expected. Their press landed on a copy of the row with no
    place on the screen; here nothing is pressed, which is what that press did."""
    s = 'k2a-ow-setting.flow:'
    name, rx = 'Check for modifications', '^Check.for.modifications$'
    return open_file(s + '6') + [(s + '7 sleep 2', 'sleep', 2)] + to_file_handling(s, 8) + [
        (f'{s}17 scrollto {rx}', 'scrollto', 'text:' + name),
        (f'{s}18 checkstate {rx}', 'checkstate', name),
        (f'{s}20 sleep 2', 'sleep', 2),
        (f'{s}21 checkstate {rx}', 'checkstate', name),
        prefs(s + '22', 'after-tap')] + back_three(s, 23) + [
        replace(s + '30'), (s + '31 sleep 3', 'sleep', 3)] + ow_edit(ctx, s + '32')


def ow_setting_reopen(ctx):
    """k2a-ow-setting-reopen.flow (case 6b): as 6a, then locked, closed and reopened before the
    replacement."""
    s = 'k2a-ow-setting-reopen.flow:'
    return open_file(s + '7') + [(s + '8 sleep 2', 'sleep', 2)] + to_file_handling(s, 9) + \
        setting(s, 18, 'Check for modifications', True) + back_three(s, 27) + [
            (s + '34 tap menu_lock', 'tap', 'rid:menu_lock'),
            (s + '35 waitfor QuickUnlock_buttonLock 20', 'waitfor', 'rid:QuickUnlock_buttonLock', 20),
            (s + '36 tap QuickUnlock_buttonLock', 'tap', 'rid:QuickUnlock_buttonLock'),
            (s + '37 sleep 3', 'sleep', 3)] + reopen(s + '38') + [
            prefs(s + '39', 'after-reopen'), replace(s + '40'), (s + '41 sleep 3', 'sleep', 3)] + ow_edit(ctx, s + '42') + [
            (s + '43 sleep 3', 'sleep', 3),
            (s + '44 host sh <work>/scripts/devstat.sh ' + FILE + ' after-wait', 'host', 'sh', '${K}/devstat.sh', FILE,
             'after-wait'),
            (s + '45 dialog', 'dialog')]


def ow_qu(ctx):
    """k2a-ow-qu.flow (case 3d, the screen lock PIN set): locked, the QuickUnlock screen logged,
    replaced while locked, the last three characters of the password, QuickUnlock!, the home screen
    and the program started again (k2a-after-qu.flow), KPG listed, the edit."""
    q = 'k2a-ow-qu.flow:'
    return open_file(q + '6') + [
        (q + '7 sleep 2', 'sleep', 2),
        (q + '8 tap menu_lock', 'tap', 'rid:menu_lock'),
        (q + '9 waitfor QuickUnlock_password 20', 'waitfor', 'rid:QuickUnlock_password', 20),
        (q + '10 sleep 2', 'sleep', 2),
        *dialog_list(q + '11', q + '12'),
        replace(q + '13'),
        (q + '14 sleep 2', 'sleep', 2),
        # The old flow's own three characters, the end of the database password.
        (q + '15 typepw QuickUnlock_password ile', 'typepw', 'rid:QuickUnlock_password', 'ile'),
        (q + '16 tap QuickUnlock_button$', 'tap', 'rid:QuickUnlock_button'),
    ] + after_qu(q + '17') + [
        (q + '18 sleep 3', 'sleep', 3),
        (q + '19 dialog', 'dialog'),
        (q + '20 waitfor fabAddNew 60', 'waitfor', 'rid:fabAddNew', 60),
    ] + look_kpg(q + '21') + ow_edit(ctx, q + '22')


# ---- The synchronize measurement (RUN.md 12), over WebDAV through rclone, as run-sy.sh ran it: the
# opened copy SOLD put on the server as kpg-<tag>.kdbx (run.py's kind `sy`), the flow's presses,
# then the server's file and the cache stated and pulled. Cases 1 to 5 ran earlier states of
# k2a-sy-sync.flow and k2a-sy-online.flow than the later cases (RUN.md 13), and each case follows
# its own log. The accessibility events events.sh logged are the `events` step (steps.py). k.py's
# `appendpw entry_password -phone` is the password typed whole, p2-old becoming p2-old-phone.

def sy_open(at, sname='${SNAME}'):
    """k2a-sy-open.flow, included at `at`: the program started from the launcher and its change log
    answered, as run-sy.sh left it never started, Open file..., HTTP (WebDav), the address, user and
    password, OK, the program's browser listed, the file, the password screen listed, Unlock."""
    o = 'k2a-sy-open.flow:'
    return [
        (at + ' include k2a-sy-open.flow',),
        (o + '4' + MONKEY_LINE, *MONKEY),
        (o + '5 clear ^OK$ start_open_file 40', 'clear', 'text:OK', 'rid:start_open_file', 40),
        (o + '6 tap start_open_file', 'tap', 'rid:start_open_file'),
        (o + '7 tap ^HTTP..WebDav.$', 'tap', 'text:HTTP (WebDav)'),
        (o + '8 waitfor http_url 20', 'waitfor', 'rid:http_url', 20),
        (o + '9 type http_url 10.0.2.2:8080/', 'type', 'rid:http_url', '10.0.2.2:8080/'),
        (o + '10 type http_user kpg', 'type', 'rid:http_user', 'kpg'),
        (o + '11 typepw http_password <the password>', 'typepw', 'rid:http_password', '${DAVPW}'),
        (o + '12 dialog', 'dialog'),
        (o + '13 tap ^OK$', 'tap', 'text:OK'),
        (o + '14 sleep 5', 'sleep', 5),
        *dialog_list(o + '15', o + '16'),
        (o + f'17 tap ^{sname}$', 'tap', 'text:' + sname, 15),
        (o + '18 sleep 3', 'sleep', 3),
        (o + '19 dialog', 'dialog'),
        (o + '20 waitfor password_edit 40', 'waitfor', 'rid:password_edit', 40),
        PAUSE,
        (o + '21 list', 'list'),
        (o + '22 typepwck password_edit <the password>', 'typepw', 'rid:password_edit', '${PW}'),
        (o + '23 tap pass_ok', 'tap', 'rid:pass_ok'),
        (o + '24 waitfor fabAddNew 90', 'waitfor', 'rid:fabAddNew', 90),
        (o + '25 dialog', 'dialog'),
    ]


def sy_look(at):
    """k2a-sy-look.flow: the KeePassGate and Passwords groups listed, and back."""
    lk = 'k2a-sy-look.flow:'
    out = [(at + ' include k2a-sy-look.flow',)]
    for n, group in ((2, 'KeePassGate'), (8, 'Passwords')):
        out += [(f'{lk}{n} tap ^{group}$', 'tap', 'text:' + group), (f'{lk}{n + 1} sleep 2', 'sleep', 2),
                (f'{lk}{n + 2} log entries listed in {group} follow', 'log', f'entries listed in {group} follow'),
                (f'{lk}{n + 3} list', 'list'), (f'{lk}{n + 4} key BACK', 'key', 'BACK'), (f'{lk}{n + 5} sleep 2', 'sleep', 2)]
    return out + [(lk + '14 waitfor fabAddNew 20', 'waitfor', 'rid:fabAddNew', 20)]


def srv(at, script, *args):
    """srv-stat.sh or srv-put.sh, the synchronize measurement's, at the old flow's line `at`."""
    old = {'srv-put.sh': ' <work>/sync/base/SNEW-fixed.kdbx'}.get(script, ' ' + ' '.join(args[1:]))
    new = {'srv-put.sh': ('${BASES}/SNEW-fixed.kdbx',)}.get(script, args[1:])
    return (f'{at} host sh <work>/scripts/{script} {args[0]}{old}', 'host', 'sh', '${K}/' + script, args[0], *new)


def srv_stat(at, label):
    return srv(at, 'srv-stat.sh', '${SNAME}', label)


def srv_put(at):
    return srv(at, 'srv-put.sh', '${SNAME}')


def events(at, secs, label):
    return (f'{at} host sh <work>/scripts/events.sh {secs} {label}', 'events', secs, label)


def sy_sync_early(at):
    """k2a-sy-sync.flow as cases 1 to 5 ran it: More options, Synchronize database..., 20 s of
    events, the screen logged."""
    s = 'k2a-sy-sync.flow:'
    return [(at + ' include k2a-sy-sync.flow',),
            (s + '3 tap More.options', 'tap', 'desc:More options'),
            (s + '4 tap ^Synchronize.database', 'tap', 'textre:^Synchronize database.*'),
            events(s + '5', 20, 'synchronize'),
            *dialog_list(s + '6', s + '7')]


def sy_sync(at, answer='none'):
    """k2a-sy-sync.flow as it stands: More options, Synchronize database..., a question looked for
    25 s and answered as `answer` has it (none expected by default), 15 s of events, the screen
    logged."""
    s = 'k2a-sy-sync.flow:'
    return [(at + ' include k2a-sy-sync.flow',),
            (s + '4 tap More.options', 'tap', 'desc:More options'),
            (s + '5 tap ^Synchronize.database', 'tap', 'textre:^Synchronize database.*'),
            (s + f'6 ifthen Merge.changes 25 k2a-ans-{answer}.flow', 'ifthen', 'text:Merge changes?', 25, answers(answer)),
            events(s + '7', 15, 'after-synchronize'),
            *dialog_list(s + '8', s + '9')]


def sy_pw_p2(at, answer, offline=False, alias='P2'):
    """k2a-sy-pw-P2.flow (or its -offline form, or the same flow of another entry, `alias`): the
    entry's password made <alias>-old-phone, SOLD's value with -phone appended, and saved, a
    question answered as `answer` has it (the offline form: 8 s of events first, then 3 s for a
    question, and an OK if a message asks), back to the group view."""
    flow = f'k2a-sy-pw-{alias}{"-offline" if offline else ""}.flow'
    p = flow + ':'
    out = [(f'{at} include {flow}',),
           (p + '3 tap ^Passwords$', 'tap', 'text:Passwords'),
           (p + f'4 tap ^{alias}$', 'tap', 'text:' + alias),
           (p + '5 waitfor entry_edit 20', 'waitfor', 'rid:entry_edit', 20),
           (p + '6 tap entry_edit', 'tap', 'rid:entry_edit'),
           (p + '7 waitfor entry_password 20', 'waitfor', 'rid:entry_password', 20),
           (p + '8 appendpw entry_password -phone', 'typepw', 'rid:entry_password', alias.lower() + '-old-phone'),
           (p + '9 tap menu_save', 'tap', 'rid:menu_save')]
    if offline:
        out += [events(p + '10', 8, 'save-' + alias),
                (p + f'11 ifthen Merge.changes 3 k2a-ans-{answer}.flow', 'ifthen', 'text:Merge changes?', 3, answers(answer)),
                (p + '12 maybe ^OK$ 3', 'maybe', 'text:OK', 3)]
        n = 13
    else:
        out.append((p + f'10 ifthen Merge.changes 15 k2a-ans-{answer}.flow', 'ifthen', 'text:Merge changes?', 15,
                    answers(answer)))
        n = 11
    return out + [(f'{p}{n} sleep 2', 'sleep', 2), (f'{p}{n + 1} dialog', 'dialog'),
                  (f'{p}{n + 2} waitfor entry_edit 60', 'waitfor', 'rid:entry_edit', 60),
                  (f'{p}{n + 3} key BACK', 'key', 'BACK'), (f'{p}{n + 4} sleep 2', 'sleep', 2),
                  (f'{p}{n + 5} key BACK', 'key', 'BACK'), (f'{p}{n + 6} sleep 2', 'sleep', 2),
                  (f'{p}{n + 7} waitfor fabAddNew 20', 'waitfor', 'rid:fabAddNew', 20)]


def sy_s1(ctx):
    """k2a-sy-s1.flow (case 1, nothing changed): open, look, the server stated, Synchronize
    database..., stated again, look."""
    s = 'k2a-sy-s1.flow:'
    return sy_open(s + '2') + sy_look(s + '3') + [srv_stat(s + '4', 'before-sync')] + sy_sync_early(s + '5') + \
        [srv_stat(s + '6', 'after-sync')] + sy_look(s + '7')


def sy_s2(ctx):
    """k2a-sy-s2.flow (case 2, only the server changed): open, SNEW-fixed put, Synchronize
    database..., look."""
    s = 'k2a-sy-s2.flow:'
    return sy_open(s + '3') + [srv_put(s + '4'), srv_stat(s + '5', 'before-sync')] + sy_sync_early(s + '6') + \
        [srv_stat(s + '7', 'after-sync')] + sy_look(s + '8')


def sy_s3a(ctx):
    """k2a-sy-s3a.flow (case 3a, the phone changed, the server reachable): P2 edited and saved,
    then Synchronize database..."""
    s = 'k2a-sy-s3a.flow:'
    return sy_open(s + '3') + sy_pw_p2(s + '4', 'none') + [srv_stat(s + '5', 'after-save')] + sy_sync_early(s + '6') + \
        [srv_stat(s + '7', 'after-sync')]


def sy_s3b(ctx):
    """k2a-sy-s3b.flow (case 3b): the server stopped, P2 edited and saved, the server started,
    Synchronize database..."""
    s = 'k2a-sy-s3b.flow:'
    return sy_open(s + '3') + [(s + '4 host sh <work>/scripts/server.sh stop', 'host', 'sh', '${F}/rclone.sh', 'stop')] + \
        sy_pw_p2(s + '5', 'none', offline=True) + [
            srv_stat(s + '6', 'after-save-server-stopped'),
            (s + '7 host sh <work>/scripts/server.sh start', 'host', 'sh', '${F}/rclone.sh', 'start')] + \
        sy_sync_early(s + '8') + [srv_stat(s + '9', 'after-sync')]


def sy_s3c(ctx):
    """k2a-sy-s3c.flow (case 3c): Work on internal cache only, P2 edited and saved to the cache,
    Synchronize cache copy with source, the cache pulled, Synchronize database..."""
    s, f, n = 'k2a-sy-s3c.flow:', 'k2a-sy-offline.flow:', 'k2a-sy-online.flow:'
    offline = [(s + '6 include k2a-sy-offline.flow',),
               (f + '3 tap More.options', 'tap', 'desc:More options'), (f + '4 sleep 2', 'sleep', 2),
               (f + '5 list', 'list'),
               (f + '6 checkstate ^Work.on.internal.cache.only$', 'checkstate', 'Work on internal cache only'),
               (f + '7 tap ^Work.on.internal.cache.only$', 'tap', 'text:Work on internal cache only'),
               events(f + '8', 8, 'offline-toggle'), (f + '9 dialog', 'dialog')]
    online = [(s + '9 include k2a-sy-online.flow',),
              (n + '4 tap More.options', 'tap', 'desc:More options'), (n + '5 sleep 2', 'sleep', 2),
              (n + '6 list', 'list'),
              (n + '7 tap ^Synchronize.cache.copy.with.source$', 'tap', 'text:Synchronize cache copy with source'),
              events(n + '8', 20, 'synchronize-cache-copy'), *dialog_list(n + '9', n + '10')]
    return sy_open(s + '5') + offline + sy_pw_p2(s + '7', 'none') + [srv_stat(s + '8', 'after-save-cache-only')] + \
        online + [srv_stat(s + '10', 'after-sync-cache-copy'),
                  (s + '11 host sh <work>/scripts/pull-cache.sh <work>/work/sync/${TAG} cache-after-sync-cache-copy',
                   'host', 'sh', '${K}/pull-cache.sh', '${OUT}', 'cache-after-sync-cache-copy')] + \
        sy_sync_early(s + '12') + [srv_stat(s + '13', 'after-sync')]


def sy_s5(ctx):
    """k2a-sy-s5.flow (cases 5, a plain save while the server's file changed): SNEW-fixed put, P2
    edited and saved, the question answered as ${ANSWER} has it, 6 s of events."""
    s = 'k2a-sy-s5.flow:'
    return sy_open(s + '3') + [srv_put(s + '4')] + sy_pw_p2(s + '5', ctx['ANSWER']) + \
        [events(s + '6', 6, 'after-save'), srv_stat(s + '7', 'after-save')]


def sy_s6(ctx):
    """k2a-sy-s6.flow (case 6, "Always merge on conflict", and case 7, "Check for modifications",
    by ${SETTING}): the setting pressed on the File handling screen (k2a-setting.flow), SNEW-fixed
    put, P2 edited and saved, the question answered as ${ANSWER} has it, 8 s of events."""
    s, t = 'k2a-sy-s6.flow:', 'k2a-setting.flow:'
    name = ctx['SETTING'].strip('^$').replace('.', ' ')     # the old batch line's pattern
    return sy_open(s + '4') + [(s + '5 include k2a-setting.flow',)] + to_file_handling(t, 3) + \
        setting(t, 12, name, False) + back_three(t, 20) + [srv_put(s + '6')] + \
        sy_pw_p2(s + '7', ctx['ANSWER']) + [events(s + '8', 8, 'after-save'), srv_stat(s + '9', 'after-save')]


def sy_s8(ctx):
    """k2a-sy-s8.flow (case 8): locked, the database closed, SNEW-fixed put, reopened, 5 s of
    events, look, the cache pulled, Synchronize database..., look."""
    s = 'k2a-sy-s8.flow:'
    return sy_open(s + '3') + [
        (s + '4 tap menu_lock', 'tap', 'rid:menu_lock'),
        (s + '5 waitfor QuickUnlock_buttonLock 20', 'waitfor', 'rid:QuickUnlock_buttonLock', 20),
        (s + '6 tap QuickUnlock_buttonLock', 'tap', 'rid:QuickUnlock_buttonLock'),
        (s + '7 sleep 3', 'sleep', 3),
        srv_put(s + '8')] + reopen(s + '9') + [events(s + '10', 5, 'after-reopen')] + sy_look(s + '11') + [
        (s + '12 host sh <work>/scripts/pull-cache.sh <work>/work/sync/${TAG} cache-after-reopen',
         'host', 'sh', '${K}/pull-cache.sh', '${OUT}', 'cache-after-reopen')] + sy_sync(s + '13') + sy_look(s + '14')


def sy_s9(ctx):
    """k2a-sy-s9.flow (case 9, the screen lock PIN set): the lock, SNEW-fixed put while locked,
    QuickUnlock with the last three characters, the home screen and the program started again, 6 s
    of events, look, P2 edited and saved, "Yes, merge"."""
    s = 'k2a-sy-s9.flow:'
    return sy_open(s + '4') + [
        (s + '5 tap menu_lock', 'tap', 'rid:menu_lock'),
        (s + '6 waitfor QuickUnlock_password 20', 'waitfor', 'rid:QuickUnlock_password', 20),
        srv_put(s + '7'),
        (s + '8 typepw QuickUnlock_password ile', 'typepw', 'rid:QuickUnlock_password', 'ile'),
        (s + '9 tap QuickUnlock_button$', 'tap', 'rid:QuickUnlock_button')] + after_qu(s + '10') + [
        events(s + '11', 6, 'after-quickunlock'),
        (s + '12 waitfor fabAddNew 60', 'waitfor', 'rid:fabAddNew', 60)] + sy_look(s + '13') + \
        sy_pw_p2(s + '14', ctx['ANSWER']) + [srv_stat(s + '15', 'after-save')]


def x_webdav(ctx):
    """x-k2a-webdav.flow, the overwrite measurement's exploration, from nothing stored: the open
    over WebDAV refused ("Cleartext HTTP is disabled by user preference"), the screen listed, and
    the press on the file that is not there failing the case as it failed the exploration."""
    return sy_open('x-k2a-webdav.flow:2', sname='x-explore.kdbx')


# <case>: (kind, starting state, steps or a function of the context giving them). The kind decides
# how the opened file is put in place and what is pulled after (run.py): `main` as section 17's
# run-m.sh, `op` as the first measurement's run-op.sh, `ow` as the overwrite measurement's run-ow.sh
# (the file's time set to the device's clock less 600 s), `explore` as its explore.sh (nothing
# pulled), `dav` as section 17's run-dav.sh, `sy` as the synchronize measurement's run-sy.sh. The
# state is run.STATES': section 17's `a`, or the legacy runs' `none` and `none-pin` (sections 5
# and 11) and `sa` and `sa-pin` (section 12, PREFS=A).
CASES = {'save': ('main', 'a', SAVE), 'merge': ('main', 'a', MERGE), 'dav': ('dav', 'a', DAV_MERGE),
         'davquick': ('dav', 'a', DAV_QUICK),
         'rename-g': ('op', 'none', rename_g), 'delete': ('op', 'none', delete),
         'merge-first': ('op', 'none', merge_first),
         'x-menu': ('explore', 'none', menu), 'x-storages': ('explore', 'none', storages),
         'x-webdav': ('explore', 'none', x_webdav),
         'ow-fg': ('ow', 'none', ow_fg), 'ow-bg': ('ow', 'none', ow_bg), 'ow-close': ('ow', 'none', ow_close),
         'ow-openclose': ('ow', 'none', ow_openclose), 'ow-look': ('ow', 'none', ow_look),
         'ow-sync': ('ow', 'none', ow_sync), 'ow-setting': ('ow', 'none', ow_setting),
         'ow-setting-shown': ('ow', 'none', ow_setting_shown), 'ow-setting-reopen': ('ow', 'none', ow_setting_reopen),
         'ow-qu': ('ow', 'none-pin', ow_qu),
         'sy-s1': ('sy', 'sa', sy_s1), 'sy-s2': ('sy', 'sa', sy_s2), 'sy-s3a': ('sy', 'sa', sy_s3a),
         'sy-s3b': ('sy', 'sa', sy_s3b), 'sy-s3c': ('sy', 'sa', sy_s3c), 'sy-s5': ('sy', 'sa', sy_s5),
         'sy-s6': ('sy', 'sa', sy_s6), 'sy-s8': ('sy', 'sa', sy_s8), 'sy-s9': ('sy', 'sa-pin', sy_s9)}
