# cspell:ignore textre typepwdx typepwck kunzisoft tapuntil longpressuntil appendto mfPD mfDP DXMFPD
# cspell:ignore DXEDIT DXSAVE DXAES dumm SRCNAME logcat nochange devsaved OPENEDSHA SRCSHA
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
where k.py walked the list by keys (`fast\\probe\\h3.py`); and k.py's `append` and `appendto` of a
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
${F} the fast harness's scripts (the KeePassDX measurement's below `kpdx/`).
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
        (ln(28, 'host sh <work>/scripts/devstat.sh ' + FILE + ' after-add'), 'host', 'sh', '${F}/kpdx/devstat.sh', FILE,
         'after-add'),
        (ln(29, 'list'), 'list'),
    ]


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
        (s + '8 host sh <work>/scripts/devstat.sh ' + FILE + ' after-save', 'host', 'sh', '${F}/kpdx/devstat.sh', FILE,
         'after-save'),
        (s + '9 list', 'list'),
    ]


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
# the same, since it asks for no such access (fast\\probe\\h3.py).
CASES = {
    'dx-merge-ten': ('op', 'dx', b_from_ten), 'dx-edit-e1': ('op', 'dx', edit_e1),
    'dx-edit-carriers': ('op', 'dx', edit_carriers), 'dx-rename-g': ('op', 'dx', rename_g),
    'dx-mf-ten': ('B', 'dx', b_from_ten), 'dx-mf': ('B', 'dx', b_from), 'dx-mf-hang': ('B', 'dx', b_from_hang),
    'dx-ext-merge': ('B', 'dx', lambda ctx: ext(ctx, 'Merge')), 'dx-ext-save': ('B', 'dx', lambda ctx: ext(ctx, 'Save')),
    'dx-ext-reload': ('B', 'dx', lambda ctx: ext(ctx, 'Reload')),
    'dx-save': ('ow', 'dx', save), 'dx-ch-entry': ('ow', 'dx', ch_entry),
    'k2a-on-dx': ('ow', 'none', k2a_a), 'k2a-merge-on-dx': ('ow', 'none', k2a_merge),
}
