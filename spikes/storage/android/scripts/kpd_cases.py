# cspell:ignore textre typepwck appendpw tapor tapxy devsaved OPENEDSHA SRCSHA DEVSHA confpassword TMODE
"""KeePassDroid's emulator cases, in the steps of `steps.py`: the first measurement's KeePassDroid
cases and the overwrite measurement's.

Each case makes the measurement's presses in the measurement's order, every step under its step
label (steps.py), as the KeePassDX cases are written (`kpdx_cases.py`), from KeePassDroid's own
starting state `kpd` (`run.prep_kpd`: cleared and never started, touch and hold at Android's
default). The changes are those of the cases before: the screen read through the session; the file
pressed in the system file picker by the session; a `list` the window in front listed in the
listing's format; and the first measurement's last fixed sleep after a save the wait for the write
(`devsaved`), as the first measurement's Keepass2Android cases have it, where the overwrite
measurement's stays a fixed sleep, when the program writes against the replacement being what it
measures. KeePassDroid's bottom buttons, which `uiautomator dump` gives no bounds, are pressed
through the session where it finds their bounds and tapped at the place in the step where it does
not (`tapor`), for a step labeled `tapxy` as for `tapor`.

The harness has a thing of its own: **the edit the first measurement meant** in its attempt at
step 2 that it did not count (`measured-android.md` 3.3): that attempt's keys meant for E1's
password and its confirmation went to a label, and the editor was saved with nothing typed; the
case types them, as the maintainer ruled.

${NAME} is the file's name on the device, ${ENTRY} the entry the overwrite cases add, ${OUT} the
case's work directory, ${PW} the database password.
"""
from k2a_cases import replace

PKG = 'com.android.keepass'
FILE = '/sdcard/Download/${NAME}.kdbx'
OPEN = 'ui:new UiSelector().resourceIdMatches(".*:id/open").text("OPEN")'
MONKEY_LINE = f' sh monkey -p {PKG} -c android.intent.category.LAUNCHER 1'


def text(t):
    """`^<text>$` in a step label, on a node of KeePassDroid's lists."""
    return 'text:' + t


def entry_text(t):
    return f'ui:new UiSelector().resourceIdMatches(".*:id/entry_text").text("{t}")'


def kpd_open(at):
    """kpd-open.flow and picker.flow, included at `at`: started from the launcher, its first-start
    notices answered until OPEN shows, OPEN pressed until the picker shows, the file, the password,
    OK pressed until the group view shows."""
    o = 'kpd-open.flow:'
    return [
        (at + ' include kpd-open.flow',),
        (o + '4' + MONKEY_LINE, 'raw', 'shell', 'monkey', '-p', PKG, '-c', 'android.intent.category.LAUNCHER', '1'),
        (o + '5 clear ^(OK|Accept|Allow)$ open@^OPEN$ 40', 'clear', 'textre:^(OK|Accept|Allow)$', OPEN, 40),
        (o + '6 tapuntil open@^OPEN$ Show.roots 40', 'tapuntil', OPEN, 'desc:Show roots', 40),
        (o + '7 include picker.flow',),
        ('picker.flow:4 pick ${NAME}.kdbx', 'pick', '${NAME}.kdbx'),
        (o + '8 waitfor pass_ok 40', 'waitfor', 'rid:pass_ok', 40),
        (o + '9 typepwck password@.* <the password>', 'typepw', 'rid:password', '${PW}'),
        (o + '10 tapuntil pass_ok add_entry 60', 'tapuntil', 'rid:pass_ok', 'rid:add_entry', 60),
    ]


def add(ctx):
    """kpd-A.flow (steps 1 of the first measurement): open, ADD ENTRY, the title, SAVE, the entry
    listed, the write."""
    a = 'kpd-A.flow:'
    return kpd_open(a + '4') + [
        (a + '5 list', 'list'),
        (a + '6 tapor add_entry 415 2141', 'tapor', 'rid:add_entry', 415, 2141),
        (a + '7 waitfor entry_save 30', 'waitfor', 'rid:entry_save', 30),
        (a + '8 type entry_title@.* droid-added', 'type', 'rid:entry_title', 'droid-added'),
        (a + '9 tapor entry_save 140 2141', 'tapor', 'rid:entry_save', 140, 2141),
        (a + '10 waitfor entry_text@^droid-added$ 40', 'waitfor', entry_text('droid-added'), 40),
        (a + '11 sleep 5', 'devsaved', FILE, '${OPENEDSHA}', 60),
        (a + '12 list', 'list'),
    ]


def edit(first, at, cmd, group, entry, appends):
    """An entry opened in the editor by EDIT, the editor listed, the appends, SAVE, the entry shown
    again: kpd-edit-e1.flow's and kpd-edit-carriers.flow's steps, from `at`."""
    def ln(i, t):
        return f'{first}{at + i} {t}'
    out = [(ln(0, f'tap ^{group}$'), 'tap', text(group)),
           (ln(1, f'tap ^{entry.replace(" ", ".")}$'), 'tap', text(entry)),
           (ln(2, 'waitfor entry_edit 30'), 'waitfor', 'rid:entry_edit', 30),
           (ln(3, 'tapxy 140 2141'), 'tapor', 'rid:entry_edit', 140, 2141),
           (ln(4, 'waitfor entry_confpassword 30'), 'waitfor', 'rid:entry_confpassword', 30),
           (ln(5, 'list'), 'list')]
    for i, (old, step) in enumerate(appends):
        out.append((ln(6 + i, f'{cmd(step)} {old}'),) + step)
    n = 6 + len(appends)
    return out + [(ln(n, 'tapor entry_save 140 2141'), 'tapor', 'rid:entry_save', 140, 2141),
                  (ln(n + 1, 'waitfor entry_edit 60'), 'waitfor', 'rid:entry_edit', 60)]


def edit_e1(ctx):
    """kpd-edit-e1.flow (step 2): E1's password and its confirmation with -phone appended. With
    OLDER=1 on the batch line, the routine as the first attempt ran it (its patterns without `@.*`,
    its step numbers lower by 1), the attempt whose keys went to a label, made with the edit it
    means (the module's comment)."""
    e = 'kpd-edit-e1.flow:'
    older = bool(ctx.get('OLDER'))
    at = 3 if older else 4
    tail = '' if older else '@.*'
    appends = [(f'entry_password{tail} -phone', ('appendpw', 'rid:entry_password', '-phone')),
               (f'entry_confpassword{tail} -phone', ('appendpw', 'rid:entry_confpassword', '-phone'))]
    return kpd_open(f'{e}{at}') + edit(e, at + 1, lambda s: 'appendpw', 'G', 'E1', appends) + [
        (f'{e}{at + 11} sleep 6', 'devsaved', FILE, '${OPENEDSHA}', 60),
        (f'{e}{at + 12} list', 'list'),
    ]


def edit_unchanged(ctx):
    """kpd-edit-unchanged.flow: E1 opened in the editor by EDIT and saved with nothing typed into
    any field. Whether the program writes at all is what the case measures, so the wait after SAVE
    is a fixed 8 s and not the wait for the write; the file is pulled 2 s after the listing."""
    u = 'kpd-edit-unchanged.flow:'
    return kpd_open(u + '4') + edit(u, 5, lambda s: '', 'G', 'E1', []) + [
        (u + '13 sleep 8', 'sleep', 8),
        (u + '14 list', 'list'),
    ]


def edit_carriers(ctx):
    """kpd-edit-carriers.flow (step 3): KPG record 1's title, back twice, KPG marker's title in G."""
    c = 'kpd-edit-carriers.flow:'
    return kpd_open(c + '3') + \
        edit(c, 4, lambda s: 'append', 'KPG', 'KPG record 1',
             [('entry_title@.* -phone', ('append', 'rid:entry_title', '-phone', 'KPG record 1-phone'))]) + [
            (c + '13 sleep 5', 'devsaved', FILE, '${OPENEDSHA}', 60),
            (c + '14 key BACK', 'key', 'BACK'),
            (c + '15 waitfor ^KPG.record.2$ 20', 'waitfor', text('KPG record 2'), 20),
            (c + '16 key BACK', 'key', 'BACK'),
            (c + '17 waitfor ^Recycle.Bin$ 20', 'waitfor', text('Recycle Bin'), 20)] + \
        edit(c, 18, lambda s: 'append', 'G', 'KPG marker',
             [('entry_title@.* -phone', ('append', 'rid:entry_title', '-phone', 'KPG marker-phone'))]) + [
            (c + '27 sleep 6', 'devsaved', FILE, '${DEVSHA}', 60),
            (c + '28 list', 'list'),
        ]


def delete(ctx):
    """kpd-delete.flow (step 5): E2 deleted in G (to the recycle bin, nothing asked), the file
    pulled; in the recycle bin, E2 deleted again."""
    d = 'kpd-delete.flow:'

    def one(at, written):
        def ln(i, t):
            return f'{d}{at + i} {t}'
        return [(ln(0, 'longpress ^E2$'), 'longpress', text('E2')),
                (ln(1, 'waitfor ^Delete$ 10'), 'waitfor', text('Delete'), 10),
                (ln(2, 'list'), 'list'),
                (ln(3, 'tap ^Delete$'), 'tap', text('Delete')),
                (ln(4, 'gone ^E2$ 60'), 'gone', text('E2'), 60),
                (ln(5, 'sleep 6'), 'devsaved', FILE, written, 60)]
    return kpd_open(d + '5') + [(d + '6 tap ^G$', 'tap', text('G'))] + one(7, '${OPENEDSHA}') + [
        (d + '13 adb pull ' + FILE + ' <work>/work/runs/kpd/delete/mid-recycled.kdbx', 'raw', 'pull', FILE,
         '${OUT}/mid-recycled.kdbx'),
        (d + '14 key BACK', 'key', 'BACK'),
        (d + '15 waitfor ^Recycle.Bin$ 20', 'waitfor', text('Recycle Bin'), 20),
        (d + '16 tap ^Recycle.Bin$', 'tap', text('Recycle Bin'))] + one(17, '${DEVSHA}') + [
        (d + '23 list', 'list'),
    ]


def menus(ctx):
    """kpd-menus.flow (3.1): G's menu, E1's menu and the options menu listed; nothing saved."""
    m = 'kpd-menus.flow:'
    out = kpd_open(m + '4')
    for at, what in ((5, 'longpress ^G$'), (11, 'longpress ^E1$')):
        name = what.split('^')[1].rstrip('$')
        if at == 11:
            out.append((m + '10 tap ^G$', 'tap', text('G')))
        out += [(f'{m}{at} {what}', 'longpress', text(name)),
                (f'{m}{at + 1} sleep 2', 'sleep', 2),
                (f'{m}{at + 2} list', 'list'),
                (f'{m}{at + 3} key BACK', 'key', 'BACK'),
                (f'{m}{at + 4} sleep 1', 'sleep', 1)]
    return out + [(m + '16 key MENU', 'key', 'MENU'), (m + '17 sleep 2', 'sleep', 2), (m + '18 list', 'list'),
                  (m + '19 key BACK', 'key', 'BACK')]


def ow_edit(at):
    """kpd-ow-edit.flow of the overwrite measurement, included at `at`: ADD ENTRY, ${ENTRY}, SAVE,
    what the screen showed, the entry listed, a fixed 5 s, the screen."""
    e = 'kpd-ow-edit.flow:'
    return [(at + ' include kpd-ow-edit.flow',),
            (e + '4 list', 'list'),
            (e + '5 tapor add_entry 415 2141', 'tapor', 'rid:add_entry', 415, 2141),
            (e + '6 waitfor entry_save 30', 'waitfor', 'rid:entry_save', 30),
            (e + '7 type entry_title@.* ${ENTRY}', 'type', 'rid:entry_title', '${ENTRY}'),
            (e + '8 tapor entry_save 140 2141', 'tapor', 'rid:entry_save', 140, 2141),
            (e + '9 sleep 2', 'sleep', 2),
            (e + '10 dialog', 'dialog'),
            (e + '11 waitfor entry_text@^${ENTRY}$ 40', 'waitfor', entry_text('${ENTRY}'), 40),
            (e + '12 sleep 5', 'sleep', 5),
            (e + '13 dialog', 'dialog'),
            (e + '14 list', 'list')]


def ow_fg(ctx):
    """kpd-ow-fg.flow (the overwrite measurement's case 1): open, the arriving copy put over the
    file at ${TMODE}, what the screen showed, then the edit."""
    f = 'kpd-ow-fg.flow:'
    return kpd_open(f + '4') + [(f + '5 sleep 2', 'sleep', 2), replace(f + '6'), (f + '7 sleep 3', 'sleep', 3),
                                (f + '8 dialog', 'dialog')] + ow_edit(f + '9')


def ow_lock(ctx):
    """kpd-ow-lock.flow (case 3b): open, the arriving copy put over the file, KeePassDroid's own
    lock, the screen listed, the file unlocked again (kpd-reopen.flow), KPG listed, then the edit."""
    k = 'kpd-ow-lock.flow:'
    r = 'kpd-reopen.flow:'
    t = 'kpd-tap-recent.flow:'
    g = 'kpd-look-kpg.flow:'
    name = 'textre:.*${NAME}.*'
    return kpd_open(k + '6') + [
        (k + '7 sleep 2', 'sleep', 2),
        replace(k + '8'),
        (k + '9 sleep 3', 'sleep', 3),
        (k + '10 tap Lock.Database', 'tap', 'desc:Lock Database'),
        (k + '11 sleep 3', 'sleep', 3),
        (k + '12 dialog', 'dialog'),
        (k + '13 list', 'list'),
        (k + '14 include kpd-reopen.flow',),
        (r + '3 ifthen ${NAME} 5 kpd-tap-recent.flow', 'ifthen', name, 5, [
            (t + '2 ifthen pass_ok 2 kpd-noop.flow', 'ifthen', 'rid:pass_ok', 2, [
                ('kpd-noop.flow:2 log password screen already shown', 'log', 'password screen already shown')]),
            (t + '3 tap ${NAME}', 'tap', name)]),
        (r + '4 waitfor pass_ok 40', 'waitfor', 'rid:pass_ok', 40),
        (r + '5 typepwck password@.* <the password>', 'typepw', 'rid:password', '${PW}'),
        (r + '6 tapuntil pass_ok add_entry 60', 'tapuntil', 'rid:pass_ok', 'rid:add_entry', 60),
        (k + '15 include kpd-look-kpg.flow',),
        (g + '2 tap ^KPG$', 'tap', text('KPG')),
        (g + '3 sleep 3', 'sleep', 3),
        (g + '4 log entries listed in KPG follow', 'log', 'entries listed in KPG follow'),
        (g + '5 list', 'list'),
        (g + '6 key BACK', 'key', 'BACK'),
        (g + '7 sleep 2', 'sleep', 2),
        (g + '8 waitfor add_entry 20', 'waitfor', 'rid:add_entry', 20),
    ] + ow_edit(k + '16')


# <case>: (kind, starting state, steps or a function of the context giving them), as
# k2a_cases.CASES: `op` for the first measurement's cases, `ow` for the overwrite measurement's
# (the file's time set to the device's clock less 600 s), both from KeePassDroid's state `kpd`.
CASES = {
    'kpd-add': ('op', 'kpd', add), 'kpd-edit-e1': ('op', 'kpd', edit_e1),
    'kpd-edit-carriers': ('op', 'kpd', edit_carriers), 'kpd-edit-unchanged': ('op', 'kpd', edit_unchanged),
    'kpd-delete': ('op', 'kpd', delete),
    'kpd-menus': ('op', 'kpd', menus),
    'kpd-ow-fg': ('ow', 'kpd', ow_fg), 'kpd-ow-lock': ('ow', 'kpd', ow_lock),
}
