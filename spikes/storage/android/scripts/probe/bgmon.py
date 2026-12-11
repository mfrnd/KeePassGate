# cspell:ignore bgmon tcpdump netsimd wlan pids dumpsys logcat threadtime conntrack netns netpolicy dport
# cspell:ignore deviceidle jobscheduler wakefulness
"""Beside a run of the background cases, what the program, the device and the host do around the
synchronization a save starts, for what decides whether it reaches the server (RUN.md 5.8): the
case's steps are not touched, everything here is read beside them.

    python3 bgmon.py <out dir> <work dir>

As the WSL user who runs `run.py`, until `<out dir>/stop` exists. Into `<out dir>`:

- `logcat.txt`: the device log as it comes (main, system and crash, UTC with the year), taken up
  again whenever a snapshot load ends the reading, so that lines from before a load can come twice;
- `wlan0-<UTC start>.pcap`: the device's packets of port 8080 on wlan0, the program's way to
  the server, by the device's own tcpdump, the first 128 bytes of each, a file from each start of
  the device to the snapshot load that ends the capture;
- `mon.txt`, a line per change with its UTC time: the host's TCP connections to and from port
  8080 with their state and queues (`host`), the server process's state from /proc, stopped or not
  (`server`), the device's TCP sockets to port 8080 with their state, queues and owner, and the
  connection tracking of the device and of its `router` namespace for that port (`device`), each
  case's first and last line (`case`); and the moments the snapshots below were taken;
- `snap-<tag>-<point>.txt` at the press on Save of `k2a-bg-save-frozen` (`save`), at the thaw
  (`thaw`) and 5 s after it (`thaw5`): the connectivity service, the program's jobs, its alarms,
  the network policy of its user id, the idle state, the screen, the program's services.

adb is used only while its server is up, so that a call made between the run's end and this
script's stop starts no server; the host's packets are taken apart from this script (`bgmon.sh`).
"""
import os
import re
import socket
import subprocess
import sys
import threading
import time
from datetime import UTC, datetime

OUT, W = sys.argv[1], sys.argv[2]
STOP = os.path.join(OUT, 'stop')
ADB = os.path.join(os.environ.get('ANDROID_HOME', os.path.expanduser('~/android-sdk')), 'platform-tools', 'adb')
SERIAL = 'emulator-5554'
PKG = 'keepass2android.keepass2android'
TCP_STATES = {'01': 'ESTABLISHED', '02': 'SYN_SENT', '03': 'SYN_RECV', '04': 'FIN_WAIT1', '05': 'FIN_WAIT2',
              '06': 'TIME_WAIT', '07': 'CLOSE', '08': 'CLOSE_WAIT', '09': 'LAST_ACK', '0A': 'LISTEN',
              '0B': 'CLOSING'}
LOCK = threading.Lock()
MON = os.path.join(OUT, 'mon.txt')


def now():
    return datetime.now(UTC).strftime('%Y-%m-%dT%H:%M:%S.%f')[:-3] + 'Z'


def log(source, text):
    with LOCK, open(MON, 'a', encoding='utf-8') as f:
        f.writelines(f'{now()} {source} {ln}\n' for ln in text.splitlines() or [''])


def stopped():
    return os.path.exists(STOP)


def adb_up():
    try:
        socket.create_connection(('127.0.0.1', 5037), 0.5).close()
        return True
    except OSError:
        return False


def adb(*a, timeout=5):
    if not adb_up():
        return None
    try:
        r = subprocess.run([ADB, '-s', SERIAL, *a], capture_output=True, text=True, errors='replace',
                           timeout=timeout, check=False)
    except subprocess.TimeoutExpired:
        return None
    # A grep that finds nothing ends the device's command with 1: only an empty answer with an
    # error is no answer.
    return r.stdout if r.returncode == 0 or r.stdout.strip() else None


def logcat():
    """The device log, read again after each end of the reading."""
    while not stopped():
        if not adb_up():
            time.sleep(1)
            continue
        with open(os.path.join(OUT, 'logcat.txt'), 'a', encoding='utf-8', errors='replace') as f:
            f.write(f'--------- bgmon: reading from {now()}\n')
            f.flush()
            p = subprocess.Popen([ADB, '-s', SERIAL, 'logcat', '-v', 'threadtime', '-v', 'UTC', '-v', 'year',
                                  '-b', 'main', '-b', 'system', '-b', 'crash'], stdout=f, stderr=subprocess.DEVNULL)
            while p.poll() is None and not stopped():
                time.sleep(0.5)
            if p.poll() is None:
                p.terminate()
                p.wait()
        time.sleep(1)


def wlan0():
    """The device's own packets of port 8080 on wlan0, the program's way to the server, by the
    device's tcpdump, each capture until a snapshot load ends it, its first 128 bytes a packet."""
    n = 0
    while not stopped():
        if adb('shell', 'echo', 'ok', timeout=3) is None:
            time.sleep(1)
            continue
        n += 1
        with open(os.path.join(OUT, f'wlan0-{datetime.now(UTC):%Y%m%dT%H%M%S}.pcap'), 'wb') as f:
            # tcpdump's own messages go to the device's /dev/null: exec-out carries them in the
            # same stream as the packets.
            p = subprocess.Popen([ADB, '-s', SERIAL, 'exec-out', ("su 0 sh -c 'tcpdump -i wlan0 -nn -U -s 128 -w - "
                                  "tcp port 8080 2>/dev/null'")], stdout=f, stderr=subprocess.DEVNULL)
            while p.poll() is None and not stopped():
                time.sleep(0.5)
            if p.poll() is None:
                p.terminate()
                p.wait()
        log('mon', f'wlan0 capture {n} ended')
        time.sleep(1)


def hex_addr(h):
    """An address of /proc/net/tcp or tcp6 as text: IPv4 or IPv4 mapped into IPv6."""
    ip, port = h.split(':')
    b = bytes.fromhex(ip)
    if len(b) == 16:
        b = b[12:]
    return '.'.join(str(x) for x in reversed(b)) + ':' + str(int(port, 16))


def host_conns():
    r = subprocess.run(['ss', '-tanHp', '( sport = :8080 or dport = :8080 )'], capture_output=True, text=True,
                       check=False)
    rows = []
    for ln in r.stdout.splitlines():
        f = ln.split()
        if len(f) < 5 or f[0] == 'LISTEN':
            continue
        who = re.search(r'\(\("([^"]+)"', ln)
        rows.append(f'{f[0]} rq={f[1]} sq={f[2]} {f[3]} > {f[4]} {who[1] if who else "-"}')
    return sorted(rows)


def server_state():
    try:
        with open(os.path.join(W, 'out', 'rclone.pid')) as f:
            pid = f.read().strip()
        with open(f'/proc/{pid}/stat') as f:
            return f'{pid} ' + f.read().split(') ', 1)[1].split()[0]
    except (OSError, IndexError):
        return 'none'


GUEST = ("su 0 sh -c 'cat /proc/net/tcp /proc/net/tcp6 2>/dev/null | grep -i \":1F90 \"; echo ==ct; "
         "grep \"port=8080\" /proc/net/nf_conntrack 2>/dev/null; echo ==router; "
         "ip netns exec router grep \"port=8080\" /proc/net/nf_conntrack 2>/dev/null; echo ==end'")


def guest():
    out = adb('shell', GUEST, timeout=4)
    if out is None:
        return None
    rows, part = [], 'tcp'
    for ln in out.replace('\r', '').splitlines():
        if ln.startswith('=='):
            part = ln[2:]
            continue
        f = ln.split()
        if part == 'tcp' and len(f) > 8 and ':' in f[1]:
            tx, rx = f[4].split(':')
            rows.append(f'sock {TCP_STATES.get(f[3], f[3])} {hex_addr(f[1])} > {hex_addr(f[2])} '
                        f'tx={int(tx, 16)} rx={int(rx, 16)} uid={f[7]}')
        elif part in ('ct', 'router') and f:
            # The countdown of an entry's lifetime is left out, so that only a change is logged.
            rows.append(f'{part} ' + ' '.join(x for i, x in enumerate(f) if i != 4))
    return sorted(rows)


SNAP = ("dumpsys connectivity; echo ==jobs; dumpsys jobscheduler | grep -B2 -A12 " + PKG + "; echo ==alarms; "
        "dumpsys alarm | grep -B2 -A8 " + PKG + "; echo ==policy; dumpsys netpolicy | grep -i -E "
        "'uid=$U|restrict|blocked|mRestrictBackground|mRestrictPower|mDeviceIdleMode'; echo ==idle; "
        "dumpsys deviceidle | grep -E 'mState|mLightState|mScreenOn|mCharging'; echo ==power; "
        "dumpsys power | grep -E 'mWakefulness=|mDeviceIdleMode|mLightDeviceIdleMode|mIsPowered'; echo ==services; "
        "dumpsys activity services " + PKG + " | grep -E 'ServiceRecord|isForeground|startRequested|createTime'; "
        "echo ==standby; am get-standby-bucket " + PKG)


def snapshot(tag, point):
    t0 = now()
    uid = (adb('shell', 'pm', 'list', 'packages', '-U', PKG) or '').split('uid:')[-1].strip()
    out = adb('shell', f'U={uid}; ' + SNAP, timeout=30)
    with open(os.path.join(OUT, f'snap-{tag}-{point}.txt'), 'w', encoding='utf-8') as f:
        f.write(f'## {tag} {point} from {t0} to {now()}, the program\'s user id {uid}\n{out or "no answer"}\n')
    log('snap', f'{tag} {point} taken from {t0}')


def later(secs, tag, point):
    time.sleep(secs)
    snapshot(tag, point)


class Steps:
    """The newest step log of the run, read as it grows, for the moments the snapshots are taken."""

    def __init__(self):
        self.path, self.pos, self.tag = None, 0, '-'

    def newest(self):
        best = None
        root = os.path.join(W, 'out', 'runs')
        for d in os.listdir(root) if os.path.isdir(root) else []:
            for name in os.listdir(os.path.join(root, d)):
                if name.endswith('.log'):
                    p = os.path.join(root, d, name)
                    m = os.path.getmtime(p)
                    if best is None or m > best[0]:
                        best = (m, p)
        return best[1] if best else None

    def poll(self):
        p = self.newest()
        if p is None:
            return
        if p != self.path:
            # A step log already there when this script starts is read from its end, so that a
            # moment it passed is not taken again; its case is the one the log is named after.
            self.pos = os.path.getsize(p) if self.path is None else 0
            self.path, self.tag = p, os.path.basename(p)[:-4]
        with open(p, encoding='utf-8', errors='replace') as f:
            f.seek(self.pos)
            text = f.read()
            self.pos = f.tell()
        for ln in text.splitlines():
            if ln.startswith('### ') and ' case rc=' not in ln:
                m = re.match(r'### \S+ (?:sync )?(\S+)', ln)
                self.tag = os.path.basename(p)[:-4]
                log('case', f'{self.tag} begins: {ln[4:120]} ({m[1] if m else ""})')
            elif ln.startswith('### case rc='):
                log('case', f'{self.tag} ends: {ln[4:]}')
            elif 'k2a-bg-save-frozen:11 tap menu_save' in ln:
                threading.Thread(target=snapshot, args=(self.tag, 'save')).start()
            elif 'server thawed' in ln:
                threading.Thread(target=snapshot, args=(self.tag, 'thaw')).start()
                threading.Thread(target=later, args=(5, self.tag, 'thaw5')).start()


def main():
    threading.Thread(target=logcat).start()
    threading.Thread(target=wlan0).start()
    steps = Steps()
    last = {}
    log('mon', f'started, adb {"up" if adb_up() else "down"}')
    while not stopped():
        t = time.monotonic()
        try:
            steps.poll()
        except OSError as e:
            log('mon', f'step log: {e}')
        for source, rows in (('host', host_conns()), ('server', [server_state()]), ('device', guest())):
            if rows is not None and rows != last.get(source):
                log(source, '\n'.join(rows) if rows else '(none)')
                last[source] = rows
        time.sleep(max(0.0, 1.0 - (time.monotonic() - t)))
    log('mon', 'stopped')


main()
