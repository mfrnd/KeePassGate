"""One command to the emulator's console on port 5554, authenticated, its answer and how long it took.

    python3 console.py "<command>"
"""
import os
import socket
import sys
import time

token = open(os.path.expanduser('~/.emulator_console_auth_token')).read().strip()
s = socket.create_connection(('127.0.0.1', 5554))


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
t0 = time.time()
s.sendall(f'{sys.argv[1]}\r\n'.encode())
print(f'console {sys.argv[1]!r}: {answer().strip()!r} after {time.time() - t0:.2f} s', flush=True)
