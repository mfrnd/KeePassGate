#!/usr/bin/env python3
# cspell:ignore appium textre
"""What the port of sections 5 and 11 rests on that no record shows, measured once (RUN.md 18.8).

    python3 h1.py

As the WSL user, the emulator not yet running (KVM opened by the family's root-setup.sh first), the
overwrite bases staged into ~/kpg-emulator/files/bases/ (stage.ps1 -Bases <work\\base>). Starts kpg30
as run.py does, makes an Appium session, and measures:

1. the two starting states: what Keepass2Android has stored after `run.prep` with nothing set
   (state `none`, the legacy runs' own) and with preferences A (state `a`, section 17's);
2. the listing: the storage list, the group view and its menu, each read three ways: through the
   session with every window searched (as the finds read it), through the session with the window
   in front only (the `list` step), and by `uiautomator dump` as k.py read it (the session's server
   stopped for it and a new session made after); each written as a step log under
   ~/kpg-emulator/out/probe-h1/ in the form of a `list` step, to be held to one another and to the
   overwrite measurement's explorations (`logs\\explore\\k2a-storages.log`, `k2a-menu.log`) by
   `compare_screens.py`;
3. the long press: G held for 1.2 s, as k.py held it, and for 2.5 s, with touch and hold at the
   starting state's 1.5 s: which opens G and which selects it (its Edit shows);
4. HOME and the launcher: whether the session still finds the program's screen after the program
   went to the background and came back, as the overwrite measurement's case 2g has it;
5. run-ow.sh's put in place and replace.sh's three modes, through the staged scripts: the `given`
   line and each `replace:` pair, with the time each mode gives, as `checks\\overwrite.py` reads
   them.

Prints what it measured and stops everything it started.
"""
import os
import re
import subprocess
import sys
import time
from datetime import UTC, datetime

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.dirname(HERE))
import run as R
import steps
import wd

OUT = R.W + '/out/probe-h1'
FILE = '/sdcard/Download/k2a-h1.kdbx'
OPEN = [('tap', 'rid:start_open_file'), ('tap', 'text:System file picker'), ('tap', 'text:k2a-h1.kdbx', 30),
        ('typepw', 'rid:password_edit', R.PW), ('tap', 'rid:pass_ok'), ('waitfor', 'rid:fabAddNew', 120)]


def say(m):
    print(m, flush=True)


def dumped(session, name):
    """The screen as `uiautomator dump` gives it and k.py's list printed it, into a step log of its
    own: the session's server stopped first, since the device serves one UiAutomation connection,
    and a new session made after. Returns the new session and the count of nodes."""
    import xml.etree.ElementTree as ET
    session.quit()
    for p in ('io.appium.uiautomator2.server', 'io.appium.uiautomator2.server.test'):
        R.adb('shell', 'am', 'force-stop', p)
    time.sleep(1)
    out = R.adb('exec-out', 'uiautomator', 'dump', '/dev/tty')
    i, j = out.find('<?xml'), out.rfind('</hierarchy>')
    lines = [f'[{steps.now()}] list']
    for n in ET.fromstring(out[i:j + len('</hierarchy>')]).iter('node'):
        t, d, r = n.get('text', ''), n.get('content-desc', ''), n.get('resource-id', '')
        if not (t or d or r):
            continue
        flags = ''.join(c for c, k in (('c', 'clickable'), ('k', 'checked'), ('f', 'focused'), ('x', 'checkable'))
                        if n.get(k) == 'true') + ('D' if n.get('enabled') == 'false' else '')
        lines.append(f'  {n.get("class", "").rsplit(".", 1)[-1]:<14} {flags:<4} {steps.center(n.get("bounds"))!s:<12} '
                     f'id={r.rsplit("/", 1)[-1]!s:<28} text={t!r} desc={d!r}')
    with open(f'{OUT}/{name}.log', 'w', encoding='utf-8') as f:
        f.write('\n'.join(lines) + '\n')
    return R.new_session(R.AGAIN), len(lines) - 1


def listing(session, name, front):
    """A screen listed into a step log of its own under a `list` step, with the window in front
    only (the step itself) or every window (the failure's listing); returns the count of nodes."""
    lines = []
    r = steps.Runner(session, R.adb, lines.append)
    if front:
        r.run([('list',)], {})
    else:
        lines.append(f'[{steps.now()}] list')
        r.screen()
    with open(f'{OUT}/{name}.log', 'w', encoding='utf-8') as f:
        f.write('\n'.join(lines) + '\n')
    return sum(' id=' in ln for ln in lines)


def main():
    os.makedirs(OUT, exist_ok=True)
    with open(R.W + '/out/emu-h1.log', 'w') as log:
        emu = subprocess.Popen([R.SDK + '/emulator/emulator'] + R.EMULATOR, stdout=log, stderr=subprocess.STDOUT,
                               env=dict(os.environ, ANDROID_SNAPSHOT_COMPRESS='0'))
    appium = session = None
    try:
        say(R.sh(R.K + '/wait-boot.sh', '600'))
        appium = R.appium_up()
        session = R.new_session(R.CAPS)
        run = steps.Runner(session, R.adb, say)

        say('== 1. the starting states')
        R.prep(session, say, 'a')
        R.prep(session, say, 'none')

        say('== 2. the listing: through the session, every window and the one in front; uiautomator dump')
        src = session.source()
        say('  every window holds the packages ' + ' '.join(sorted(set(re.findall(r'package="([^"]+)"', src)))))
        run.run([('tap', 'rid:start_open_file'), ('sleep', 2)], {})
        for screen, after in (('storages', [('key', 'BACK'), ('waitfor', 'rid:start_open_file', 15)] + OPEN),
                              ('group', [('tap', 'desc:More options'), ('sleep', 2)]), ('menu', [('key', 'BACK')])):
            n_all = listing(session, screen + '-all', False)
            n_front = listing(session, screen + '-front', True)
            session, n_dump = dumped(session, screen + '-dump')
            run = steps.Runner(session, R.adb, say)
            say(f'  {screen}: every window {n_all} nodes, the window in front {n_front}, uiautomator dump {n_dump}')
            if screen == 'storages':
                R.adb('push', R.W + '/files/bases/OLD.kdbx', FILE)
            run.run(after, {})

        say('== 3. the long press, touch and hold at '
            + R.adb('shell', 'settings', 'get', 'secure', 'long_press_timeout').strip() + ' ms')
        for ms in (1200, 2500):
            run.run([('waitfor', 'rid:fabAddNew', 20), ('longpress', 'text:G', ms), ('sleep', 2)], {})
            edit = session.find(*session.by('rid:menu_edit')) is not None
            inside = session.find(*session.by('text:E1')) is not None
            say(f'  held {ms} ms: Edit {"shown" if edit else "not shown"}, G\'s entries {"shown" if inside else "not shown"}')
            R.adb('shell', 'input', 'keyevent', 'KEYCODE_BACK')
            time.sleep(2)

        say('== 4. HOME and the launcher')
        R.adb('shell', 'input', 'keyevent', 'KEYCODE_HOME')
        time.sleep(3)
        say(f'  after HOME: the session answers {R.alive(session)}, the program\'s screen found '
            f'{session.find(*session.by("rid:fabAddNew")) is not None}')
        R.adb('shell', 'monkey', '-p', R.PKG, '-c', 'android.intent.category.LAUNCHER', '1')
        t0 = time.monotonic()
        back = session.wait('rid:fabAddNew', 30)
        say(f'  after the launcher: the session answers {R.alive(session)}, the group view found '
            f'{back is not None} after {time.monotonic() - t0:.1f} s')

        say('== 5. the put in place and replace.sh')
        for mode in ('later', 'equal', 'earlier'):
            dev = f'/sdcard/Download/k2a-h1-{mode}.kdbx'
            R.adb('push', R.W + '/files/bases/OLD.kdbx', dev)
            ago = int(R.adb('shell', 'date', '+%s').strip()) - 600
            R.adb('shell', 'touch', '-d', datetime.fromtimestamp(ago, UTC).strftime('%Y-%m-%dT%H:%M:%SZ'), dev)
            say(f'  given {R.stat(dev)}')
            time.sleep(1)
            arriving = 'NEW-same' if mode == 'equal' else 'NEW-diff'
            say('  ' + R.sh(R.K + '/replace.sh', dev, f'{R.W}/files/bases/{arriving}.kdbx', mode).replace('\n', '\n  '))
    except (wd.WebDriverError, steps.Failed, OSError, RuntimeError, subprocess.TimeoutExpired) as e:
        say(f'FAILED {e}')
    finally:
        if session is not None:
            session.quit()
        for p in R.DRIVER_PACKAGES:
            R.adb('uninstall', p)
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
    main()
