# cspell:ignore cachemark cachesaved cachestable davmark davpw davquick davrequest devsaved
# cspell:ignore openedsha serversaved sname srcsha textre
"""The k2a-store measurement's emulator cases, in the steps of `steps.py`.

Each is what the family's flow of the same name did on the screen, from the snapshot's state
(Keepass2Android at its start screen, the first-start notices gone, the system file picker left
in Download, preferences A), with three things changed and nothing else: the screen is read through
the live session instead of a dump per step; a fixed sleep that waited for something is a wait for
that thing (the file written, the server's file written, a request reaching the server); and the
accessibility events the old flows logged after a press are not taken, since a second UiAutomation
connection would end the session's (they logged window titles only in the record). What the
program was asked and answered, and the order of every press, are the old flows'.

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

CASES = {'save': ('main', SAVE), 'merge': ('main', MERGE), 'dav': ('dav', DAV_MERGE),
         'davquick': ('dav', DAV_QUICK)}
