#!/usr/bin/env python3
# cspell:ignore appium
"""Maestro against Appium, on one emulator and the same steps.

    python3 probe_tools.py <reps>

As the WSL user, the emulator not yet running (KVM opened by the family's root-setup.sh first).
Starts kpg30 as run.py does, runs a one-command Maestro flow twice (the first brings its driver up,
the second with --no-reinstall-driver), makes an Appium session, and then <reps> times for each
driver: brings Keepass2Android to run.py's starting state (`run.prep`, over the Appium session),
pushes big-A, and opens and unlocks it through the system file picker: for Maestro by `open.yaml`
in one `maestro test` (Appium's instrumentation stopped first, since the device serves one
UiAutomation connection at a time), for Appium by the same steps over the live session (made again
when Maestro's driver took the connection). Prints a TIME line per measured part, Maestro's own
duration of each command, and a summary. Stops everything it started.
"""
import glob
import json
import os
import subprocess
import sys
import time
from pathlib import Path

HERE = os.path.dirname(os.path.abspath(__file__))
SCRIPTS = os.path.dirname(HERE)
sys.path.insert(0, SCRIPTS)
import run as R
import steps
import wd

HOME = os.environ['HOME']
MAESTRO = R.T + '/maestro-2.12.1/maestro/bin/maestro'
os.environ['MAESTRO_CLI_NO_ANALYTICS'] = '1'
os.environ['MAESTRO_CLI_ANALYSIS_NOTIFICATION_DISABLED'] = 'true'
os.environ['MAESTRO_DISABLE_UPDATE_CHECK'] = 'true'
RESULTS = []
OPEN = [('tap', 'rid:start_open_file'), ('tap', 'text:System file picker'), ('tap', 'text:${NAME}'),
        ('typepw', 'rid:password_edit', R.PW), ('tap', 'rid:pass_ok'), ('waitfor', 'rid:fabAddNew', 60)]


def say(m):
    print(m, flush=True)


def run(argv, timeout=None):
    return subprocess.run(argv, capture_output=True, text=True, errors='replace', timeout=timeout, check=False)


def timed(label, fn):
    t0 = time.monotonic()
    out = fn()
    d = time.monotonic() - t0
    RESULTS.append((label, d))
    say(f'TIME {label} {d:.2f} s')
    return out


def maestro(*a):
    return run([MAESTRO, '--device', 'emulator-5554', 'test', *a], timeout=600)


def stop_appium_instrumentation():
    for p in ('io.appium.uiautomator2.server', 'io.appium.uiautomator2.server.test'):
        R.adb('shell', 'am', 'force-stop', p)


def stop_maestro_driver():
    for p in ('dev.mobile.maestro', 'dev.mobile.maestro.test'):
        R.adb('shell', 'am', 'force-stop', p)
    R.adb('shell', "for p in $(ps -A -o PID,ARGS | grep -i maestro | grep -v grep | awk '{print $1}'); do kill $p; done")
    time.sleep(2)


def main(reps):
    os.makedirs(R.W + '/out', exist_ok=True)
    say(f'PART emulator {R.up():.2f}')
    with open(R.W + '/out/emu-probe.log', 'w') as log:
        emu = subprocess.Popen([R.SDK + '/emulator/emulator'] + R.EMULATOR, stdout=log, stderr=subprocess.STDOUT)
    appium = None
    session = None
    try:
        say(R.sh(R.K + '/wait-boot.sh', '600'))
        R.adb('shell', 'monkey', '-p', R.PKG, '-c', 'android.intent.category.LAUNCHER', '1')
        time.sleep(3)
        r = timed('maestro: a one-command flow, first (brings its driver up)', lambda: maestro(HERE + '/hello.yaml'))
        say((r.stdout + r.stderr)[-300:])
        r = timed('maestro: a one-command flow, --no-reinstall-driver', lambda: maestro('--no-reinstall-driver', HERE + '/hello.yaml'))
        say((r.stdout + r.stderr)[-300:])
        stop_maestro_driver()
        appium = timed('appium: the server', R.appium_up)
        session = timed('appium: the first session (installs its server)', lambda: R.new_session(R.CAPS))
        for tool, rep in [(t, n) for n in range(1, reps + 1) for t in ('maestro', 'appium')]:
            name = f'k2a-probe-{tool}-{rep}.kdbx'
            say(f'PART {tool}-{rep} {R.up():.2f}')
            try:
                if not R.alive(session):
                    session = timed(f'appium {rep}: a new session after Maestro took the connection', lambda: R.new_session(R.AGAIN))
                R.prep(session, say)
                R.adb('push', R.W + '/files/bases/big-A.kdbx', '/sdcard/Download/' + name)
                if tool == 'appium':
                    timed(f'appium {rep}: open and unlock', lambda session=session, name=name: steps.Runner(session, R.adb, say).run(OPEN, {'NAME': name}))
                else:
                    stop_appium_instrumentation()
                    before = set(glob.glob(HOME + '/.maestro/tests/*'))
                    res = timed(f'maestro {rep}: open and unlock, one maestro test --no-reinstall-driver', lambda name=name: maestro(
                        '--no-reinstall-driver', '-e', 'NAME=' + name, '-e', 'PW=' + R.PW, HERE + '/open.yaml'))
                    say((res.stdout + res.stderr)[-800:])
                    for d in sorted(set(glob.glob(HOME + '/.maestro/tests/*')) - before):
                        for c in glob.glob(d + '/commands-*.json'):
                            for cmd in json.loads(Path(c).read_text()):
                                md = cmd.get('metadata', {})
                                say(f"  maestro command {list(cmd.get('command', {}).keys())} {md.get('status')} {md.get('duration')} ms")
                    stop_maestro_driver()
            except (wd.WebDriverError, steps.Failed, OSError, RuntimeError, subprocess.TimeoutExpired) as e:
                say(f'{tool} {rep}: FAILED {e}')
        say(f'PART done {R.up():.2f}')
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
        say('SUMMARY')
        for label, d in RESULTS:
            say(f'  {d:7.2f} s  {label}')


if __name__ == '__main__':
    main(int(sys.argv[1]) if len(sys.argv) > 1 else 2)
