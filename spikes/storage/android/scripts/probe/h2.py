#!/usr/bin/env python3
# cspell:ignore appium textre rclone davserve locksettings keyguard dumpsys davpw sname lockscreen
# cspell:ignore gmtime propfind uiscrollable notif
"""What the port of the overwrite and synchronize measurements' settings, QuickUnlock and WebDAV
cases rests on that no record shows, measured once (RUN.md 18.9).

    python3 h2.py [servers] [pin] [scroll] [events] [toast]

As the WSL user, the emulator not yet running (KVM opened by the family's root-setup.sh first), the
overwrite and synchronize bases staged into ~/kpg-emulator/files/bases/, rclone fetched by
`fetch-rclone.sh` (stage.ps1 puts it in place) and $KPG_DAV_PASSWORD set. Starts kpg30 as run.py
does, makes an Appium session, and measures the parts named (all of them by default):

- servers: the two servers inside a case, davserve.py through dav.sh and rclone through rclone.sh,
  each started, a file put and its state read, frozen (a request then gets no answer), thawed (it
  is answered), stopped and started again, and reached from the device;
- pin: the screen lock PIN across a snapshot load: states `a` and `none` prepared and saved, the PIN
  set on `a` and that saved as a third snapshot; `none` loaded, and whether the device is then
  secure and the program's start screen is in front (a keyguard would hide it);
- scroll: File handling's "Check for modifications" reached k.py's way (its swipes, then the old
  flow's extra swipe) and by a UiScrollable, each screen listed into a step log of its own; the row
  pressed, and the setting as stored before and after;
- events: the events step against events.sh, window by window, on the PIN's state over WebDAV
  (rclone): nothing pressed for 8 s, "Synchronize database..." and 20 s, an entry opened and 8 s,
  an entry's password changed and saved and 6 s. Every window twice, each pass from
  the state loaded afresh: first by the events step in the session, its raw polls kept
  (KPG_EVENTS_RAW), then by events.sh after the same press, the session's server stopped for it
  and the press made by adb at the place the session found; and whether events.sh can run at all
  while the session holds the device's UiAutomation connection. With the notifications (notif.sh)
  before and after the entry opened;
- toast: a toast, the same two ways (`toast_part`), Keepass2Android's cases here showing none.

Prints what it measured, writes the listings and the raw polls under ~/kpg-emulator/out/probe-h2/, and
stops everything it started, the PIN taken away first.
"""
import os
import re
import subprocess
import sys
import time

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.dirname(HERE))
import run as R
import steps
import wd

OUT = R.W + '/out/probe-h2'
SCRIPTS = os.path.dirname(HERE)
SNAPS = {'a': 'kpg-h2-a', 'none': 'kpg-h2-none', 'a-pin': 'kpg-h2-a-pin'}
DEV = '/sdcard/Download/k2a-h2.kdbx'
SNAME = 'kpg-h2.kdbx'
OPEN = [('tap', 'rid:start_open_file'), ('tap', 'text:System file picker'), ('tap', 'text:k2a-h2.kdbx', 30),
        ('typepw', 'rid:password_edit', R.PW), ('tap', 'rid:pass_ok'), ('waitfor', 'rid:fabAddNew', 120)]
DAV_OPEN = [('tap', 'rid:start_open_file'), ('tap', 'text:HTTP (WebDav)'), ('type', 'rid:http_url', '10.0.2.2:8080/'),
            ('type', 'rid:http_user', 'kpg'), ('typepw', 'rid:http_password', R.DAVPW), ('tap', 'text:OK'),
            ('tap', 'text:' + SNAME, 30), ('typepw', 'rid:password_edit', R.PW), ('tap', 'rid:pass_ok'),
            ('waitfor', 'rid:fabAddNew', 120)]
EDIT_P2 = [('waitfor', 'rid:entry_edit', 20), ('tap', 'rid:entry_edit'), ('typepw', 'rid:entry_password', 'p2-old-phone')]


def say(m):
    print(m, flush=True)


def secure():
    """Whether the device has a screen lock credential (run.pin_set) and what the window manager
    holds of a keyguard."""
    guard = ' '.join(x.strip() for x in R.adb('shell', 'dumpsys window').splitlines()
                     if re.search(r'mKeyguardOccluded=|mShowingDream=|mDreamingLockscreen=', x))[:160]
    return f'a credential set: {R.pin_set()}; {guard}'


def load(state, session):
    R.adb('shell', 'am', 'force-stop', R.PKG)
    time.sleep(0.5)
    say('  load ' + state + ': ' + R.adb('emu', 'avd', 'snapshot', 'load', SNAPS[state]).strip())
    R.wait_adb()
    R.adb('shell', 'date -u ' + time.strftime('%m%d%H%M%Y.%S', time.gmtime()))
    if not R.alive(session):
        session = R.new_session(R.AGAIN)
    return session


def server(script, name):
    say(f'== servers: {name}')
    base = R.W + '/files/bases/SOLD.kdbx'
    say('  ' + R.sh(script, 'start'))
    if name == 'rclone':
        say('  ' + R.sh(script, 'version').replace('\n', '\n  '))
        say('  ' + R.sh(R.K + '/srv-put.sh', SNAME, base).replace('\n', '\n  '))
        say('  ' + R.sh(R.K + '/srv-stat.sh', SNAME, 'probe').replace('\n', '\n  '))
    else:
        say('  ' + R.sh(script, 'put', SNAME, base).replace('\n', '\n  '))
        say('  ' + R.sh(script, 'stat', SNAME, 'probe'))
    curl = ['curl', '-s', '-o', '/dev/null', '-w', '%{http_code} %{time_total}', '--max-time', '3', '-u',
            'kpg:' + R.DAVPW, '-X', 'PROPFIND', '-H', 'Depth: 1', 'http://127.0.0.1:8080/']
    for act in ('freeze', 'probe', 'thaw', 'probe', 'stop', 'probe', 'start', 'probe'):
        if act == 'probe':
            r = subprocess.run(curl, capture_output=True, text=True, check=False)
            say(f'    PROPFIND: {r.stdout or "no answer"} (exit {r.returncode})')
        else:
            say('  ' + R.sh(script, act))
    R.wait_server(lambda m: say('  ' + m))


def listing_log(session, name):
    lines = []
    steps.Runner(session, R.adb, lines.append).run([('list',)], {})
    with open(f'{OUT}/{name}.log', 'w', encoding='utf-8') as f:
        f.write('\n'.join(lines) + '\n')
    say(f'  {name}: {sum(" id=" in x for x in lines)} nodes listed')


def center_of(session, spec):
    el = session.wait(spec, 15)
    if el is None:
        raise steps.Failed('no ' + spec)
    r = session.rect(el)
    return r['x'] + r['width'] // 2, r['y'] + r['height'] // 2


def by_events_sh(session, secs, label, press, early=0):
    """events.sh after a press made by adb, the session's server stopped for it; a new session after.
    With early, events.sh is started that many seconds before the press, connected when it comes."""
    xy = center_of(session, press) if press else None
    session.quit()
    for p in ('io.appium.uiautomator2.server', 'io.appium.uiautomator2.server.test'):
        R.adb('shell', 'am', 'force-stop', p)
    time.sleep(1)
    if early:
        sh = subprocess.Popen(['sh', R.K + '/events.sh', str(secs + early), label], stdout=subprocess.PIPE, text=True)
        time.sleep(early)
    if xy:
        R.adb('shell', 'input', 'tap', str(xy[0]), str(xy[1]))
    got = sh.communicate()[0].strip() if early else R.sh(R.K + '/events.sh', str(secs), label)
    say(f'  events.sh {label} {"started " + str(early) + " s before " if early else "after "}'
        f'{"a press at " + str(xy) if xy else "nothing pressed"}:')
    for x in got.splitlines() or ['(nothing)']:
        say('    ' + x)
    return R.new_session(R.AGAIN)


def by_step(session, secs, label, press):
    run = steps.Runner(session, R.adb, lambda m: None)
    if press:
        run.run([('tap', press)], {})
    got = run.events(secs, label)
    say(f'  the events step {label} after {"the press " + press if press else "nothing pressed"}:')
    for x in got or ['(nothing)']:
        say('    ' + x)


def prepared(session, with_pin):
    for s in ('a', 'none'):
        R.prep(session, lambda m: None, s)
        say(f'  {s} prepared; saved: ' + R.adb('emu', 'avd', 'snapshot', 'save', SNAPS[s]).strip())
    say('  before the PIN: ' + secure())
    if with_pin:
        session = load('a', session)
        R.pin(say, True)
        say('  after setting the PIN: ' + secure())
        say('  a-pin saved: ' + R.adb('emu', 'avd', 'snapshot', 'save', SNAPS['a-pin']).strip())
    return session


def scroll_part(session):
    say('== scroll: to a setting (state none)')
    session = load('none', session)
    R.adb('push', R.W + '/files/bases/OLD.kdbx', DEV)
    run = steps.Runner(session, R.adb, say)
    run.run(OPEN + [('host', 'sh', R.K + '/prefs.sh', 'before-settings'), ('tap', 'desc:More options'),
                    ('tap', 'text:Settings'), ('sleep', 2), ('tap', 'text:App'), ('sleep', 2),
                    ('tap', 'text:File handling'), ('sleep', 3),
                    ('host', 'sh', R.K + '/prefs.sh', 'on-file-handling-screen'),
                    ('scrollto', 'text:Check for modifications'),
                    ('adb', 'shell', 'input', 'swipe', '540', '1500', '540', '1000', '400'), ('sleep', 2),
                    ('checkstate', 'Check for modifications')], {})
    listing_log(session, 'scroll-kpy')
    run.run([('tap', 'text:Check for modifications'), ('sleep', 2), ('checkstate', 'Check for modifications'),
             ('host', 'sh', R.K + '/prefs.sh', 'after-tap'), ('key', 'BACK'), ('sleep', 2),
             ('tap', 'text:File handling'), ('sleep', 3)], {})
    t0 = time.monotonic()
    el = session.find('-android uiautomator', 'new UiScrollable(new UiSelector().scrollable(true))'
                      '.scrollIntoView(new UiSelector().text("Check for modifications"))')
    say(f'  UiScrollable: found {el is not None} after {time.monotonic() - t0:.1f} s')
    time.sleep(2)
    listing_log(session, 'scroll-uiscrollable')
    return session


def watch(session, how, secs, label, press, before=(), early=0):
    """One window: the steps before it, then the press and the watch, by the events step or by
    events.sh (the module's comment); returns the session, a new session after events.sh."""
    steps.Runner(session, R.adb, say).run(list(before), {})
    if how == 'step':
        by_step(session, secs, label, press)
        return session
    return by_events_sh(session, secs, label, press, early)


def toast_part(session):
    """A toast, both ways: Android's Settings, "Build number" pressed three times, then a fourth
    time, which shows "You are now ... steps away from being a developer." for about 2 s; events.sh
    started 3 s before the fourth press, so that it is connected when the toast comes."""
    say('== toast: the events step against events.sh, a toast of Android\'s Settings')
    for how in ('step', 'events.sh'):
        session = load('a', session)
        tap = ('tap', 'text:Build number')
        session = watch(session, how, 6, 'toast', 'text:Build number', [
            ('adb', 'shell', 'am', 'start', '-a', 'android.settings.DEVICE_INFO_SETTINGS'),
            ('scrollto', 'text:Build number'), tap, ('sleep', 1), tap, ('sleep', 1), tap, ('sleep', 4)], early=3)
        R.adb('shell', 'am', 'force-stop', 'com.android.settings')
    return session


def events_part(session):
    """The same windows twice, each time from the state with the PIN loaded afresh: first every
    window by the events step, then every window by events.sh, so that both see the same history."""
    say('== events: the events step against events.sh (state a with the PIN, over WebDAV through rclone)')
    for how in ('step', 'events.sh'):
        session = load('a-pin', session)
        say(f'  -- by {how}; after loading a-pin: ' + secure())
        say(f'  the program\'s start screen found: {session.wait("rid:start_open_file", 15) is not None}')
        R.wait_server(lambda m: say('  ' + m))
        R.sh(R.K + '/srv-put.sh', SNAME, R.W + '/files/bases/SOLD.kdbx')
        steps.Runner(session, R.adb, say).run(DAV_OPEN, {})
        if how == 'step':
            r = subprocess.run([R.ADB, 'shell', 'timeout 3 uiautomator events'], capture_output=True, text=True,
                               errors='replace', check=False)
            say(f'  uiautomator events beside the session: exit {r.returncode}, out {r.stdout.strip()[:200]!r}, '
                f'err {r.stderr.strip()[:300]!r}; the session answers {R.alive(session)}')
            if not R.alive(session):
                session = R.new_session(R.AGAIN)
        session = watch(session, how, 8, 'static', None)
        session = watch(session, how, 20, 'synchronize', 'textre:^Synchronize database.*', [('tap', 'desc:More options')])
        if how == 'step':
            say('  ' + R.sh(R.K + '/notif.sh', 'before-entry').replace('\n', '\n  '))
        session = watch(session, how, 8, 'entry', 'text:P2', [('waitfor', 'rid:fabAddNew', 30), ('tap', 'text:Passwords')])
        if how == 'step':
            say('  ' + R.sh(R.K + '/notif.sh', 'after-entry').replace('\n', '\n  '))
        session = watch(session, how, 6, 'after-save', 'rid:menu_save', EDIT_P2)
    return session


def main(parts):
    os.makedirs(OUT, exist_ok=True)
    os.environ['KPG_EVENTS_RAW'] = OUT + '/raw'
    with open(R.W + '/out/emu-h2.log', 'w') as log:
        emu = subprocess.Popen([R.SDK + '/emulator/emulator'] + R.EMULATOR, stdout=log, stderr=subprocess.STDOUT,
                               env=dict(os.environ, ANDROID_SNAPSHOT_COMPRESS='0'))
    appium = session = None
    try:
        say(R.sh(R.K + '/wait-boot.sh', '600'))
        if 'servers' in parts:
            server(R.K + '/dav.sh', 'davserve.py')
            say('  ' + R.sh(R.K + '/dav.sh', 'stop'))
            server(SCRIPTS + '/rclone.sh', 'rclone')
        else:
            say('  ' + R.sh(SCRIPTS + '/rclone.sh', 'start'))
        appium = R.appium_up()
        session = R.new_session(R.CAPS)
        say('== pin: the PIN across a snapshot load')
        session = prepared(session, 'pin' in parts or 'events' in parts)
        if 'pin' in parts:
            session = load('none', session)
            say('  after loading none: ' + secure())
            say(f'  the program\'s start screen found: {session.wait("rid:start_open_file", 15) is not None}')
        if 'scroll' in parts:
            session = scroll_part(session)
        if 'events' in parts:
            session = events_part(session)
        if 'toast' in parts:
            session = toast_part(session)
    except (wd.WebDriverError, steps.Failed, OSError, RuntimeError, subprocess.TimeoutExpired) as e:
        say(f'FAILED {e}')
    finally:
        try:
            if R.pin_set():
                R.pin(say, False)
            for s in SNAPS.values():
                R.adb('emu', 'avd', 'snapshot', 'delete', s)
            if session is not None:
                session.quit()
            for p in R.DRIVER_PACKAGES:
                R.adb('uninstall', p)
            R.sh(SCRIPTS + '/rclone.sh', 'stop')
            R.sh(R.K + '/dav.sh', 'stop')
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
    main(sys.argv[1:] or ['servers', 'pin', 'scroll', 'events', 'toast'])
