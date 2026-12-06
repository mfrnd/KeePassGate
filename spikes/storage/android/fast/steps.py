# cspell:ignore cachemark cachesaved cachestable davlog davmark davrequest davroot devsaved
# cspell:ignore serversaved textre
"""The steps a case is written in, over one live WebDriver session, each logged with its UTC time.

A case is a list of steps; `run(steps, ctx)` runs them in order and raises `Failed` at the first
that does not hold. The vocabulary is the old k.py's, as far as the cases here use it, with the
screen read through the session rather than a dump per step:

  ('tap', SPEC[, secs])          wait for the element (default 15 s), click it
  ('maybe', SPEC, secs)          click it if it appears within secs, else go on
  ('waitfor', SPEC, secs)        wait for it, else fail
  ('type', SPEC, TEXT)           click the field, type TEXT, check the field holds it
  ('typepw', SPEC, TEXT)         the same for a password field, checked by its length
  ('dialog',)                    log the title, the message and the buttons on screen
  ('host', ARGV...)              run a command on this side, log its output, fail on non-zero
  ('adb', ARGV...)               adb ARGV, logged
  ('ifthen', SPEC, secs, STEPS)  run STEPS if SPEC appears within secs
  ('sleep', secs)                wait
  ('log', TEXT)

SPEC is wd.Session.by's: `id:<resource id>`, `text:<exact>`, `textre:<regex>`, `desc:<exact>`,
`ui:<UiSelector>`. `${VAR}` in any string is replaced from ctx.
"""
import re
import subprocess
import time
from datetime import UTC, datetime
from pathlib import Path


class Failed(RuntimeError):
    pass


def now():
    return datetime.now(UTC).strftime('%Y-%m-%dT%H:%M:%S.%f')[:-3] + 'Z'


CACHE_DIR = '/data/data/keepass2android.keepass2android/no_backup/OfflineCache'


def sha256(path):
    import hashlib
    try:
        with open(path, 'rb') as f:
            return hashlib.sha256(f.read()).hexdigest()
    except OSError:
        return None


class Runner:
    def __init__(self, wd, adb, out):
        self.wd, self.adb, self.out = wd, adb, out

    def cache(self):
        """Keepass2Android's cache as one line: each cached file's hash and its two version files."""
        out = self.adb('shell', f'cd {CACHE_DIR} 2>/dev/null && for f in *; do echo "$f $(sha256sum "$f" | cut -c1-16)"; done')
        return ' '.join(out.split()) or 'none'

    def screen(self):
        """Log every node of the screen with a text, a description or an id, as k.py's list did."""
        import xml.etree.ElementTree as ET
        try:
            root = ET.fromstring(self.wd.source())
        except Exception as e:  # noqa: BLE001 - a diagnostic only
            self.log(f'  (no page source: {e})')
            return
        for n in root.iter():
            t, d, r = n.get('text', ''), n.get('content-desc', ''), n.get('resource-id', '')
            if t or d or r:
                flags = ''.join(c for c, k in (('c', 'clickable'), ('k', 'checked'), ('f', 'focused')) if n.get(k) == 'true')
                self.log(f'  {n.tag.rsplit(".", 1)[-1]:<14} {flags:<3} {n.get("bounds", "")} id={r.rsplit("/", 1)[-1]} text={t!r} desc={d!r}')

    def stable(self, read, not_value, secs, what):
        """Wait until read() is not not_value (when given) and gives the same twice, 1 s apart."""
        t0 = time.monotonic()
        last = None
        while time.monotonic() - t0 < secs:
            v = read()
            if v and v != not_value and v == last:
                self.log(f'  {what} written and steady after {time.monotonic() - t0:.1f} s: {str(v)[:80]}')
                return
            last = v
            time.sleep(1)
        self.screen()
        raise Failed(f'{what}: not written and steady within {secs} s (last {str(last)[:80]})')

    def log(self, msg):
        self.out(f'[{now()}] {msg}')

    def sub(self, v, ctx):
        if isinstance(v, str):
            return re.sub(r'\$\{(\w+)\}', lambda m: ctx[m.group(1)], v)
        if isinstance(v, (list, tuple)):
            return type(v)(self.sub(x, ctx) for x in v)
        return v

    def run(self, steps, ctx):
        for st in steps:
            st = self.sub(st, ctx) if st[0] != 'ifthen' else (st[0],) + tuple(self.sub(list(st[1:3]), ctx)) + (st[3],)
            t0 = time.monotonic()
            shown = st[:2] + ('<the password>',) if st[0] == 'typepw' else st
            self.log(' '.join(str(x) for x in shown if not isinstance(x, (list, tuple))))
            self.step(st, ctx)
            self.log(f'  ({time.monotonic() - t0:.2f} s)')

    def step(self, st, ctx):
        cmd, a = st[0], st[1:]
        wd = self.wd
        if cmd in ('tap', 'waitfor'):
            el = wd.wait(a[0], float(a[1]) if len(a) > 1 else (15 if cmd == 'tap' else 30))
            if el is None:
                self.screen()
                raise Failed(f'{cmd}: nothing matches {a[0]}')
            if cmd == 'tap':
                wd.click(el)
                self.log(f'  tapped {a[0]}')
        elif cmd == 'maybe':
            el = wd.wait(a[0], float(a[1]))
            if el is None:
                self.log('  maybe: absent')
            else:
                wd.click(el)
                self.log(f'  maybe tapped {a[0]}')
        elif cmd in ('type', 'typepw'):
            for attempt in range(4):
                el = wd.wait(a[0], 15)
                if el is None:
                    raise Failed(f'{cmd}: no field {a[0]}')
                wd.click(el)
                wd.type(el, a[1])      # the driver sets the field's text: what it held is replaced
                got = wd.text_of(el) or ''
                ok = (len(got) == len(a[1])) if cmd == 'typepw' else (got == a[1])
                if ok:
                    self.log(f'  typed {len(a[1])} characters' if cmd == 'typepw' else f'  typed {a[1]!r}')
                    return
                self.log(f'  {cmd}: the field holds {len(got)} characters (attempt {attempt + 1})')
            raise Failed(f'{cmd}: gave up on {a[0]}')
        elif cmd == 'dialog':
            for rid in ('alertTitle', 'message', 'button3', 'button2', 'button1'):
                el = wd.find(*wd.by('rid:' + rid))
                if el is not None:
                    self.log(f'  dialog {rid}: {wd.text_of(el)!r}')
        elif cmd == 'host':
            r = subprocess.run(list(a), capture_output=True, text=True, errors='replace', check=False)
            for ln in (r.stdout + r.stderr).splitlines():
                self.log('  | ' + ln)
            if r.returncode:
                raise Failed(f'host: exit {r.returncode}')
        elif cmd == 'adb':
            for ln in self.adb(*a).splitlines():
                self.log('  | ' + ln)
        elif cmd == 'ifthen':
            el = wd.wait(a[0], float(a[1]))
            if el is None:
                self.log(f'  {a[0]} is not there')
                self.screen()
            else:
                self.log(f'  {a[0]} is there')
                self.run(a[2], ctx)
        elif cmd == 'checkstate':
            # The checkbox on the menu row holding the text, from the page source (logged only).
            import xml.etree.ElementTree as ET
            root = ET.fromstring(wd.source())
            parent = {c: p for p in root.iter() for c in p}
            state = None
            for n in root.iter():
                if n.get('text') == a[0]:
                    m = n
                    for _ in range(6):
                        if m is None:
                            break
                        hit = next((x for x in m.iter() if x.get('checkable') == 'true'), None)
                        if hit is not None:
                            state = hit.get('checked')
                            break
                        m = parent.get(m)
                    break
            self.log(f'  {a[0]!r} checked={state}')
        elif cmd == 'devsaved':
            # The device's file written: its hash no longer the one given, and the same twice, 1 s
            # apart.
            self.stable(lambda: self.adb('shell', 'sha256sum', a[0]).split(' ')[0].strip(), a[1], float(a[2]), a[0])
        elif cmd == 'serversaved':
            path = ctx['DAVROOT'] + '/' + a[0]
            self.stable(lambda: sha256(path), a[1], float(a[2]), 'the server\'s ' + a[0])
        elif cmd == 'cachemark':
            ctx['CACHE'] = self.cache()
            self.log(f'  cache now {ctx["CACHE"]}')
        elif cmd in ('cachesaved', 'cachestable'):
            self.stable(self.cache, ctx.get('CACHE') if cmd == 'cachesaved' else None, float(a[0]), 'the cache')
        elif cmd == 'davmark':
            ctx['DAVMARK'] = len(Path(ctx['DAVLOG']).read_text(encoding='utf-8', errors='replace').splitlines())
        elif cmd == 'davrequest':
            # A request reaching the server after the mark, and then no other for 2 s.
            end = time.monotonic() + float(a[0])
            seen, quiet = None, None
            while time.monotonic() < end:
                lines = Path(ctx['DAVLOG']).read_text(encoding='utf-8', errors='replace').splitlines()[ctx['DAVMARK']:]
                if lines and len(lines) != seen:
                    seen, quiet = len(lines), time.monotonic()
                if seen and time.monotonic() - quiet >= 2:
                    for ln in lines:
                        self.log('  | server: ' + ln[:160])
                    return
                time.sleep(0.25)
            raise Failed('davrequest: no request reached the server' if not seen else 'davrequest: still busy')
        elif cmd == 'sleep':
            time.sleep(float(a[0]))
        elif cmd == 'log':
            self.log('  ' + ' '.join(a))
        else:
            raise Failed('unknown step ' + cmd)
