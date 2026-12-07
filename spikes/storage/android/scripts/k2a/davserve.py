#!/usr/bin/env python3
# cspell:ignore davserve PROPFIND MKCOL gmtime usegmt displayname getlastmodified resourcetype getcontentlength getcontenttype getetag propstat multistatus
"""A WebDAV server of this run's own, from Python's standard library alone, standing in for the
rclone v1.68.2 the earlier runs served with, which is not on the machine any more.

It serves one directory to Keepass2Android's "HTTP (WebDav)" storage: OPTIONS, PROPFIND (depth 0
and 1), GET, HEAD, PUT (written beside the file and renamed over it), DELETE, MOVE and MKCOL, with
basic authentication, and logs every request with its status. It keeps no listing cache, as the
earlier runs' server was told not to. A PUT whose body ends short writes nothing; while a file
`slow-put` stands beside the served directory, a PUT's body is read 2 KiB every 0.1 s.

    python3 davserve.py <root> <port> <user> <password> <log>
"""
import base64
import email.utils
import hashlib
import os
import sys
import time
import urllib.parse
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from xml.sax.saxutils import escape

ROOT, PORT, USER, PASSWORD, LOG = sys.argv[1], int(sys.argv[2]), sys.argv[3], sys.argv[4], sys.argv[5]
ROOT = os.path.realpath(ROOT)
# While this file exists, a PUT's body is read slowly, so that a kill can land in the middle of it.
SLOW = os.path.join(os.path.dirname(ROOT), 'slow-put')


def stamp():
    return time.strftime('%Y-%m-%dT%H:%M:%S', time.gmtime()) + f'.{int(time.time() * 1000) % 1000:03d}Z'


def note(text):
    with open(LOG, 'a', encoding='utf-8') as f:
        f.write(f'{stamp()} {text}\n')


def etag(path):
    st = os.stat(path)
    return '"' + hashlib.sha256(f'{st.st_size}-{st.st_mtime_ns}'.encode()).hexdigest()[:16] + '"'


def entry(href, path):
    st = os.stat(path)
    modified = email.utils.formatdate(st.st_mtime, usegmt=True)
    name = escape(os.path.basename(path.rstrip('/')) or '/')
    if os.path.isdir(path):
        props = (f'<d:displayname>{name}</d:displayname><d:getlastmodified>{modified}</d:getlastmodified>'
                 '<d:resourcetype><d:collection/></d:resourcetype>')
    else:
        props = (f'<d:displayname>{name}</d:displayname><d:getlastmodified>{modified}</d:getlastmodified>'
                 f'<d:getcontentlength>{st.st_size}</d:getcontentlength>'
                 '<d:getcontenttype>application/octet-stream</d:getcontenttype>'
                 f'<d:getetag>{escape(etag(path))}</d:getetag><d:resourcetype/>')
    return (f'<d:response><d:href>{escape(href)}</d:href><d:propstat><d:prop>{props}</d:prop>'
            '<d:status>HTTP/1.1 200 OK</d:status></d:propstat></d:response>')


class Handler(BaseHTTPRequestHandler):
    protocol_version = 'HTTP/1.1'

    def log_message(self, fmt, *args):
        pass

    def reply(self, code, body=b'', headers=()):
        self.send_response(code)
        for k, v in headers:
            self.send_header(k, v)
        self.send_header('Content-Length', str(len(body)))
        self.end_headers()
        if body and self.command != 'HEAD':
            self.wfile.write(body)
        note(f'{self.client_address[0]} {self.command} {self.path} -> {code} ({len(body)} bytes)')

    def allowed(self):
        h = self.headers.get('Authorization', '')
        if h.startswith('Basic '):
            try:
                if base64.b64decode(h[6:]).decode('utf-8') == f'{USER}:{PASSWORD}':
                    return True
            except ValueError:
                pass
        self.body()
        self.reply(401, b'', [('WWW-Authenticate', 'Basic realm="kpg"')])
        return False

    def local(self, raw=None):
        p = urllib.parse.unquote(urllib.parse.urlsplit(raw or self.path).path)
        full = os.path.realpath(os.path.join(ROOT, p.lstrip('/')))
        if full != ROOT and not full.startswith(ROOT + os.sep):
            return None
        return full

    def body(self):
        n = int(self.headers.get('Content-Length') or 0)
        return self.rfile.read(n) if n else b''

    def do_OPTIONS(self):
        self.body()
        self.reply(200, b'', [('DAV', '1'), ('Allow', 'OPTIONS, PROPFIND, GET, HEAD, PUT, DELETE, MOVE, MKCOL')])

    def do_PROPFIND(self):
        if not self.allowed():
            return
        self.body()
        path = self.local()
        if path is None or not os.path.exists(path):
            self.reply(404)
            return
        href = urllib.parse.urlsplit(self.path).path
        parts = [entry(href, path)]
        if os.path.isdir(path) and self.headers.get('Depth', '1') != '0':
            base = href if href.endswith('/') else href + '/'
            for name in sorted(os.listdir(path)):
                if name.endswith('.tmp-put'):
                    continue
                child = os.path.join(path, name)
                parts.append(entry(base + urllib.parse.quote(name) + ('/' if os.path.isdir(child) else ''), child))
        xml = '<?xml version="1.0" encoding="utf-8"?><d:multistatus xmlns:d="DAV:">' + ''.join(parts) + '</d:multistatus>'
        self.reply(207, xml.encode('utf-8'), [('Content-Type', 'application/xml; charset=utf-8')])

    def do_GET(self):
        if not self.allowed():
            return
        path = self.local()
        if path is None or not os.path.isfile(path):
            self.reply(404)
            return
        with open(path, 'rb') as f:
            data = f.read()
        st = os.stat(path)
        self.reply(200, data, [('Content-Type', 'application/octet-stream'), ('ETag', etag(path)),
                               ('Last-Modified', email.utils.formatdate(st.st_mtime, usegmt=True))])

    def do_HEAD(self):
        self.do_GET()

    def do_PUT(self):
        if not self.allowed():
            return
        n = int(self.headers.get('Content-Length') or 0)
        if os.path.exists(SLOW):
            # Slow reading, for a kill in the middle of an upload: 2 KiB every 0.1 s.
            note(f'  reading {n} bytes slowly')
            chunks = []
            got = 0
            while got < n:
                chunk = self.rfile.read(min(2048, n - got))
                if not chunk:
                    break
                chunks.append(chunk)
                got += len(chunk)
                time.sleep(0.1)
            data = b''.join(chunks)
        else:
            data = self.rfile.read(n) if n else b''
        if len(data) < n:
            note(f'  short body: {len(data)} of {n} bytes, nothing written')
            self.close_connection = True
            return
        path = self.local()
        if path is None or os.path.isdir(path):
            self.reply(409)
            return
        existed = os.path.exists(path)
        tmp = path + '.tmp-put'
        with open(tmp, 'wb') as f:
            f.write(data)
        os.replace(tmp, path)
        note(f'  wrote {os.path.basename(path)} {len(data)} bytes sha256 {hashlib.sha256(data).hexdigest()}')
        self.reply(204 if existed else 201)

    def do_DELETE(self):
        if not self.allowed():
            return
        self.body()
        path = self.local()
        if path is None or not os.path.exists(path):
            self.reply(404)
            return
        os.remove(path)
        self.reply(204)

    def do_MKCOL(self):
        if not self.allowed():
            return
        self.body()
        path = self.local()
        if path is None or os.path.exists(path):
            self.reply(405)
            return
        os.mkdir(path)
        self.reply(201)

    def do_MOVE(self):
        if not self.allowed():
            return
        self.body()
        src = self.local()
        dst = self.local(self.headers.get('Destination', ''))
        if src is None or dst is None or not os.path.exists(src):
            self.reply(404)
            return
        existed = os.path.exists(dst)
        if existed and self.headers.get('Overwrite', 'T') == 'F':
            self.reply(412)
            return
        os.replace(src, dst)
        self.reply(204 if existed else 201)


if __name__ == '__main__':
    os.makedirs(ROOT, exist_ok=True)
    note(f'serving {ROOT} on {PORT}')
    ThreadingHTTPServer(('0.0.0.0', PORT), Handler).serve_forever()
