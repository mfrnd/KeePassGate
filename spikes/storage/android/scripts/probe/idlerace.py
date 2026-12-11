#!/usr/bin/env python3
# cspell:ignore idlerace SIGSTOP SIGCONT urandom gmtime okhttp
"""rclone's WebDAV server held as the background cases hold it, with a kept-alive connection whose
idle time runs out while the server is stopped: is the request that arrived in the stop read at the
thaw, or the connection closed?

    python3 idlerace.py <rclone> <out dir> idle | race <rounds> | control <rounds>

Each server is rclone serve webdav on a port of its own (8081 and up), its flags rclone.sh's but the
address. `idle`: one request, then the connection left alone, the time until rclone closes it.
`race`: per server, a request answered, 40 s, SIGSTOP, 36 s, a second request on the same
connection, 21 s, SIGCONT, as the case's freeze, save and thaw fall after the open's last request;
then what the connection gives: an answer, a reset, a close or nothing in 10 s. `control`: the same
with the thaw 25 s after the first answer, before any idle limit. Six servers run side by side,
started 3 s apart.
"""
import os
import signal
import socket
import subprocess
import sys
import threading
import time

R, OUT, MODE = sys.argv[1], sys.argv[2], sys.argv[3]
ROUNDS = int(sys.argv[4]) if len(sys.argv) > 4 else 1
ROOT = OUT + '/root'
os.makedirs(ROOT, exist_ok=True)
with open(ROOT + '/x.bin', 'wb') as f:
    f.write(os.urandom(2048))
LOCK = threading.Lock()


def say(m):
    with LOCK:
        print(f'{time.strftime("%H:%M:%S", time.gmtime())}.{int(time.time() * 1000) % 1000:03d} {m}', flush=True)


def request(port):
    return (f'GET /x.bin HTTP/1.1\r\nHost: 10.0.2.2:{port}\r\nConnection: Keep-Alive\r\n'
            'Accept-Encoding: gzip\r\nUser-Agent: okhttp/4.12.0\r\n\r\n').encode()


def response(s):
    """One response off the socket: its status line, or what ended the wait."""
    buf = b''
    try:
        while b'\r\n\r\n' not in buf:
            got = s.recv(4096)
            if not got:
                return 'closed (FIN)' if not buf else 'closed mid-response'
            buf += got
        head, _, body = buf.partition(b'\r\n\r\n')
        n = 0
        for ln in head.split(b'\r\n'):
            if ln.lower().startswith(b'content-length:'):
                n = int(ln.split(b':')[1])
        while len(body) < n:
            got = s.recv(4096)
            if not got:
                break
            body += got
        return 'answered ' + head.split(b'\r\n')[0].decode()
    except ConnectionResetError:
        return 'reset (RST)'
    except TimeoutError:
        return 'nothing'


def server(port):
    p = subprocess.Popen([R, 'serve', 'webdav', ROOT, '--addr', f'127.0.0.1:{port}', '--user', 'kpg', '--pass',
                          'invented', '--dir-cache-time', '0s', '--poll-interval', '0', '--log-file',
                          f'{OUT}/rclone-{port}.log', '-v'], stdout=subprocess.DEVNULL, stderr=subprocess.STDOUT)
    for _ in range(50):
        try:
            socket.create_connection(('127.0.0.1', port), 0.2).close()
            break
        except OSError:
            time.sleep(0.1)
    return p


def idle(port):
    p = server(port)
    s = socket.create_connection(('127.0.0.1', port))
    s.sendall(request(port))
    say(f'{port} first: {response(s)}')
    t = time.monotonic()
    s.settimeout(120)
    end = response(s)
    say(f'{port} left alone: {end} after {time.monotonic() - t:.1f} s')
    p.terminate()
    p.wait()


def held(port, before_stop, stopped_before_send, send_before_thaw, rnd, results):
    p = server(port)
    s = socket.create_connection(('127.0.0.1', port))
    s.settimeout(10)
    s.sendall(request(port))
    first = response(s)
    time.sleep(before_stop)
    p.send_signal(signal.SIGSTOP)
    time.sleep(stopped_before_send)
    s.sendall(request(port))
    time.sleep(send_before_thaw)
    t = time.monotonic()
    p.send_signal(signal.SIGCONT)
    got = response(s)
    say(f'round {rnd} port {port}: first {first}; after the thaw: {got} in {time.monotonic() - t:.2f} s')
    results.append(got.split(' (')[0].split(' HTTP')[0])
    s.close()
    p.terminate()
    p.wait()


if MODE == 'idle':
    idle(8081)
    sys.exit(0)
timing = (40, 36, 21) if MODE == 'race' else (5, 10, 10)
say(f'{MODE}: answer, {timing[0]} s, SIGSTOP, {timing[1]} s, request, {timing[2]} s, SIGCONT; six servers a round')
results = []
for rnd in range(1, ROUNDS + 1):
    threads = []
    for i in range(6):
        th = threading.Thread(target=held, args=(8081 + i, *timing, rnd, results))
        th.start()
        threads.append(th)
        time.sleep(3)
    for th in threads:
        th.join()
counts = {k: results.count(k) for k in sorted(set(results))}
say(f'{MODE}: {len(results)} connections: ' + ', '.join(f'{k} {v}' for k, v in counts.items()))
