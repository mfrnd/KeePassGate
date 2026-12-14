#!/usr/bin/env python3
# cspell:ignore appium appops davlog davpw davroot dumpsys fstat libc lmkd logcat lowmemorykiller tmode
# cspell:ignore mincore munmap netdelay netns netspeed openedsha sname srcsha tcpdump textre srcname
# cspell:ignore threadtime toybox udid davserve locksettings KPDS SIGSEGV RUNSY qcow aerr
"""One run of emulator cases, every case from the same starting state, the program driven over a
live Appium session.

    python3 run.py [--reset snapshot|app] [--k2a <release>] <batch file> [<batch file> ...]

As the WSL user, KVM opened to that user first (the family's root-setup.sh, as root). --k2a names
the Keepass2Android release the run drives, `1.15-r6` unless given, the measurement's: the pin
`k2a-<release>` of the android.sha256 its pins are held by (`PROGRAMS`), which the run's first
line names. A batch line:

    <case> <opened base> <arriving base or -> <tag> [<VAR>=<value> ...]

with <case> one of `k2a_cases.CASES`, `kpdx_cases.CASES`, `kpd_cases.CASES` or
`bins_cases.CASES`, and each VAR=value put into the case's context for its steps (ENTRY, TMODE,
ANSWER, SETTING, PREFS, SRCNAME; NAME, the file's name, for a case run under an attempt's tag or a
run the KeePassDX measurement named by its operation alone). Some are the run's own: ROUTINE, the
routine the case runs, which its log's first line names with the program's version, and which
makes its presses logged with their center and label as well (steps.py); KEEP=<base>[:<file>],
the file the case left made a base for the cases after it, as the
KeePassDX measurement made its DX* bases of its own runs' files (only when the program wrote it,
and only once a run); and the cases opening a base no case made are not run. PACE=<name> holds the
case to its pace, `pace\\<name>.txt` (pace.py, steps.py). LOGCAT=<file> keeps the program's
process's lines of the device log after the case's steps, whatever their outcome, as the KeePassDX
measurement kept the refusal's. WARM=off loads the case's snapshot without warming it after a
pass, as the runs before warm.py loaded theirs; the watch marks the passes all the same. The run:

1. starts kpg30 headless, without wiping, able to take snapshots, the locks an emulator of it that
   has gone left taken away first (`stale_locks`), and waits for its boot (the family's
   wait-boot.sh, each of its waits bounded: root, animations off, the screen kept on), a run whose
   emulator does not boot ending there, and holds each program the cases drive to its pin
   (`programs_in_place`);
2. starts the Appium server and a session, which installs its driver's server on the device;
3. brings the program to each state the batch's cases start from (`STATES`, `HOW`): KeePassDX's
   (`dx`, `prep_dx`) cleared, started and its picker left in Download; KeePassDroid's (`kpd`,
   `prep_kpd`) the same, its first-start notices answered; Keepass2Android's data cleared,
   for the k2a-store measurement's state `a` preferences A (the family's setprefs.sh: only "Allow cleartext HTTP"
   stored), for state `none` nothing stored, as the first and overwrite measurements' runs had it,
   with the screen lock PIN of the QuickUnlock runs for `none-pin`; for those, all-files access
   allowed, started, the first-start notices answered and Android's dialog for a program not
   responding answered with Wait (`not_responding`), back at its start screen, and the system
   file picker opened once from it and left showing the device's Download folder (by the device's
   root and Download, if it did not open there), then closed with nothing picked, so that the
   program knows no file and holds no cache. Every state but `a` then has the program cleared again
   and never started, its access allowed again, for the case's routine to start it, and touch and
   hold at Android's default; the synchronize and background measurements' states (`sa`, `sa-pin`
   with the PIN, `b`) are only cleared and given preferences A or B, the case's routine starting
   the program;
4. with --reset snapshot (the default): saves each state as a snapshot of its own (`SNAPS`);
5. for each case: loads its state's snapshot (or, with --reset app, does step 3 again for it),
   the emulator's memory and the snapshot's device state read first by eight threads where
   warm.py's watch has marked a pass since the load before (its zeros read slow against its
   random bytes, as after Windows takes WSL's zero-filled pages back or in a stall of the
   machine; each pass marked in the run's log, and a pass that came during the case named in the
   step log and the case's line),
   the emulator started again, cold, where it ended or hung before the load or in it (`restart`,
   up to three starts, and the load made up to three times), every state then prepared and saved
   again by the emulator started again (`save_again`), a start that does not bring a state about
   counting as one of the three and the run ending after them, makes a new session when the load
   ended the earlier session's instrumentation, puts the opened base in place as the case's kind
   has it (Download, or the WebDAV server's directory, the server the
   kind reaches started and the other stopped), runs the case's steps, and pulls every file left
   in Download, or the server's file and the cache, into work/runs/<program>/<tag>/, with the
   opened file copied to files/pulled/<program>/<tag>.kdbx and a line in files/pulled/manifest.txt
   when the case ended without a failure; a case under which the device, adb or the Appium session
   stopped answering fails, whatever form that took (`guarded`), and with the emulator found ended
   or hung under it is run again, once;
6. takes the PIN away if a state set it, deletes the snapshots, uninstalls the driver's server,
   stops the emulator, the servers and adb.

The kinds, each by how the opened file is put in place and what is pulled after (RUN.md 5.2):
`main` (pushed to Download, an `opened sha256` line), `op` (pushed, a `pushed sha256` line), `ow`
(pushed, the file's time set to the device's clock less 600 s and a `given` line with its size,
time and hash), `B` (the KeePassDX measurement's merge paths: a `target sha256` line, the case's
steps pushing the arriving copy, and the first line's `target=` and `source=`, which that
measurement's check reads), `explore` (pushed, nothing pulled), `dav` (on davserve.py), `sy` (on
rclone v1.68.2, the server the synchronize measurement ran: the opened copy put by srv-put.sh, the
server's file and the cache stated by srv-stat.sh and pulled after) and `sftp` (the same with
rclone's SFTP server beside it). A `sy` or `sftp` case keeps the device log's fatal exceptions in
<tag>.logcat.txt beside its step log, and writes a line counting them where its batch line has
RUNSY=2; with ROUTINE, its first line is `sync <tag> routine=<routine> ...`, as the background
measurement's check reads it. Every file pulled from Download gets a `device` line with its hash,
size and time. A case's program is its state's (`PROGRAM`), its files under work/runs/kpdx/ for
KeePassDX and work/runs/kpd/ for KeePassDroid.

Every step goes to out/runs/<program>/<tag>.log with its UTC time; a PART line with the uptime
marks each part of the run in out/run-<utc>.log, and a line per case gives its parts' times.
"""
import ctypes
import hashlib
import http.client
import itertools
import mmap
import os
import re
import shutil
import subprocess
import sys
import time
import urllib.error
import urllib.request
from datetime import UTC, datetime
from pathlib import Path

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import bins_cases
import k2a_bg_cases
import k2a_cases
import kpd_cases
import kpdx_cases
import steps
import wd
from pace import load as load_pace
from warm import Watch, warm

HOME = os.environ['HOME']
W = os.environ.get('KPG_EMULATOR_WORK', HOME + '/kpg-emulator')
T = W + '/tools'
K = HERE + '/k2a'
SDK = os.environ.get('ANDROID_HOME', HOME + '/android-sdk')
ADB = SDK + '/platform-tools/adb'
NODE = T + '/node-24.22.3/bin'
PKG = 'keepass2android.keepass2android'
DX = 'com.kunzisoft.keepass.libre'
KPD = 'com.android.keepass'
# Each program a case may drive: its package, and its pin's name in the android.sha256 its pins are
# held by: the KeePassDX measurement's (kpdx/) for Keepass2Android and KeePassDX, the first
# measurement's (kpd/), which pins all three, for a run that drives KeePassDroid. verify-apks.sh
# and install.sh beside each read it. Keepass2Android's is the release the run drives (--k2a), each
# release pinned there beside 1.15-r6 (RUN.md 5.1).
K2A_RELEASE = '1.15-r6'
PROGRAMS = {'k2a': (PKG, 'k2a-' + K2A_RELEASE), 'kpdx': (DX, 'kpdx-4.5.8'), 'kpd': (KPD, 'kpd-2.7')}
KPDX = HERE + '/kpdx'
KPDS = HERE + '/kpd'
PW = 'dummy-password-for-a-throwaway-file'
# The starting states: for Keepass2Android, the preferences setprefs.sh writes before the first
# start (None for none), and whether the device has the screen lock PIN the QuickUnlock runs had
# (4826); for KeePassDX (`PROGRAM`), all-files access allowed after its data is cleared,
# and no PIN. Allowed or not, KeePassDX is the same: it asks for no such access, and the device
# records no allowance for it either way, so one state serves its cases of
# every kind. KeePassDroid's (`kpd`) the same, all-files access allowed.
# State `sa` and `b`: preferences A or B written before the first start, as the background and
# synchronize measurements' runs with PREFS=A or PREFS=B had them, `sa-pin` the first with the PIN.
STATES = {'a': ('A', False), 'none': (None, False), 'none-pin': (None, True), 'sa': ('A', False),
          'sa-pin': ('A', True), 'b': ('B', False), 'dx': ('allow', False), 'kpd': ('allow', False)}
PROGRAM = {'dx': 'kpdx', 'kpd': 'kpd'}
SNAPS = {state: 'kpg-' + state for state in STATES}
# How each state leaves the program (RUN.md 5.2): the k2a-store measurement's `a` started at its start screen,
# the system file picker opened once and left in Download, touch and hold 1.5 s (RUN.md 5.7);
# every other at Android's default, 0.4 s, as the measurements' runs were made, and the program
# cleared and never started, the case's routine starting it. `device`: all-files access allowed,
# and the picker opened once from the program and left in Download before the program is cleared
# again, so that the picker opens in Download for the case and `pick` finds the file where it
# opens; `sync`: `pm clear` and the preferences alone, no access allowed and no picker opened.
DEFAULT_HOLD = '400'
HOW = {'a': 'store', 'none': 'device', 'none-pin': 'device', 'dx': 'device', 'kpd': 'device',
       'sa': 'sync', 'sa-pin': 'sync', 'b': 'sync'}
# The words a step log's first line names the opened base and the arriving base by: `target=` and
# `source=` for the kind `B`, which the KeePassDX measurement's check reads; the other kinds have
# this harness's own, which no check reads.
WORDS = {'B': ('target', 'source')}
PIN = '4826'
# What setprefs.sh printed when each state was prepared (`prefs set A: ...`), which every case
# loading the state's snapshot logs, so that each step log names the preferences its case started
# from.
PREPARED = {}
# The server each kind of case reaches over WebDAV, and its log of requests: the k2a-store measurement's
# davserve.py, or the synchronize measurement's rclone, both on port 8080. A case of the kind
# `sftp` is a `sy` case over the same rclone's `serve sftp` on port 2022 beside it, as the
# background measurement ran its SFTP cases, the WebDAV server running as well.
SERVERS = {'dav': (K + '/dav.sh', 'dav.log'), 'sy': (HERE + '/rclone.sh', 'rclone.log'),
           'sftp': (HERE + '/rclone.sh', 'rclone.log')}
SY = ('sy', 'sftp')
PROG = {'dav': 'k2a-dav', 'sy': 'k2a-sy', 'sftp': 'k2a-sy'}
PORT = 4723
DAVPW = os.environ.get('KPG_DAV_PASSWORD', '')
os.environ['PATH'] = NODE + ':' + SDK + '/platform-tools:' + os.environ['PATH']
os.environ['ANDROID_SERIAL'] = 'emulator-5554'
os.environ['ANDROID_HOME'] = os.environ['ANDROID_SDK_ROOT'] = SDK
os.environ['KPG_EMULATOR_WORK'] = W
CAPS = {'platformName': 'Android', 'appium:automationName': 'UiAutomator2', 'appium:udid': 'emulator-5554',
        'appium:noReset': True, 'appium:newCommandTimeout': 7200, 'appium:disableWindowAnimation': True,
        'appium:skipUnlock': True}
AGAIN = dict(CAPS, **{'appium:skipServerInstallation': True, 'appium:skipDeviceInitialization': True})
DRIVER_PACKAGES = ('io.appium.uiautomator2.server', 'io.appium.uiautomator2.server.test', 'io.appium.settings')
AVD = 'kpg30'
AVD_DIR = f"{os.environ.get('ANDROID_AVD_HOME', HOME + '/.android/avd')}/{AVD}.avd"
EMULATOR = ['-avd', AVD, '-port', '5554', '-no-window', '-no-audio', '-no-boot-anim', '-no-snapshot-load',
            '-no-snapshot-save', '-gpu', 'swiftshader_indirect', '-accel', 'on', '-netdelay', 'none', '-netspeed', 'full']
LOG = None


def up():
    with open('/proc/uptime') as f:
        return float(f.read().split()[0])


def utc():
    return datetime.now(UTC).strftime('%Y-%m-%dT%H:%M:%S.%f')[:-3] + 'Z'


def say(m):
    print(m, flush=True)
    if LOG:
        LOG.write(m + '\n')
        LOG.flush()


def part(name):
    say(f'PART {name} {up():.2f} {utc()}')


def moment(when):
    """A moment of time.time() in UTC, to the millisecond."""
    return datetime.fromtimestamp(when, UTC).strftime('%Y-%m-%dT%H:%M:%S.%f')[:-3] + 'Z'


# A case's parts, by the name `one_case` marks each one's beginning with.
PARTS = {'load': 'load', 'file': 'putting its file in place', 'steps': 'steps', 'pull': 'pull'}


def passes(state):
    """Each pass the watch saw since the run's log last named one, named there: a moment its zeros
    read slow against its random bytes, as after Windows takes WSL's zero-filled pages back, or in
    a stall of the machine (RUN.md 5.7)."""
    marks = state['watch'].since(0)
    for when, ms in marks[state['logged']:]:
        say(f"PASS {moment(when)}: the canary's zeros read in {ms:.0f} ms, eight times its random bytes and more")
    state['logged'] = len(marks)


def adb(*a, timeout=180):
    r = subprocess.run([ADB, *a], capture_output=True, text=True, errors='replace', timeout=timeout,
                       check=False)
    return (r.stdout or '') + (r.stderr or '')


def sh(*a, timeout=None):
    r = subprocess.run(['sh', *a], capture_output=True, text=True, errors='replace', check=False, timeout=timeout)
    return (r.stdout + r.stderr).strip()


def sha(path):
    with open(path, 'rb') as f:
        return hashlib.sha256(f.read()).hexdigest()


def cached_share(path):
    """The share of a file in the page cache, in percent, by mincore over a mapping of it."""
    libc = ctypes.CDLL(None, use_errno=True)
    libc.mmap.restype = ctypes.c_void_p
    libc.mmap.argtypes = (ctypes.c_void_p, ctypes.c_size_t, ctypes.c_int, ctypes.c_int, ctypes.c_int, ctypes.c_long)
    libc.mincore.argtypes = (ctypes.c_void_p, ctypes.c_size_t, ctypes.c_void_p)
    libc.munmap.argtypes = (ctypes.c_void_p, ctypes.c_size_t)
    with open(path, 'rb') as f:
        size = os.fstat(f.fileno()).st_size
        addr = libc.mmap(None, size, mmap.PROT_READ, mmap.MAP_SHARED, f.fileno(), 0)
        if addr in (None, ctypes.c_void_p(-1).value):
            return -1
        try:
            pages = (size + mmap.PAGESIZE - 1) // mmap.PAGESIZE
            vec = (ctypes.c_ubyte * pages)()
            if libc.mincore(addr, size, vec) != 0:
                return -1
            return sum(b & 1 for b in vec) * 100 // pages
        finally:
            libc.munmap(addr, size)


def read_bytes(pid):
    """What a process has read from the disk itself, not from the page cache; 0 for an emulator
    that has ended, whose process number may already be another process's."""
    try:
        with open(f'/proc/{pid}/io') as f:
            return next(int(x.split()[1]) for x in f if x.startswith('read_bytes:'))
    except OSError:
        return 0


def avd_emulator(pid, proc='/proc'):
    """Whether a process runs an emulator of the run's AVD: a qemu-system process, which the
    launcher replaces itself with, whose command line names the AVD. A process that has ended and
    not been waited for keeps an empty command line."""
    try:
        comm = Path(f'{proc}/{pid}/comm').read_text(errors='replace').strip()
        args = Path(f'{proc}/{pid}/cmdline').read_bytes().decode(errors='replace').split('\0')
    except OSError:
        return False
    return comm.startswith(('qemu-system', 'emulator')) and (
        f'@{AVD}' in args or any(a == '-avd' and b == AVD for a, b in itertools.pairwise(args)))


def stale_locks(avd_dir=AVD_DIR, proc='/proc'):
    """The AVD's locks taken away before a start where no emulator of the AVD runs, a line for each.
    The emulator writes its process number into each lock it takes and refuses to start on a lock
    whose process is alive, which a number given to another process defeats: WSL started again
    gives its low numbers out again, and the locks of g14's emulator, which had ended, named pid
    510, another process's when g15 began, whose start the emulator refused. Where an emulator of
    the AVD runs, every lock is left, and the emulator refuses the start."""
    locks = sorted(p for p in Path(avd_dir).glob('*.lock') if p.is_file())
    if not locks:
        return []
    running = sorted(int(p.name) for p in Path(proc).iterdir() if p.name.isdigit() and avd_emulator(p.name, proc))
    lines = []
    for lock in locks:
        try:
            named = re.match(rb'\s*(\d+)', lock.read_bytes())
        except FileNotFoundError:
            continue
        pid = named.group(1).decode() if named else None
        if running:
            lines.append(f'the lock {AVD}.avd/{lock.name} left, naming pid {pid or "none"}: an emulator of {AVD} '
                         f'runs as pid {" ".join(map(str, running))}, and the emulator refuses the start')
            continue
        try:
            whose = (f'its pid {pid} is a process of `{Path(f"{proc}/{pid}/comm").read_text(errors="replace").strip()}`, '
                     f'not an emulator of {AVD}') if pid else 'it names no process'
        except OSError:
            whose = f'its pid {pid} has ended'
        lock.unlink(missing_ok=True)
        lines.append(f'the stale lock {AVD}.avd/{lock.name} taken away: {whose}')
    return lines


def emulator(state, out=None):
    """The emulator started, as step 1 of the module's comment has it, into the run's log of it
    (a second start after an end appends to that log), the AVD's stale locks taken away first
    (`stale_locks`), each in the run's log and in `out`."""
    for line in stale_locks():
        say(line)
        if out is not None:
            out(line)
    # ANDROID_SNAPSHOT_COMPRESS=0: the snapshot's memory is saved uncompressed. The emulator
    # compresses it where the disk reports itself as rotational, as WSL's virtual disks do, and a
    # compressed snapshot is loaded a page at a time through a thread pool, about 40 s here
    # (RUN.md 5.7).
    # KPG_EMULATOR_FLAGS: flags added for one run, as `-tcpdump <file>` to keep the device's packets.
    more = os.environ.get('KPG_EMULATOR_FLAGS', '').split()
    with open(f"{W}/out/emu-{state['stamp']}.log", 'a') as log:
        proc = subprocess.Popen([SDK + '/emulator/emulator'] + EMULATOR + more, stdout=log,
                                stderr=subprocess.STDOUT, env=dict(os.environ, ANDROID_SNAPSHOT_COMPRESS='0'))
    # The launcher replaces itself with the emulator's own process, so the pid is the emulator's.
    state.update(proc=proc, emu=proc.pid, starts=state['starts'] + 1)


def wait_adb(proc=None, secs=240):
    # 240 s: a snapshot load once left adb unanswered for more than 60 s, and the run ended there;
    # the emulator had ended in that load (RUN.md 5.7), which `proc` tells at once.
    # A call left unanswered for its 10 s is waited past like an answer without `ok`: an emulator
    # ended by a SIGSEGV in a load runs on without answering for a while before its process ends
    # (RUN.md 5.7).
    t0 = time.monotonic()
    while True:
        try:
            if 'ok' in adb('shell', 'echo', 'ok', timeout=10):
                return
        except subprocess.TimeoutExpired:
            pass
        if proc is not None and proc.poll() is not None:
            raise RuntimeError(f'the emulator ended (exit {proc.returncode})')
        if time.monotonic() - t0 > secs:
            raise RuntimeError('adb did not answer')
        time.sleep(0.2)


def wait_boot(secs):
    """wait-boot.sh's lines, and whether it ended booted. Every wait of the script is bounded, and
    a wait that runs out ends it with exit 1 and a line naming what it waited for; the bound here,
    past all of them, is for the script itself."""
    r = subprocess.run(['sh', K + '/wait-boot.sh', str(secs)], capture_output=True, text=True, errors='replace',
                       check=False, timeout=secs + 180)
    return (r.stdout + r.stderr).strip(), r.returncode == 0


def gone(state):
    """Whether the emulator has ended, or runs with adb not answering for 30 s (a hang)."""
    if state['proc'].poll() is not None:
        return f'ended (exit {state["proc"].returncode})'
    try:
        wait_adb(state['proc'], 30)
    except RuntimeError as e:
        return str(e)
    except subprocess.TimeoutExpired:
        return 'adb did not answer'
    return None


def restart(state, out, why):
    """The emulator started again, cold, after it ended or hung (RUN.md 5.7): stopped if
    it still runs, started, its boot waited for, as at the start of the run, and every state of the
    run prepared and saved again (`save_again`). A start that does not boot, whose adb does not
    answer or that does not bring a state about is made again, up to three starts, and the run ends
    after the third. A state not brought about is a preparation that met the device not answering
    or not showing what it waits for (`NotPrepared`, `steps.Failed`, `SILENT`): an emulator started
    again after a crash booted in 117 s and left the program's start screen unseen for 90 s. Started
    cold, it finds the snapshots where the run saved them. Logged in the case's log and the run's."""
    for attempt in (1, 2, 3):
        if state['proc'].poll() is None:
            state['proc'].kill()
            try:
                state['proc'].wait(60)
            except subprocess.TimeoutExpired:
                pass
        say(f'the emulator {why}: started again ({attempt} of 3)')
        out(f'the emulator {why}: started again ({attempt} of 3)')
        emulator(state, out)
        why = 'did not start'
        try:
            booted, ok = wait_boot(300)
            out(booted)
            if not ok:
                continue
            wait_adb(state['proc'], 120)
        except (RuntimeError, subprocess.TimeoutExpired) as e:
            out(f'the start failed: {e}')
            continue
        try:
            save_again(state, out)
            return
        except (NotPrepared, steps.Failed, subprocess.TimeoutExpired, *SILENT) as e:
            failed = f'the start failed: the states not prepared again ({type(e).__name__}: {e})'
            say(failed)
            out(failed)
            why = 'started without its states'
    say('the emulator did not start again in three starts, and the run ends')
    raise RuntimeError('the emulator did not start again in three starts')


def save_again(state, out):
    """Every state of the run prepared again and saved again, by the emulator started again. Loaded
    by an emulator started again, a snapshot an earlier start saved ended it in the second or third
    load after the start, again and again (RUN.md 5.7); a new session first, the earlier session's
    instrumentation having gone with the emulator."""
    t0 = time.monotonic()
    state['session'] = new_session(AGAIN)
    for s in state['states']:
        prep(state['session'], out, s)
        out(f'snapshot {SNAPS[s]} saved again: ' + adb('emu', 'avd', 'snapshot', 'save', SNAPS[s]).strip())
    say(f'the states {" ".join(state["states"])} prepared and saved again in {time.monotonic() - t0:.1f} s')


def chmod_probes():
    """The probes the desktop's writer runs through WSL's interop (mksnew.sh, deskstep.sh), which
    runs a file only where it may be executed, as a copy through \\\\wsl.localhost\\ may not
    (stage.ps1)."""
    for p in ('probe/bin', 'probe/overwrite/bin'):
        exe = f'{W}/{p}/Release/net48/StoreProbe.exe'
        if os.path.exists(exe):
            os.chmod(exe, 0o755)


def appium_up():
    # A server answering before this run has started its own is somebody else's: the run would be
    # driven by it, and its own could not bind.
    try:
        urllib.request.urlopen(f'http://127.0.0.1:{PORT}/status', timeout=2).read()
    except OSError:
        pass
    else:
        raise RuntimeError(f'a server answers on port {PORT} before this run has started its own')
    env = dict(os.environ, APPIUM_HOME=T + '/appium')
    with open(W + '/out/appium.log', 'a') as log:
        p = subprocess.Popen([NODE + '/node', T + '/appium/node_modules/appium/index.js', '--port', str(PORT),
                              '--log-level', 'warn', '--relaxed-security', '--session-override'],
                             stdout=log, stderr=subprocess.STDOUT, env=env)
    t0 = time.monotonic()
    while True:
        try:
            urllib.request.urlopen(f'http://127.0.0.1:{PORT}/status', timeout=2).read()
            return p
        except OSError:
            if time.monotonic() - t0 > 120:
                raise
            time.sleep(0.3)


def new_session(caps):
    """A session, its driver told to wait at most 1 s for the screen to be idle before an action
    (10 s by default, which a screen with a blinking cursor spends in full)."""
    s = wd.Session(f'http://127.0.0.1:{PORT}', caps)
    # Every window searched, not only the window the driver takes for the active window: a dialog
    # over a menu that had just closed was seen missed for 25 s while on the screen.
    s.s('POST', '/appium/settings', {'settings': {'waitForIdleTimeout': 1000, 'enableMultiWindows': True}})
    return s


def wait_server(out):
    """The device reaching the WebDAV server: after a snapshot load its network was seen to come
    back some seconds after adb did."""
    t0 = time.monotonic()
    while time.monotonic() - t0 < 60:
        r = adb('shell', 'printf "HEAD / HTTP/1.0\\r\\n\\r\\n" | toybox nc -w 2 10.0.2.2 8080 | head -1', timeout=15)
        if 'HTTP/' in r:
            out(f'the server reached from the device after {time.monotonic() - t0:.1f} s: {r.strip()}')
            return
        time.sleep(0.5)
    out('the device did NOT reach the WebDAV server within 60 s')


def alive(session):
    try:
        session.s('GET', '/window/rect', timeout=20)
        return True
    except (wd.WebDriverError, OSError):
        return False


def pin_set():
    """Whether the device has a screen lock credential: `locksettings get-disabled` answers for a
    device with no credential and refuses to answer, the credential not given, for a device with
    a credential."""
    return "Credential can't be null" in adb('shell', 'locksettings', 'get-disabled')


def pin(out, wanted):
    """The screen lock PIN set or taken away. It lives in the device's storage, which a snapshot
    load takes back to the snapshot's, and outlives the run unless taken away."""
    if wanted and not pin_set():
        out('screen lock: ' + ' '.join(adb('shell', 'locksettings', 'set-pin', PIN).split()))
    elif not wanted and pin_set():
        out('screen lock: ' + ' '.join(adb('shell', 'locksettings', 'clear', '--old', PIN).split()))
    out(f'screen lock PIN set: {pin_set()}')


def picker_in_download(session, r, out):
    """The system file picker, open, left showing the device's Download folder (by the device's
    root and Download, if it did not open there)."""
    els = session.s('POST', '/elements', {'using': '-android uiautomator',
                                          'value': 'new UiSelector().resourceIdMatches(".*:id/breadcrumb_text")'})
    crumbs = [session.text_of(x.get(wd.W3C) or x.get('ELEMENT')) for x in els]
    out(f'  the picker opened at {" > ".join(crumbs)}')
    if not (crumbs and crumbs[-1] == 'Download' and crumbs[0].startswith('sdk_gphone')):
        # Each press made again until its next screen shows: a press on the device's root in the
        # roots' drawer was seen to leave the picker at Recent.
        r.run([('tapuntil', 'desc:Show roots', 'textre:^sdk_gphone.*', 20),
               ('tapuntil', 'textre:^sdk_gphone.*', 'text:Download', 30),
               ('tapuntil', 'text:Download',
                'ui:new UiSelector().resourceIdMatches(".*:id/breadcrumb_text").text("Download")', 30)], {})


def hold(out, ms):
    """Touch and hold set to ms, and logged as the device then holds it."""
    adb('shell', 'settings', 'put', 'secure', 'long_press_timeout', ms)
    out('long press after ' + adb('shell', 'settings', 'get', 'secure', 'long_press_timeout').strip() + ' ms')


def not_started(out, pkg, access=None):
    """The program cleared again once its preparation is done, never started, for the case's
    routine to start it (`HOW`, RUN.md 5.2): its data cleared, its access
    allowed again where the state allows it, its process gone. What the system's file picker
    remembers for the program is the picker's own and stays."""
    adb('shell', 'am', 'force-stop', pkg)
    out('  cleared again: ' + adb('shell', 'pm', 'clear', pkg).strip())
    if access:
        out('  ' + (adb('shell', 'appops', 'set', pkg, 'MANAGE_EXTERNAL_STORAGE', access).strip() or 'appops set'))
    out(f'  not started: process {adb("shell", "pidof", pkg).strip() or "none"}')


class NotPrepared(RuntimeError):
    """A state the device did not bring about in its preparation (step 3 of the module's comment):
    the program's start screen not shown, or not shown again."""


# Android's dialog for a program not answering in time, as the emulator shows it: its title
# `<program> isn't responding` (`android:id/alertTitle`) over Close app (`android:id/aerr_close`)
# and Wait, the button pressed here, which leaves the program running.
ANR_WAIT = 'id:android:id/aerr_wait'


def not_responding(session, out):
    """Android's dialog for a program not answering in time, answered with Wait where it shows, a
    line naming the program it was about. While the dialog shows, UI automation sees its window
    alone: an emulator started again after a crash booted in 117 s, left System UI not answering a
    service for its bound, and the program's start screen was not found for 90 s (RUN.md 5.7)."""
    wait = session.find(*session.by(ANR_WAIT))
    if wait is None:
        return
    title = session.find(*session.by('rid:alertTitle'))
    out(f'  answered {session.text_of(title) if title else "a program not responding"!r} with Wait')
    session.click(wait)


def prep_dx(session, out, state):
    """A KeePassDX state (step 3 of the module's comment, for KeePassDX): its data cleared,
    all-files access allowed or left as clearing leaves it, started, at its start screen with "Open
    existing vault", and the system file picker opened once from that button and left showing
    Download, then closed with nothing picked; then cleared
    again, never started (`not_started`), for the case's routine to start it."""
    access, _ = STATES[state]
    adb('shell', 'am', 'force-stop', DX)
    adb('shell', 'am', 'force-stop', PKG)
    pin(out, False)
    adb('shell', 'settings', 'put', 'secure', 'long_press_timeout', DEFAULT_HOLD)
    out('long press after ' + adb('shell', 'settings', 'get', 'secure', 'long_press_timeout').strip() + ' ms')
    out(adb('shell', 'pm', 'clear', DX).strip())
    if access:
        out(adb('shell', 'appops', 'set', DX, 'MANAGE_EXTERNAL_STORAGE', access).strip() or 'appops set')
    PREPARED[state] = 'all-files access ' + ' '.join(adb('shell', 'appops', 'get', DX, 'MANAGE_EXTERNAL_STORAGE').split())
    out(f'state {state}: ' + PREPARED[state])
    adb('shell', 'rm -f /sdcard/Download/*')
    adb('shell', 'monkey', '-p', DX, '-c', 'android.intent.category.LAUNCHER', '1')
    t0 = time.monotonic()
    while session.wait('rid:open_database_button', 1) is None:
        not_responding(session, out)
        if time.monotonic() - t0 > 60:
            raise NotPrepared('no start screen')
    r = steps.Runner(session, adb, out)
    r.run([('tapuntil', 'rid:open_database_button', 'desc:Show roots', 40)], {})
    picker_in_download(session, r, out)
    for _ in range(4):
        if session.wait('rid:open_database_button', 2) is not None:
            break
        session.key(4)
    if session.wait('rid:open_database_button', 5) is None:
        raise NotPrepared('not back at the start screen')
    out('  app data: ' + ' '.join(adb('shell', f'cd /data/data/{DX} && ls -R files shared_prefs 2>&1').split()))
    stored = adb('shell', f'cat /data/data/{DX}/shared_prefs/{DX}_preferences.xml 2>/dev/null')
    out('  preferences stored: ' + ' '.join(f'{k}={v or t.strip()}' for k, v, t in re.findall(
        r'<\w+ name="([^"]+)"(?: value="([^"]*)")?\s*/?>([^<]*)', stored)))
    not_started(out, DX, access)


def prep_kpd(session, out, state):
    """KeePassDroid's state (step 3 of the module's comment, for KeePassDroid): its data cleared,
    all-files access allowed, started, its first-start notices answered as the step labeled
    `kpd-open:5 clear ^(OK|Accept|Allow)$ open@^OPEN$` answers them (kpd_cases.kpd_open), at
    its start screen with OPEN, and the system file picker opened once from OPEN and left showing
    Download, then closed with nothing picked. The picker
    opened at Recent for KeePassDroid, never given a file: a file is picked in Download once and
    KeePassDroid cleared and started again, so that the picker remembers Download for it and the
    program knows no file. Then cleared again, never started (`not_started`), for the case's
    routine to start it."""
    access, _ = STATES[state]
    opened = 'ui:new UiSelector().resourceIdMatches(".*:id/open").text("OPEN")'
    r = steps.Runner(session, adb, out)

    def started():
        """Cleared, allowed, started, its notices answered, at its start screen."""
        for p in (KPD, DX, PKG):
            adb('shell', 'am', 'force-stop', p)
        out(adb('shell', 'pm', 'clear', KPD).strip())
        out(adb('shell', 'appops', 'set', KPD, 'MANAGE_EXTERNAL_STORAGE', access).strip() or 'appops set')
        adb('shell', 'monkey', '-p', KPD, '-c', 'android.intent.category.LAUNCHER', '1')
        t0 = time.monotonic()
        while session.wait(opened, 1) is None:
            not_responding(session, out)
            ok = session.wait('textre:^(OK|Accept|Allow)$', 2)
            if ok is not None:
                title = session.find(*session.by('rid:alertTitle'))
                out(f'  answered {session.text_of(title) if title else "a notice"!r} with {session.text_of(ok)}')
                session.click(ok)
            if time.monotonic() - t0 > 90:
                raise NotPrepared('no start screen')
        r.run([('tapuntil', opened, 'desc:Show roots', 40)], {})

    pin(out, False)
    hold(out, DEFAULT_HOLD)
    adb('shell', 'rm -f /sdcard/Download/*')
    # The system file picker remembers a folder for a program once a file is picked there, which a
    # program cleared and never given a file has not had: KeePassDroid's opened at Recent, empty
    # A file picked in Download once, KeePassDroid is cleared again.
    base = next(iter(sorted(Path(W + '/files/bases').glob('*.kdbx'))))
    out(adb('push', str(base), '/sdcard/Download/kpd-prep.kdbx').strip())
    started()
    picker_in_download(session, r, out)
    r.run([('pick', 'kpd-prep.kdbx'), ('waitfor', 'rid:pass_ok', 30)], {})
    adb('shell', 'rm -f /sdcard/Download/*')
    started()
    picker_in_download(session, r, out)
    PREPARED[state] = 'all-files access ' + ' '.join(adb('shell', 'appops', 'get', KPD, 'MANAGE_EXTERNAL_STORAGE').split())
    out(f'state {state}: ' + PREPARED[state])
    for _ in range(4):
        if session.wait(opened, 2) is not None:
            break
        session.key(4)
    if session.wait(opened, 5) is None:
        raise NotPrepared('not back at the start screen')
    out('  app data: ' + ' '.join(adb('shell', f'cd /data/data/{KPD} && ls -R files shared_prefs 2>&1').split()))
    stored = adb('shell', f'cat /data/data/{KPD}/shared_prefs/{KPD}_preferences.xml 2>/dev/null')
    out('  preferences stored: ' + ' '.join(f'{k}={v or t.strip()}' for k, v, t in re.findall(
        r'<\w+ name="([^"]+)"(?: value="([^"]*)")?\s*/?>([^<]*)', stored)))
    not_started(out, KPD, access)


def prep(session, out, state='a'):
    """A state the batch's cases start from (step 3 of the module's comment), as `HOW` has it."""
    if PROGRAM.get(state) == 'kpdx':
        prep_dx(session, out, state)
        return
    if PROGRAM.get(state) == 'kpd':
        prep_kpd(session, out, state)
        return
    prefs, with_pin = STATES[state]
    adb('shell', 'am', 'force-stop', PKG)
    # The PIN first: a state without the PIN may follow a state with it in the same run.
    pin(out, with_pin)
    # The k2a-store measurement's state: touch and hold at its longest, 1.5 s: a tap that reaches a slow screen
    # late was once taken as a long press, which marked a file in the picker rather than opening
    # it (RUN.md 5.7). Every other state: Android's default, as the measurements' runs were made.
    hold(out, '1500' if HOW[state] == 'store' else DEFAULT_HOLD)
    out(adb('shell', 'pm', 'clear', PKG).strip())
    PREPARED[state] = sh(K + '/setprefs.sh', prefs) if prefs else 'no preferences set'
    out(f'state {state}: ' + PREPARED[state])
    adb('shell', 'rm -f /sdcard/Download/*')
    if HOW[state] == 'sync':
        # `pm clear` and setprefs.sh alone; the case's routine starts the program.
        out(f'  not started: process {adb("shell", "pidof", PKG).strip() or "none"}')
        return
    out(adb('shell', 'appops', 'set', PKG, 'MANAGE_EXTERNAL_STORAGE', 'allow').strip() or 'appops set')
    adb('shell', 'monkey', '-p', PKG, '-c', 'android.intent.category.LAUNCHER', '1')
    t0 = time.monotonic()
    while session.wait('rid:start_open_file', 1) is None:
        not_responding(session, out)
        ok = session.wait('text:OK', 2)
        if ok is not None:
            title = session.find(*session.by('rid:alertTitle'))
            out(f'  answered {session.text_of(title) if title else "a notice"!r} with OK')
            session.click(ok)
        if time.monotonic() - t0 > 90:
            raise NotPrepared('no start screen')
    r = steps.Runner(session, adb, out)
    r.run([('tap', 'rid:start_open_file'), ('tap', 'text:System file picker'), ('waitfor', 'desc:Show roots', 30)], {})
    picker_in_download(session, r, out)
    for _ in range(4):
        if session.wait('rid:start_open_file', 2) is not None:
            break
        session.key(4)
    if session.wait('rid:start_open_file', 5) is None:
        raise NotPrepared('not back at the start screen')
    out('  app data: ' + ' '.join(adb('shell', f'cd /data/data/{PKG} && ls -R no_backup files shared_prefs 2>&1').split()))
    stored = adb('shell', f'cat /data/data/{PKG}/shared_prefs/{PKG}_preferences.xml')
    out('  preferences stored: ' + ' '.join(f'{k}={v or t.strip()}' for k, v, t in re.findall(
        r'<\w+ name="([^"]+)"(?: value="([^"]*)")?\s*/?>([^<]*)', stored)))
    if HOW[state] == 'device':
        # Nothing stored, as the states `none` and `none-pin` have it.
        not_started(out, PKG, 'allow')


VERSIONS = {}


def installed_apk(pkg):
    apk = adb('shell', 'pm', 'path', pkg).split('\n')[0].replace('package:', '').strip()
    return adb('shell', 'sha256sum', apk).split(' ')[0] if apk else ''


def programs_in_place(progs):
    """Each program the batch drives installed from its pinned file: every pinned APK of the run's
    programs held first to its hash and to its one pinned signer by the KeePassDX measurement's
    verify-apks.sh, which fails on any other answer; a program whose installed APK is not that file
    installed from it by the same measurement's install.sh, which holds the file to its pin once
    more and uninstalls the package first, so that an older release goes in where a newer one was.
    Keepass2Android is held so as well in a run that drives it alone. A run that drives KeePassDroid
    holds the three programs' APKs by the first measurement's own verify-apks.sh and
    android.sha256, which pin KeePassDroid's beside the two others, and installs from its
    install.sh. The run's programs are every program the file pins but the Keepass2Android releases
    the run does not drive (--k2a)."""
    scripts = KPDS if 'kpd' in progs else KPDX
    pins = {w[1].split('/')[0]: w[0] for w in (x.split() for x in Path(scripts + '/android.sha256').read_text().splitlines()
                                              if x.strip() and not x.startswith('#'))}
    if PROGRAMS['k2a'][1] not in pins:
        raise RuntimeError(f'{PROGRAMS["k2a"][1]} is not pinned in {os.path.basename(scripts)}/android.sha256')
    names = [n for n in pins if n != 'sdk' and not (n.startswith('k2a-') and n != PROGRAMS['k2a'][1])]
    v = sh(scripts + '/verify-apks.sh', *names)
    for ln in v.splitlines():
        say('  ' + ln)
    if 'MISMATCH' in v or 'NOT FETCHED' in v or 'NOT PINNED' in v or v.count('SIGNER MATCH') != len(names):
        raise RuntimeError('verify-apks.sh did not hold the pinned APKs')
    for prog in sorted(progs):
        pkg, name = PROGRAMS[prog]
        got = installed_apk(pkg)
        if got != pins[name]:
            say(f'{pkg}: installed apk sha256 {got or "none"}, not the pinned file: installed from it')
            say(sh(scripts + '/install.sh', name, 'replace'))
            got = installed_apk(pkg)
            if got != pins[name]:
                raise RuntimeError(f'{pkg}: the installed apk is not the pinned file')
        v = adb('shell', 'dumpsys', 'package', pkg)
        VERSIONS[prog] = re.search(r'versionName=(\S+)', v).group(1)
        say(f'{pkg} installed: ' + ' '.join(x.strip() for x in v.splitlines() if 'versionName' in x or 'versionCode' in x))
        say(f'{pkg} installed apk sha256 {got}' + (' (the pinned file)' if got == pins[name] else ''))


def stat(path):
    """A device file's size and time, as replace.sh prints them."""
    return adb('shell', 'stat', '-c', "'%s bytes, mtime %y'", path).strip()


def server_for(state, kind, out):
    """The server a kind of case reaches, running and not frozen, the other server stopped: a case
    may have stopped or frozen its server and failed before starting or thawing it again. A case
    of the kind `sftp` has rclone's SFTP server started beside its WebDAV server."""
    script = SERVERS[kind][0]
    if state.get('server') not in (None, script):
        out(sh(state['server'], 'stop'))
    if state.get('server') == script:
        sh(script, 'thaw')
    out(sh(script, 'start'))
    state['server'] = script
    if kind == 'sftp':
        out(sh(script, 'sftp-start'))


CASES = {**k2a_cases.CASES, **k2a_bg_cases.CASES, **kpdx_cases.CASES, **kpd_cases.CASES, **bins_cases.CASES}


def keep_base(state, tag, work, name, opened_sha, what, out):
    """KEEP=<base>[:<file>]: the file the case left (its opened file, or the file of its work
    directory named) made the base <base> for the cases after it, as the KeePassDX measurement made
    its DX* bases of its own runs' files. Kept only when the program wrote it (its hash other than
    the opened base's: a merge that never ended leaves it as given) and no earlier case of the run
    made that base."""
    base, _, file = what.partition(':')
    src = f'{work}/{file or name + ".kdbx"}'
    dst = f'{W}/files/bases/{base}.kdbx'
    if base in state['kept']:
        out(f'not kept as the base {base}: {state["kept"][base]} made it')
    elif not os.path.exists(src):
        out(f'not kept as the base {base}: no {os.path.basename(src)}')
    elif not file and sha(src) == opened_sha:
        out(f'not kept as the base {base}: the file is the opened base as given, not written')
    else:
        shutil.copy(src, dst)
        os.makedirs(f'{W}/work/bases', exist_ok=True)
        shutil.copy(src, f'{W}/work/bases/{base}.kdbx')
        state['kept'][base] = tag
        out(f'kept as the base {base}: {os.path.basename(src)} sha256 {sha(src)}')
        say(f'the base {base} made by {tag}')


def forget_pulled(prog, tag):
    """An earlier run's pulled file of the tag and its manifest line taken away as the case starts,
    so that a case that leaves no file leaves none for the reading, where an earlier run's file
    would be read for a case that failed."""
    for t in (tag, tag + '-cache'):
        p = f'{W}/files/pulled/{prog}/{t}.kdbx'
        if os.path.exists(p):
            os.remove(p)
    man = f'{W}/files/pulled/manifest.txt'
    if os.path.exists(man):
        keep = [x for x in Path(man).read_text().splitlines()
                if x and not any(x.startswith(f'{prog} {t} ') for t in (tag, tag + '-cache'))]
        with open(man, 'w') as f:
            f.write('\n'.join(keep) + ('\n' if keep else ''))


def pulled(work, names):
    """The names among the files a case's pull was to leave in its work directory that it did not
    leave: a pull that left nothing fails the case."""
    return [n for n in names if not (os.path.isfile(f'{work}/{n}') and os.path.getsize(f'{work}/{n}'))]


def one_case(state, reset, case, opened, arriving, tag, given=None):
    kind, start, routine = CASES[case]
    program = PROGRAM.get(start, 'k2a')
    pkg = PROGRAMS[program][0]
    prog = PROG.get(kind, program)
    work = f'{W}/work/runs/{prog}/{tag}'
    shutil.rmtree(work, ignore_errors=True)
    os.makedirs(work)
    os.makedirs(f'{W}/out/runs/{prog}', exist_ok=True)
    os.makedirs(f'{W}/files/pulled/{prog}', exist_ok=True)
    forget_pulled(prog, tag)
    bases = W + '/files/bases'
    given = given or {}
    times = []
    rc = 0
    with open(f'{W}/out/runs/{prog}/{tag}.log', 'w', encoding='utf-8') as lg:
        def out(m):
            lg.write(m + '\n')
            lg.flush()
        # ROUTINE on the batch line: the routine the case runs, named after the tag on the first
        # line, with the program's version, which the KeePassDX measurement's check reads there.
        named = f' routine={given["ROUTINE"]}' if 'ROUTINE' in given else ''
        version = f' (versionName={VERSIONS.get(program, "?")})' if 'ROUTINE' in given else ''
        word, word2 = WORDS.get(kind, ('opened', 'arriving'))
        if kind in SY and 'ROUTINE' in given:
            # `sync <tag> routine=<routine> <VAR=value...> (versionName=...)`, which the background
            # measurement's check reads, then this harness's own words, the pace among them. A case
            # run under an attempt's tag names there the run its file is named after
            # (NAME=kpg-<run>).
            run_tag = given['NAME'][4:] if given.get('NAME', '').startswith('kpg-') else tag
            out(f'### {utc()} sync {run_tag}{named}' + ''.join(f' {k}={v}' for k, v in given.items()
                                                               if k not in ('ROUTINE', 'PACE', 'NAME'))
                + f'{version} {case} {prog} {word}={opened} {word2}={arriving} reset={reset} state={start}'
                + (f' PACE={given["PACE"]}' if 'PACE' in given else ''))
        else:
            out(f'### {utc()} {case} {prog} {tag}{named} {word}={opened} {word2}={arriving} reset={reset} state={start}'
                + ''.join(f' {k}={v}' for k, v in given.items()) + version)
        # A base a case of the run makes (KEEP), which a later case opens or merges: the case is
        # not run when no case made it.
        missing = [b for b in (opened, arriving) if b != '-' and not os.path.exists(f'{bases}/{b}.kdbx')]
        if missing:
            out(f'NOT RUN: no base {" ".join(missing)}; no case of this run made it')
            out(f'### case rc=2 {utc()}')
            say(f'CASE {utc()} {prog} {tag}: rc=2, not run: no base {" ".join(missing)}')
            return 1
        passes(state)
        # Where the case's parts begin, for a pass that comes during the case (RUN.md 5.7).
        begun = {'load': time.time()}
        t0 = time.monotonic()
        if reset == 'snapshot':
            # The program is stopped first, which closes its connections. The emulator's network
            # side keeps a connection across a load while the device, taken back, knows nothing
            # of it; the program's next connection leaves from the same port, and where its
            # sequence numbers start below the kept connection's it is never answered
            # (RUN.md 5.7). Both programs: a merge that never ended leaves KeePassDX busy.
            # An emulator that ended (or hung) since the last load, in a case's steps or between
            # two cases, is started again first.
            why = gone(state)
            if why:
                restart(state, out, why + ' before the load of ' + tag)
            for p in (PKG, DX, KPD):
                adb('shell', 'am', 'force-stop', p)
            time.sleep(0.5)
            # What a load costs and why: the share of the snapshot's memory file in the page
            # cache before it, what was warmed and in how long, what the emulator then read from
            # the disk, the console's wait and adb's. The file is read whole at every load
            # (RUN.md 5.7).
            snap = SNAPS[start]
            avd = AVD_DIR
            ram = f'{avd}/snapshots/{snap}/ram.bin'
            for attempt in (1, 2, 3):
                cached = cached_share(ram)
                disk0 = read_bytes(state['emu'])
                # Windows takes the pages of WSL that hold only zeros back in a pass about every
                # 15 minutes, and the first touch of each afterwards waits on the host; a load
                # touches about 1 GB of them one page at a time, 15 to 22 s after a pass (RUN.md
                # 5.7). After a pass the watch's canary marks, the emulator's memory and
                # the snapshot's device state in the page cache are read first by eight threads
                # together (warm.py), unless the batch line has WARM=off.
                passed = state['watch'].since(state['loaded'])
                cold = given.get('WARM') == 'off'
                warmed, warmed_mb = (warm(state['emu'], f'{avd}/cache.img.qcow2', snap) if passed and not cold
                                     else (0, 0))
                state['loaded'] = time.time()
                t1 = time.monotonic()
                try:
                    out(adb('emu', 'avd', 'snapshot', 'load', snap).strip())
                except subprocess.TimeoutExpired:
                    out('the console did not answer the load in 180 s')
                t2 = time.monotonic()
                try:
                    wait_adb(state['proc'])
                    break
                except RuntimeError as e:
                    # The emulator ends in a load at times, its crash handler writing "no stack
                    # mapping", or by a SIGSEGV (exit -11) (RUN.md 5.7): started again, cold, it
                    # finds the snapshots where the run saved them, and the load is made again, up
                    # to three times. A load that leaves adb unanswered for 240 s with the
                    # emulator still running is the same, the emulator stopped first.
                    if attempt == 3:
                        raise
                    hung = state['proc'].poll() is None
                    out(f'the load failed: {e}')
                    restart(state, out, f'{"hung" if hung else "ended"} in the load of {tag}')
            out(f'load: ram.bin {cached}% in the page cache before, '
                f'{"a pass" if passed else "no pass"} since the load before, {warmed_mb} MB warmed in {warmed:.1f} s'
                f'{" (WARM=off)" if cold else ""}, '
                f'{(read_bytes(state["emu"]) - disk0) // 2**20} MB read from the disk, '
                f'console {t2 - t1:.1f} s, adb {time.monotonic() - t2:.1f} s')
            # A load brings back the clock of the moment the snapshot was saved, and the device
            # does not set it again: set to the host's, as a device that had stayed on would be.
            out(f"device clock {adb('shell', 'date -u +%Y-%m-%dT%H:%M:%S').strip()}, host {utc()}")
            out('device clock set: ' + adb('shell', 'date -u ' + datetime.now(UTC).strftime('%m%d%H%M%Y.%S')).strip())
            times.append(('snapshot load', time.monotonic() - t0))
            t0 = time.monotonic()
            if not alive(state['session']):
                state['session'] = new_session(AGAIN)
                out(f'new session after the load ({time.monotonic() - t0:.1f} s)')
            times.append(('session', time.monotonic() - t0))
            out(f'state {start} as its preparation left it: {PREPARED.get(start, "not prepared in this run")}, '
                f'long press after {adb("shell", "settings", "get", "secure", "long_press_timeout").strip()} ms, '
                f'process {adb("shell", "pidof", PROGRAMS[program][0]).strip() or "none"}')
        else:
            if not alive(state['session']):
                state['session'] = new_session(AGAIN)
                out(f'new session ({time.monotonic() - t0:.1f} s)')
            prep(state['session'], out, start)
            times.append(('app reset', time.monotonic() - t0))
        session = state['session']
        t1 = time.monotonic()
        begun['file'] = time.time()
        # NAME on the batch line: the file's name, for a case run under an attempt's tag
        # (`<tag>-attempt<n>`) whose file is named after its run.
        name = given.get('NAME') or (f'kpg-{tag}' if kind in ('dav', *SY) else f'{prog}-{tag}')
        ctx = {'SNAME': name + '.kdbx', 'PW': PW, 'DAVPW': DAVPW, 'ENTRY': 'phone-entry', 'K': K, 'F': HERE,
               'SRC': f'{bases}/{arriving}.kdbx', 'SRCSHA': sha(f'{bases}/{arriving}.kdbx') if arriving != '-' else '',
               'OPENEDSHA': sha(f'{bases}/{opened}.kdbx'), 'DAVROOT': W + '/server/root',
               'DAVLOG': W + '/out/' + SERVERS.get(kind, SERVERS['dav'])[1], 'BASES': bases, 'TAG': tag,
               'OUT': work, 'ARRIVING': arriving, 'PKG': pkg, **given, 'NAME': name}
        dev = f'/sdcard/Download/{name}.kdbx'
        if kind not in ('dav', *SY):
            out(adb('push', f'{bases}/{opened}.kdbx', dev).strip())
            got = adb('shell', 'sha256sum', dev).split(' ')[0]
            if kind == 'B':
                # The kind `B`: the target alone in Download; the case's steps push the arriving
                # copy, beside it or over it.
                out(f'target sha256 {got}')
            elif kind == 'ow':
                # The kind `ow`: the opened file's time set to the device's clock less 600 s, so
                # that a replacement "later" can take the clock itself.
                adb('shell', 'rm -f /data/local/tmp/ow-ref')
                ago = int(adb('shell', 'date', '+%s').strip()) - 600
                adb('shell', 'touch', '-d', datetime.fromtimestamp(ago, UTC).strftime('%Y-%m-%dT%H:%M:%SZ'), dev)
                out(f'given {stat(dev)} sha256 {got}')
            elif kind == 'main':
                out(f"opened sha256 {got}, given {ctx['OPENEDSHA']}")
            else:
                out(f'pushed sha256 {got}')
        else:
            server_for(state, kind, out)
            os.makedirs(ctx['DAVROOT'], exist_ok=True)
            for f in os.listdir(ctx['DAVROOT']):
                os.remove(os.path.join(ctx['DAVROOT'], f))
            if kind in SY:
                # The kinds `sy` and `sftp`: the opened copy put on the server as the desktop's
                # synchronizer puts it, written beside and renamed over (srv-put.sh), its lines
                # logged.
                out(sh(K + '/srv-put.sh', name + '.kdbx', f'{bases}/{opened}.kdbx'))
            else:
                out(sh(K + '/dav.sh', 'put', name + '.kdbx', f'{bases}/{opened}.kdbx'))
            wait_server(out)
            out('the way to the server: ' + ' '.join(adb('shell', 'ip route get 10.0.2.2').split()))
            if kind == 'sftp':
                out('the SFTP server from the device: ' + (adb(
                    'shell', 'toybox nc -w 2 10.0.2.2 2022 </dev/null | head -1', timeout=15).strip() or 'no answer'))
        if kind in SY:
            # The device log cleared at the start, its fatal exceptions kept at the end, for every
            # case of the kinds `sy` and `sftp`.
            adb('logcat', '-c')
        if arriving != '-':
            out(f"arriving sha256 {ctx['SRCSHA']}")
        times.append(('the file put in place', time.monotonic() - t1))
        t2 = time.monotonic()
        begun['steps'] = time.time()
        pace = None
        if 'PACE' in given:
            # PACE=<name>: the case's pace, the moments its steps are kept apart by (pace.py).
            pace = load_pace(f'{HERE}/pace/{given["PACE"]}.txt')
            out(f'paced to the steps of pace/{given["PACE"]}.txt, {len(pace)} steps')
        try:
            # A case carrying its routine's name (ROUTINE) logs a press with its center and label
            # as well, as the KeePassDX measurement's check reads it (steps.py); a `sy` or `sftp`
            # case its waits and checks in its step labels' words, as the background measurement's
            # check reads them.
            steps.Runner(session, adb, out, kpy='ROUTINE' in given, waits='ROUTINE' in given and kind in SY,
                         pace=pace).run(routine(ctx) if callable(routine) else routine, ctx)
        except (steps.Failed, wd.WebDriverError, OSError) as e:
            out(f'[{utc()}] FAILED: {e}')
            rc = 1
            # What the system logged about the program meanwhile: a process that died, a kill for
            # memory, a crash.
            for ln in adb('logcat', '-d', '-v', 'time', '-t', '4000').splitlines():
                if re.search(r'(keepass2android|kunzisoft).*(died|kill|crash|ANR)|lowmemorykiller|lmkd|FATAL EXCEPTION|'
                             r'Process (keepass2android|com\.kunzisoft)', ln, re.IGNORECASE):
                    out('  logcat: ' + ln[:220])
            out('  memory: ' + ' '.join(adb('shell', 'head -3 /proc/meminfo').split()))
            # The whole system log beside the step log, for a failure the lines above do not
            # explain. It names this device's paths and packages and is not for committing.
            with open(f'{W}/out/runs/{prog}/{tag}.logcat', 'w', encoding='utf-8') as f:
                f.write(adb('logcat', '-d', '-v', 'threadtime'))
            # And the device's network as it stands: its addresses and namespaces, the way to the
            # host, its TCP sockets and what its connection tracking holds for the server's port.
            with open(f'{W}/out/runs/{prog}/{tag}.net', 'w', encoding='utf-8') as f:
                asked = ('ip -4 -o addr show', 'ip route get 10.0.2.2', 'ip netns list', 'ss -tan',
                         'grep 8080 /proc/net/nf_conntrack', 'ip netns exec router ip -4 -o addr show',
                         'ip netns exec router ss -tan', 'ip netns exec router grep 8080 /proc/net/nf_conntrack',
                         'ip netns exec router iptables-save', 'iptables-save')
                f.writelines(f'## {c}\n' + adb('shell', f"su 0 sh -c '{c}' 2>&1") + '\n' for c in asked)
        times.append(('the steps', time.monotonic() - t2))
        t3 = time.monotonic()
        begun['pull'] = time.time()
        if 'LOGCAT' in given:
            # LOGCAT=<file>: the program's own process's lines of the device log, kept in out/<file>
            # as the KeePassDX measurement kept the refusal's (logs\logcat-B41unk.txt), whatever
            # the case's outcome; layout.py puts it into the family's logs\.
            pid = adb('shell', 'pidof', pkg).split()
            with open(f'{W}/out/{given["LOGCAT"]}', 'w', encoding='utf-8') as f:
                f.write(adb('logcat', '-d', '-v', 'time', '--pid=' + pid[0]) if pid else '')
            out(f'the device log of {pkg} (pid {" ".join(pid) or "none"}) kept as {given["LOGCAT"]}')
        got = None
        if kind in ('op', 'ow', 'B'):
            # The kinds `op`, `ow` and `B` after the steps: 2 s, as the measurements' runs waited,
            # then the files pulled, as the kinds `sy` and `sftp` wait 2 s below.
            time.sleep(2)
        if kind == 'explore':
            pass
        elif kind in SY:
            # The kinds `sy` and `sftp` after the steps: 2 s, the server's file and the cache
            # stated, the server's file copied, the cache and the local backup pulled, the server's
            # directory listed. And the device log's fatal exceptions in <tag>.logcat.txt beside
            # the step log, kept for every case, and the line counting them written in the step
            # log where the batch line has RUNSY=2, which the background measurement's check reads.
            time.sleep(2)
            server_for(state, kind, out)
            out(sh(K + '/srv-stat.sh', name + '.kdbx', 'end'))
            if os.path.exists(f"{ctx['DAVROOT']}/{name}.kdbx"):
                shutil.copy(f"{ctx['DAVROOT']}/{name}.kdbx", f'{work}/server.kdbx')
            out(sh(K + '/pull-cache.sh', work, 'cache'))
            fatal = sh('-c', f'"{ADB}" logcat -d -v time | grep -E -A12 "FATAL EXCEPTION|DuplicateUuids" | head -60')
            with open(f'{W}/out/runs/{prog}/{tag}.logcat.txt', 'w', encoding='utf-8') as f:
                f.write(fatal + '\n' if fatal else '')
            n = fatal.count('FATAL EXCEPTION')
            if given.get('RUNSY') == '2':
                out(f'logcat: {n} fatal exception(s) in the run')
            say(f'  {tag}: {n} fatal exception(s) in the device log')
            out(sh('-c', f"ls -la {ctx['DAVROOT']}/"))
            expected = ['server.kdbx', 'cache.kdbx']
        elif kind != 'dav':
            out(adb('shell', 'ls', '-l', '--full-time', '/sdcard/Download/'))
            on_device = adb('shell', 'ls /sdcard/Download/').split()
            for f in on_device:
                out(f"device {f} sha256 {adb('shell', 'sha256sum', '/sdcard/Download/' + f).split(' ')[0]} "
                    f"{stat('/sdcard/Download/' + f)}")
                out(adb('pull', '/sdcard/Download/' + f, f'{work}/{f}').strip())
            got = f'{work}/{name}.kdbx'
            # Every file the device holds, the opened file among them, pulled.
            expected = sorted(set(on_device) | {f'{name}.kdbx'})
        else:
            out(sh(K + '/dav.sh', 'stat', name + '.kdbx', 'end'))
            if os.path.exists(f"{ctx['DAVROOT']}/{name}.kdbx"):
                shutil.copy(f"{ctx['DAVROOT']}/{name}.kdbx", f'{work}/server.kdbx')
            out(sh(K + '/pull-cache.sh', work, 'cache'))
            got = f'{work}/server.kdbx'
            expected = ['server.kdbx', 'cache.kdbx']
        missing = pulled(work, expected) if kind != 'explore' else []
        if missing and rc == 0:
            out(f'[{utc()}] FAILED: nothing pulled of {" ".join(missing)}')
            rc = 1
        elif missing:
            # A case that failed already, at a step before its file was there (an attempt's case
            # that never opens its file): what it left is named, and it fails once.
            out(f'nothing pulled of {" ".join(missing)}')
        if rc == 0 and 'KEEP' in given:
            keep_base(state, tag, work, name, ctx['OPENEDSHA'], given['KEEP'], out)
        # A pass during the case: whatever the case touched of pages Windows took back waited on
        # the host, as the case waited through a stall of the machine; a case whose timing is its
        # observation is run again (RUN.md 5.7).
        overlap = [(when, next(p for p, at in reversed(begun.items()) if at <= when))
                   for when, _ in state['watch'].since(begun['load'])]
        for when, where in overlap:
            out(f"A PASS at {moment(when)}, in the case's {PARTS[where]}: the canary's zeros read slow "
                'against its random bytes; where the timing is what the case observes, run it again')
        if overlap:
            state['overlapped'].append(f'{tag} ({", ".join(PARTS[w] for _, w in overlap)})')
        out(f'### case rc={rc} {utc()}')
        times.append(('the pull', time.monotonic() - t3))
    if rc == 0 and got and os.path.exists(got):
        shutil.copy(got, f'{W}/files/pulled/{prog}/{tag}.kdbx')
        lines = [f'{prog} {tag} {opened}' + (f' {arriving}' if arriving != '-' else '')]
        if kind == 'dav' and os.path.exists(f'{work}/cache.kdbx'):
            shutil.copy(f'{work}/cache.kdbx', f'{W}/files/pulled/{prog}/{tag}-cache.kdbx')
            lines.append(f'{prog} {tag}-cache {opened}' + (f' {arriving}' if arriving != '-' else ''))
        man = f'{W}/files/pulled/manifest.txt'
        keep = []
        if os.path.exists(man):
            keep = [x for x in Path(man).read_text().splitlines() if x and not any(x.startswith(f'{prog} {t} ') for t in (tag, tag + '-cache'))]
        with open(man, 'w') as f:
            f.write('\n'.join(keep + lines) + '\n')
    total = sum(d for _, d in times)
    say(f'CASE {utc()} {prog} {tag}: rc={rc}, {total:.1f} s: ' + ', '.join(f'{n} {d:.1f} s' for n, d in times)
        + ''.join(f'; A PASS at {moment(when)} in its {PARTS[where]}' for when, where in overlap))
    return rc


# What a request to the Appium session raises where the session stopped answering, by its type:
# wd.py's urlopen raises URLError for a connection refused or a request it could not send,
# TimeoutError for an answer not begun within the request's bound, and ConnectionError or
# HTTPException for an answer broken off. Nothing else in a case reaches a server over the network.
SILENT = (TimeoutError, ConnectionError, urllib.error.URLError, http.client.HTTPException)
# What a case raises by an answer, not by a silence, where the emulator ended under it: the
# driver's error, as Appium answers a new session for a device that has gone, and adb's error read
# where a number was asked for (the device's clock of the kind `ow`). A defect of the harness's own
# raises the same, so these fail the case only with the emulator found ended or hung.
ANSWERED = (wd.WebDriverError, ValueError)


def request_of(e):
    """The request to the session that `e` came out of, as `POST /session`, read from wd.py's frame
    in its traceback."""
    tb = e.__traceback__
    while tb is not None:
        if tb.tb_frame.f_code is wd.Session._call.__code__:
            return f"{tb.tb_frame.f_locals['method']} {tb.tb_frame.f_locals['path']}"
        tb = tb.tb_next
    return 'a request'


def guarded(state, reset, c):
    """A case, as `one_case` runs it, failed where the device, adb or the Appium session stopped
    answering under it, whatever form that took: an adb call left unanswered past its bound, a
    request to the session left unanswered or its connection refused or broken (`SILENT`), or an
    error answer (`ANSWERED`) with the emulator found ended or hung (`gone`). The run's loop answers
    such a case as any case the emulator ended or hung under (RUN.md 5.7). Anything else is a defect
    of the harness's own and ends the run."""
    try:
        return one_case(state, reset, *c)
    except subprocess.TimeoutExpired as e:
        what = (f'the device left `{" ".join([os.path.basename(e.cmd[0]), *e.cmd[1:3]])}` unanswered for '
                f'{e.timeout:.0f} s')
    except TimeoutError as e:
        what = f'the Appium session left `{request_of(e)}` unanswered past its bound ({str(e) or "timed out"})'
    except SILENT as e:
        what = f'the connection to the Appium session failed at `{request_of(e)}` ({type(e).__name__}: {e})'
    except ANSWERED as e:
        why = gone(state)
        if not why:
            raise
        what = f'the emulator {why}, the case ending in {type(e).__name__}: {str(e)[:200]}'
    say(f'CASE {utc()} {c[3]}: rc=1, {what}')
    return 1


def main(argv):
    global LOG
    reset = 'snapshot'
    while argv[:1] in (['--reset'], ['--k2a']):
        if argv[0] == '--reset':
            reset = argv[1]
        else:
            PROGRAMS['k2a'] = (PKG, 'k2a-' + argv[1])
        argv = argv[2:]
    os.makedirs(W + '/out', exist_ok=True)
    stamp = datetime.now(UTC).strftime('%Y%m%dT%H%M%SZ')
    with open(f'{W}/out/run-{stamp}.log', 'w', encoding='utf-8') as LOG:
        return run_cases(argv, reset, stamp)


def run_cases(argv, reset, stamp):
    """The run itself, `say` writing to the run's log."""
    cases = []
    for b in argv:
        for ln in Path(b).read_text(encoding='utf-8').splitlines():
            if ln.strip() and not ln.startswith('#'):
                words = ln.split()
                given = dict(w.split('=', 1) for w in words[4:])
                cases.append((*words[:4], given))
    # The starting states the cases name, each prepared once, in the order the batch first needs it.
    starts = list(dict.fromkeys(CASES[c[0]][1] for c in cases))
    say(f'run {stamp}: {len(cases)} cases, reset by {reset}, states {" ".join(starts)}, '
        f'Keepass2Android {PROGRAMS["k2a"][1][4:]}')
    # A base a case makes (KEEP) is made in this run or not at all: an earlier run's copy is gone.
    for c in cases:
        if 'KEEP' in c[4]:
            base = c[4]['KEEP'].partition(':')[0]
            for f in (f'{W}/files/bases/{base}.kdbx', f'{W}/work/bases/{base}.kdbx'):
                if os.path.exists(f):
                    os.remove(f)
    part('emulator')
    # ANDROID_SNAPSHOT_COMPRESS=0: the snapshot's memory is saved uncompressed. The emulator
    # compresses it where the disk reports itself as rotational, as WSL's virtual disks do, and a
    # compressed snapshot is loaded a page at a time through a thread pool, about 40 s here
    # (RUN.md 5.7).
    # KPG_EMULATOR_FLAGS: flags added for one run, as `-tcpdump <file>` to keep the device's packets.
    # The watch: a canary of random bytes and zeros looked at every 2 s, which marks each look
    # where its zeros read slow against its bytes, as in a pass in which Windows takes WSL's
    # zero-filled pages back (warm.py, RUN.md 5.7); `loaded`, the moment of the last load.
    state = {'session': None, 'stamp': stamp, 'starts': 0, 'kept': {},
             'states': starts if reset == 'snapshot' else [], 'watch': Watch(), 'loaded': time.time(),
             'logged': 0, 'overlapped': []}
    emulator(state)
    appium = None
    failed = 0
    try:
        booted, ok = wait_boot(600)
        say(booted)
        if not ok:
            raise RuntimeError('the emulator did not boot at the start of the run')
        with open(f"/proc/{state['emu']}/comm") as f:
            say(f"emulator process {state['emu']}: {f.read().strip()}")
        # The emulator's version, logged so that every run names the emulator it ran on.
        v = subprocess.run([SDK + '/emulator/emulator', '-version'], capture_output=True, text=True, errors='replace',
                           timeout=60, check=False)
        say('emulator ' + ((v.stdout + v.stderr).strip().splitlines() or ['?'])[0])
        programs_in_place({PROGRAM.get(CASES[c[0]][1], 'k2a') for c in cases})
        if any(CASES[k[0]][0] in SERVERS for k in cases) and not DAVPW:
            raise RuntimeError('KPG_DAV_PASSWORD is not set')
        if any(CASES[k[0]][0] in SY for k in cases):
            # rclone as fetch-rclone.sh held it, and the SHA256SUMS it was held to, beside the
            # run's server log, where layout.py finds them for a record's `server\`.
            say(sh(HERE + '/rclone.sh', 'version'))
            shutil.copy(W + '/rclone/spikes/storage/android/server/rclone-dl/SHA256SUMS', W + '/out/rclone-SHA256SUMS')
            chmod_probes()
        part('driver')
        appium = appium_up()
        state['session'] = new_session(CAPS)
        for s in starts if reset == 'snapshot' else starts[:1]:
            part('prep ' + s)
            prep(state['session'], say, s)
            if reset == 'snapshot':
                part('snapshot-save ' + s)
                say(adb('emu', 'avd', 'snapshot', 'save', SNAPS[s]).strip())
        part('cases')
        for c in cases:
            rc = guarded(state, reset, c)
            # A case that failed with the emulator ended or hung under it is the emulator's
            # failure, not the program's answer: its log kept beside as <tag>.log.ended, the case
            # is run again, the emulator started again first by the next load (RUN.md 5.7).
            why = gone(state) if rc and reset == 'snapshot' else None
            if why:
                prog = PROG.get(CASES[c[0]][0], PROGRAM.get(CASES[c[0]][1], 'k2a'))
                log = f'{W}/out/runs/{prog}/{c[3]}.log'
                if os.path.exists(log):
                    os.replace(log, log + '.ended')
                say(f'the emulator {why} in the case {c[3]}: the case run again')
                rc = guarded(state, reset, c)
            failed += rc
        part('cases-done')
    finally:
        try:
            # The PIN lives in the device's storage, which outlives the run: taken away.
            if any(STATES[s][1] for s in starts):
                pin(say, False)
            if reset == 'snapshot':
                for s in starts:
                    adb('emu', 'avd', 'snapshot', 'delete', SNAPS[s])
            if state['session'] is not None:
                state['session'].quit()
            for p in DRIVER_PACKAGES:
                adb('uninstall', p)
            for script in sorted({s for s, _ in SERVERS.values()}):
                sh(script, 'stop')
            sh(HERE + '/rclone.sh', 'sftp-stop')
        finally:
            if appium is not None:
                appium.terminate()
            adb('emu', 'kill')
            try:
                state['proc'].wait(60)
            except subprocess.TimeoutExpired:
                state['proc'].kill()
            adb('kill-server')
            part('stopped')
    passes(state)
    say(f'{len(cases)} cases, {failed} failed')
    # The cases a pass came during, each to be run again where its timing is what it observes.
    say(f'{len(state["overlapped"])} cases a pass came during' + ''.join(f'\n  {c}' for c in state['overlapped']))
    return 1 if failed else 0


if __name__ == '__main__':
    sys.exit(main(sys.argv[1:]))
