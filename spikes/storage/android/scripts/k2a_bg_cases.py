# cspell:ignore amcoff amcon cancelsync deskstep keyguard notif sname typepwck appendpw tapb devstate RUNSY RETURND
# cspell:ignore RUNDIR textre DAVPW hostkey
"""Keepass2Android's emulator cases of the background measurement and the synchronize
measurement's cases where the desktop writes between two presses, in the steps of `steps.py`.

Each case makes the measurement's presses in the measurement's order, every step under its step
label, from the starting state the measurement's run had (`sa`, preferences A, or `b`, preferences
B, run.STATES), over rclone as the measurements ran it (run.py's kinds `sy` and `sftp`). The
background measurement's host scripts run unchanged through the `host` step (`watch.sh`,
`notif.sh`, `devstate.sh`, `snap.sh`, `keep.sh`, `kill9.sh`, `deskstep.sh`, `mksnew.sh`), each
named in its step label as `<work>/scripts/<script>`, its run directory `${OUT}`; `server.sh` in a
label is `rclone.sh`, the same server and flags. As in the synchronize measurement's cases
(k2a_cases.py), a step labeled `appendpw entry_password -phone` is the password typed whole where
the value before is SOLD's, and an append by keys where it is a merge's (the second save, `-phone`
appended to Q1 as the merge left it). A routine an `ifthen` or `ifnot` runs logs no `include` line.

The batch line names what the case's routine takes (FLOW, ALWAYSMERGE, SETTING, ANSWER, SANSWER,
PREFS, ENTRY), RUNSY=2 for a run whose step log counts its fatal exceptions (run.py), and
RETURND=old for the two runs of state d that run `k2a-bg-return-d.flow` without its `ifnot`, as the
measurement's runs bg-d-amcoff-r1 and bg-d-amcon-r1 were made.
"""
import re

from k2a_cases import (
    MONKEY,
    MONKEY_LINE,
    PAUSE,
    answers,
    back_three,
    dialog_list,
    events,
    prefs,
    setting,
    srv_put,
    srv_stat,
    sy_look,
    sy_open,
    sy_pw_p2,
    sy_s5,
    sy_sync,
    to_file_handling,
)

RUNDIR = '<work>/work/sync/${TAG}'


def hs(at, script, *args, real=None):
    """A host script of the measurement at the step label `at`: `server.sh` is `rclone.sh`, the
    run directory `<work>/work/sync/<tag>` the case's `${OUT}`, and `real` the staged name of a script
    two families both call `mksnew.sh` (stage.ps1)."""
    path = '${F}/rclone.sh' if script == 'server.sh' else '${K}/' + (real or script)
    return (f'{at} host sh <work>/scripts/{script}' + ''.join(' ' + a for a in args),
            'host', 'sh', path, *['${OUT}' if a == RUNDIR else a for a in args])


def watch(at, secs, label):
    return hs(at, 'watch.sh', '${SNAME}', str(secs), label)


def snap(at, label):
    return hs(at, 'snap.sh', RUNDIR, '${SNAME}', label)


def bg_setting(name):
    """The background measurement's k2a-setting.flow: as the synchronize measurement's, with
    "Synchronize in background" checked on the File handling screen before the scroll (its step
    12)."""
    t = 'k2a-setting.flow:'
    return to_file_handling(t, 3) + [(t + '12 checkstate ^Synchronize.in.background', 'checkstate',
                                      'textre:^Synchronize.in.background')] + \
        setting(t, 13, name, False) + back_three(t, 21)


def setting_name(ctx):
    return ctx['SETTING'].strip('^$').replace('.', ' ')


def amc(at, ctx):
    """k2a-bg-amc-on.flow (the setting pressed) or k2a-bg-amc-off.flow (the preferences as written)."""
    if ctx['ALWAYSMERGE'] == 'on':
        return [(at + ' include k2a-bg-amc-on.flow',), ('k2a-bg-amc-on.flow:3 include k2a-setting.flow',)] + \
            bg_setting(setting_name(ctx))
    return [(at + ' include k2a-bg-amc-off.flow',), prefs('k2a-bg-amc-off.flow:2', 'as-written')]


def save_frozen(at):
    """k2a-bg-save-frozen.flow: the server frozen, P2's password saved, back to the group list."""
    f = 'k2a-bg-save-frozen.flow:'
    return [(at + ' include k2a-bg-save-frozen.flow',), hs(f + '4', 'server.sh', 'freeze'),
            (f + '5 tap ^Passwords$', 'tap', 'text:Passwords'), (f + '6 tap ^P2$', 'tap', 'text:P2'),
            (f + '7 waitfor entry_edit 20', 'waitfor', 'rid:entry_edit', 20), (f + '8 tap entry_edit', 'tap', 'rid:entry_edit'),
            (f + '9 waitfor entry_password 20', 'waitfor', 'rid:entry_password', 20),
            (f + '10 appendpw entry_password -phone', 'typepw', 'rid:entry_password', 'p2-old-phone'),
            (f + '11 tap menu_save', 'tap', 'rid:menu_save'), (f + '12 waitfor entry_edit 60', 'waitfor', 'rid:entry_edit', 60),
            (f + '13 dialog', 'dialog'), srv_stat(f + '14', 'after-save'),
            (f + '15 key BACK', 'key', 'BACK'), (f + '16 sleep 2', 'sleep', 2), (f + '17 key BACK', 'key', 'BACK'),
            (f + '18 sleep 2', 'sleep', 2), (f + '19 waitfor fabAddNew 20', 'waitfor', 'rid:fabAddNew', 20),
            hs(f + '20', 'devstate.sh', 'after-save')]


def state_flow(at, s):
    """k2a-bg-<s>.flow: a, in front on Settings; b, HOME; c, the process killed; d, the screen off."""
    f = f'k2a-bg-{s}.flow:'
    head = [(f'{at} include k2a-bg-{s}.flow',)]
    if s == 'a':
        return head + [(f + '2 tap More.options', 'tap', 'desc:More options'), (f + '3 tap ^Settings$', 'tap', 'text:Settings'),
                       (f + '4 sleep 3', 'sleep', 3), (f + '5 list', 'list'), hs(f + '6', 'devstate.sh', 'state-a')]
    if s == 'b':
        return head + [(f + '2 key HOME', 'key', 'HOME'), (f + '3 sleep 3', 'sleep', 3), hs(f + '4', 'devstate.sh', 'state-b')]
    if s == 'c':
        return head + [hs(f + '3', 'kill9.sh'), hs(f + '4', 'devstate.sh', 'state-c')]
    return head + [(f + '2 key SLEEP', 'key', 'SLEEP'), (f + '3 sleep 3', 'sleep', 3), hs(f + '4', 'devstate.sh', 'state-d')]


def unattended(at):
    """k2a-bg-unattended.flow: thawed, 45 s watched, the notifications, the device, the files kept."""
    u = 'k2a-bg-unattended.flow:'
    return [(at + ' include k2a-bg-unattended.flow',), hs(u + '3', 'server.sh', 'thaw'), watch(u + '4', 45, 'unattended'),
            hs(u + '5', 'notif.sh', 'unattended'), hs(u + '6', 'devstate.sh', 'unattended'), srv_stat(u + '7', 'unattended'),
            snap(u + '8', 'unattended')]


def reopen(at=None):
    """k2a-bg-reopen.flow: started again from the launcher, the recent file pressed if listed, the
    password screen unlocked, 20 s watched; included at `at`, or run by a wait with no include line."""
    r = 'k2a-bg-reopen.flow:'
    return ([(at + ' include k2a-bg-reopen.flow',)] if at else []) + [
        (r + '3' + MONKEY_LINE, *MONKEY), (r + '4 sleep 5', 'sleep', 5), *dialog_list(r + '5', r + '6'),
        (r + '7 ifthen start_open_file 3 k2a-tap-recent.flow', 'ifthen', 'rid:start_open_file', 3,
         [('k2a-tap-recent.flow:2 tap ${NAME}', 'tap', 'textre:.*${NAME}.*')]),
        (r + '8 ifthen password_edit 30 k2a-bg-unlock.flow', 'ifthen', 'rid:password_edit', 30,
         [('k2a-bg-unlock.flow:1 typepwck password_edit <the password>', 'typepw', 'rid:password_edit', '${PW}'),
          ('k2a-bg-unlock.flow:2 tap pass_ok', 'tap', 'rid:pass_ok')]),
        watch(r + '9', 20, 'after-unlock'), *dialog_list(r + '10', r + '11')]


def back():
    """k2a-bg-back.flow, run by return-a's `ifnot`."""
    b = 'k2a-bg-back.flow:'
    return [(b + '1 key BACK', 'key', 'BACK'), (b + '2 sleep 3', 'sleep', 3), (b + '3 list', 'list')]


def returns(at, s, ctx):
    """k2a-bg-return-<s>.flow: back to the program as the state has it. State d's without its
    `ifnot` (RETURND=old) and with it."""
    f = f'k2a-bg-return-{s}.flow:'
    head = [(f'{at} include k2a-bg-return-{s}.flow',)]
    if s == 'a':
        return head + [*dialog_list(f + '3', f + '4'),
                       (f + '5 ifnot Merge.changes 3 k2a-bg-back.flow', 'ifnot', 'text:Merge changes?', 3, back())]
    if s == 'b':
        return head + [(f + '2' + MONKEY_LINE, *MONKEY), (f + '3 sleep 6', 'sleep', 6), *dialog_list(f + '4', f + '5')]
    if s == 'c':
        return head + reopen(f + '2')
    n = 2 if ctx.get('RETURND') == 'old' else 4
    out = head + [(f'{f}{n} key WAKEUP', 'key', 'WAKEUP'), (f'{f}{n + 1} sleep 2', 'sleep', 2),
                  (f'{f}{n + 2} sh wm dismiss-keyguard', 'adb', 'shell', 'wm', 'dismiss-keyguard'),
                  (f'{f}{n + 3} sleep 4', 'sleep', 4), *dialog_list(f'{f}{n + 4}', f'{f}{n + 5}')]
    if n == 4:
        out.append((f + '10 ifnot (fabAddNew|Merge.changes) 5 k2a-bg-reopen.flow', 'ifnot',
                    'rid:fabAddNew || text:Merge changes?', 5, reopen()))
    return out


def pending():
    """k2a-bg-pending.flow: the question that stands logged, BACK, HOME with 30 s watched, the
    program stopped, started again and unlocked."""
    p = 'k2a-bg-pending.flow:'
    return [(p + '3 dialog', 'dialog'), (p + '4 key BACK', 'key', 'BACK'), (p + '5 sleep 2', 'sleep', 2),
            *dialog_list(p + '6', p + '7'), (p + '8 key HOME', 'key', 'HOME'), watch(p + '9', 30, 'question-left'),
            hs(p + '10', 'notif.sh', 'question-left'), snap(p + '11', 'question-left'),
            (p + '12 sh am force-stop ${PKG}', 'adb', 'shell', 'am', 'force-stop', '${PKG}'),
            (p + '13 sleep 2', 'sleep', 2)] + reopen(p + '14') + [hs(p + '15', 'notif.sh', 'after-restart')]


def second():
    """k2a-bg-second.flow: Q1's password saved again, an append by keys to the value the merge
    left."""
    s = 'k2a-bg-second.flow:'
    return [(s + '3 tap ^Passwords$', 'tap', 'text:Passwords'), (s + '4 tap ^Q1$', 'tap', 'text:Q1'),
            (s + '5 waitfor entry_edit 20', 'waitfor', 'rid:entry_edit', 20), (s + '6 tap entry_edit', 'tap', 'rid:entry_edit'),
            (s + '7 waitfor entry_password 20', 'waitfor', 'rid:entry_password', 20),
            (s + '8 appendpw entry_password -phone', 'appendpw', 'rid:entry_password', '-phone'),
            (s + '9 tap menu_save', 'tap', 'rid:menu_save'), watch(s + '10', 30, 'second-save'),
            *dialog_list(s + '11', s + '12'), hs(s + '13', 'notif.sh', 'second-save'), snap(s + '14', 'second-save')]


def after(at):
    """k2a-bg-after.flow: the notifications and the device on return, a question that stands
    (pending), 20 s watched, the files kept, a second save where the group list shows."""
    a = 'k2a-bg-after.flow:'
    return [(at + ' include k2a-bg-after.flow',), hs(a + '3', 'notif.sh', 'on-return'), hs(a + '4', 'devstate.sh', 'on-return'),
            (a + '5 ifthen Merge.changes 5 k2a-bg-pending.flow', 'ifthen', 'text:Merge changes?', 5, pending()),
            watch(a + '6', 20, 'after-return'), snap(a + '7', 'after-return'),
            (a + '8 ifthen fabAddNew 8 k2a-bg-second.flow', 'ifthen', 'rid:fabAddNew', 8, second())]


def bg_run(ctx):
    """k2a-bg-<s>-run.flow (item 1, the states a to d, the merge setting off or on): open; the
    setting; SNEW-fixed put; the save with the server frozen; the state; nobody there; back; after."""
    s = re.search(r'k2a-bg-(\w)-run\.flow', ctx['FLOW']).group(1)
    r = f'k2a-bg-{s}-run.flow:'
    return sy_open(r + '4') + amc(r + '5', ctx) + [prefs(r + '6', 'before-run'), srv_put(r + '7')] + \
        save_frozen(r + '8') + state_flow(r + '9', s) + unattended(r + '10') + returns(r + '11', s, ctx) + after(r + '12')


def cancel_a(ctx):
    """k2a-cancel-sync-A.flow (item 2, preferences A): the server stopped, P2 saved to the cache,
    SNEW-fixed put, the server started, Synchronize database... answered Cancel, 15 s watched, then
    Synchronize database... answered as SANSWER has it, look."""
    c = 'k2a-cancel-sync-A.flow:'
    return sy_open(c + '4') + [hs(c + '5', 'server.sh', 'stop')] + sy_pw_p2(c + '6', ctx['ANSWER'], offline=True) + [
        srv_put(c + '7'), hs(c + '8', 'server.sh', 'start'), snap(c + '9', 'before-sync'),
        (c + '10 tap More.options', 'tap', 'desc:More options'),
        (c + '11 tap ^Synchronize.database', 'tap', 'textre:^Synchronize database.*'),
        (c + '12 ifthen Merge.changes 25 k2a-ans-cancelsync.flow', 'ifthen', 'text:Merge changes?', 25,
         answers('cancelsync')),
        watch(c + '13', 15, 'after-cancel'), hs(c + '14', 'notif.sh', 'after-cancel'), snap(c + '15', 'after-cancel')] + \
        sy_sync(c + '16', ctx['SANSWER']) + [srv_stat(c + '17', 'after-sync')] + sy_look(c + '18')


def cancel_b(ctx):
    """k2a-cancel-sync-B.flow (item 2, preferences B): SNEW-fixed put, P2 saved and the question of
    the background synchronization answered Cancel (ANSWER=cancelsync), 15 s watched, Synchronize
    database... answered as SANSWER has it, look."""
    c = 'k2a-cancel-sync-B.flow:'
    return sy_open(c + '4') + [srv_put(c + '5')] + sy_pw_p2(c + '6', ctx['ANSWER']) + [
        watch(c + '7', 15, 'after-cancel'), hs(c + '8', 'notif.sh', 'after-cancel'), snap(c + '9', 'after-cancel')] + \
        sy_sync(c + '10', ctx['SANSWER']) + [srv_stat(c + '11', 'after-sync')] + sy_look(c + '12')


def sy_edit(at, answer, offline=False):
    """k2a-ow-edit.flow or k2a-ow-edit-offline.flow over WebDAV: an entry ${ENTRY} added and saved,
    a question answered as `answer` has it (the offline form: 8 s of events and an OK if a message
    asks), 4 s, the group list listed."""
    flow = 'k2a-ow-edit-offline.flow' if offline else 'k2a-ow-edit.flow'
    e = flow + ':'
    out = [(f'{at} include {flow}',), (e + '3 tap fabAddNew', 'tap', 'rid:fabAddNew'),
           (e + '4 tap fabAddNewEntry', 'tap', 'text:Add entry'), (e + '5 maybe ^No$ 4', 'maybe', 'text:No', 4),
           (e + '6 waitfor entry_title 20', 'waitfor', 'rid:entry_title', 20), (e + '7 tap entry_title',),
           (e + '8 text ${ENTRY}', 'type', 'rid:entry_title', '${ENTRY}'), (e + '9 tap menu_save', 'tap', 'rid:menu_save')]
    if offline:
        out += [events(e + '10', 8, 'save-new'), (e + '11 maybe ^OK$ 3', 'maybe', 'text:OK', 3)]
        n = 12
    else:
        out.append((e + f'10 ifthen Merge.changes 25 k2a-ans-{answer}.flow', 'ifthen', 'text:Merge changes?', 25,
                    answers(answer)))
        n = 11
    return out + [(f'{e}{n} sleep 3', 'sleep', 3), (f'{e}{n + 1} dialog', 'dialog'),
                  (f'{e}{n + 2} waitfor fabAddNew 60', 'waitfor', 'rid:fabAddNew', 60), (f'{e}{n + 3} sleep 4', 'sleep', 4),
                  (f'{e}{n + 4} list', 'list')]


def adv(ctx):
    """k2a-adv-run.flow (item 3, six alternating turns): open; the setting; the desktop's step a;
    P2 saved, 20 s watched; the desktop's step b; the server stopped; Q1, Q2, Q3 saved; the desktop's
    step c on the server's disk; phone-new added; the phone's copy and the server's kept; the server
    started, 60 s watched; Synchronize database...; 15 s watched; look."""
    a = 'k2a-adv-run.flow:'
    return sy_open(a + '13') + [(a + '14 include k2a-setting.flow',)] + bg_setting(setting_name(ctx)) + [
        prefs(a + '15', 'before-run'), hs(a + '16', 'deskstep.sh', RUNDIR, '${SNAME}', 'a'), snap(a + '17', 'turn-1')] + \
        sy_pw_p2(a + '18', ctx['ANSWER']) + [
        watch(a + '19', 20, 'turn-2'), hs(a + '20', 'notif.sh', 'turn-2'), snap(a + '21', 'turn-2'),
        hs(a + '22', 'deskstep.sh', RUNDIR, '${SNAME}', 'b'), snap(a + '23', 'turn-3'), hs(a + '24', 'server.sh', 'stop')] + \
        sy_pw_p2(a + '25', ctx['ANSWER'], True, 'Q1') + sy_pw_p2(a + '26', ctx['ANSWER'], True, 'Q2') + \
        sy_pw_p2(a + '27', ctx['ANSWER'], True, 'Q3') + [
        hs(a + '28', 'notif.sh', 'turn-4'), snap(a + '29', 'turn-4'), hs(a + '30', 'deskstep.sh', RUNDIR, '${SNAME}', 'c'),
        snap(a + '31', 'turn-5')] + sy_edit(a + '32', ctx['ANSWER'], offline=True) + [
        hs(a + '33', 'notif.sh', 'turn-6'), hs(a + '34', 'pull-cache.sh', RUNDIR, 'phone-before-sync'),
        hs(a + '35', 'keep.sh', RUNDIR, '${SNAME}', 'SNEW.kdbx'), hs(a + '36', 'server.sh', 'start'),
        watch(a + '37', 60, 'server-back')] + sy_sync(a + '38', ctx['SANSWER']) + [watch(a + '39', 15, 'after-sync')] + \
        sy_look(a + '40')


def sy_offline(at):
    """k2a-sy-offline.flow: More options listed, "Work on internal cache only" checked and pressed,
    8 s of events."""
    f = 'k2a-sy-offline.flow:'
    return [(at + ' include k2a-sy-offline.flow',), (f + '3 tap More.options', 'tap', 'desc:More options'),
            (f + '4 sleep 2', 'sleep', 2), (f + '5 list', 'list'),
            (f + '6 checkstate ^Work.on.internal.cache.only$', 'checkstate', 'Work on internal cache only'),
            (f + '7 tap ^Work.on.internal.cache.only$', 'tap', 'text:Work on internal cache only'),
            events(f + '8', 8, 'offline-toggle'), (f + '9 dialog', 'dialog')]


def sy_online(at, answer):
    """k2a-sy-online.flow as cases 4 and the SFTP case 4 ran it: More options listed, "Synchronize
    cache copy with source", a question answered as `answer` has it, 15 s of events."""
    n = 'k2a-sy-online.flow:'
    return [(at + ' include k2a-sy-online.flow',), (n + '5 tap More.options', 'tap', 'desc:More options'),
            (n + '6 sleep 2', 'sleep', 2), (n + '7 list', 'list'),
            (n + '8 tap ^Synchronize.cache.copy.with.source$', 'tap', 'text:Synchronize cache copy with source'),
            (n + f'9 ifthen Merge.changes 25 k2a-ans-{answer}.flow', 'ifthen', 'text:Merge changes?', 25, answers(answer)),
            events(n + '10', 15, 'after-synchronize-cache-copy'), *dialog_list(n + '11', n + '12')]


def both_changed(f, opening, ctx, mksnew):
    """Case 4's body after the opening, k2a-sy-s4.flow's and k2a-sftp-s4.flow's alike (lines 7 to
    19): cache only; P2, Q1, Q2, Q3 and phone-new saved to the cache; the run's own SNEW made from SOLD
    and the phone's cached copy by the desktop's probe and put on the server (mksnew.sh); Synchronize
    cache copy with source and Synchronize database..., each answered as SANSWER has it; look."""
    ans, sans = ctx['ANSWER'], ctx['SANSWER']
    return opening + sy_offline(f + '7') + sy_pw_p2(f + '8', ans) + sy_pw_p2(f + '9', ans, alias='Q1') + \
        sy_pw_p2(f + '10', ans, alias='Q2') + sy_pw_p2(f + '11', ans, alias='Q3') + sy_edit(f + '12', ans) + [
        hs(f + '13', 'mksnew.sh', RUNDIR, '${SNAME}', real=mksnew)] + sy_online(f + '14', sans) + [
        srv_stat(f + '15', 'after-sync-cache-copy'), hs(f + '16', 'pull-cache.sh', RUNDIR, 'cache-after-sync-cache-copy')] + \
        sy_sync(f + '17', sans) + [srv_stat(f + '18', 'after-sync')] + sy_look(f + '19')


def sy_s4(ctx):
    """k2a-sy-s4.flow (case 4, both changed, cache only; from preferences A, or B for sy-s4-b)."""
    return both_changed('k2a-sy-s4.flow:', sy_open('k2a-sy-s4.flow:6'), ctx, 'mksnew.sh')


def sy_s4b(ctx):
    """k2a-sy-s4b.flow (case 4b): as case 4 with the server stopped in place of cache only."""
    b = 'k2a-sy-s4b.flow:'
    ans = ctx['ANSWER']
    return sy_open(b + '3') + [hs(b + '4', 'server.sh', 'stop')] + sy_pw_p2(b + '5', ans, True) + \
        sy_pw_p2(b + '6', ans, True, 'Q1') + sy_pw_p2(b + '7', ans, True, 'Q2') + sy_pw_p2(b + '8', ans, True, 'Q3') + \
        sy_edit(b + '9', ans, offline=True) + [hs(b + '10', 'mksnew.sh', RUNDIR, '${SNAME}'), hs(b + '11', 'server.sh', 'start')] + \
        sy_sync(b + '12', ctx['SANSWER']) + [srv_stat(b + '13', 'after-sync')] + sy_look(b + '14')


def sftp_open(at):
    """k2a-sftp-open.flow, included at `at`: the program started from the launcher and its change
    log answered, as the starting state leaves it never started, Open file..., SFTP (SSH File
    Transfer), the login dialog listed (host, port, user, password), OK, the two host key questions
    each answered Yes if it comes, the program's browser, the file, the password screen, Unlock.
    The port's prefilled text is pressed away by keys, as the measurement's runs pressed it, and
    the session's typing sets the field."""
    o = 'k2a-sftp-open.flow:'
    return [
        (at + ' include k2a-sftp-open.flow',),
        (o + '3' + MONKEY_LINE, *MONKEY),
        (o + '4 clear ^OK$ start_open_file 40', 'clear', 'text:OK', 'rid:start_open_file', 40),
        (o + '5 tap start_open_file', 'tap', 'rid:start_open_file'),
        (o + '6 tap ^SFTP..SSH.File.Transfer.$', 'tap', 'text:SFTP (SSH File Transfer)'),
        (o + '7 waitfor sftp_host 20', 'waitfor', 'rid:sftp_host', 20), (o + '8 list', 'list'),
        (o + '9 type sftp_host 10.0.2.2', 'type', 'rid:sftp_host', '10.0.2.2'),
        (o + '10 tap sftp_port', 'tap', 'rid:sftp_port'), (o + '11 key MOVE_END', 'key', 'MOVE_END'),
        (o + '12 key DEL', 'key', 'DEL'), (o + '13 key DEL', 'key', 'DEL'),
        (o + '14 text 2022', 'type', 'rid:sftp_port', '2022'),
        (o + '15 type sftp_user kpg', 'type', 'rid:sftp_user', 'kpg'),
        (o + '16 typepw sftp_password <the password>', 'typepw', 'rid:sftp_password', '${DAVPW}'),
        (o + '17 list', 'list'), (o + '18 dialog', 'dialog'), (o + '19 tap ^OK$', 'tap', 'text:OK'), (o + '20 sleep 6', 'sleep', 6),
        *dialog_list(o + '21', o + '22'), (o + '23 maybe ^Yes$ 5', 'maybe', 'text:Yes', 5), (o + '24 sleep 3', 'sleep', 3),
        (o + '25 dialog', 'dialog'), (o + '26 maybe ^Yes$ 5', 'maybe', 'text:Yes', 5), (o + '27 sleep 3', 'sleep', 3),
        *dialog_list(o + '28', o + '29'), (o + '30 tap ^${SNAME}$', 'tap', 'text:${SNAME}', 15), (o + '31 sleep 3', 'sleep', 3),
        (o + '32 dialog', 'dialog'), (o + '33 waitfor password_edit 40', 'waitfor', 'rid:password_edit', 40), PAUSE,
        (o + '34 list', 'list'), (o + '35 typepwck password_edit <the password>', 'typepw', 'rid:password_edit', '${PW}'),
        (o + '36 tap pass_ok', 'tap', 'rid:pass_ok'), (o + '37 waitfor fabAddNew 90', 'waitfor', 'rid:fabAddNew', 90),
        (o + '38 dialog', 'dialog')]


def sftp_hostkey(ctx):
    """k2a-sftp-open.flow as the background measurement's first run of each SFTP case made it, the
    runs it did not count (`1-not-counted`): the login as above, the first host key question
    answered by a single `maybe` and the second, "...known_hosts does not exist...", left standing,
    the screen logged and listed, and the press on the file failing where the question stands, as
    those runs failed. Included at the step label of the case's routine, FLOW on the batch line,
    that includes it."""
    o = 'k2a-sftp-open.flow:'
    login = sftp_open(f'{ctx["FLOW"]}:' + {'k2a-sftp-s2.flow': '3', 'k2a-sftp-s4.flow': '6'}[ctx['FLOW']])
    upto = next(i for i, s in enumerate(login) if s[0].startswith(o + '23 '))
    return login[:upto] + [
        (o + '23 maybe ^(Yes|OK|Accept|Trust|Connect)$ 3', 'maybe', 'textre:^(Yes|OK|Accept|Trust|Connect)$', 3),
        (o + '24 sleep 3', 'sleep', 3), *dialog_list(o + '25', o + '26'),
        (o + '27 tap ^${SNAME}$', 'tap', 'text:${SNAME}', 15)]


def sftp_s2(ctx):
    """k2a-sftp-s2.flow (SFTP, case 2, only the server changed): open; SNEW-fixed put; Synchronize
    database...; look."""
    s = 'k2a-sftp-s2.flow:'
    return sftp_open(s + '3') + [srv_put(s + '4'), srv_stat(s + '5', 'before-sync')] + sy_sync(s + '6', ctx['SANSWER']) + \
        [srv_stat(s + '7', 'after-sync')] + sy_look(s + '8')


def sftp_s4(ctx):
    """k2a-sftp-s4.flow (SFTP, case 4, both changed): as case 4 over SFTP, the background
    measurement's mksnew.sh (mksnew-bg.sh)."""
    return both_changed('k2a-sftp-s4.flow:', sftp_open('k2a-sftp-s4.flow:6'), ctx, 'mksnew-bg.sh')


# <case>: (kind, starting state, steps), as k2a_cases.CASES. The background measurement's runs with
# the setting off started from preferences B, those with it on from A (the setting then pressed),
# each from the program as the state's `sync` preparation leaves it (run.HOW).
CASES = {'bg-off': ('sy', 'b', bg_run), 'bg-on': ('sy', 'sa', bg_run),
         'cancel-a': ('sy', 'sa', cancel_a), 'cancel-b': ('sy', 'b', cancel_b), 'adv': ('sy', 'sa', adv),
         'sftp-s2': ('sftp', 'sa', sftp_s2), 'sftp-s4': ('sftp', 'sa', sftp_s4), 'sftp-hostkey': ('sftp', 'sa', sftp_hostkey),
         'sy-s4': ('sy', 'sa', sy_s4), 'sy-s4-b': ('sy', 'b', sy_s4), 'sy-s4b': ('sy', 'sa', sy_s4b),
         'sy-s5-b': ('sy', 'b', sy_s5)}
