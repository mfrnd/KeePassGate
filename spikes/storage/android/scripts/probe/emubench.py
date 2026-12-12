# cspell:ignore emubench kpgbench AVDS WHPX gmtime getprop stayon pstore urandom
"""The same emulator measured the same way on the host that runs this, Windows or WSL (RUN.md 5.7).

    python emubench.py <sdk> <kpg30's config.ini> <out file> [loads] [gap seconds]

On Windows the SDK is `whpx-setup.ps1`'s and the emulator runs on Windows' own hypervisor (WHPX);
in WSL it is the harness's SDK on KVM, opened as a run opens it (`k2a\\root-setup.sh`). Either
way the emulator is the same release and the system image the same package.

The AVD `kpgbench` is made beside the user's AVDs with kpg30's config.ini and data of its own,
booted with its data wiped and left 120 s to settle, stopped, then booted cold and timed, with the
harness's flags and ANDROID_SNAPSHOT_COMPRESS=0. Then: adb's round trip; the guest's own work timed
by its uptime (a shell loop, dd over fresh memory, md5 over a file of 128 MB, a write of 256 MB and
a sync); Settings started cold; a UI dump; a snapshot saved and loaded N times, Settings swiped
between two loads for the gap, each load timed at the console and until adb answers. At the end the
emulator is stopped through its console, adb's server stopped and the AVD taken away. Every line
is stamped with the UTC time and written to the out file; the emulator's own lines are stamped as
they arrive into `<out>-first.emu.log` and `<out>-cold.emu.log` beside it, which name the host's
paths and are not kept.
"""
import os
import re
import shutil
import socket
import stat
import statistics
import subprocess
import sys
import threading
import time
from pathlib import Path

SDK = Path(sys.argv[1])
CONFIG = Path(sys.argv[2])
OUT = Path(sys.argv[3])
LOADS = int(sys.argv[4]) if len(sys.argv) > 4 else 10
GAP = int(sys.argv[5]) if len(sys.argv) > 5 else 30
WIN = os.name == 'nt'
EXE = '.exe' if WIN else ''
EMU = str(SDK / 'emulator' / f'emulator{EXE}')
ADB = str(SDK / 'platform-tools' / f'adb{EXE}')
AVDS = Path.home() / '.android' / 'avd'
AVD = AVDS / 'kpgbench.avd'
ENV = dict(os.environ, ANDROID_HOME=str(SDK), ANDROID_SDK_ROOT=str(SDK), ANDROID_AVD_HOME=str(AVDS),
           ANDROID_SERIAL='emulator-5554', ANDROID_SNAPSHOT_COMPRESS='0')
FLAGS = ['-avd', 'kpgbench', '-port', '5554', '-no-window', '-no-audio', '-no-boot-anim',
         '-no-snapshot-load', '-no-snapshot-save']
OUT.parent.mkdir(parents=True, exist_ok=True)
log_file = OUT.open('a', encoding='utf-8')


def say(text):
    line = f'{time.strftime("%H:%M:%S", time.gmtime())} {text}'
    print(line, flush=True)
    log_file.write(line + '\n')
    log_file.flush()


def stamp(stream, path):
    with path.open('w', encoding='utf-8') as f:
        for line in stream:
            f.write(f'{time.strftime("%H:%M:%S", time.gmtime())} {line}')
            f.flush()


def adb(*args, timeout=120):
    r = subprocess.run([ADB, *args], check=False, env=ENV, capture_output=True, text=True, timeout=timeout)
    return r.stdout.replace('\r', '')


def sh(cmd, timeout=300):
    return adb('shell', cmd, timeout=timeout).strip()


def console(cmd, timeout=600):
    token = (Path.home() / '.emulator_console_auth_token').read_text().strip()
    with socket.create_connection(('127.0.0.1', 5554), timeout=timeout) as s:
        def answer():
            out = b''
            while not (out.endswith(b'OK\r\n') or b'KO' in out):
                chunk = s.recv(4096)
                if not chunk:
                    break
                out += chunk
            return out.decode(errors='replace')
        answer()
        s.sendall(f'auth {token}\r\n'.encode())
        answer()
        t0 = time.perf_counter()
        s.sendall(f'{cmd}\r\n'.encode())
        a = answer().strip()
        return a, time.perf_counter() - t0


def adb_answers(bound=120):
    end = time.monotonic() + bound
    while time.monotonic() < end:
        try:
            if 'ok' in adb('shell', 'echo ok', timeout=10):
                return True
        except subprocess.TimeoutExpired:
            pass
        time.sleep(0.2)
    return False


def boot(extra, name):
    emu_log = OUT.with_name(f'{OUT.stem}-{name.split()[0]}.emu.log')
    t0 = time.perf_counter()
    proc = subprocess.Popen([EMU, *FLAGS, *extra], env=ENV, stdout=subprocess.PIPE,
                            stderr=subprocess.STDOUT, text=True, errors='replace')
    threading.Thread(target=stamp, args=(proc.stdout, emu_log), daemon=True).start()
    online = None
    while time.perf_counter() - t0 < 900:
        if proc.poll() is not None:
            say(f'{name}: emulator ended with {proc.returncode} before booting')
            return proc, None
        try:
            state = adb('get-state', timeout=10).strip()
        except subprocess.TimeoutExpired:
            state = ''
        if state == 'device':
            online = online or time.perf_counter() - t0
            try:
                if sh('getprop sys.boot_completed', timeout=10) == '1':
                    took = time.perf_counter() - t0
                    say(f'{name}: adb online after {online:.1f} s, booted after {took:.1f} s')
                    return proc, took
            except subprocess.TimeoutExpired:
                pass
        time.sleep(1)
    say(f'{name}: NOT BOOTED after 900 s')
    return proc, None


def stop(proc, name):
    try:
        a, _ = console('kill', timeout=30)
    except OSError as e:
        a = f'console refused: {e}'
    try:
        proc.wait(timeout=60)
        say(f'{name}: stopped ({a!r})')
    except subprocess.TimeoutExpired:
        proc.kill()
        proc.wait(timeout=30)
        say(f'{name}: killed after the console kill did not end it')


def guest_ms(cmd):
    r = sh(f'a=$(cut -d" " -f1 /proc/uptime); {cmd}; b=$(cut -d" " -f1 /proc/uptime); echo "T $a $b"')
    m = re.search(r'T ([\d.]+) ([\d.]+)', r)
    return round((float(m.group(2)) - float(m.group(1))) * 1000) if m else None


def summary(xs):
    xs = [x for x in xs if x is not None]
    if not xs:
        return 'none'
    return f'n={len(xs)} median {statistics.median(xs):.2f} min {min(xs):.2f} max {max(xs):.2f}'


def prepare():
    sh('settings put global window_animation_scale 0; settings put global transition_animation_scale 0; '
       'settings put global animator_duration_scale 0; svc power stayon true; input keyevent 82')


def remove_tree(path):
    # The emulator leaves files read-only (pstore.bin), which Windows will not delete as they are.
    if path.exists():
        for p in path.rglob('*'):
            if p.is_file():
                p.chmod(stat.S_IREAD | stat.S_IWRITE)
        shutil.rmtree(path)


def make_avd():
    remove_tree(AVD)
    AVD.mkdir(parents=True)
    shutil.copyfile(CONFIG, AVD / 'config.ini')
    (AVDS / 'kpgbench.ini').write_text(
        f'avd.ini.encoding=UTF-8\npath={AVD}\npath.rel=avd/kpgbench.avd\ntarget=android-30\n')


def remove_avd():
    try:
        remove_tree(AVD)
        (AVDS / 'kpgbench.ini').unlink(missing_ok=True)
    except OSError as e:
        say(f'the AVD was not taken away: {e}')


def measure(proc):
    rtt = []
    for _ in range(30):
        t = time.perf_counter()
        sh('true')
        rtt.append((time.perf_counter() - t) * 1000)
    say(f'adb shell round trip ms: {summary(rtt)}')

    loop = [guest_ms('i=0; while [ $i -lt 300000 ]; do i=$((i+1)); done') for _ in range(3)]
    say(f'guest shell loop 300000 ms: {summary(loop)}')
    mem = [guest_ms('dd if=/dev/zero of=/dev/null bs=64M count=4 2>/dev/null') for _ in range(5)]
    say(f'guest dd 4 x 64 MB fresh memory ms: {summary(mem)}')
    sh('dd if=/dev/urandom of=/data/local/tmp/bench.bin bs=1M count=128 2>/dev/null; sync')
    md5 = [guest_ms('md5sum /data/local/tmp/bench.bin > /dev/null') for _ in range(3)]
    say(f'guest md5sum 128 MB file ms: {summary(md5)}')
    wr = [guest_ms('dd if=/dev/zero of=/data/local/tmp/w.bin bs=1M count=256 2>/dev/null; sync')
          for _ in range(3)]
    say(f'guest write 256 MB and sync ms: {summary(wr)}')
    sh('rm -f /data/local/tmp/bench.bin /data/local/tmp/w.bin')

    total, wall = [], []
    for _ in range(6):
        sh('am force-stop com.android.settings')
        time.sleep(2)
        t = time.perf_counter()
        r = sh('am start -W -n com.android.settings/.Settings')
        wall.append(time.perf_counter() - t)
        m = re.search(r'TotalTime: (\d+)', r)
        total.append(int(m.group(1)) if m else None)
        time.sleep(2)
    say(f'Settings cold start TotalTime ms: {summary(total)}; host wall s: {summary(wall)}')

    dump = []
    for _ in range(5):
        t = time.perf_counter()
        sh('uiautomator dump /data/local/tmp/ui.xml > /dev/null')
        dump.append(time.perf_counter() - t)
    say(f'uiautomator dump s: {summary(dump)}')

    a, s = console('avd snapshot save kpg-bench')
    say(f'snapshot save: {a!r} after {s:.2f} s')
    con, wait = [], []
    for i in range(1, LOADS + 1):
        a, s = console('avd snapshot load kpg-bench')
        t = time.perf_counter()
        ok = adb_answers()
        w = time.perf_counter() - t
        con.append(s)
        wait.append(w)
        say(f'load {i}: {a!r} console {s:.2f} s, adb {w:.2f} s{"" if ok else " (adb never answered)"}')
        if i < LOADS:
            sh('am start -a android.settings.SETTINGS > /dev/null')
            end = time.monotonic() + GAP
            while time.monotonic() < end:
                sh('input swipe 540 1800 540 600 300; sleep 1; input swipe 540 600 540 1800 300; sleep 1')
    say(f'loads console s: {summary(con)}; adb s: {summary(wait)}')
    a, _ = console('avd snapshot delete kpg-bench')
    say(f'snapshot delete: {a!r}')


def main():
    say(f'host {"Windows" if WIN else "Linux"}; {adb("version").splitlines()[0]}')
    v = subprocess.run([EMU, '-version'], check=False, env=ENV, capture_output=True, text=True).stdout
    say(f'emulator: {v.splitlines()[0] if v else "?"}')
    a = subprocess.run([EMU, '-accel-check'], check=False, env=ENV, capture_output=True, text=True).stdout
    say('accel-check: ' + ' | '.join(x.strip() for x in a.splitlines() if x.strip()))
    make_avd()
    adb('kill-server')
    adb('start-server')
    proc, took = boot(['-wipe-data'], 'first boot (data wiped)')
    if took is not None:
        prepare()
        time.sleep(120)
    stop(proc, 'first boot')
    if took is None:
        return
    time.sleep(5)
    proc, took = boot([], 'cold boot')
    if took is not None:
        prepare()
        time.sleep(45)
        measure(proc)
    stop(proc, 'cold boot')


try:
    main()
except Exception as e:  # say what stopped the run; the finally below leaves nothing running
    say(f'FAILED: {type(e).__name__}: {e}')
    subprocess.run([ADB, 'emu', 'kill'], check=False, env=ENV, capture_output=True, timeout=30)
    time.sleep(10)
    raise
finally:
    adb('kill-server')
    remove_avd()
    say('done')
