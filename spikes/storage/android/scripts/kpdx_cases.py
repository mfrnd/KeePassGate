# cspell:ignore textre typepwdx typepwck kunzisoft tapuntil longpressuntil appendto mfPD mfDP DXMFPD
# cspell:ignore DXEDIT DXSAVE DXAES dumm SRCNAME logcat nochange devsaved OPENEDSHA SRCSHA noauto
"""KeePassDX's emulator cases, and Keepass2Android's on KeePassDX's files, in the steps of
`steps.py`: the first measurement's KeePassDX cases (RUN.md 5) and the KeePassDX measurement's
(RUN.md 15).

Each case is the old flow's presses in the old flow's order, as the recorded step log of its tag has
them, every step under the old flow's line it stands for, as the overwrite and synchronize
measurements' cases are written (`k2a_cases.py`), since the KeePassDX measurement's check finds a
step by that line. Several flows changed while the measurements ran, the password typed by
`typepw`, then `typepwck`, then `typepwdx`, and "Merge from ..." first waiting a fixed 10 s, then
for the write; each case follows its own log, the variant given by the batch line (TYPED, the open
flow's line 9 as the log has it). The changes are those section 17's cases made: the screen read
through the session; the system file picker's row pressed by the session, which opens the file,
where k.py walked the list by keys (`scripts\\probe\\h3.py`); and k.py's `append` and `appendto` of a
text to a field the field typed whole, its value known (E1's title `E1` becoming `E1-t`).

Three things are the port's own and named where they are:

- **the edit the first measurement meant** in its step 2 (A-X07): the old flow appended `-phone` to
  E1's password and the old driver's keystrokes landed in the title; the case types the password,
  as the maintainer ruled, and the record's cell stays what the old driver did (RUN.md 18.10);
- **the bounded watch** of a merge that may never end (D16, D17, D19, D52, D53): the old flow's wait
  for the write bounded at 150 s, as the watched runs were (steps.py's `waitchange` with a bound,
  WATCH on the batch line); the old flow that waited a fixed 10 s gets the watch after its
  listing;
- **the DX\\* bases**: a case that made such a base in the record makes it here (KEEP on the batch line,
  run.py), and the cases opening it come after.

${NAME} is the file's name on the device, ${SRCNAME} the arriving copy's beside it, ${SRC} the
arriving base, ${ARRIVING} its name, ${PW} the database password, ${OUT} the case's work directory,
${F} the harness's scripts (the KeePassDX measurement's below `kpdx/`).
"""
from k2a_cases import open_file

DX = 'com.kunzisoft.keepass.libre'
FILE = '/sdcard/Download/${NAME}.kdbx'
SRCFILE = '/sdcard/Download/${SRCNAME}.kdbx'
MONKEY = ('raw', 'shell', 'monkey', '-p', DX, '-c', 'android.intent.category.LAUNCHER', '1')
MONKEY_LINE = f' sh monkey -p {DX} -c android.intent.category.LAUNCHER 1'
# The second "More options" (k.py's More.options#2): the selection's own menu, below the toolbar's.
MORE2 = 'ui:new UiSelector().description("More options").instance(1)'
# KeePassDX's "modified outside the app" message runs over several lines.
OUTSIDE = 'textre:(?s).*modified outside.*'
# k.py's ^Delete$ matched a node's text or its description: the selection's Delete is an item of
# its overflow menu for an entry and an icon of its toolbar, described Delete, for a group; and the
# recycle bin's "Empty the recycle bin" is an icon of its toolbar (RUN.md 18.11).
DELETE = 'text:Delete || desc:Delete'
EMPTY = 'text:Empty the recycle bin || desc:Empty the recycle bin'
STAT = "stat -c '%s bytes, mtime %y' "


def node(text):
    """k.py's node_text@^<text>$: a row of the group list by its title."""
    return f'ui:new UiSelector().resourceIdMatches(".*:id/node_text").text("{text}")'


def node_from(text):
    """k.py's node_text@^<text>, open at its end: a row whose title begins so, as a chain finds its
    entry again once an earlier step appended to its title (E1 becoming E1-t)."""
    return f'ui:new UiSelector().resourceIdMatches(".*:id/node_text").textStartsWith("{text}")'


def field(text):
    """An editor's field by the text it holds (its fields have no ids)."""
    return f'ui:new UiSelector().className("android.widget.EditText").text("{text}")'


def dx_open(at, typed):
    """kpdx-open.flow, included at `at`: started from the launcher, "Open existing vault" pressed
    until the picker shows, the file, the password (`typed`, the old line's own command), Unlock
    pressed until the group view shows."""
    o = 'kpdx-open.flow:'
    return [
        (at + ' include kpdx-open.flow',),
        (o + '4' + MONKEY_LINE, *MONKEY),
        (o + '5 waitfor open_database_button 30', 'waitfor', 'rid:open_database_button', 30),
        (o + '6 tapuntil open_database_button Show.roots 40', 'tapuntil', 'rid:open_database_button', 'desc:Show roots',
         40),
        (o + '7 include picker.flow',),
        ('picker.flow:4 pick ${NAME}.kdbx', 'pick', '${NAME}.kdbx'),
        (o + '8 waitfor password_text_view 40', 'waitfor', 'rid:password_text_view', 40),
        (o + '9 ' + typed, 'typepw', 'rid:password_text_view', '${PW}'),
        (o + '10 tapuntil activity_password_open_button add_button 60', 'tapuntil', 'rid:activity_password_open_button',
         'rid:add_button', 60),
    ]


def typed(ctx):
    """The open flow's line 9 as the case's log has it: `typepw password_text_view <the password>`
    by default, TYPED=typepwdx or TYPED=typepwck on the batch line."""
    return {'typepwdx': 'typepwdx <the password>',
            'typepwck': 'typepwck password_text_view <the password>'}.get(ctx.get('TYPED'),
                                                                          'typepw password_text_view <the password>')


def watch(ctx):
    """WATCH on the batch line: the bound of the wait for the write (the module's comment)."""
    return float(ctx.get('WATCH', 0))


def merge_from(at, first):
    """kpdx-B-from.flow's lines from `first` (the push of the arriving copy beside the open file)
    to the arriving copy's password: the drawer's "Merge from ...", the check of the open
    database's first characters, the picker, the arriving file."""
    def ln(i, text):
        return f'{at}{first + i} {text}'
    return [
        (ln(0, 'adb push <work>/work/base/${ARRIVING}.kdbx ' + SRCFILE), 'raw', 'push', '${SRC}', SRCFILE),
        (ln(1, 'sh sha256sum ' + SRCFILE), 'raw', 'shell', 'sha256sum ' + SRCFILE),
    ]


def merge_check(at, first):
    def ln(i, text):
        return f'{at}{first + i} {text}'
    return [
        (ln(0, 'drawer menu_merge_from'), 'drawer', 'rid:menu_merge_from'),
        (ln(1, 'tap menu_merge_from'), 'tap', 'rid:menu_merge_from'),
        (ln(2, 'waitfor setup_check_password_edit_text 20'), 'waitfor', 'rid:setup_check_password_edit_text', 20),
        (ln(3, 'type setup_check_password_edit_text dumm'), 'type', 'rid:setup_check_password_edit_text', 'dumm'),
        (ln(4, 'tapuntil ^Check$ Show.roots 30'), 'tapuntil', 'text:Check', 'desc:Show roots', 30),
        (ln(5, 'include picker-src.flow'),),
        ('picker-src.flow:2 pick ${SRCNAME}.kdbx', 'pick', '${SRCNAME}.kdbx'),
        (ln(6, 'waitfor title_database 30'), 'waitfor', 'rid:title_database', 30),
        (ln(7, 'typepw password_text_view <the password>'), 'typepw', 'rid:password_text_view', '${PW}'),
    ]


def b_from_ten(ctx):
    """kpdx-B-from.flow as the first measurement and the KeePassDX measurement's first runs ran it
    (mfPD-r1, mfPD-r2, mfDP-r1): OK, then a fixed 10 s and the screen listed. With WATCH, the
    bounded watch after the listing, the file marked as the case gave it."""
    b = 'kpdx-B-from.flow:'
    out = dx_open(b + '5', typed(ctx)) + merge_from(b, 6) + [(b + '8 sleep 4', 'sleep', 4)] + merge_check(b, 9) + [
        ('mark', FILE),
        (b + '17 tap ^OK$', 'tap', 'text:OK'),
        (b + '18 sleep 10', 'sleep', 10),
        (b + '19 list', 'list'),
    ]
    if watch(ctx):
        out.append(('watch', FILE, watch(ctx) - 12))
    return out


def b_from(ctx):
    """kpdx-B-from.flow as it stands: the file marked, OK, the wait for the write (90 s; WATCH
    bounds it at 150 s), 2 s, the screen's dialog logged and the screen listed."""
    b = 'kpdx-B-from.flow:'
    return dx_open(b + '5', typed(ctx)) + merge_from(b, 6) + [(b + '8 sleep 4', 'sleep', 4)] + merge_check(b, 9) + [
        (b + '17 mark ' + FILE, 'mark', FILE),
        (b + '18 tap ^OK$', 'tap', 'text:OK'),
        (b + '19 waitchange ' + FILE + ' 90', 'waitchange', FILE, 90, watch(ctx) or 90),
        (b + '20 sleep 2', 'sleep', 2),
        (b + '21 dialog', 'dialog'),
        (b + '22 list', 'list'),
    ]


def b_from_hang(ctx):
    """kpdx-B-from-hang.flow: "Merge from ..." as kpdx-B-from.flow, then the screen and the
    program's process at 15, 60 and 150 s after OK, the file's time and hash, and the program's
    lines of the device log; the watch is the old flow's own."""
    h = 'kpdx-B-from-hang.flow:'
    top = 'top -b -n 1 -o PID,USER,%CPU,S,TIME+,ARGS'
    out = dx_open(h + '4', typed(ctx)) + merge_from(h, 5) + [
        (h + '7 sh ' + STAT + FILE, 'raw', 'shell', STAT + FILE),
        (h + '8 sleep 4', 'sleep', 4)] + merge_check(h, 9) + [(h + '17 tap ^OK$', 'tap', 'text:OK')]
    n = 18
    for secs, wait in ((15, 15), (60, 45), (150, 90)):
        out += [(f'{h}{n} sleep {wait}', 'sleep', wait),
                (f'{h}{n + 1} log {secs} s after OK', 'log', f'{secs} s after OK'),
                (f'{h}{n + 2} list', 'list'),
                (f'{h}{n + 3} sh {top}', 'raw', 'shell', top)]
        n += 4
    return out + [
        (h + '30 sh ' + STAT + FILE, 'raw', 'shell', STAT + FILE),
        (h + '31 sh sha256sum ' + FILE, 'raw', 'shell', 'sha256sum ' + FILE),
        (h + '32 sh logcat -d -t 300 -s DatabaseTaskNotificationService:* AndroidRuntime:* ActivityManager:W',
         'raw', 'shell', 'logcat -d -t 300 -s DatabaseTaskNotificationService:* AndroidRuntime:* ActivityManager:W'),
    ]


def outside_dialog(at):
    """kpdx-ow-dialog.flow: the "modified outside the app" dialog logged and answered OK."""
    d = 'kpdx-ow-dialog.flow:'
    return [(at,), (d + '2 dialog', 'dialog'), (d + '3 tap ^OK$', 'tap', 'text:OK'), (d + '4 sleep 2', 'sleep', 2)]


def ext(ctx, answer):
    """kpdx-ext-merge.flow, kpdx-ext-save.flow or kpdx-ext-reload.flow: open, 11 s (KeePassDX
    reports a change only when the new time is more than 10 s on), the arriving copy pushed over the
    file and touched to the device's clock, HOME, the launcher, the dialog listed and answered OK,
    the overflow menu's answer, the write waited for, the screen listed; for Reload data its
    question answered OK and, with ADD on the batch line, an entry phone-after-reload added and
    saved (kpdx-ow-add.flow), as the later runs had it."""
    flow = {'Merge': 'kpdx-ext-merge.flow:', 'Save': 'kpdx-ext-save.flow:', 'Reload': 'kpdx-ext-reload.flow:'}[answer]
    n = {'Merge': 4, 'Save': 2, 'Reload': 3}[answer]

    def ln(i, text):
        return f'{flow}{n + i} {text}'
    out = dx_open(f'{flow}{n}', typed(ctx)) + [
        (ln(1, 'sleep 11'), 'sleep', 11),
        (ln(2, 'sh ' + STAT + FILE), 'raw', 'shell', STAT + FILE),
        (ln(3, 'adb push <work>/work/base/${ARRIVING}.kdbx ' + FILE), 'raw', 'push', '${SRC}', FILE),
        (ln(4, 'sh touch ' + FILE), 'raw', 'shell', 'touch ' + FILE),
        (ln(5, 'sh ' + STAT + FILE), 'raw', 'shell', STAT + FILE),
        (ln(6, 'sh sha256sum ' + FILE), 'raw', 'shell', 'sha256sum ' + FILE),
        (ln(7, 'mark ' + FILE), 'mark', FILE),
        (ln(8, 'key HOME'), 'key', 'HOME'),
        (ln(9, 'sleep 2'), 'sleep', 2),
        (ln(10, MONKEY_LINE[1:]), *MONKEY),
        (ln(11, 'waitfor modified.outside 40'), 'waitfor', OUTSIDE, 40),
        (ln(12, 'dialog'), 'dialog'),
        (ln(13, 'list'), 'list'),
        (ln(14, 'tap ^OK$'), 'tap', 'text:OK'),
        (ln(15, 'sleep 3'), 'sleep', 3),
        (ln(16, f'tapuntil More.options ^{answer}.data$ 30'), 'tapuntil', 'desc:More options', f'text:{answer} data', 30),
        (ln(17, f'tap ^{answer}.data$'), 'tap', f'text:{answer} data'),
    ]
    if answer == 'Merge':
        return out + [
            (ln(18, 'waitchange ' + FILE + ' 90'), 'waitchange', FILE, 90, watch(ctx) or 90),
            (ln(19, 'sleep 10'), 'sleep', 10),
            (ln(20, 'dialog'), 'dialog'),
            (ln(21, 'sh ' + STAT + FILE), 'raw', 'shell', STAT + FILE),
            (ln(22, 'list'), 'list'),
        ]
    if answer == 'Save':
        return out + [
            (ln(18, 'waitchange ' + FILE + ' 60'), 'waitchange', FILE, 60),
            (ln(19, 'sleep 3'), 'sleep', 3),
            (ln(20, 'dialog'), 'dialog'),
            (ln(21, 'sleep 8'), 'sleep', 8),
            (ln(22, 'sh ' + STAT + FILE), 'raw', 'shell', STAT + FILE),
            (ln(23, 'list'), 'list'),
        ]
    out += [
        (ln(18, 'sleep 3'), 'sleep', 3),
        (ln(19, 'dialog'), 'dialog'),
        (ln(20, 'maybe ^OK$ 5'), 'maybe', 'text:OK', 5),
        (ln(21, 'waitchange ' + FILE + ' 30'), 'waitchange', FILE, 30),
        (ln(22, 'sleep 10'), 'sleep', 10),
        (ln(23, 'sh ' + STAT + FILE), 'raw', 'shell', STAT + FILE),
        (ln(24, 'list'), 'list'),
    ]
    if not ctx.get('ADD'):
        return out
    a = 'kpdx-ow-add.flow:'
    return out + [
        (ln(25, 'log after the reload: an entry phone-after-reload added and saved, to read what the program holds'),
         'log', 'after the reload: an entry phone-after-reload added and saved, to read what the program holds'),
        (ln(26, 'set TAG after-reload'),),
        (ln(27, 'include kpdx-ow-add.flow'),),
        (a + '3 mark ' + FILE, 'mark', FILE),
        (a + '4 tapuntil add_button fab_add_entry 20', 'tapuntil', 'rid:add_button', 'rid:fab_add_entry', 20),
        (a + '5 tapuntil fab_add_entry entry_edit_validate 30', 'tapuntil', 'rid:fab_add_entry',
         'rid:entry_edit_validate', 30),
        (a + '6 ifthen modified.outside 6 kpdx-ow-dialog.flow', 'ifthen', OUTSIDE, 6,
         outside_dialog('kpdx-ow-dialog.flow:1')[1:]),
        (a + '7 type ^Title$ phone-after-reload', 'append', field('Title'), 'phone-after-reload', 'phone-after-reload'),
        (a + '8 tapuntil entry_edit_validate add_button 30', 'tapuntil', 'rid:entry_edit_validate', 'rid:add_button', 30),
        (a + '9 ifthen modified.outside 6 kpdx-ow-dialog.flow', 'ifthen', OUTSIDE, 6,
         outside_dialog('kpdx-ow-dialog.flow:1')[1:]),
        (a + '10 waitchange ' + FILE + ' 45', 'waitchange', FILE, 45),
    ] + saved_list(f'{flow}{n + 28}', 'after-add', f'{flow}{n + 29}')


def save(ctx):
    """kpdx-save.flow (item 1): open, 3 s, the overflow menu's Save data, the write, the file's
    state, the screen listed."""
    s = 'kpdx-save.flow:'
    return dx_open(s + '2', typed(ctx)) + [
        (s + '3 sleep 3', 'sleep', 3),
        (s + '4 mark ' + FILE, 'mark', FILE),
        (s + '5 tapuntil More.options ^Save.data$ 30', 'tapuntil', 'desc:More options', 'text:Save data', 30),
        (s + '6 tap ^Save.data$', 'tap', 'text:Save data'),
        (s + '7 waitchange ' + FILE + ' 45', 'waitchange', FILE, 45),
    ] + saved_list(s + '8', 'after-save', s + '9')


def verify(at, then):
    """kpdx-verify.flow under an `ifthen` at `at`: the open database's first characters, Check
    pressed until `then` shows."""
    v = 'kpdx-verify.flow:'
    return (at + ' ifthen setup_check_password_edit_text 8 kpdx-verify.flow', 'ifthen',
            'rid:setup_check_password_edit_text', 8, [
                (v + '3 type setup_check_password_edit_text dumm', 'type', 'rid:setup_check_password_edit_text', 'dumm'),
                (v + '4 tapuntil ^Check$ entry_edit_validate 30', 'tapuntil', 'text:Check', 'rid:entry_edit_validate', 30)])


def sel_edit(at, sel):
    """kpdx-sel-edit.flow: the entry `sel` selected by a 2 s hold at x=600 on its row, the
    selection's overflow, Edit, the user verification if asked."""
    s = 'kpdx-sel-edit.flow:'
    return [(at + ' include kpdx-sel-edit.flow',),
            (s + f'3 longpressuntil node_text@^{sel} menu_move 60 2000 600', 'longpressuntil', node_from(sel),
             'rid:menu_move', 60, 2000, 600),
            (s + '4 tapuntil More.options#2 ^Edit$ 30', 'tapuntil', MORE2, 'text:Edit', 30),
            (s + '5 tap ^Edit$', 'tap', 'text:Edit'),
            verify(s + '6', None),
            (s + '7 waitfor entry_edit_validate 20', 'waitfor', 'rid:entry_edit_validate', 20)]


def edit_validate(at):
    """kpdx-edit-validate.flow: Validate pressed until the group view shows, the dialog answered if
    it shows, the write."""
    e = 'kpdx-edit-validate.flow:'
    return [(at + ' include kpdx-edit-validate.flow',),
            (e + '2 tapuntil entry_edit_validate add_button 30', 'tapuntil', 'rid:entry_edit_validate', 'rid:add_button',
             30),
            (e + '3 ifthen modified.outside 4 kpdx-ow-dialog.flow', 'ifthen', OUTSIDE, 4,
             outside_dialog('kpdx-ow-dialog.flow:1')[1:]),
            (e + '4 waitchange ' + FILE + ' 45', 'waitchange', FILE, 45)]


def ch_entry(ctx):
    """kpdx-ch-entry.flow's counted steps, s01 to s04 (the record's run stopped at s05): E1 in G
    opened in the editor and validated with nothing changed, then its title, its password and its
    notes each with a letter appended, the file pulled after each. s04's file is the base DXEDIT."""
    c = 'kpdx-ch-entry.flow:'
    out = dx_open(c + '3', typed(ctx)) + [
        (c + '4 tapuntil node_text@^G$ node_text@^E1$ 40', 'tapuntil', node('G'), node('E1'), 40),
        (c + '5 sleep 3', 'sleep', 3),
        (c + '6 set SEL ^E1',)]
    n = 7
    for step, what, old, value in (('s01', 'the editor opened and validated with nothing changed', None, None),
                                   ('s02', 'title', '^E1$ -t', ('E1', 'E1-t')),
                                   ('s03', 'password', '^pw-e1-not-real$ -p', ('pw-e1-not-real', 'pw-e1-not-real-p')),
                                   ('s04', 'notes', '^ordinary.notes$ -n', ('ordinary notes', 'ordinary notes-n'))):
        name = {'s01': 's01-nochange', 's02': 's02-title', 's03': 's03-password', 's04': 's04-notes'}[step]
        out += [(f'{c}{n} log {step} {what}', 'log', f'{step} {what}'),
                (f'{c}{n + 1} mark {FILE}', 'mark', FILE)] + sel_edit(f'{c}{n + 2}', 'E1')
        n += 3
        if old:
            out.append((f'{c}{n} appendto {old}', 'append', field(value[0]), value[1][len(value[0]):], value[1]))
            n += 1
        out += edit_validate(f'{c}{n}') + [
            (f'{c}{n + 1} pull <work>/work/runs/kpdx/ch-entry/{name}.kdbx {FILE}', 'pull', '${OUT}/' + name + '.kdbx',
             FILE)]
        n += 2
    return out


# ---- the KeePassDX measurement's overwrite (RUN.md 15, item 3; inventory X3): run-ow.sh's cases,
# OLD given at the device's clock less 600 s, replace.sh putting ${ARRIVING} over it at ${MODE}

def replace(at):
    """replace.sh, the KeePassDX measurement's: the arriving copy over the open file, its time the
    replaced file's plus N s (`plusN`), the same (`equal`) or 3600 s earlier (`earlier`)."""
    return (at + ' host sh <work>/scripts/replace.sh ' + FILE + ' <work>/work/base/${ARRIVING}.kdbx ${MODE}',
            'host', 'sh', '${F}/kpdx/replace.sh', FILE, '${SRC}', '${MODE}')


def devstat(at, label):
    return (f'{at} host sh <work>/scripts/devstat.sh {FILE} {label}', 'host', 'sh', '${F}/kpdx/devstat.sh', FILE,
            label)


# The listing after the write: k.py's dump of it began 0.2 to 0.4 s after the write was seen and took
# about 2.5 s, where the session lists the screen at once, so the case pauses as K1's cases pause
# before a listing that followed a dump (k2a_cases.PAUSE, RUN.md 18.8): the listing is of the
# record's moment (RUN.md 18.14).
PAUSE = ('sleep', 2.5)


def saved_list(at_stat, label, at_list):
    """The file's state after the write and the screen listed at the record's moment."""
    return [devstat(at_stat, label), PAUSE, (at_list + ' list', 'list')]


def dialog_if(at, secs):
    """`ifthen modified.outside <secs> kpdx-ow-dialog.flow`: the dialog logged and answered OK."""
    return (f'{at} ifthen modified.outside {secs} kpdx-ow-dialog.flow', 'ifthen', OUTSIDE, secs,
            outside_dialog('kpdx-ow-dialog.flow:1')[1:])


def ow_add(at, ctx):
    """kpdx-ow-add.flow, included at `at`: an entry ${TITLE} added through the editor and saved, the
    dialog answered wherever it shows. ADD=1 on the batch line is the flow as the measurement's
    first overwrite runs ran it, its title `phone-<tag>`; else the flow as it stands, which waits
    for the dialog as well as for the editor (the record's later runs, `phone-ow` but where TITLE
    names another)."""
    a = 'kpdx-ow-add.flow:'
    title = ctx.get('TITLE', 'phone-ow')
    head = [(at + ' include kpdx-ow-add.flow',),
            (a + '3 mark ' + FILE, 'mark', FILE),
            (a + '4 tapuntil add_button fab_add_entry 20', 'tapuntil', 'rid:add_button', 'rid:fab_add_entry', 20)]
    if ctx.get('ADD') == '1':
        return head + [
            (a + '5 tapuntil fab_add_entry entry_edit_validate 30', 'tapuntil', 'rid:fab_add_entry',
             'rid:entry_edit_validate', 30),
            dialog_if(a + '6', 6),
            (a + f'7 type ^Title$ {title}', 'append', field('Title'), title, title),
            (a + '8 tapuntil entry_edit_validate add_button 30', 'tapuntil', 'rid:entry_edit_validate', 'rid:add_button',
             30),
            dialog_if(a + '9', 6),
            (a + '10 waitchange ' + FILE + ' 45', 'waitchange', FILE, 45)]
    return head + [
        (a + '5 tapuntil fab_add_entry (entry_edit_validate|modified.outside) 30', 'tapuntil', 'rid:fab_add_entry',
         'rid:entry_edit_validate || ' + OUTSIDE, 30),
        dialog_if(a + '6', 6),
        (a + '7 waitfor entry_edit_validate 20', 'waitfor', 'rid:entry_edit_validate', 20),
        (a + f'8 type ^Title$ {title}', 'append', field('Title'), title, title),
        (a + '9 tapuntil entry_edit_validate (add_button|modified.outside) 30', 'tapuntil', 'rid:entry_edit_validate',
         'rid:add_button || ' + OUTSIDE, 30),
        dialog_if(a + '10', 6),
        (a + '11 waitchange ' + FILE + ' 45', 'waitchange', FILE, 45)]


def unlock_again(at):
    """The lines a flow unlocks the file again with after a stop or a lock, from `at`: the file
    chosen again if the start screen shows (kpdx-ow-reopen.flow), the password, Unlock until the
    group view, 2 s, the dialog if it shows."""
    r = 'kpdx-ow-reopen.flow:'

    def ln(i, t):
        return f'{at[0]}{at[1] + i} {t}'
    return [(ln(0, f'ifthen open_database_button {at[2]} kpdx-ow-reopen.flow'), 'ifthen', 'rid:open_database_button',
             at[2], [(r + '2 list', 'list'),
                     (r + '3 tapuntil open_database_button Show.roots 40', 'tapuntil', 'rid:open_database_button',
                      'desc:Show roots', 40),
                     (r + '4 include picker.flow',),
                     ('picker.flow:4 pick ${NAME}.kdbx', 'pick', '${NAME}.kdbx')]),
            (ln(1, 'waitfor password_text_view 40'), 'waitfor', 'rid:password_text_view', 40),
            (ln(2, 'typepwdx <the password>'), 'typepw', 'rid:password_text_view', '${PW}'),
            (ln(3, 'tapuntil activity_password_open_button add_button 60'), 'tapuntil',
             'rid:activity_password_open_button', 'rid:add_button', 60),
            (ln(4, 'sleep 2'), 'sleep', 2),
            dialog_if(f'{at[0]}{at[1] + 5}', 6)]


def ow_fg(ctx):
    """kpdx-ow-fg.flow: open OLD; with KeePassDX in front, ${ARRIVING} put over the file; an entry
    added and saved by autosave."""
    f = 'kpdx-ow-fg.flow:'
    return dx_open(f + '3', typed(ctx)) + [(f + '4 sleep 3', 'sleep', 3), replace(f + '5'), (f + '6 sleep 2', 'sleep', 2)] + \
        ow_add(f + '7', ctx) + saved_list(f + '8', 'after-save', f + '9')


def ow_bg(ctx):
    """kpdx-ow-bg.flow: open OLD; HOME; the replacement; KeePassDX brought back by its launcher, the
    dialog if any; an entry added and saved."""
    b = 'kpdx-ow-bg.flow:'
    return dx_open(b + '3', typed(ctx)) + [
        (b + '4 sleep 3', 'sleep', 3), (b + '5 key HOME', 'key', 'HOME'), (b + '6 sleep 2', 'sleep', 2),
        replace(b + '7'), (b + '8 sleep 1', 'sleep', 1), (b + '9' + MONKEY_LINE, *MONKEY), (b + '10 sleep 4', 'sleep', 4),
        dialog_if(b + '11', 8)] + ow_add(b + '12', ctx) + saved_list(b + '13', 'after-save', b + '14')


def ow_inplace(ctx):
    """kpdx-ow-inplace.flow: open OLD, into G; the replacement; E2 selected and deleted to the bin
    from the same screen."""
    i = 'kpdx-ow-inplace.flow:'
    return dx_open(i + '3', typed(ctx)) + [
        (i + '4 tapuntil node_text@^G$ node_text@^E2$ 40', 'tapuntil', node('G'), node('E2'), 40),
        (i + '5 sleep 3', 'sleep', 3), replace(i + '6'), (i + '7 sleep 2', 'sleep', 2),
        (i + '8 longpressuntil node_text@^E2$ menu_move 60 2000 600', 'longpressuntil', node('E2'), 'rid:menu_move', 60,
         2000, 600),
        dialog_if(i + '9', 4),
        (i + '10 tapuntil More.options#2 ^Delete$ 30', 'tapuntil', MORE2, DELETE, 30),
        (i + '11 mark ' + FILE, 'mark', FILE),
        (i + '12 tap ^Delete$', 'tap', DELETE),
        dialog_if(i + '13', 6),
        (i + '14 gone node_text@^E2$ 30', 'gone', node('E2'), 30),
        (i + '15 waitchange ' + FILE + ' 45', 'waitchange', FILE, 45)] + saved_list(i + '16', 'after-save', i + '17')


def ow_kill(ctx):
    """kpdx-ow-kill.flow: open OLD; KeePassDX force-stopped; the replacement; started again, the file
    opened and unlocked as at first; an entry added and saved."""
    k = 'kpdx-ow-kill.flow:'
    return dx_open(k + '3', typed(ctx)) + [
        (k + '4 sleep 3', 'sleep', 3), (k + '5 sh am force-stop ' + DX, 'raw', 'shell', 'am force-stop ' + DX),
        (k + '6 sleep 2', 'sleep', 2), replace(k + '7'), (k + '8 sleep 1', 'sleep', 1),
        (k + '9' + MONKEY_LINE, *MONKEY), (k + '10 sleep 4', 'sleep', 4), (k + '11 list', 'list')] + \
        unlock_again((k, 12, 8)) + ow_add(k + '18', ctx) + saved_list(k + '19', 'after-save', k + '20')


def ow_lock(ctx):
    """kpdx-ow-lock.flow: open OLD; the drawer's lock; the replacement while locked; unlocked again
    with the password; an entry added and saved."""
    lk = 'kpdx-ow-lock.flow:'
    return dx_open(lk + '3', typed(ctx)) + [
        (lk + '4 sleep 3', 'sleep', 3),
        (lk + '5 drawer menu_lock_all', 'drawer', 'rid:menu_lock_all'),
        (lk + '6 tap menu_lock_all', 'tap', 'rid:menu_lock_all'),
        (lk + '7 waitfor (password_text_view|open_database_button) 30', 'waitfor',
         'rid:password_text_view || rid:open_database_button', 30),
        (lk + '8 sleep 4', 'sleep', 4), (lk + '9 list', 'list'), replace(lk + '10'), (lk + '11 sleep 2', 'sleep', 2)] + \
        unlock_again((lk, 12, 5)) + ow_add(lk + '18', ctx) + saved_list(lk + '19', 'after-save', lk + '20')


def ow_noauto(ctx):
    """kpdx-ow-noauto.flow: autosave off, the stored preference written before KeePassDX starts; open
    OLD; the replacement; an entry added through the editor (nothing written); then the overflow
    menu's ${ANSWER} (Save data or Merge data), opened by the menu key. The preference is written
    before KeePassDX's first start, the starting state leaving it cleared and never started, as
    run-ow.sh's `pm clear` left it (RUN.md 18.11, 18.14)."""
    n = 'kpdx-ow-noauto.flow:'
    answer = ctx['ANSWER']
    w = f'kpdx-ow-answer-{answer}.flow:'
    data = answer.replace('.', ' ')
    return [(n + '4 host sh <work>/scripts/kpdx-prefs.sh autosave-off', 'host', 'sh', '${F}/kpdx/kpdx-prefs.sh',
             'autosave-off')] + dx_open(n + '5', typed(ctx)) + [
        (n + '6 host sh <work>/scripts/kpdx-prefs.sh show after-open', 'host', 'sh', '${F}/kpdx/kpdx-prefs.sh', 'show',
         'after-open'),
        (n + '7 sleep 3', 'sleep', 3), replace(n + '8'), (n + '9 sleep 2', 'sleep', 2)] + ow_add(n + '10', ctx) + [
        devstat(n + '11', 'after-add-before-answer'), (n + '12 sleep 5', 'sleep', 5), (n + '13 list', 'list'),
        (n + f'14 include kpdx-ow-answer-{answer}.flow',),
        (w + '3 maybe ^Cancel$ 2', 'maybe', 'text:Cancel', 2),
        (w + '4 key MENU', 'key', 'MENU'),
        (w + '5 sleep 2', 'sleep', 2),
        (w + '6 list', 'list'),
        (w + f'7 tapuntil ^{answer}$ (modified.outside|add_button|Reloading) 20', 'tapuntil', 'text:' + data,
         'rid:add_button || ' + OUTSIDE + ' || textre:(?s).*Reloading.*', 20),
        (n + '15 sleep 3', 'sleep', 3), (n + '16 dialog', 'dialog'), (n + '17 maybe ^OK$ 4', 'maybe', 'text:OK', 4),
        (n + '18 sleep 8', 'sleep', 8), devstat(n + '19', 'after-answer'), (n + '20 list', 'list')]


def write_protected(ctx):
    """kpdx-ro.flow as its first attempt ran it (ro-r1-a1, the KeePassDX measurement's item 4, its
    paper's section 5; RUN.md 18.14): open, the password typed and the mode pressed until it reads
    Write-protected as k.py typed and pressed (its typepwdx, and adb's input tap: by the session's
    typing and press, part 1's run of this case saw the mode take no press, RUN.md 18.14), listed,
    the file marked, Unlock until the group view, the group screen listed,
    the overflow menu opened until Reload data shows and listed, Save data looked for, the file
    watched 15 s, the screen's views logged, BACK, and the press on the add button that the
    write-protected screen does not offer, which fails the case as it failed the attempt."""
    r = 'kpdx-ro.flow:'
    return [
        (r + '5' + MONKEY_LINE, *MONKEY),
        (r + '6 waitfor open_database_button 30', 'waitfor', 'rid:open_database_button', 30),
        (r + '7 tapuntil open_database_button Show.roots 40', 'tapuntil', 'rid:open_database_button', 'desc:Show roots', 40),
        (r + '8 include picker.flow',),
        ('picker.flow:4 pick ${NAME}.kdbx', 'pick', '${NAME}.kdbx'),
        (r + '9 waitfor password_text_view 40', 'waitfor', 'rid:password_text_view', 40),
        (r + '10 typepwdx <the password>', 'typepwdx', 'rid:password_text_view', '${PW}'),
        (r + '11 tapuntil menu_open_file_read_mode_key Write.protected 30', 'tapuntil', 'rid:menu_open_file_read_mode_key',
         'desc:Write-protected || text:Write-protected', 30, 'adb'),
        (r + '12 list', 'list'),
        (r + '13 mark ' + FILE, 'mark', FILE),
        (r + '14 tapuntil activity_password_open_button node_text@^KeePassGate$ 60', 'tapuntil',
         'rid:activity_password_open_button', node('KeePassGate'), 60),
        (r + '15 sleep 3', 'sleep', 3),
        (r + '16 log the group screen', 'log', 'the group screen'),
        (r + '17 list', 'list'),
        # k.py's pattern found a description as well: the write-protected group screen's toolbar
        # shows Reload data as its button's description, and the old step ended on it unpressed.
        (r + '18 tapuntil More.options ^Reload.data$ 15', 'tapuntil', 'desc:More options',
         'desc:Reload data || text:Reload data', 15),
        (r + '19 log the overflow menu', 'log', 'the overflow menu'),
        (r + '20 list', 'list'),
        (r + '21 maybe ^Save.data$ 3', 'maybe', 'text:Save data', 3),
        (r + '22 waitchange ' + FILE + ' 15', 'waitchange', FILE, 15),
        (r + '23 dialog', 'dialog'),
        (r + '24 key BACK', 'key', 'BACK'),
        (r + '25 sleep 1', 'sleep', 1),
        (r + '26 log the add button', 'log', 'the add button'),
        (r + '27 tap add_button', 'tap', 'rid:add_button'),
    ]


# ---- the KeePassDX measurement's chains (RUN.md 15, item 1; inventory X4): the counted steps, the
# file pulled after each

def pull(at, name):
    return (f'{at} pull <work>/work/runs/kpdx/${{TAG}}/{name}.kdbx {FILE}', 'pull', '${OUT}/' + name + '.kdbx', FILE)


def sel(at, flow, pattern, spec, then):
    """kpdx-sel-edit.flow or kpdx-sel-group.flow, included at `at`: the node `spec` (the old flow's
    SEL `pattern`) selected by a 2 s hold at x=600 on its row, the selection's second "More
    options", Edit, then `then` (the user verification and the editor, or the group dialog)."""
    s = f'{flow}:'
    return [(f'{at} include {flow}',),
            (s + f'3 longpressuntil node_text@{pattern} menu_move 60 2000 600', 'longpressuntil', spec, 'rid:menu_move',
             60, 2000, 600),
            (s + '4 tapuntil More.options#2 ^Edit$ 30', 'tapuntil', MORE2, 'text:Edit', 30),
            (s + '5 tap ^Edit$', 'tap', 'text:Edit')] + then(s)


def sel_entry(at, pattern, spec):
    return sel(at, 'kpdx-sel-edit.flow', pattern, spec,
               lambda s: [verify(s + '6', None), (s + '7 waitfor entry_edit_validate 20', 'waitfor',
                                                    'rid:entry_edit_validate', 20)])


def sel_group(at, pattern, spec):
    return sel(at, 'kpdx-sel-group.flow', pattern, spec,
               lambda s: [(s + '6 waitfor group_edit_name 20', 'waitfor', 'rid:group_edit_name', 20)])


def validate(at, alt):
    """kpdx-edit-validate.flow, included at `at`; with `alt`, as it stands, Validate pressed until
    the group view or the dialog shows."""
    e = 'kpdx-edit-validate.flow:'
    until = ('(add_button|modified.outside)', 'rid:add_button || ' + OUTSIDE) if alt else ('add_button', 'rid:add_button')
    return [(at + ' include kpdx-edit-validate.flow',),
            (e + f'2 tapuntil entry_edit_validate {until[0]} 30', 'tapuntil', 'rid:entry_edit_validate', until[1], 30),
            (e + '3 ifthen modified.outside 4 kpdx-ow-dialog.flow', 'ifthen', OUTSIDE, 4,
             outside_dialog('kpdx-ow-dialog.flow:1')[1:]),
            (e + '4 waitchange ' + FILE + ' 45', 'waitchange', FILE, 45)]


def ch_records(ctx):
    """kpdx-ch-records.flow (2.3), s01 to s04: the titles of AD1, GR1, E3 and MR, each with -phone
    appended."""
    c = 'kpdx-ch-records.flow:'
    out = dx_open(c + '3', typed(ctx)) + [
        (c + '4 tapuntil node_text@^KeePassGate$ node_text@^KPG.client.build-agent$ 40', 'tapuntil', node('KeePassGate'),
         node('KPG client build-agent'), 40),
        (c + '5 sleep 3', 'sleep', 3)]
    steps_ = (
        (6, '^KPG.client.build-agent$', node('KPG client build-agent'), 's01 title of the admission record AD1',
         'KPG client build-agent', 's01-ad1-title', []),
        (14, '^KPG.grant.reader', node_from('KPG grant reader'), 's02 title of the grant GR1',
         'KPG grant reader .R...L.P Passwords', 's02-gr1-title', []),
        (25, '^E3$', node('E3'), 's03 title of the marked entry E3', 'E3', 's03-e3-title', [
            (21, 'key BACK', ('key', 'BACK')), (22, 'waitfor node_text@^G$ 20', ('waitfor', node('G'), 20)),
            (23, 'tapuntil node_text@^G$ node_text@^E3$ 40', ('tapuntil', node('G'), node('E3'), 40)),
            (24, 'sleep 3', ('sleep', 3))]),
        (38, '^KPG.mark$', node('KPG mark'), 's04 title of the mark\'s reference entry MR in Personal/Health', 'KPG mark',
         's04-mr-title', [
             (32, 'key BACK', ('key', 'BACK')), (33, 'waitfor node_text@^Personal$ 20', ('waitfor', node('Personal'), 20)),
             (34, 'tapuntil node_text@^Personal$ node_text@^Health$ 40', ('tapuntil', node('Personal'), node('Health'), 40)),
             (35, 'sleep 2', ('sleep', 2)),
             (36, 'tapuntil node_text@^Health$ node_text@^HE1$ 40', ('tapuntil', node('Health'), node('HE1'), 40)),
             (37, 'sleep 3', ('sleep', 3))]))
    for at, pattern, spec, what, title, name, before in steps_:
        out += [(f'{c}{i} {t}',) + st for i, t, st in before]
        out += [(f'{c}{at} set SEL {pattern}',), (f'{c}{at + 1} log {what}', 'log', what),
                (f'{c}{at + 2} mark {FILE}', 'mark', FILE)] + sel_entry(f'{c}{at + 3}', pattern, spec)
        n = at + 4
        if at == 6:
            out.append((f'{c}{n} list', 'list'))
            n += 1
        out += [(f'{c}{n} appendto ^{title.replace(" ", ".")}$ -phone', 'append', field(title), '-phone', title + '-phone')]
        out += validate(f'{c}{n + 1}', True) + [pull(f'{c}{n + 2}', name)]
    return out + [(c + '45 list', 'list')]


def ch_group(ctx):
    """kpdx-ch-group.flow (2.4), s01 and s02 (the record's run stopped at s03): G renamed G-r, then
    G's notes with -n appended. s02 makes the edit the flow meant, -n at the end of the notes, where
    the old driver's MOVE_END went to the end of the visible line of the wrapping field and put -n
    before the last two characters (the module's comment; RUN.md 18.11)."""
    c = 'kpdx-ch-group.flow:'
    notes = '{"kpg.rules":{"reader":".R...L..","writer":"CRU..L.."}}'
    return dx_open(c + '2', typed(ctx)) + [
        (c + '3 waitfor node_text@^G$ 20', 'waitfor', node('G'), 20), (c + '4 sleep 2', 'sleep', 2),
        (c + '5 set SEL ^G$',), (c + '6 log s01 rename G', 'log', 's01 rename G'), (c + '7 mark ' + FILE, 'mark', FILE),
    ] + sel_group(c + '8', '^G$', node('G')) + [
        (c + '9 list', 'list'),
        (c + '10 appendto group_edit_name@.* -r', 'append', 'rid:group_edit_name', '-r', 'G-r'),
        (c + '11 tap ^OK$', 'tap', 'text:OK'),
        (c + '12 waitfor node_text@^G-r$ 30', 'waitfor', node('G-r'), 30),
        (c + '13 waitchange ' + FILE + ' 45', 'waitchange', FILE, 45),
        pull(c + '14', 's01-rename'),
        (c + '15 set SEL ^G-r$',), (c + '16 log s02 notes of G', 'log', 's02 notes of G'),
        (c + '17 mark ' + FILE, 'mark', FILE),
    ] + sel_group(c + '18', '^G-r$', node('G-r')) + [
        (c + '19 appendto group_edit_note@.* -n', 'append', 'rid:group_edit_note', '-n', notes + '-n', 'end'),
        (c + '20 tap ^OK$', 'tap', 'text:OK'),
        (c + '21 waitchange ' + FILE + ' 45', 'waitchange', FILE, 45),
        pull(c + '22', 's02-notes'),
    ]


def ch_group2(ctx):
    """kpdx-ch-group2.flow (2.4), s04 (the record's run stopped at s05): G's tags with `added,`
    appended by keys at the end of the field, the edit the flow meant. The record's run left `team`
    out, which the paper put down to the old driver's keys; typed at the end, the keys leave it out
    as well, KeePassDX's field turning what is typed into tags (RUN.md 18.11). What the field then
    holds is taken as it is and logged, and the file shows what came of it."""
    c = 'kpdx-ch-group2.flow:'
    return dx_open(c + '3', typed(ctx)) + [
        (c + '4 waitfor node_text@^G$ 20', 'waitfor', node('G'), 20), (c + '5 sleep 2', 'sleep', 2),
        (c + '6 set SEL ^G$',), (c + '7 log s04 tags of G', 'log', 's04 tags of G'), (c + '8 mark ' + FILE, 'mark', FILE),
    ] + sel_group(c + '9', '^G$', node('G')) + [
        (c + '11 sleep 2', 'sleep', 2), (c + '12 list', 'list'),
        (c + '13 appendto group_tags_completion_view added,', 'append', 'rid:group_tags_completion_view', 'added,', '*',
         'end'),
        (c + '14 tap ^OK$', 'tap', 'text:OK'),
        (c + '15 waitchange ' + FILE + ' 45', 'waitchange', FILE, 45),
        pull(c + '16', 's04-tags'),
    ]


def ch_delete(ctx):
    """kpdx-ch-delete.flow (2.5), s01 to s05: E2, AD1 and GD to the recycle bin, E2 deleted for good,
    the bin emptied; the confirmations logged."""
    c = 'kpdx-ch-delete.flow:'

    def one(at, what, pattern, spec, name, ok):
        def ln(i, t):
            return f'{c}{at + i} {t}'
        return [(ln(0, f'log {what}'), 'log', what), (ln(1, 'mark ' + FILE), 'mark', FILE),
                (ln(2, f'longpressuntil node_text@{pattern} menu_move 60 2000 600'), 'longpressuntil', spec,
                 'rid:menu_move', 60, 2000, 600),
                (ln(3, 'tapuntil More.options#2 ^Delete$ 30'), 'tapuntil', MORE2, DELETE, 30),
                (ln(4, 'tap ^Delete$'), 'tap', DELETE),
                (ln(5, 'sleep 2'), 'sleep', 2), (ln(6, 'dialog'), 'dialog'),
                (ln(7, f'maybe ^OK$ {ok}'), 'maybe', 'text:OK', ok),
                (ln(8, f'gone node_text@{pattern} 30'), 'gone', spec, 30),
                (ln(9, 'waitchange ' + FILE + ' 45'), 'waitchange', FILE, 45), pull(ln(10, '').strip(), name)]
    return dx_open(c + '3', typed(ctx)) + [
        (c + '4 tapuntil node_text@^G$ node_text@^E2$ 40', 'tapuntil', node('G'), node('E2'), 40),
        (c + '5 sleep 3', 'sleep', 3)] + \
        one(6, 's01 E2 to the recycle bin', '^E2$', node('E2'), 's01-e2-recycled', 3) + [
        (c + '17 key BACK', 'key', 'BACK'),
        (c + '18 waitfor node_text@^KeePassGate$ 20', 'waitfor', node('KeePassGate'), 20),
        (c + '19 tapuntil node_text@^KeePassGate$ node_text@^KPG.client.build-agent$ 40', 'tapuntil',
         node('KeePassGate'), node('KPG client build-agent'), 40),
        (c + '20 sleep 3', 'sleep', 3)] + \
        one(21, 's02 the admission record AD1 to the recycle bin', '^KPG.client.build-agent$',
            node('KPG client build-agent'), 's02-ad1-recycled', 3) + [
        (c + '32 key BACK', 'key', 'BACK'),
        (c + '33 waitfor node_text@^GD$ 20', 'waitfor', node('GD'), 20),
        (c + '34 sleep 2', 'sleep', 2)] + \
        one(35, 's03 the group GD to the recycle bin', '^GD$', node('GD'), 's03-gd-recycled', 3) + [
        (c + '46 log s04 E2 deleted for good from the bin', 'log', 's04 E2 deleted for good from the bin'),
        (c + '47 mark ' + FILE, 'mark', FILE),
        (c + '48 tapuntil node_text@^Recycle.Bin$ node_text@^E2$ 40', 'tapuntil', node('Recycle Bin'), node('E2'), 40),
        (c + '49 sleep 3', 'sleep', 3),
        (c + '50 longpressuntil node_text@^E2$ menu_move 60 2000 600', 'longpressuntil', node('E2'), 'rid:menu_move',
         60, 2000, 600),
        (c + '51 tapuntil More.options#2 ^Delete$ 30', 'tapuntil', MORE2, DELETE, 30),
        (c + '52 tap ^Delete$', 'tap', DELETE),
        (c + '53 sleep 2', 'sleep', 2), (c + '54 dialog', 'dialog'),
        (c + '55 maybe ^OK$ 4', 'maybe', 'text:OK', 4),
        (c + '56 gone node_text@^E2$ 30', 'gone', node('E2'), 30),
        (c + '57 waitchange ' + FILE + ' 45', 'waitchange', FILE, 45),
        pull(c + '58', 's04-e2-deleted'),
        (c + '59 log s05 the recycle bin emptied', 'log', 's05 the recycle bin emptied'),
        (c + '60 mark ' + FILE, 'mark', FILE),
        (c + '61 tapuntil More.options ^Empty.the.recycle.bin$ 30', 'tapuntil', 'desc:More options', EMPTY, 30),
        (c + '62 tap ^Empty.the.recycle.bin$', 'tap', EMPTY),
        (c + '63 sleep 2', 'sleep', 2), (c + '64 dialog', 'dialog'),
        (c + '65 tap ^OK$', 'tap', 'text:OK'),
        (c + '66 waitchange ' + FILE + ' 45', 'waitchange', FILE, 45),
        pull(c + '67', 's05-bin-emptied'),
        (c + '68 list', 'list'),
    ]


def ch_move(ctx):
    """kpdx-ch-move.flow (2.6), s01 (the record's run stopped at s02): E1 moved from G into N."""
    c = 'kpdx-ch-move.flow:'
    m = 'kpdx-move-to.flow:'
    return dx_open(c + '4', typed(ctx)) + [
        (c + '5 tapuntil node_text@^G$ node_text@^E1$ 40', 'tapuntil', node('G'), node('E1'), 40),
        (c + '6 sleep 3', 'sleep', 3),
        (c + '7 log s01 E1 from G into N', 'log', 's01 E1 from G into N'),
        (c + '8 mark ' + FILE, 'mark', FILE),
        (c + '9 longpressuntil node_text@^E1$ menu_move 60 2000 600', 'longpressuntil', node('E1'), 'rid:menu_move', 60,
         2000, 600),
        (c + '10 set TARGET ^N$',), (c + '11 set INSIDE ^N1$',), (c + '12 set MOVED ^E1$',),
        (c + '13 include kpdx-move-to.flow',),
        (m + '3 tap menu_move', 'tap', 'rid:menu_move'),
        (m + '4 sleep 2', 'sleep', 2),
        (m + '5 tapuntil node_text@^N$ node_text@^N1$ 40', 'tapuntil', node('N'), node('N1'), 40),
        (m + '6 waitfor menu_paste 20', 'waitfor', 'rid:menu_paste', 20),
        (m + '7 tapuntil menu_paste node_text@^E1$ 30', 'tapuntil', 'rid:menu_paste', node('E1'), 30),
        (m + '8 waitchange ' + FILE + ' 45', 'waitchange', FILE, 45),
        pull(c + '14', 's01-e1-into-n'),
    ]


STORAGE = 'ui:new UiSelector().resourceIdMatches(".*:id/group_name").text("Storage probe")'


def new_entry(c, at, title):
    """An entry added through the editor, `type ^Title$ <title>` typed by keys."""
    def ln(i, t):
        return f'{c}{at + i} {t}'
    return [(ln(0, 'tapuntil add_button fab_add_entry 20'), 'tapuntil', 'rid:add_button', 'rid:fab_add_entry', 20),
            (ln(1, 'tapuntil fab_add_entry entry_edit_validate 30'), 'tapuntil', 'rid:fab_add_entry',
             'rid:entry_edit_validate', 30)]


def ch_copy(ctx):
    """kpdx-ch-copy.flow (2.7), s01 and s02 (the record's run stopped at s03): E1 copied into N, then
    a new entry in KeePassGate."""
    c = 'kpdx-ch-copy.flow:'
    return dx_open(c + '3', typed(ctx)) + [
        (c + '4 tapuntil node_text@^G$ node_text@^E1$ 40', 'tapuntil', node('G'), node('E1'), 40),
        (c + '5 sleep 3', 'sleep', 3),
        (c + '6 log s01 E1 copied into N', 'log', 's01 E1 copied into N'),
        (c + '7 mark ' + FILE, 'mark', FILE),
        (c + '8 longpressuntil node_text@^E1$ menu_move 60 2000 600', 'longpressuntil', node('E1'), 'rid:menu_move', 60,
         2000, 600),
        (c + '9 tap menu_copy', 'tap', 'rid:menu_copy'),
        (c + '10 sleep 2', 'sleep', 2),
        (c + '11 tapuntil node_text@^N$ menu_paste 40', 'tapuntil', node('N'), 'rid:menu_paste', 40),
        (c + '12 waitfor menu_paste 20', 'waitfor', 'rid:menu_paste', 20),
        (c + '13 tap menu_paste', 'tap', 'rid:menu_paste'),
        (c + '14 waitchange ' + FILE + ' 45', 'waitchange', FILE, 45),
        pull(c + '15', 's01-e1-copied'),
        (c + '16 tapuntil group_name@^Storage.probe$ node_text@^KeePassGate$ 40', 'tapuntil', STORAGE,
         node('KeePassGate'), 40),
        (c + '17 tapuntil node_text@^KeePassGate$ node_text@^KPG.client.build-agent$ 40', 'tapuntil',
         node('KeePassGate'), node('KPG client build-agent'), 40),
        (c + '18 sleep 3', 'sleep', 3),
        (c + '19 log s02 a new entry in KeePassGate', 'log', 's02 a new entry in KeePassGate'),
        (c + '20 mark ' + FILE, 'mark', FILE)] + new_entry(c, 21, 'phone-entry-in-kg') + [
        (c + '23 list', 'list'),
        (c + '24 type ^Title$ phone-entry-in-kg', 'append', field('Title'), 'phone-entry-in-kg', 'phone-entry-in-kg'),
        (c + '25 tapuntil entry_edit_validate add_button 30', 'tapuntil', 'rid:entry_edit_validate', 'rid:add_button',
         30),
        (c + '26 waitchange ' + FILE + ' 45', 'waitchange', FILE, 45),
        pull(c + '27', 's02-new-entry-kg'),
    ]


def ch_copy2(ctx):
    """kpdx-ch-copy2.flow (2.7), s03 to s05: a new group in KeePassGate, a new group at the root, a
    new entry at the root."""
    c = 'kpdx-ch-copy2.flow:'

    def group(at, what, title, name):
        def ln(i, t):
            return f'{c}{at + i} {t}'
        return [(ln(0, f'log {what}'), 'log', what), (ln(1, 'mark ' + FILE), 'mark', FILE),
                (ln(2, 'tapuntil add_button fab_add_group 20'), 'tapuntil', 'rid:add_button', 'rid:fab_add_group', 20),
                (ln(3, 'tapuntil fab_add_group group_edit_name 30'), 'tapuntil', 'rid:fab_add_group',
                 'rid:group_edit_name', 30)]
    return dx_open(c + '3', typed(ctx)) + [
        (c + '4 tapuntil node_text@^KeePassGate$ node_text@^KPG.client.build-agent$ 40', 'tapuntil',
         node('KeePassGate'), node('KPG client build-agent'), 40),
        (c + '5 sleep 3', 'sleep', 3)] + group(6, 's03 a new group in KeePassGate', 'phone-group-in-kg', '') + [
        (c + '10 list', 'list'),
        (c + '11 appendto group_edit_name@.* phone-group-in-kg', 'append', 'rid:group_edit_name', 'phone-group-in-kg',
         'phone-group-in-kg'),
        (c + '12 tap ^OK$', 'tap', 'text:OK'),
        (c + '13 waitchange ' + FILE + ' 45', 'waitchange', FILE, 45),
        pull(c + '14', 's03-new-group-kg'),
        (c + '15 tapuntil group_name@^Storage.probe$ node_text@^Recycle.Bin$ 40', 'tapuntil', STORAGE,
         node('Recycle Bin'), 40),
        (c + '16 sleep 2', 'sleep', 2)] + group(17, 's04 a new group at the root', 'phone-group-root', '') + [
        (c + '21 appendto group_edit_name@.* phone-group-root', 'append', 'rid:group_edit_name', 'phone-group-root',
         'phone-group-root'),
        (c + '22 tap ^OK$', 'tap', 'text:OK'),
        (c + '23 waitchange ' + FILE + ' 45', 'waitchange', FILE, 45),
        pull(c + '24', 's04-new-group-root'),
        (c + '25 log s05 a new entry at the root', 'log', 's05 a new entry at the root'),
        (c + '26 mark ' + FILE, 'mark', FILE)] + new_entry(c, 27, 'phone-entry-root') + [
        (c + '29 type ^Title$ phone-entry-root', 'append', field('Title'), 'phone-entry-root', 'phone-entry-root'),
        (c + '30 tapuntil entry_edit_validate add_button 30', 'tapuntil', 'rid:entry_edit_validate', 'rid:add_button',
         30),
        (c + '31 waitchange ' + FILE + ' 45', 'waitchange', FILE, 45),
        pull(c + '32', 's05-new-entry-root'),
        (c + '33 list', 'list'),
    ]


def ch_history(ctx):
    """kpdx-ch-history.flow (7), on HL, s01 to s03: HL1's password twice, HL2's once."""
    c = 'kpdx-ch-history.flow:'
    out = dx_open(c + '4', typed(ctx)) + [
        (c + '5 tapuntil node_text@^History$ node_text@^HL1$ 40', 'tapuntil', node('History'), node('HL1'), 40),
        (c + '6 sleep 3', 'sleep', 3)]
    for at, sel_, what, old, new, name in (
            (7, 'HL1', "s01 HL1's password, one item past the item limit", 'hl1-v3', '-a', 's01-hl1-a'),
            (14, None, "s02 HL1's password again", 'hl1-v3-a', '-b', 's02-hl1-b'),
            (20, 'HL2', "s03 HL2's password, past the size limit", 'hl2-v0', '-a', 's03-hl2-a')):
        n = at
        if sel_:
            out.append((f'{c}{n} set SEL ^{sel_}$',))
            n += 1
            current = sel_
        out += [(f'{c}{n} log {what}', 'log', what), (f'{c}{n + 1} mark {FILE}', 'mark', FILE)] + \
            sel_entry(f'{c}{n + 2}', f'^{current}$', node(current)) + [
            (f'{c}{n + 3} appendto ^{old}$ {new}', 'append', field(old), new, old + new)] + \
            validate(f'{c}{n + 4}', False) + [pull(f'{c}{n + 5}', name)]
    return out + [(c + '27 list', 'list')]


# ---- the first measurement's KeePassDX edits (RUN.md 5): steps 2 to 4

def edit_entry(c, at, group, until, sel, old, value, first):
    """An entry of the first measurement's edit flows: the group opened until `until` shows, 3 s,
    the entry selected, the selection's second "More options", Edit, the user verification, the
    editor, `-phone` appended (the field typed whole), Validate pressed until the group view
    shows."""
    def ln(i, text):
        return f'{c}{at + i} {text}'
    return [
        (ln(0, f'tapuntil node_text@^{group}$ node_text@^{until.replace(" ", ".")}$ 40'), 'tapuntil', node(group),
         node(until), 40),
        (ln(1, 'sleep 3'), 'sleep', 3),
        (ln(2, f'longpressuntil node_text@^{sel.replace(" ", ".")}$ menu_move 60 2000 600'), 'longpressuntil', node(sel),
         'rid:menu_move', 60, 2000, 600),
        (ln(3, 'tap More.options#2'), 'tap', MORE2),
        (ln(4, 'tap ^Edit$'), 'tap', 'text:Edit'),
        verify(ln(5, '').strip(), None),
        (ln(6, 'waitfor entry_edit_validate 20'), 'waitfor', 'rid:entry_edit_validate', 20),
    ] + ([(ln(7, 'list'), 'list')] if first else []) + [
        (ln(7 + first, f'append {old} -phone'), 'append', field(value), '-phone', value + '-phone'),
        (ln(8 + first, 'tapuntil entry_edit_validate add_button 30'), 'tapuntil', 'rid:entry_edit_validate',
         'rid:add_button', 30),
    ]


def edit_e1(ctx):
    """kpdx-edit-e1.flow as its log has it (step 2): E1's password with -phone appended, the edit
    the flow meant (the module's comment), the editor listed before and the group view after."""
    c = 'kpdx-edit-e1.flow:'
    return dx_open(c + '5', typed(ctx)) + edit_entry(c, 6, 'G', 'Y3', 'E1', '^pw-e1-not-real$', 'pw-e1-not-real', True) + [
        (c + '16 sleep 6', 'sleep', 6),
        (c + '17 list', 'list'),
    ]


def edit_carriers(ctx):
    """kpdx-edit-carriers.flow (step 3): KPG record 1's title, back, KPG marker's title in G."""
    c = 'kpdx-edit-carriers.flow:'
    return dx_open(c + '3', typed(ctx)) + \
        edit_entry(c, 4, 'KPG', 'KPG record 2', 'KPG record 1', '^KPG.record.1$', 'KPG record 1', False) + [
            (c + '13 sleep 5', 'sleep', 5),
            (c + '14 key BACK', 'key', 'BACK'),
            (c + '15 waitfor node_text@^Recycle.Bin$ 20', 'waitfor', node('Recycle Bin'), 20)] + \
        edit_entry(c, 16, 'G', 'Y3', 'KPG marker', '^KPG.marker$', 'KPG marker', False) + [
            (c + '25 sleep 6', 'sleep', 6),
            (c + '26 list', 'list'),
        ]


def rename_g(ctx):
    """kpdx-rename-g.flow (step 4): G selected, the selection's second "More options" pressed until
    Edit shows, Edit, the group dialog listed, G renamed G-phone, OK, the group view listed."""
    c = 'kpdx-rename-g.flow:'
    return dx_open(c + '3', typed(ctx)) + [
        (c + '4 waitfor node_text@^G$ 20', 'waitfor', node('G'), 20),
        (c + '5 sleep 2', 'sleep', 2),
        (c + '6 longpressuntil node_text@^G$ menu_move 60 2000 600', 'longpressuntil', node('G'), 'rid:menu_move', 60,
         2000, 600),
        (c + '7 tapuntil More.options#2 ^Edit$ 30', 'tapuntil', MORE2, 'text:Edit', 30),
        (c + '8 tap ^Edit$', 'tap', 'text:Edit'),
        (c + '9 waitfor group_edit_name 20', 'waitfor', 'rid:group_edit_name', 20),
        (c + '10 list', 'list'),
        (c + '11 append group_edit_name -phone', 'append', 'rid:group_edit_name', '-phone', 'G-phone'),
        (c + '12 tap ^OK$', 'tap', 'text:OK'),
        (c + '13 waitfor node_text@^G-phone$ 30', 'waitfor', node('G-phone'), 30),
        (c + '14 sleep 6', 'sleep', 6),
        (c + '15 list', 'list'),
    ]


# ---- Keepass2Android on KeePassDX's files (RUN.md 15, keepassdx 8.2): the measurement's own
# k2a-A.flow and k2a-merge.flow, from Keepass2Android with nothing stored (state `none`), as its
# run-ow.sh started them. The open is k2a_cases.open_file, the same k2a-open.flow. Its last fixed
# sleep is the wait for the write, as K1's cases have it.

def k2a_add(at, written):
    a = 'k2a-add.flow:'
    return [(at + ' include k2a-add.flow',),
            (a + '3 tap fabAddNew', 'tap', 'rid:fabAddNew'),
            (a + '4 tap fabAddNewEntry', 'tap', 'text:Add entry'),
            (a + '5 maybe ^No$ 4', 'maybe', 'text:No', 4),
            (a + '6 waitfor entry_title 20', 'waitfor', 'rid:entry_title', 20),
            (a + '7 tap entry_title',),
            (a + '8 text ${ENTRY}', 'type', 'rid:entry_title', '${ENTRY}'),
            (a + '9 tap menu_save', 'tap', 'rid:menu_save'),
            (a + '10 waitfor fabAddNew 60', 'waitfor', 'rid:fabAddNew', 60),
            (a + '11 sleep 4', *written)]


def k2a_a(ctx):
    """k2a-A.flow: open, an entry ${ENTRY} added at the root, saved."""
    return open_file('k2a-A.flow:2') + k2a_add('k2a-A.flow:3', ('devsaved', FILE, '${OPENEDSHA}', 60))


def k2a_merge(ctx):
    """k2a-merge.flow of the KeePassDX measurement: open, the arriving copy pushed over the file, an
    entry added, "Merge changes?" listed and answered "Yes, merge", the group view listed."""
    m = 'k2a-merge.flow:'
    return open_file(m + '4') + [
        (m + '5 adb push <work>/work/base/${ARRIVING}.kdbx ' + FILE, 'raw', 'push', '${SRC}', FILE),
        (m + '6 sh sha256sum ' + FILE, 'raw', 'shell', 'sha256sum ' + FILE),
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


# <case>: (kind, starting state, steps or a function of the context giving them), as
# k2a_cases.CASES. The kinds are the old run scripts': `op` the first measurement's run-op.sh, `ow`
# the KeePassDX measurement's run-ow.sh (the file's time set to the device's clock less 600 s), `B`
# its run-B.sh (the target alone; the flow pushes the arriving copy). KeePassDX's state is `dx`:
# run-op.sh and run-ow.sh allowed it all-files access and run-B.sh did not, which leaves KeePassDX
# the same, since it asks for no such access (scripts\\probe\\h3.py).
CASES = {
    'dx-merge-ten': ('op', 'dx', b_from_ten), 'dx-edit-e1': ('op', 'dx', edit_e1),
    'dx-edit-carriers': ('op', 'dx', edit_carriers), 'dx-rename-g': ('op', 'dx', rename_g),
    'dx-mf-ten': ('B', 'dx', b_from_ten), 'dx-mf': ('B', 'dx', b_from), 'dx-mf-hang': ('B', 'dx', b_from_hang),
    'dx-ext-merge': ('B', 'dx', lambda ctx: ext(ctx, 'Merge')), 'dx-ext-save': ('B', 'dx', lambda ctx: ext(ctx, 'Save')),
    'dx-ext-reload': ('B', 'dx', lambda ctx: ext(ctx, 'Reload')),
    'dx-save': ('ow', 'dx', save), 'dx-ch-entry': ('ow', 'dx', ch_entry),
    'dx-ow-fg': ('ow', 'dx', ow_fg), 'dx-ow-bg': ('ow', 'dx', ow_bg), 'dx-ow-inplace': ('ow', 'dx', ow_inplace),
    'dx-ow-kill': ('ow', 'dx', ow_kill), 'dx-ow-lock': ('ow', 'dx', ow_lock), 'dx-ow-noauto': ('ow', 'dx', ow_noauto),
    'dx-ro': ('ow', 'dx', write_protected),
    'dx-ch-records': ('ow', 'dx', ch_records), 'dx-ch-group': ('ow', 'dx', ch_group),
    'dx-ch-group2': ('ow', 'dx', ch_group2), 'dx-ch-delete': ('ow', 'dx', ch_delete), 'dx-ch-move': ('ow', 'dx', ch_move),
    'dx-ch-copy': ('ow', 'dx', ch_copy), 'dx-ch-copy2': ('ow', 'dx', ch_copy2), 'dx-ch-history': ('ow', 'dx', ch_history),
    'k2a-on-dx': ('ow', 'none', k2a_a), 'k2a-merge-on-dx': ('ow', 'none', k2a_merge),
}
