# cspell:ignore bginst pids tcpdump wlan dport bgmon logcat threadtime conntrack dumpsys netpolicy
# cspell:ignore jobscheduler deviceidle appium
"""What `bgmon.py` and the packets kept of each case, cut to the case: one text file per case,
`<tag>.inst.txt`, for beside its step log.

    python3 bginst.py <bgmon dir> <step log dir> <out dir> [<tag> ...]

Each case's span is its step log's, from its first line to `### case rc=`. Into the file, each
part in UTC: the program's own lines of the device log (every line of a process the program ran
in), and the system's lines naming the program but those of the search app, the keyboard and the
driver (`OTHERS`), each line cut at 300 characters; the host's TCP connections to and from port
8080 and the server process's state, each change of them; the device's sockets to port 8080 and the
connection tracking of the device and of its `router` namespace, each change; at the press on Save,
at the thaw and 5 s after it, the default network and the networks' state, the program's jobs and
alarms, its network policy, the idle state, the screen and its services; and the packets of port
8080 on the host's loopback (`lo.pcap`) and on the device's wlan0 (`wlan0-*.pcap`), each by its
flags, sequence and acknowledgement numbers and length, read by tcpdump. The WSL home is written
`<home>`.
"""
import os
import re
import subprocess
import sys
from datetime import UTC, datetime, timedelta
from pathlib import Path

MON, LOGS, OUT = Path(sys.argv[1]), Path(sys.argv[2]), Path(sys.argv[3])
TAGS = sys.argv[4:]
HOME = os.path.expanduser('~')
PKG = 'keepass2android.keepass2android'
# Lines naming the program that other programs write about what is on the screen or typed: the
# search app's query lines, the keyboard's, the driver's.
OTHERS = {'QueryController', 'ConversationToQueryExtension', 'AndroidIME', 'appium', 'Monkey'}


def iso(s):
    return datetime.strptime(s.rstrip('Z')[:23], '%Y-%m-%dT%H:%M:%S.%f').replace(tzinfo=UTC)


def span(log):
    text = log.read_text(encoding='utf-8', errors='replace')
    first = re.match(r'### (\S+)', text)
    last = re.findall(r'^### case rc=\S+ (\S+)', text, re.MULTILINE)
    return iso(first[1]), iso(last[-1]) if last else iso(first[1]) + timedelta(hours=1)


def logcat(t0, t1):
    """The device log in the span: (the program's lines, the system's lines naming it)."""
    rows = []
    path = MON / 'logcat.txt'
    for ln in path.read_text(encoding='utf-8', errors='replace').splitlines() if path.exists() else []:
        m = re.match(r'(\d{4}-\d\d-\d\d \d\d:\d\d:\d\d\.\d{3}) \+0000\s+(\d+)\s+(\d+)\s+(\w)\s+(.*?)\s*: (.*)', ln)
        if not m:
            continue
        t = datetime.strptime(m[1], '%Y-%m-%d %H:%M:%S.%f').replace(tzinfo=UTC)
        if t0 <= t <= t1:
            rows.append((t, m[2], m[3], m[4], m[5], m[6]))
    seen, uniq = set(), []
    for r in rows:
        if r not in seen:
            seen.add(r)
            uniq.append(r)
    uniq.sort(key=lambda r: r[0])
    pids = {r[1] for r in uniq if r[4] == 'KP2A'}
    for r in uniq:
        m = re.search(r'Start proc (\d+):' + re.escape(PKG), r[5])
        if m:
            pids.add(m[1])
    own = [r for r in uniq if r[1] in pids]
    system = [r for r in uniq if r[1] not in pids and PKG in r[5] and r[4] not in OTHERS]

    def fmt(r):
        return f'{r[0].strftime("%H:%M:%S.%f")[:-3]} {r[1]} {r[2]} {r[3]} {r[4]}: {r[5]}'[:300]
    return [fmt(r) for r in own], [fmt(r) for r in system]


def mon(t0, t1):
    parts = {'case': [], 'host': [], 'server': [], 'device': [], 'snap': []}
    for ln in (MON / 'mon.txt').read_text(encoding='utf-8').splitlines():
        f = ln.split(' ', 2)
        if len(f) < 3 or f[1] not in parts:
            continue
        t = iso(f[0])
        if t0 - timedelta(seconds=2) <= t <= t1:
            parts[f[1]].append(f'{t.strftime("%H:%M:%S.%f")[:-3]} {f[2]}')
    return parts


def snap(tag, point):
    p = MON / f'snap-{tag}-{point}.txt'
    if not p.exists():
        return [f'(no snapshot {point})']
    out, part = [], 'connectivity'
    for ln in p.read_text(encoding='utf-8', errors='replace').replace('\r', '').splitlines():
        if ln.startswith('## '):
            out.append(ln[3:])
        elif ln.startswith('=='):
            part = ln[2:]
            out.append(f'-- {part}')
        elif part == 'connectivity':
            s = ln.strip()
            if s.startswith(('Active default network', 'NetworkAgentInfo{', 'NetworkAgentInfo [')) or \
                    re.match(r'^(Current state|Validated|Captive|Partial)', s):
                out.append('   ' + s[:400])
        elif ln.strip():
            out.append('   ' + ln.strip()[:300])
    return out


def packets(pattern, t0, t1):
    """The packets of the captures named by `pattern` in the span, in time order."""
    rows = []
    for p in sorted(MON.glob(pattern)):
        r = subprocess.run(['tcpdump', '-r', str(p), '-nn', '-tt', '-S', 'tcp port 8080'], capture_output=True,
                           text=True, errors='replace', check=False)
        for ln in r.stdout.splitlines():
            m = re.match(r'(\d+\.\d+) (.*)', ln)
            if not m:
                continue
            t = datetime.fromtimestamp(float(m[1]), UTC)
            if t0 <= t <= t1:
                rows.append((t, re.sub(r', options \[[^\]]*\]', '', m[2])))
    return [f'{t.strftime("%H:%M:%S.%f")} {body}' for t, body in sorted(rows)] or [f'(none in {pattern})']


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    logs = sorted(LOGS.glob('*.log'))
    for log in logs:
        tag = log.stem
        if TAGS and tag not in TAGS:
            continue
        t0, t1 = span(log)
        own, system = logcat(t0, t1)
        m = mon(t0, t1)
        lines = [(f'# {tag}: what bgmon.py and the packets kept of the case, '
                  f'{t0.strftime("%Y-%m-%dT%H:%M:%S")}Z to {t1.strftime("%H:%M:%S")}Z'),
                 '## the program\'s lines of the device log', *own,
                 '## the system\'s lines naming the program', *system,
                 '## the host\'s connections to and from port 8080, each change', *m['host'],
                 '## the server process\'s state (S running, T stopped), each change', *m['server'],
                 '## the device\'s sockets to port 8080 and its connection tracking, each change', *m['device'],
                 '## the snapshots', *m['snap']]
        for point in ('save', 'thaw', 'thaw5'):
            lines += [f'## at {point}', *snap(tag, point)]
        lines += ['## the packets of port 8080 on the host\'s loopback', *packets('lo.pcap', t0, t1),
                  '## the packets of port 8080 on the device\'s wlan0', *packets('wlan0-*.pcap', t0, t1)]
        text = '\n'.join(lines) + '\n'
        (OUT / f'{tag}.inst.txt').write_text(text.replace(HOME, '<home>'), encoding='utf-8')
        print(f'{tag}: {len(own)} lines of the program, {len(m["host"])} host changes, '
              f'{len(m["device"])} device changes')


main()
