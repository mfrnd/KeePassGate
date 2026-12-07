#!/usr/bin/env python3
# cspell:ignore appium textre appops kunzisoft gmtime dumpsys dumm
"""What the port of the KeePassDX measurements' cases rests on that no record shows, measured once
(RUN.md 18.10).

    python3 h3.py [states] [edit] [type] [once] [watch]

As the WSL user, the emulator not yet running (KVM opened by the family's root-setup.sh first), the
first measurement's S-argon staged into ~/kpg-emulator/files/bases/ and the KeePassDX measurement's
scripts into ~/kpg-emulator/scripts/kpdx/ (stage.ps1). Starts kpg30 as run.py does, holds the pins, and
with `states` prepares and loads every state, else `dx` alone; then opens a file from `dx` and
measures the parts named (states, edit and watch by default):

- the pins: both programs' APKs held to their hashes and signers by the KeePassDX measurement's
  verify-apks.sh, and each installed APK held to its pin (run.programs_in_place);
- the states: Keepass2Android's `none` and KeePassDX's `dx` and `dx-b` prepared in turn
  on the one device and each saved, where the system file picker opened for each program, and
  whether all-files access survives KeePassDX's data being cleared (`dx-b` sets nothing);
- both programs on one device: each state's snapshot loaded in turn, and the program in front;
- KeePassDX's open, from `dx`: "Open existing vault" pressed until the picker shows, the file
  pressed in the picker (does a press open it, where k.py walked the list by keys), the password,
  Unlock pressed until the group view shows; each press counted, since KeePassDX was seen to take
  no notice of a press while a screen opens;
- edit: G opened, E1 selected by a hold at x=600, the selection's second "More options", Edit, the
  user verification, the editor listed, `-phone` appended to its password field by keys as k.py
  did, the focus checked first, Validate, the write; G renamed in its dialog the same way; the
  navigation drawer opened;
- type: the same editor, its password field typed whole by the session instead;
- once: Unlock pressed once, and whether the group view then comes;
- watch: `waitchange` on a file nothing writes, with a bound past its seconds.

Prints what it measured, writes each part's step log under ~/kpg-emulator/out/probe-h3/, and stops
everything it started. Its runs: `h3-1.txt` (states, the password typed whole, watch), `h3-2.txt`
(edit) and `h3-3.txt` (once), under scripts\\probe\\recorded\\ with the parts' logs in `h3-logs\\`.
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

OUT = R.W + '/out/probe-h3'
SNAPS = {'none': 'kpg-h3-none', 'dx': 'kpg-h3-dx', 'dx-b': 'kpg-h3-dx-b'}
# KeePassDX's data cleared and all-files access left as clearing leaves it, as run-B.sh started
# its runs: a state of the probe's own, to measure whether it differs from `dx`.
R.STATES['dx-b'] = (None, False)
R.PROGRAM['dx-b'] = 'kpdx'
NAME = 'kpdx-h3'
DEV = f'/sdcard/Download/{NAME}.kdbx'
MORE2 = 'ui:new UiSelector().description("More options").instance(1)'


def say(m):
    print(m, flush=True)


def load(state, session):
    R.adb('shell', 'am', 'force-stop', R.PKG)
    R.adb('shell', 'am', 'force-stop', R.DX)
    time.sleep(0.5)
    say('  load ' + state + ': ' + R.adb('emu', 'avd', 'snapshot', 'load', SNAPS[state]).strip())
    R.wait_adb()
    R.adb('shell', 'date -u ' + time.strftime('%m%d%H%M%Y.%S', time.gmtime()))
    if not R.alive(session):
        session = R.new_session(R.AGAIN)
    return session


def front(session):
    focus = ' '.join(R.adb('shell', 'dumpsys window | grep mCurrentFocus').split())
    return focus[:160]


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
            if not ln.startswith('  ') or 'tapped' in ln or 'press' in ln:
                say('    ' + ln.rstrip()[:200])
    return ok


def main(parts):
    os.makedirs(OUT, exist_ok=True)
    state = {'stamp': 'h3', 'starts': 0}
    with open(R.W + '/out/emu-h3.log', 'w') as log:
        emu = subprocess.Popen([R.SDK + '/emulator/emulator'] + R.EMULATOR, stdout=log, stderr=subprocess.STDOUT,
                               env=dict(os.environ, ANDROID_SNAPSHOT_COMPRESS='0'))
    state.update(proc=emu)
    appium = session = None
    try:
        say(R.sh(R.K + '/wait-boot.sh', '600'))
        say('== the pins')
        R.programs_in_place({'k2a', 'kpdx'})
        appium = R.appium_up()
        session = R.new_session(R.CAPS)
        if 'states' in parts:
            say('== the states, in turn, each saved')
            for s in ('none', 'dx', 'dx-b'):
                R.prep(session, say, s)
                say(f'  {s} prepared; saved: ' + R.adb('emu', 'avd', 'snapshot', 'save', SNAPS[s]).strip())
            say('== both programs on one device: each state loaded, and what is in front')
            for s in ('none', 'dx', 'dx-b', 'none'):
                session = load(s, session)
                k2a = session.wait('rid:start_open_file', 10) is not None
                dx = session.wait('rid:open_database_button', 3) is not None
                say(f'  {s}: Keepass2Android start screen {k2a}, KeePassDX start screen {dx}; {front(session)}')
                say('  installed: ' + ' '.join(R.adb('shell', 'pm list packages | grep -E "kunzisoft|keepass2android"').split()))
                say('  all-files access: ' + ' '.join(R.adb('shell', 'appops', 'get', R.DX, 'MANAGE_EXTERNAL_STORAGE').split()))
        else:
            R.prep(session, say, 'dx')
            say('  dx prepared; saved: ' + R.adb('emu', 'avd', 'snapshot', 'save', SNAPS['dx']).strip())
        say('== the start screen of dx, listed')
        session = load('dx', session)
        part(session, 'dx-start', [('list',)])
        say('== KeePassDX, from dx: the open, the presses each screen took')
        R.adb('push', R.W + '/files/bases/S-argon.kdbx', DEV)
        ok = part(session, 'dx-open', [
            ('raw', 'shell', f'monkey -p {R.DX} -c android.intent.category.LAUNCHER 1'),
            ('waitfor', 'rid:open_database_button', 30),
            ('tapuntil', 'rid:open_database_button', 'desc:Show roots', 40),
            ('list',),
            ('pick', NAME + '.kdbx'),
            ('waitfor', 'rid:password_text_view', 40),
            ('typepw', 'rid:password_text_view', R.PW),
            ('tapuntil', 'rid:activity_password_open_button', 'rid:add_button', 60),
            ('list',),
        ])
        edit = [
            ('tapuntil', K.node('G'), K.node('Y3'), 40),
            ('sleep', 3),
            ('longpressuntil', K.node('E1'), 'rid:menu_move', 60, 2000, 600),
            ('list',),
            ('tapuntil', MORE2, 'text:Edit', 30),
            ('tap', 'text:Edit'),
            ('ifthen', 'rid:setup_check_password_edit_text', 8, [
                ('type', 'rid:setup_check_password_edit_text', 'dumm'),
                ('tapuntil', 'text:Check', 'rid:entry_edit_validate', 30)]),
            ('waitfor', 'rid:entry_edit_validate', 20),
            ('list',),
        ]
        if 'once' in parts:
            say('== each screen pressed once, and how long its next screen then took')
            session = load('dx', session)
            R.adb('push', R.W + '/files/bases/S-argon.kdbx', DEV)
            part(session, 'dx-once', [
                ('tapuntil', 'rid:open_database_button', 'desc:Show roots', 40),
                ('pick', NAME + '.kdbx'),
                ('waitfor', 'rid:password_text_view', 40),
                ('typepw', 'rid:password_text_view', R.PW),
                ('tap', 'rid:activity_password_open_button'),
                ('waitfor', 'rid:add_button', 90),
                ('tap', K.node('G')),
                ('waitfor', K.node('Y3'), 30),
                ('sleep', 3),
                ('raw', 'shell', 'input swipe 600 856 600 856 2000'),
                ('waitfor', 'rid:menu_move', 60),
            ])
        if ok and 'type' in parts:
            say('== the password field typed whole by the session')
            part(session, 'dx-edit-type', edit + [('type', 'text:pw-e1-not-real', 'pw-e1-not-real-phone'), ('list',)])
        elif ok and 'edit' in parts:
            say('== the password field appended to by keys, as k.py did, the focus checked first')
            part(session, 'dx-edit', edit + [
                ('append', K.field('pw-e1-not-real'), '-phone', 'pw-e1-not-real-phone'),
                ('list',),
                ('mark', DEV),
                ('tapuntil', 'rid:entry_edit_validate', 'rid:add_button', 30),
                ('waitchange', DEV, 45),
                ('list',),
                ('raw', 'shell', 'sha256sum ' + DEV),
            ])
            say('== G renamed in its dialog, the name appended to by keys')
            part(session, 'dx-rename', [
                ('key', 'BACK'),
                ('waitfor', K.node('Recycle Bin'), 20),
                ('longpressuntil', K.node('G'), 'rid:menu_move', 60, 2000, 600),
                ('tapuntil', MORE2, 'text:Edit', 30),
                ('tap', 'text:Edit'),
                ('waitfor', 'rid:group_edit_name', 20),
                ('list',),
                ('append', 'rid:group_edit_name', '-phone', 'G-phone'),
                ('mark', DEV),
                ('tap', 'text:OK'),
                ('waitfor', K.node('G-phone'), 30),
                ('waitchange', DEV, 45),
            ])
            say('== the navigation drawer')
            part(session, 'dx-drawer', [('drawer', 'rid:menu_merge_from'), ('list',), ('key', 'BACK')])
        if 'watch' in parts:
            say('== the bounded watch, on a file nothing writes')
            part(session, 'watch', [('mark', DEV), ('waitchange', DEV, 5, 20)])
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
                emu.wait(60)
            except subprocess.TimeoutExpired:
                emu.kill()
            R.adb('kill-server')
            say('stopped')


if __name__ == '__main__':
    main(sys.argv[1:] or ['states', 'edit', 'watch'])
