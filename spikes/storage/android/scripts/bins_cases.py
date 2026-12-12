# cspell:ignore devsaved serversaved textre typepwck tapuntil longpressuntil OPENEDSHA SRCSHA DEVSHA
# cspell:ignore SRCNAME kpdx kpd pmake BNOBIN BPURGED SNAME dxmf dxext
"""The emulator cases of the recycle bin as a record of the store (review 4's T049,
`papers/ground/measured-bins.md`), in the steps of `steps.py`: who stamps `RecycleBinChanged` when a
phone program makes a database's first bin, and the phone programs' merges of two copies that each
hold a bin.

The bases are `bins_phone.py make`'s, in the store-as-a-whole family, under the harness's password:
BNOBIN, a database that keeps a bin and has none, NA and NB in General; BPURGED, a database whose bin
KeePass deleted for good, RecycleBinUuid left naming it; and a pair of copies for each cell of the
design, `BN-<cell><x|w>-<d>o` opened and `...a` arriving. What the cases leave is read by
`bins_phone.py read`.

The batch line names what the program does before the merge, PHONE: `NA` or `NB`, that entry of
General deleted to the recycle bin, the first delete the cell has the opened copy make (`pmake` in
`bins_phone.py`); `-`, nothing (Keepass2Android then adds an entry ${ENTRY} at the root, which is
what makes its save ask). DELS, for a stamp case, the deletes in their order: an entry's title, or
`bin`, the recycle bin itself deleted. Each delete's file is pulled after its write:
after-first-delete, after-bin-deleted, after-second-delete; a KeePassDX case's delete before its
merge, after-delete.

${NAME} is the file's name on the device or the server, ${SRC} the arriving base, ${SRCNAME} its name
beside the opened file (KeePassDX's Merge from), ${PW} the database password, ${OUT} the case's work
directory, ${K} the family's scripts.
"""
from k2a_cases import open_file, sy_open
from kpd_cases import kpd_open
from kpdx_cases import (
    MONKEY,
    MONKEY_LINE,
    MORE2,
    OUTSIDE,
    STAT,
    dx_open,
    merge_check,
    merge_from,
    node,
    typed,
)

FILE = '/sdcard/Download/${NAME}.kdbx'
# "Press No to recycle", the question Keepass2Android asks where the node can go to the recycle bin.
RECYCLE = 'textre:(?s).*Press No to recycle.*'
YES = 'text:Yes || text:OK'
K2A_BIN = 'textre:^Recycle.?[Bb]in$'
# KeePassDX's row of the recycle bin, whatever its case (the bin it makes is named by its language).
DX_BIN = 'ui:new UiSelector().resourceIdMatches(".*:id/node_text").textMatches("(?i)recycle.?bin")'
DX_DELETE = 'text:Delete || desc:Delete'
PULLS = {1: 'after-first-delete', 2: 'after-second-delete'}


def dels(ctx):
    return ctx.get('DELS', 'NA').split(',')


# ---- Keepass2Android

def k2a_delete(p, n, title, permanent=False):
    """k2a-bn-delete at the label `p` from `n`: the node `title` (a pattern for the bin) selected by a
    long press, Delete, the question listed and answered: No where it offers the recycle bin ("Press
    No to recycle"), else Yes; with `permanent`, Yes whatever it offers."""
    def ln(i, t):
        return f'{p}{n + i} {t}'
    spec = title if ':' in title else 'text:' + title
    out = [(ln(0, f'longpress {title}'), 'longpress', spec),
           (ln(1, 'tap menu_delete'), 'tap', 'rid:menu_delete'),
           (ln(2, 'waitfor ^(Yes|OK)$ 20'), 'waitfor', YES, 20),
           (ln(3, 'dialog'), 'dialog'), (ln(4, 'list'), 'list')]
    if permanent:
        return out + [(ln(5, 'tap ^(Yes|OK)$'), 'tap', YES)]
    return out + [(ln(5, 'ifthen Press.No.to.recycle 2 k2a-recycle'), 'ifthen', RECYCLE, 2,
                   [('k2a-recycle:1 tap ^No$', 'tap', 'text:No')]),
                  (ln(6, 'ifthen ^(Yes|OK)$ 2 k2a-yes'), 'ifthen', YES, 2, [('k2a-yes:1 tap ^(Yes|OK)$', 'tap', YES)])]


def k2a_stamp(ctx):
    """k2a-bn-stamp: open; for each of DELS, in General an entry deleted to the recycle bin, or the
    bin deleted (Yes), the file written and pulled; the root listed."""
    s = 'k2a-bn-stamp:'
    out = open_file(s + '2')
    n, k = 3, 0
    for what in dels(ctx):
        if what == 'bin':
            out += k2a_delete(s, n, K2A_BIN, permanent=True) + [
                (f'{s}{n + 6} gone ^Recycle.?Bin$ 60', 'gone', K2A_BIN, 60),
                (f'{s}{n + 7} devsaved {FILE} 60', 'devsaved', FILE, '${DEVSHA}', 60),
                (f'{s}{n + 8} adb pull {FILE} ${{OUT}}/after-bin-deleted.kdbx', 'adb', 'pull', FILE,
                 '${OUT}/after-bin-deleted.kdbx')]
            n += 9
            continue
        k += 1
        out += [(f'{s}{n} tap ^General$', 'tap', 'text:General')] + k2a_delete(s, n + 1, what) + [
            (f'{s}{n + 8} gone ^{what}$ 60', 'gone', 'text:' + what, 60),
            (f'{s}{n + 9} devsaved {FILE} 60', 'devsaved', FILE, '${OPENEDSHA}' if k == 1 else '${DEVSHA}', 60),
            (f'{s}{n + 10} adb pull {FILE} ${{OUT}}/{PULLS[k]}.kdbx', 'adb', 'pull', FILE, f'${{OUT}}/{PULLS[k]}.kdbx'),
            (f'{s}{n + 11} tap Navigate.up', 'tap', 'desc:Navigate up'),
            (f'{s}{n + 12} waitfor ^General$ 20', 'waitfor', 'text:General', 20)]
        n += 13
    return out + [(f'{s}{n} list', 'list')]


def k2a_merge(ctx):
    """k2a-bn-merge, over WebDAV: open (k2a-sy-open), the arriving copy put on the server
    (srv-put.sh), then PHONE: that entry of General deleted to the recycle bin, or with `-` an entry
    added at the root and saved; at the save "Merge changes?" listed and answered "Yes, merge", the
    server's file written; the screen listed."""
    m = 'k2a-bn-merge:'
    out = sy_open(m + '2') + [(m + '3 host sh ${K}/srv-put.sh ${SNAME} ${SRC}', 'host', 'sh', '${K}/srv-put.sh',
                               '${SNAME}', '${SRC}')]
    phone = ctx.get('PHONE', '-')
    if phone != '-':
        out += [(m + '4 tap ^General$', 'tap', 'text:General')] + k2a_delete(m, 5, phone)
    else:
        out += [(m + '4 tap fabAddNew', 'tap', 'rid:fabAddNew'),
                (m + '5 tap ^Add.entry$', 'tap', 'text:Add entry'),
                (m + '6 maybe ^No$ 4', 'maybe', 'text:No', 4),
                (m + '7 waitfor entry_title 20', 'waitfor', 'rid:entry_title', 20),
                (m + '8 text ${ENTRY}', 'type', 'rid:entry_title', '${ENTRY}'),
                (m + '9 tap menu_save', 'tap', 'rid:menu_save')]
    return out + [
        (m + '12 waitfor Merge.changes 60', 'waitfor', 'text:Merge changes?', 60),
        (m + '13 dialog', 'dialog'), (m + '14 list', 'list'),
        (m + '15 tap ^Yes,.merge$', 'tap', 'text:Yes, merge'),
        (m + '16 serversaved ${SNAME} 60', 'serversaved', '${SNAME}', '${SRCSHA}', 60),
        (m + '17 sleep 3', 'sleep', 3), (m + '18 dialog', 'dialog'), (m + '19 list', 'list'),
    ]


# ---- KeePassDX

def dx_delete(p, n, what, spec, pull):
    """kpdx-bn-delete at the label `p` from `n`: the file marked, the node selected by a 2 s hold,
    the selection's Delete, its question listed and answered OK, the node gone, the write, the
    file pulled."""
    def ln(i, t):
        return f'{p}{n + i} {t}'
    return [(ln(0, 'mark ' + FILE), 'mark', FILE),
            (ln(1, f'longpressuntil {what} menu_move 60 2000 600'), 'longpressuntil', spec, 'rid:menu_move', 60, 2000, 600),
            (ln(2, 'tapuntil More.options#2 ^Delete$ 30'), 'tapuntil', MORE2, DX_DELETE, 30),
            (ln(3, 'tap ^Delete$'), 'tap', DX_DELETE),
            (ln(4, 'sleep 2'), 'sleep', 2), (ln(5, 'dialog'), 'dialog'), (ln(6, 'list'), 'list'),
            (ln(7, 'maybe ^OK$ 4'), 'maybe', 'text:OK', 4),
            (ln(8, f'gone {what} 30'), 'gone', spec, 30),
            (ln(9, 'waitchange ' + FILE + ' 45'), 'waitchange', FILE, 45),
            (ln(10, f'pull ${{OUT}}/{pull}.kdbx {FILE}'), 'pull', f'${{OUT}}/{pull}.kdbx', FILE)]


def dx_in_general(p, n, title):
    return [(f'{p}{n} tapuntil node_text@^General$ node_text@^{title}$ 40', 'tapuntil', node('General'), node(title), 40),
            (f'{p}{n + 1} sleep 3', 'sleep', 3)]


def dx_stamp(ctx):
    """kpdx-bn-stamp: open; for each of DELS, in General an entry deleted to the recycle bin, each
    write's file pulled; or, for `bin`, the bin selected by a 2 s hold and the selection's toolbar
    listed, then BACK: KeePassDX offers Move and Open there and no Delete, so its bin is deleted
    nowhere here; the root listed."""
    s = 'kpdx-bn-stamp:'
    out = dx_open(s + '2', typed(ctx))
    n, k = 3, 0
    for what in dels(ctx):
        if what == 'bin':
            out += [(f'{s}{n} waitfor node_text@(?i)recycle.?bin 20', 'waitfor', DX_BIN, 20),
                    (f'{s}{n + 1} longpressuntil node_text@(?i)recycle.?bin menu_move 60 2000 600', 'longpressuntil',
                     DX_BIN, 'rid:menu_move', 60, 2000, 600),
                    (f'{s}{n + 2} sleep 2', 'sleep', 2), (f'{s}{n + 3} list', 'list'),
                    (f'{s}{n + 4} key BACK', 'key', 'BACK'), (f'{s}{n + 5} sleep 2', 'sleep', 2),
                    (f'{s}{n + 6} waitfor node_text@^General$ 20', 'waitfor', node('General'), 20)]
            n += 7
            continue
        k += 1
        out += dx_in_general(s, n, what) + dx_delete(s, n + 2, f'node_text@^{what}$', node(what), PULLS[k]) + [
            (f'{s}{n + 13} key BACK', 'key', 'BACK'),
            (f'{s}{n + 14} waitfor node_text@^General$ 20', 'waitfor', node('General'), 20)]
        n += 15
    return out + [(f'{s}{n} sleep 2', 'sleep', 2), (f'{s}{n + 1} list', 'list')]


def dx_phone(p, ctx):
    """PHONE's delete before a KeePassDX merge, back at the root after it."""
    phone = ctx.get('PHONE', '-')
    if phone == '-':
        return []
    return dx_in_general(p, 3, phone) + dx_delete(p, 5, f'node_text@^{phone}$', node(phone), 'after-delete') + [
        (p + '16 key BACK', 'key', 'BACK'),
        (p + '17 waitfor node_text@^General$ 20', 'waitfor', node('General'), 20),
        (p + '18 sleep 2', 'sleep', 2)]


def watch(ctx):
    return float(ctx.get('WATCH', 0)) or 90


def dx_mf(ctx):
    """kpdx-bn-from: open; PHONE's delete; "Merge from ..." as kpdx-B-from makes it: the arriving
    copy pushed beside the file, the drawer's Merge from, the check of the password's first
    characters, the picker, the arriving copy's password, OK; the write waited for (WATCH bounds
    it, 90 s by default), the screen listed."""
    b = 'kpdx-bn-from:'
    return dx_open(b + '2', typed(ctx)) + dx_phone(b, ctx) + merge_from(b, 20) + [(b + '22 sleep 4', 'sleep', 4)] + \
        merge_check(b, 23) + [
            (b + '31 mark ' + FILE, 'mark', FILE),
            (b + '32 tap ^OK$', 'tap', 'text:OK'),
            (b + '33 waitchange ' + FILE + ' 90', 'waitchange', FILE, 90, watch(ctx)),
            (b + '34 sleep 2', 'sleep', 2), (b + '35 dialog', 'dialog'), (b + '36 list', 'list')]


def dx_ext(ctx):
    """kpdx-bn-ext: open; PHONE's delete; 11 s (KeePassDX reports a change only when the new time
    is more than 10 s on); the arriving copy pushed over the file and touched to the device's clock,
    HOME, the launcher, the "modified outside" dialog listed and answered OK, the overflow menu's
    Merge data, the write waited for (WATCH bounds it, 90 s by default), the screen listed."""
    e = 'kpdx-bn-ext:'
    return dx_open(e + '2', typed(ctx)) + dx_phone(e, ctx) + [
        (e + '20 sleep 11', 'sleep', 11),
        (e + '21 sh ' + STAT + FILE, 'raw', 'shell', STAT + FILE),
        (e + '22 adb push ${SRC} ' + FILE, 'raw', 'push', '${SRC}', FILE),
        (e + '23 sh touch ' + FILE, 'raw', 'shell', 'touch ' + FILE),
        (e + '24 sh sha256sum ' + FILE, 'raw', 'shell', 'sha256sum ' + FILE),
        (e + '25 mark ' + FILE, 'mark', FILE),
        (e + '26 key HOME', 'key', 'HOME'),
        (e + '27 sleep 2', 'sleep', 2),
        (e + '28' + MONKEY_LINE, *MONKEY),
        (e + '29 waitfor modified.outside 40', 'waitfor', OUTSIDE, 40),
        (e + '30 dialog', 'dialog'), (e + '31 list', 'list'),
        (e + '32 tap ^OK$', 'tap', 'text:OK'),
        (e + '33 sleep 3', 'sleep', 3),
        (e + '34 tapuntil More.options ^Merge.data$ 30', 'tapuntil', 'desc:More options', 'text:Merge data', 30),
        (e + '35 tap ^Merge.data$', 'tap', 'text:Merge data'),
        (e + '36 waitchange ' + FILE + ' 90', 'waitchange', FILE, 90, watch(ctx)),
        (e + '37 sleep 5', 'sleep', 5), (e + '38 dialog', 'dialog'),
        (e + '39 sh ' + STAT + FILE, 'raw', 'shell', STAT + FILE), (e + '40 list', 'list')]


# ---- KeePassDroid

def kpd_stamp(ctx):
    """kpd-bn-stamp: open; for each of DELS (entries only: KeePassDroid offers no delete of a
    group), in General the entry deleted (to the recycle bin, nothing asked), the write, the file
    pulled; back to the root, listed."""
    s = 'kpd-bn-stamp:'
    out = kpd_open(s + '2')
    n = 3
    for k, what in enumerate(dels(ctx), 1):
        out += [(f'{s}{n} tap ^General$', 'tap', 'text:General'),
                (f'{s}{n + 1} longpress ^{what}$', 'longpress', 'text:' + what),
                (f'{s}{n + 2} waitfor ^Delete$ 10', 'waitfor', 'text:Delete', 10),
                (f'{s}{n + 3} list', 'list'),
                (f'{s}{n + 4} tap ^Delete$', 'tap', 'text:Delete'),
                (f'{s}{n + 5} gone ^{what}$ 60', 'gone', 'text:' + what, 60),
                (f'{s}{n + 6} devsaved {FILE} 60', 'devsaved', FILE, '${OPENEDSHA}' if k == 1 else '${DEVSHA}', 60),
                (f'{s}{n + 7} adb pull {FILE} ${{OUT}}/{PULLS[k]}.kdbx', 'raw', 'pull', FILE, f'${{OUT}}/{PULLS[k]}.kdbx'),
                (f'{s}{n + 8} key BACK', 'key', 'BACK'),
                (f'{s}{n + 9} waitfor ^General$ 20', 'waitfor', 'text:General', 20)]
        n += 10
    return out + [(f'{s}{n} list', 'list')]


# <case>: (kind, starting state, a function of the context giving the steps), as k2a_cases.CASES.
CASES = {
    'bn-k2a-stamp': ('op', 'none', k2a_stamp), 'bn-k2a': ('sy', 'sa', k2a_merge),
    'bn-dx-stamp': ('op', 'dx', dx_stamp), 'bn-dxmf': ('B', 'dx', dx_mf), 'bn-dxext': ('B', 'dx', dx_ext),
    'bn-kpd-stamp': ('op', 'kpd', kpd_stamp),
}
