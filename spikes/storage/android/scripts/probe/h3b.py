#!/usr/bin/env python3
# cspell:ignore appium textre appops kunzisoft dumpsys gmtime noauto meminfo confpassword
"""What the port of KeePassDroid's cases and of KeePassDX's overwrite, saves and chains rests on that
no record shows, measured once, and the emulator's ends in a load watched (RUN.md 18.11).

    python3 h3b.py [kpd] [noauto] [group] [loads]

As the WSL user, the emulator not yet running (KVM opened by the family's root-setup.sh first), the
first measurement's S-argon and the KeePassDX measurement's B41 staged into ~/kpg-emulator/files/bases/
and the scripts by stage.ps1. Starts kpg30 as run.py does, holds the three programs' pins by the first
measurement's verify-apks.sh, prepares the states the parts need, each saved as a snapshot, and
measures the parts named (all by default):

- kpd: KeePassDroid's state (`run.prep_kpd`: its notices, its picker), then from it a file opened as
  kpd-open.flow opens it and an entry added and saved as kpd-A.flow does, E1's password and its
  confirmation appended to as kpd-edit-e1.flow does, and G's menu: whether the session finds the
  bottom buttons' bounds (ADD ENTRY, SAVE, EDIT), which a dump gave as [0,0][0,0], whether a press on
  the element through the session reaches them, and how its fields take a typed text;
- noauto: KeePassDX's autosave turned off as kpdx-ow-noauto.flow turned it off, the stored preference
  written before KeePassDX's start (the program stopped after the load, written, started), and
  whether an entry added is then written;
- group: G's notes appended to at the end of the whole text (ctrl and MOVE_END) and at the end of the
  line (MOVE_END alone, k.py's), and G's tags appended to, each read back from the dialog;
- loads: the snapshot loads of three states in turn and of one state over and over, each followed
  by its program started and a screen drawn, with WSL's memory before each, the emulator's ends
  and hangs counted and the emulator started again after each.

Prints what it measured, writes each part's step log under ~/kpg-emulator/out/probe-h3b/, and stops
everything it started. Its runs, under scripts\\probe\\recorded\\ with the parts' logs in `h3b-logs\\`:
`h3b-1.txt`, every part, KeePassDroid's open stopped at a picker that showed no file, the state as it
stood then; and `h3b-2.txt`, `kpd` alone, from the state `run.prep_kpd` makes since.
"""
import os
import subprocess
import sys
import time

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.dirname(HERE))
import kpdx_cases as K
import run as R
import steps
import wd

OUT = R.W + '/out/probe-h3b'
SNAPS = {'kpd': 'kpg-h3b-kpd', 'dx': 'kpg-h3b-dx', 'a': 'kpg-h3b-a'}
R.SNAPS.update(SNAPS)
MORE2 = 'ui:new UiSelector().description("More options").instance(1)'
OPEN = 'ui:new UiSelector().resourceIdMatches(".*:id/open").text("OPEN")'
T0 = time.monotonic()


def say(m):
    print(f'[{time.monotonic() - T0:7.1f}] {m}', flush=True)


def mem():
    """WSL's memory as /proc/meminfo has it, in MB."""
    with open('/proc/meminfo') as f:
        v = {x.split(':')[0]: int(x.split()[1]) // 1024 for x in f}
    return f"total {v['MemTotal']} free {v['MemFree']} available {v['MemAvailable']} cached {v['Cached']} " \
           f"swap used {v['SwapTotal'] - v['SwapFree']}"


def load(state, st, session):
    """A state's snapshot loaded as run.py loads it; the time, or the emulator's end or hang."""
    for p in (R.PKG, R.DX, R.KPD):
        R.adb('shell', 'am', 'force-stop', p)
    time.sleep(0.5)
    t0 = time.monotonic()
    r = R.adb('emu', 'avd', 'snapshot', 'load', SNAPS[state]).strip()
    t1 = time.monotonic()
    try:
        R.wait_adb(st['proc'])
        what = f'console {t1 - t0:.1f} s, adb {time.monotonic() - t1:.1f} s ({r})'
    except RuntimeError as e:
        what = f'FAILED: {e} (console {t1 - t0:.1f} s: {r})'
        R.restart(st, say, 'ended or hung in a load of the probe')
        session = None
    R.adb('shell', 'date -u ' + time.strftime('%m%d%H%M%Y.%S', time.gmtime()))
    if session is None or not R.alive(session):
        session = R.new_session(R.AGAIN)
    return session, what


def part(session, name, seq, ctx=None):
    """A sequence of steps into a step log of its own, its lines printed after; whether it ended."""
    path = f'{OUT}/{name}.log'
    with open(path, 'w', encoding='utf-8') as f:
        def out(m):
            f.write(m + '\n')
            f.flush()
        try:
            steps.Runner(session, R.adb, out, kpy=True).run(seq, ctx if ctx is not None else {})
            ok = True
        except (steps.Failed, wd.WebDriverError) as e:
            out(f'FAILED: {e}')
            ok = False
    with open(path, encoding='utf-8') as f:
        for ln in f:
            say('    ' + ln.rstrip()[:200])
    return ok


def bounds(session, spec):
    """An element's rect through the session and the bounds its page source gives it."""
    el = session.wait(spec, 5)
    if el is None:
        return 'not found'
    r = session.rect(el)
    try:
        b = session.s('GET', f'/element/{el}/attribute/bounds')
    except wd.WebDriverError as e:
        b = f'({e})'
    return f'rect {r}, bounds {b}'


def press(session, spec):
    """The element pressed through the session (its click), and what the driver answered."""
    el = session.wait(spec, 5)
    try:
        session.click(el)
        say(f'  {spec} clicked through the session')
    except wd.WebDriverError as e:
        say(f'  {spec}: the click refused: {e}')
    time.sleep(3)


def kpd(session, st):
    say('== KeePassDroid: the state')
    R.prep(session, say, 'kpd')
    say('  saved: ' + R.adb('emu', 'avd', 'snapshot', 'save', SNAPS['kpd']).strip())
    session, what = load('kpd', st, session)
    say('  loaded: ' + what)
    dev = '/sdcard/Download/kpd-h3b.kdbx'
    R.adb('push', R.W + '/files/bases/S-argon.kdbx', dev)
    say('== KeePassDroid: the open, as kpd-open.flow')
    part(session, 'kpd-open', [
        ('raw', 'shell', f'monkey -p {R.KPD} -c android.intent.category.LAUNCHER 1'),
        ('clear', 'textre:^(OK|Accept|Allow)$', OPEN, 40),
        ('tapuntil', OPEN, 'desc:Show roots', 40),
        ('pick', 'kpd-h3b.kdbx'),
        ('waitfor', 'rid:pass_ok', 40),
        ('typepw', 'rid:password', R.PW),
        ('tapuntil', 'rid:pass_ok', 'rid:add_entry', 60),
        ('list',),
    ])
    for b in ('add_entry', 'add_group'):
        say(f'  {b}: {bounds(session, "rid:" + b)}')
    say('== ADD ENTRY pressed through the session, the element')
    press(session, 'rid:add_entry')
    took = session.wait('rid:entry_save', 5) is not None
    say(f'  the editor came: {took}')
    if not took:
        say('== ADD ENTRY tapped at 415, 2141, as kpd-A.flow')
        part(session, 'kpd-add-xy', [('tapxy', 415, 2141), ('waitfor', 'rid:entry_save', 30)])
    say(f'  entry_save: {bounds(session, "rid:entry_save")}')
    part(session, 'kpd-add', [
        ('list',),
        ('type', 'rid:entry_title', 'droid-added'),
        ('mark', dev),
        ('tapor', 'rid:entry_save', 140, 2141),
        ('waitfor', 'ui:new UiSelector().resourceIdMatches(".*:id/entry_text").text("droid-added")', 40),
        ('waitchange', dev, 30),
        ('list',),
    ])
    say('== E1 edited: EDIT, the password and its confirmation appended to by keys, as kpd-edit-e1.flow')
    part(session, 'kpd-edit', [
        ('tap', 'text:G'),
        ('tap', 'text:E1'),
        ('waitfor', 'rid:entry_edit', 30),
    ])
    say(f'  entry_edit: {bounds(session, "rid:entry_edit")}')
    press(session, 'rid:entry_edit')
    took = session.wait('rid:entry_confpassword', 5) is not None
    say(f'  EDIT pressed through the session, the element: the editor came: {took}')
    seq = [] if took else [('tapxy', 140, 2141)]
    part(session, 'kpd-edit-2', seq + [
        ('waitfor', 'rid:entry_confpassword', 30),
        ('list',),
        ('appendpw', 'rid:entry_password', '-phone'),
        ('appendpw', 'rid:entry_confpassword', '-phone'),
        ('mark', dev),
        ('tapor', 'rid:entry_save', 140, 2141),
        ('waitfor', 'rid:entry_edit', 60),
        ('waitchange', dev, 30),
        ('list',),
    ])
    say('== G long-pressed: its menu; the menu key')
    part(session, 'kpd-menus', [
        ('key', 'BACK'), ('waitfor', 'text:Recycle Bin', 20),
        ('longpress', 'text:G'), ('sleep', 2), ('list',), ('key', 'BACK'), ('sleep', 1),
        ('key', 'MENU'), ('sleep', 2), ('list',), ('key', 'BACK'),
    ])
    return session


def dx_open(dev):
    return [
        ('raw', 'shell', f'monkey -p {R.DX} -c android.intent.category.LAUNCHER 1'),
        ('waitfor', 'rid:open_database_button', 30),
        ('tapuntil', 'rid:open_database_button', 'desc:Show roots', 40),
        ('pick', os.path.basename(dev)),
        ('waitfor', 'rid:password_text_view', 40),
        ('typepw', 'rid:password_text_view', R.PW),
        ('tapuntil', 'rid:activity_password_open_button', 'rid:add_button', 60),
    ]


def noauto(session, st):
    say('== KeePassDX: autosave off, written with the program stopped, before its start')
    session, what = load('dx', st, session)
    say('  loaded: ' + what)
    dev = '/sdcard/Download/kpdx-h3b.kdbx'
    R.adb('push', R.W + '/files/bases/B41.kdbx', dev)
    part(session, 'dx-noauto', [
        ('raw', 'shell', 'pidof ' + R.DX),
        ('raw', 'shell', 'am force-stop ' + R.DX),
        ('raw', 'shell', 'pidof ' + R.DX),
        ('host', 'sh', R.KPDX + '/kpdx-prefs.sh', 'autosave-off'),
    ] + dx_open(dev) + [
        ('host', 'sh', R.KPDX + '/kpdx-prefs.sh', 'show', 'after-open'),
        ('mark', dev),
        ('tapuntil', 'rid:add_button', 'rid:fab_add_entry', 20),
        ('tapuntil', 'rid:fab_add_entry', 'rid:entry_edit_validate', 30),
        ('append', K.field('Title'), 'phone-ow', 'phone-ow'),
        ('tapuntil', 'rid:entry_edit_validate', 'rid:add_button', 30),
        ('waitchange', dev, 15),
        ('list',),
    ])
    return session


def group(session, st):
    say('== KeePassDX: G\'s notes and tags appended to')
    session, what = load('dx', st, session)
    say('  loaded: ' + what)
    dev = '/sdcard/Download/kpdx-h3b.kdbx'
    R.adb('push', R.W + '/files/bases/B41.kdbx', dev)
    edit_g = [('longpressuntil', K.node('G'), 'rid:menu_move', 60, 2000, 600),
              ('tapuntil', MORE2, 'text:Edit', 30), ('tap', 'text:Edit'), ('waitfor', 'rid:group_edit_name', 20)]
    notes = '{"kpg.rules":{"reader":".R...L..","writer":"CRU..L.."}}'
    part(session, 'dx-notes-end', dx_open(dev) + [('waitfor', K.node('G'), 20), ('sleep', 2)] + edit_g + [
        ('list',),
        ('append', 'rid:group_edit_note', '-n', notes + '-n', 'end'),
        ('mark', dev), ('tap', 'text:OK'), ('waitchange', dev, 45),
    ] + edit_g + [('list',), ('key', 'BACK'), ('sleep', 2), ('key', 'BACK')])
    session, what = load('dx', st, session)
    R.adb('push', R.W + '/files/bases/B41.kdbx', dev)
    part(session, 'dx-notes-line', dx_open(dev) + [('waitfor', K.node('G'), 20), ('sleep', 2)] + edit_g + [
        ('append', 'rid:group_edit_note', '-n', notes + '-n'),
    ])
    session, what = load('dx', st, session)
    R.adb('push', R.W + '/files/bases/B41.kdbx', dev)
    part(session, 'dx-tags', dx_open(dev) + [('waitfor', K.node('G'), 20), ('sleep', 2)] + edit_g + [
        ('sleep', 2), ('list',),
        ('append', 'rid:group_tags_completion_view', 'added,', None),
        ('list',),
        ('mark', dev), ('tap', 'text:OK'), ('waitchange', dev, 45),
    ] + edit_g + [('sleep', 2), ('list',)])
    return session


def loads(session, st):
    say('== the loads: three states in turn, then one state over and over')
    activity = {'kpd': [('raw', 'shell', f'monkey -p {R.KPD} -c android.intent.category.LAUNCHER 1'),
                        ('waitfor', OPEN, 20), ('tap', OPEN), ('waitfor', 'desc:Show roots', 20), ('key', 'BACK')],
                'dx': [('raw', 'shell', f'monkey -p {R.DX} -c android.intent.category.LAUNCHER 1'),
                       ('tapuntil', 'rid:open_database_button', 'desc:Show roots', 40), ('key', 'BACK')],
                'a': [('raw', 'shell', f'monkey -p {R.PKG} -c android.intent.category.LAUNCHER 1'),
                      ('tap', 'rid:start_open_file', 20), ('tap', 'text:System file picker'),
                      ('waitfor', 'desc:Show roots', 30), ('key', 'BACK')]}
    ended = {'turn': 0, 'same': 0}
    order = [('turn', s) for _ in range(10) for s in ('kpd', 'dx', 'a')] + [('same', 'a')] * 30
    for i, (kind, s) in enumerate(order):
        before = mem()
        session, what = load(s, st, session)
        if what.startswith('FAILED'):
            ended[kind] += 1
        say(f'  load {i + 1} {kind} {s}: {what}; WSL before it: {before}')
        try:
            steps.Runner(session, R.adb, lambda m: None).run(activity[s], {})
        except (steps.Failed, wd.WebDriverError) as e:
            say(f'    the screen after it: {e}')
    say(f'  ended or hung: {ended["turn"]} of 30 loads in turn, {ended["same"]} of 30 of one state')
    return session


def main(parts):
    os.makedirs(OUT, exist_ok=True)
    st = {'stamp': 'h3b', 'starts': 0, 'session': None}
    R.emulator(st)
    appium = session = None
    try:
        say(R.sh(R.K + '/wait-boot.sh', '600'))
        say('== the pins')
        R.programs_in_place({'k2a', 'kpdx', 'kpd'})
        appium = R.appium_up()
        session = R.new_session(R.CAPS)
        if 'kpd' in parts or 'loads' in parts:
            session = kpd(session, st)
        if {'noauto', 'group', 'loads'} & set(parts):
            R.prep(session, say, 'dx')
            say('  dx saved: ' + R.adb('emu', 'avd', 'snapshot', 'save', SNAPS['dx']).strip())
        if 'noauto' in parts:
            session = noauto(session, st)
        if 'group' in parts:
            session = group(session, st)
        if 'loads' in parts:
            session, _ = load('a', st, session)
            R.prep(session, say, 'a')
            say('  a saved: ' + R.adb('emu', 'avd', 'snapshot', 'save', SNAPS['a']).strip())
            session = loads(session, st)
    except (wd.WebDriverError, steps.Failed, OSError, RuntimeError, subprocess.TimeoutExpired) as e:
        say(f'FAILED {e}')
    finally:
        try:
            for s in SNAPS.values():
                R.adb('emu', 'avd', 'snapshot', 'delete', s)
            if session is not None:
                session.quit()
            for p in R.DRIVER_PACKAGES:
                R.adb('uninstall', p)
        finally:
            if appium is not None:
                appium.terminate()
            R.adb('emu', 'kill')
            try:
                st['proc'].wait(60)
            except subprocess.TimeoutExpired:
                st['proc'].kill()
            R.adb('kill-server')
            say(f'stopped; the emulator was started {st["starts"]} times')


if __name__ == '__main__':
    main(sys.argv[1:] or ['kpd', 'noauto', 'group', 'loads'])
