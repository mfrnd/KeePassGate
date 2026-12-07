#!/usr/bin/env python3
# cspell:ignore appium rclone keyguard dumpsys notif sname deskstep wslpath mksnew Wakefulness
# cspell:ignore newsync dumpdir appendpw devstate interop gmtime DAVPW toybox
"""What the port of the background measurement and of the cases where the desktop writes between
two presses rests on that no record shows, measured once (RUN.md 18.12).

    python3 h4.py [desk] [state] [states] [sftp]

As the WSL user, the emulator not yet running (KVM opened by the family's root-setup.sh first), the
synchronize pair staged into ~/kpg-emulator/files/bases/ and ~/kpg-emulator/sync/base/, the probes into
~/kpg-emulator/probe/ (stage.ps1), rclone fetched and $KPG_DAV_PASSWORD set. The parts (all by default):

- desk: the desktop's writer reached from a run, before the emulator starts: the measurements'
  StoreProbe.exe run through WSL's interop from this process, as the old mksnew.sh and deskstep.sh
  ran it, and the same exe under Ubuntu's mono, `newsync` and `deskstep` a, b and c each, timed,
  every file each wrote read back by the probe's `dumpdir` (through the interop) and held line for
  line, the dump's first line (the file's hash and size) set aside, to the interop's;
- state: preferences B as a starting state of its own: prepared as run.py prepares it, what is
  stored after the first-start notices, saved as a snapshot and loaded, the start screen in front;
- states: on state `a` with SOLD opened over WebDAV (rclone), the session across the device's
  states the background measurement put the program in, each timed: HOME and back by the launcher;
  the screen off (the sleep key) and on with the keyguard dismissed; the program's process killed
  (SIGKILL, kill9.sh) and Android's restart of it; `force-stop` and a start from the launcher. At
  each, whether the session still answers, the device's state (devstate.sh) and how long the next
  screen took. With them, k.py's `appendpw` on Keepass2Android's password field (the second save's),
  watch.sh, notif.sh and devstate.sh beside the session, and mksnew.sh and deskstep.sh as a case
  runs them, through the `host` step;
- sftp: rclone's SFTP server (rclone.sh sftp-start) beside its WebDAV server, reached from the
  device, and Keepass2Android's opening over SFTP (k2a_bg_cases.sftp_open) from state `a`, its
  dialogs, the two host key questions among them, logged.

Prints what it measured, writes each part's step log under ~/kpg-emulator/out/probe-h4/, and stops
everything it started.
"""
import os
import re
import subprocess
import sys
import time

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.dirname(HERE))
import k2a_bg_cases
import k2a_cases
import run as R
import steps
import wd

OUT = R.W + '/out/probe-h4'
SCRIPTS = os.path.dirname(HERE)
SNAPS = {'a': 'kpg-h4-a', 'b': 'kpg-h4-b'}
SNAME = 'kpg-h4.kdbx'
PROBE = R.W + '/probe/bin/Release/net48/StoreProbe.exe'


def say(m):
    print(m, flush=True)


def lines(path):
    with open(path, encoding='utf-8', errors='replace') as f:
        return f.read().splitlines()


def win(path):
    return subprocess.run(['wslpath', '-w', path], capture_output=True, text=True, check=True).stdout.strip()


def timed(argv):
    t0 = time.monotonic()
    r = subprocess.run(argv, capture_output=True, text=True, errors='replace', check=False, timeout=300)
    return r.returncode, (r.stdout + r.stderr).strip(), time.monotonic() - t0


def dumps(d):
    """Every .kdbx of d read back by the probe's dumpdir through the interop: {name: lines but the first}."""
    subprocess.run([PROBE, 'dumpdir', win(d)], capture_output=True, text=True, check=False, timeout=300)
    out = {}
    for f in sorted(os.listdir(d)):
        if f.endswith('.kdbx.dump.txt'):
            with open(os.path.join(d, f), encoding='utf-8') as fh:
                out[f[:-len('.kdbx.dump.txt')]] = fh.read().splitlines()[1:]
    return out


def desk_part():
    say('== desk: the desktop\'s writer through the interop and under mono')
    R.chmod_probes()
    say('  WSL_INTEROP=' + os.environ.get('WSL_INTEROP', '(not set)'))
    say('  ' + timed(['mono', '--version'])[1].splitlines()[0])
    base = R.W + '/sync/base'
    for how in ('interop', 'mono'):
        d = f'{OUT}/desk-{how}'
        os.makedirs(d, exist_ok=True)
        for f in os.listdir(d):
            os.remove(os.path.join(d, f))

        def arg(p, how=how):
            return win(p) if how == 'interop' else p
        pre = [PROBE] if how == 'interop' else ['mono', PROBE]
        steps_ = [('newsync', [arg(f'{base}/SOLD.kdbx'), arg(f'{d}/SNEW.kdbx'), arg(f'{base}/SNEW-fixed.kdbx')]),
                  ('deskstep a', [arg(f'{base}/SOLD.kdbx'), arg(f'{d}/desk-a.kdbx'), 'a']),
                  ('deskstep b', [arg(f'{d}/desk-a.kdbx'), arg(f'{d}/desk-b.kdbx'), 'b']),
                  ('deskstep c', [arg(f'{d}/desk-b.kdbx'), arg(f'{d}/desk-c.kdbx'), 'c', arg(f'{base}/SNEW-fixed.kdbx')])]
        for name, args in steps_:
            rc, text, secs = timed(pre + name.split()[:1] + args)
            say(f'  {how} {name}: exit {rc} in {secs:.2f} s: ' + ' | '.join(x for x in text.splitlines()
                                                                         if not x.startswith('KeePassLib'))[:160])
    a, b = dumps(f'{OUT}/desk-interop'), dumps(f'{OUT}/desk-mono')
    for name in sorted(a):
        same = a[name] == b.get(name)
        say(f'  {name}: the interop\'s dump {len(a[name])} lines; mono\'s {"the same" if same else "DIFFERS"}')


def load(state, session):
    R.adb('shell', 'am', 'force-stop', R.PKG)
    time.sleep(0.5)
    say('  load ' + state + ': ' + R.adb('emu', 'avd', 'snapshot', 'load', SNAPS[state]).strip())
    R.wait_adb()
    R.adb('shell', 'date -u ' + time.strftime('%m%d%H%M%Y.%S', time.gmtime()))
    if not R.alive(session):
        session = R.new_session(R.AGAIN)
    return session


def state_part(session):
    say('== state: preferences B as a starting state')
    R.prep(session, lambda m: say('  ' + m), 'b')
    say('  saved: ' + R.adb('emu', 'avd', 'snapshot', 'save', SNAPS['b']).strip())
    session = load('b', session)
    say(f'  after the load, the start screen found: {session.wait("rid:start_open_file", 15) is not None}')
    say('  ' + R.sh(R.K + '/prefs.sh', 'loaded-b'))
    return session


def answers(session, t0):
    """Whether the session answers, and how long a find took."""
    t1 = time.monotonic()
    ok = R.alive(session)
    return f'the session answers: {ok} ({time.monotonic() - t1:.2f} s), {time.monotonic() - t0:.1f} s after the press'


def runner(session, name):
    lines = []
    log = open(f'{OUT}/{name}.log', 'a', encoding='utf-8')  # noqa: SIM115 - closed by the part

    def out(m):
        lines.append(m)
        log.write(m + '\n')
        log.flush()
    return steps.Runner(session, R.adb, out, kpy=True, waits=True), log


def states_part(session):
    say('== states: the session across the device\'s states (state a, SOLD over WebDAV through rclone)')
    session = load('a', session)
    R.wait_server(lambda m: say('  ' + m))
    say('  ' + R.sh(R.K + '/srv-put.sh', SNAME, R.W + '/files/bases/SOLD.kdbx').replace('\n', ' | '))
    ctx = {'SNAME': SNAME, 'DAVPW': R.DAVPW, 'PW': R.PW, 'K': R.K, 'F': SCRIPTS, 'OUT': OUT + '/states', 'TAG': 'h4',
           'BASES': R.W + '/files/bases', 'PKG': R.PKG, 'NAME': 'kpg-h4'}
    os.makedirs(ctx['OUT'], exist_ok=True)
    r, log = runner(session, 'states')
    try:
        t0 = time.monotonic()
        r.run(k2a_cases.sy_open('h4.flow:1'), ctx)
        say(f'  opened over WebDAV in {time.monotonic() - t0:.1f} s')
        # k.py's appendpw on Keepass2Android's password field, saved, and read back from the cache.
        r.run([('tap', 'text:Passwords'), ('tap', 'text:P2'), ('waitfor', 'rid:entry_edit', 20), ('tap', 'rid:entry_edit'),
               ('waitfor', 'rid:entry_password', 20), ('appendpw', 'rid:entry_password', '-phone'),
               ('tap', 'rid:menu_save'), ('waitfor', 'rid:entry_edit', 60), ('key', 'BACK'), ('sleep', 2),
               ('key', 'BACK'), ('sleep', 2), ('waitfor', 'rid:fabAddNew', 20)], ctx)
        say('  appendpw: ' + next((x for x in reversed(lines(f'{OUT}/states.log')) if 'appended' in x or 'append:' in x),
                                  'no line')[26:])
        # The observers beside the session, through the host step.
        t0 = time.monotonic()
        r.run([('host', 'sh', '${K}/watch.sh', SNAME, '6', 'probe'), ('host', 'sh', '${K}/notif.sh', 'probe'),
               ('host', 'sh', '${K}/devstate.sh', 'probe')], ctx)
        say(f'  watch.sh 6 s, notif.sh and devstate.sh: {time.monotonic() - t0:.1f} s; ' + answers(session, t0))
        # The desktop's writer as a case runs it: deskstep.sh a on the server's file; mksnew.sh's
        # pull of the cache, newsync through the interop and the put. In this order: each adds the
        # entry KG3 by its fixed identifier, so step a over a SNEW makes a file with that identifier
        # twice, which the program then refuses to open ("Database is corrupt: Duplicate IDs found"),
        # as the probe's first run found.
        for script, args in (('deskstep.sh', ['${OUT}', SNAME, 'a']), ('mksnew-bg.sh', ['${OUT}', SNAME])):
            t0 = time.monotonic()
            r.run([('host', 'sh', '${K}/' + script, *args)], ctx)
            say(f'  {script} as a host step: {time.monotonic() - t0:.1f} s')
        for f in sorted(os.listdir(ctx['OUT'])):
            say(f'    {f}')
        for name, press, back, wait in (
                ('HOME', [('key', 'HOME')], [k2a_cases.MONKEY], 'rid:fabAddNew'),
                ('the screen off', [('key', 'SLEEP')],
                 [('key', 'WAKEUP'), ('sleep', 2), ('adb', 'shell', 'wm', 'dismiss-keyguard')], 'rid:fabAddNew'),
                ('SIGKILL', [('host', 'sh', '${K}/kill9.sh')], [], 'rid:password_edit'),
                ('force-stop', [('adb', 'shell', 'am', 'force-stop', R.PKG)], [k2a_cases.MONKEY], 'rid:password_edit')):
            t0 = time.monotonic()
            r.run(press + [('sleep', 3), ('host', 'sh', '${K}/devstate.sh', name.replace(' ', '-'))], ctx)
            say(f'  {name}: ' + answers(session, t0) + '; ' + lines(f'{OUT}/states.log')[-2].split('| ', 1)[-1][:150])
            if not R.alive(session):
                t1 = time.monotonic()
                session = R.new_session(R.AGAIN)
                r.wd = session
                say(f'    a new session in {time.monotonic() - t1:.1f} s')
            t1 = time.monotonic()
            r.run(back, ctx)
            el = session.wait(wait, 60)
            say(f'    back: {wait} found {el is not None} {time.monotonic() - t1:.1f} s after the first press back')
            if wait == 'rid:password_edit' and el is not None:
                r.run([('typepw', 'rid:password_edit', '${PW}'), ('tap', 'rid:pass_ok'), ('waitfor', 'rid:fabAddNew', 90)],
                      ctx)
                say(f'    unlocked again {time.monotonic() - t1:.1f} s after the first press back')
    finally:
        log.close()
    return session


def sftp_part(session):
    say('== sftp: rclone\'s SFTP server and the opening over SFTP (state a)')
    say('  ' + R.sh(SCRIPTS + '/rclone.sh', 'sftp-start'))
    with open(R.W + '/out/rclone-sftp.log', encoding='utf-8', errors='replace') as f:
        for x in f.read().splitlines():
            if re.search(r'Generating|listening', x):
                say('    | ' + re.sub(r'"/home/[^/]+/', '"<home>/', x))
    session = load('a', session)
    say('  the device: ' + (R.adb('shell', 'toybox nc -w 2 10.0.2.2 2022 </dev/null | head -1', timeout=15).strip()
                           or 'no answer'))
    say('  ' + R.sh(R.K + '/srv-put.sh', SNAME, R.W + '/files/bases/SOLD.kdbx').replace('\n', ' | '))
    ctx = {'SNAME': SNAME, 'DAVPW': R.DAVPW, 'PW': R.PW, 'K': R.K, 'F': SCRIPTS, 'OUT': OUT, 'TAG': 'h4'}
    r, log = runner(session, 'sftp')
    try:
        t0 = time.monotonic()
        r.run(k2a_bg_cases.sftp_open('h4.flow:1'), ctx)
        say(f'  opened over SFTP in {time.monotonic() - t0:.1f} s')
    finally:
        log.close()
    for x in lines(f'{OUT}/sftp.log'):
        if re.search(r"dialog (alertTitle|message)|tapped .*'Yes'|maybe: absent", x):
            say('    ' + re.sub(r'SHA256:\S+', 'SHA256:<fingerprint>', x[26:])[:220])
    with open(R.W + '/out/rclone-sftp.log', encoding='utf-8', errors='replace') as f:
        say(f'  logins as kpg in the server\'s log: {sum("SSH login from kpg" in x for x in f)}')
    return session


def main(parts):
    os.makedirs(OUT, exist_ok=True)
    for f in os.listdir(OUT):
        if f.endswith('.log'):
            os.remove(os.path.join(OUT, f))
    if 'desk' in parts:
        desk_part()
    if not set(parts) - {'desk'}:
        return
    R.chmod_probes()
    with open(R.W + '/out/emu-h4.log', 'w') as log:
        emu = subprocess.Popen([R.SDK + '/emulator/emulator'] + R.EMULATOR, stdout=log, stderr=subprocess.STDOUT,
                               env=dict(os.environ, ANDROID_SNAPSHOT_COMPRESS='0'))
    appium = session = None
    try:
        say(R.sh(R.K + '/wait-boot.sh', '600'))
        say('  ' + R.sh(SCRIPTS + '/rclone.sh', 'start'))
        appium = R.appium_up()
        session = R.new_session(R.CAPS)
        R.prep(session, lambda m: None, 'a')
        say('  a prepared; saved: ' + R.adb('emu', 'avd', 'snapshot', 'save', SNAPS['a']).strip())
        if 'state' in parts:
            session = state_part(session)
        if 'states' in parts:
            session = states_part(session)
        if 'sftp' in parts:
            session = sftp_part(session)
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
            R.sh(SCRIPTS + '/rclone.sh', 'stop')
            R.sh(SCRIPTS + '/rclone.sh', 'sftp-stop')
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
    main(sys.argv[1:] or ['desk', 'state', 'states', 'sftp'])
