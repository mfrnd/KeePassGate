# cspell:ignore cachemark cachesaved cachestable davlog davmark davrequest davroot devsaved
# cspell:ignore serversaved textre devsha dumpsys noredact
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
  ('list',)                      log every node of the window in front, as k.py's list did
  ('longpress', SPEC[, ms])      hold the element's center for ms (default 2500), by adb
  ('key', NAME)                  adb's input keyevent KEYCODE_NAME (BACK, HOME, ...)
  ('gone', SPEC, secs)           wait until nothing matches, else fail
  ('assert', SPEC)               fail unless something matches now
  ('fail', TEXT)                 fail
  ('host', ARGV...)              run a command on this side, log its output, fail on non-zero
  ('adb', ARGV...)               adb ARGV, logged
  ('ifthen', SPEC, secs, STEPS)  run STEPS if SPEC appears within secs
  ('scrollto', SPEC[, n])        swipe up as k.py's scrollto did until SPEC is on screen (n swipes)
  ('events', secs, LABEL)        watch secs for toasts, window titles and notifications (below)
  ('sleep', secs)                wait
  ('log', TEXT)

SPEC is wd.Session.by's: `id:<resource id>`, `text:<exact>`, `textre:<regex>`, `desc:<exact>`,
`ui:<UiSelector>`. `${VAR}` in any string is replaced from ctx.

A step may begin with the line of the old flow it stands for, `<flow>.flow:<n> <k.py command>`, as
the record's step log has it: the step is then logged under that line, in k.py's form, and its own
form closes it with its time (`  (0.42 s: tap rid:menu_save)`), so that the checks, which find a
step by its old flow's line and read what a step printed up to the next timed line, read a fresh
step log as they read the record's. A step that is that line alone is the old flow's `include`,
which marks where a sub-flow began, or a press the next step makes as well (k.py's `tap` on a
field before `text`, a press the session's `type` makes itself). A password in an old line is written
`<the password>`, as every typed password is here.

`list` and a failure's listing print k.py's format, so that the checks and `compare_screens.py`
read either harness's listing alike: each node with a text, a description or an id, its class, its
flags (c clickable, k checked, f focused, x checkable, D disabled), its center, its id, text and
description. `list` reads the window in front only, as `uiautomator dump` did: the session reads
every window for its finds (`run.new_session`), and is set to the window in front for the listing
and back after it (`fast\\probe\\h1.py` measured both).

A long press is held for 2.5 s, where k.py held 1.2 s: the starting state sets touch and hold to
1.5 s (`run.prep`), so that 1.2 s would be a tap there (measured by `fast\\probe\\h1.py`).

`events` stands for the old harness's `events.sh`, which read the device's accessibility events for
a number of seconds through a UiAutomation connection of its own, the connection the session's
driver holds (RUN.md 18.4). It reads what those events carried from what the session and adb see
while the driver holds it, polling until the seconds are over: a toast from the page source, where
the driver keeps a toast's text for 3.5 s; a window's title from the accessibility windows
(`dumpsys accessibility`); a notification from `dumpsys notification`, by the time it was posted.
Each is logged as a line in events.sh's form, `events <label>: <event type> PackageName: <package>
Text: [<text>]`, sorted and once each, as events.sh printed them (`fast\\probe\\h2.py` measured it
against events.sh, RUN.md 18.9).
"""
import json
import os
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
# The line of an old flow a step stands for, as k.py logged it: `<flow>.flow:<n>`, then its command.
OLD_LINE = re.compile(r'^\S+\.flow:\d+(?: |$)')


def sha256(path):
    import hashlib
    try:
        with open(path, 'rb') as f:
            return hashlib.sha256(f.read()).hexdigest()
    except OSError:
        return None


def center(bounds):
    """The center of `[x1,y1][x2,y2]`, as k.py printed it, or None."""
    m = re.match(r'\[(\d+),(\d+)\]\[(\d+),(\d+)\]', bounds or '')
    if not m:
        return None
    x1, y1, x2, y2 = map(int, m.groups())
    return (x1 + x2) // 2, (y1 + y2) // 2


class Runner:
    def __init__(self, wd, adb, out):
        self.wd, self.adb, self.out = wd, adb, out

    def cache(self):
        """Keepass2Android's cache as one line: each cached file's hash and its two version files."""
        out = self.adb('shell', f'cd {CACHE_DIR} 2>/dev/null && for f in *; do echo "$f $(sha256sum "$f" | cut -c1-16)"; done')
        return ' '.join(out.split()) or 'none'

    def screen(self, front=False):
        """Every node of the screen with a text, a description or an id, in k.py's format: with
        front, of the window in front only and unprefixed, as k.py's list printed it; without, of
        every window and each line with its time, a diagnostic that no comparison reads."""
        import xml.etree.ElementTree as ET
        try:
            if front:
                self.wd.settings(enableMultiWindows=False)
            try:
                src = self.wd.source()
            finally:
                if front:
                    self.wd.settings(enableMultiWindows=True)
            root = ET.fromstring(src)
        except Exception as e:  # noqa: BLE001 - a diagnostic only, unless asked for by a list
            if front:
                raise Failed(f'list: no page source: {e}') from None
            self.log(f'  (no page source: {e})')
            return
        for n in root.iter():
            t, d, r = n.get('text', ''), n.get('content-desc', ''), n.get('resource-id', '')
            if not (t or d or r):
                continue
            flags = ''.join(c for c, k in (('c', 'clickable'), ('k', 'checked'), ('f', 'focused'), ('x', 'checkable'))
                            if n.get(k) == 'true')
            if n.get('enabled') == 'false':
                flags += 'D'
            cls = (n.get('class') or n.tag).rsplit('.', 1)[-1]
            line = (f'  {cls:<14} {flags:<4} {center(n.get("bounds"))!s:<12} id={r.rsplit("/", 1)[-1]!s:<28} '
                    f'text={t!r} desc={d!r}')
            if front:
                self.out(line)
            else:
                self.log(line)

    def stable(self, read, not_value, secs, what):
        """Wait until read() is not not_value (when given) and gives the same twice, 1 s apart."""
        t0 = time.monotonic()
        last = None
        while time.monotonic() - t0 < secs:
            v = read()
            if v and v != not_value and v == last:
                self.log(f'  {what} written and steady after {time.monotonic() - t0:.1f} s: {str(v)[:80]}')
                return v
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
            old = None
            if st and isinstance(st[0], str) and OLD_LINE.match(st[0]):
                old, st = self.sub(st[0], ctx), st[1:]
            if not st:
                self.log(old)
                continue
            st = self.sub(st, ctx) if st[0] != 'ifthen' else (st[0],) + tuple(self.sub(list(st[1:3]), ctx)) + (st[3],)
            t0 = time.monotonic()
            shown = st[:2] + ('<the password>',) if st[0] == 'typepw' else st
            text = ' '.join(str(x) for x in shown if not isinstance(x, (list, tuple)))
            self.log(old or text)
            self.step(st, ctx)
            self.log(f'  ({time.monotonic() - t0:.2f} s' + (f': {text})' if old else ')'))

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
        elif cmd == 'list':
            self.screen(front=True)
        elif cmd == 'longpress':
            el = wd.wait(a[0], 15)
            if el is None:
                self.screen()
                raise Failed(f'longpress: nothing matches {a[0]}')
            r = wd.rect(el)
            x, y = r['x'] + r['width'] // 2, r['y'] + r['height'] // 2
            ms = str(a[1]) if len(a) > 1 else '2500'
            self.adb('shell', 'input', 'swipe', str(x), str(y), str(x), str(y), ms)
            self.log(f'  long-pressed ({x}, {y}) for {ms} ms {a[0]}')
        elif cmd == 'key':
            self.adb('shell', 'input', 'keyevent', a[0] if a[0].isdigit() else 'KEYCODE_' + a[0].upper())
        elif cmd == 'gone':
            if not wd.gone(a[0], float(a[1])):
                self.screen()
                raise Failed(f'gone: still there {a[0]}')
        elif cmd == 'assert':
            if wd.find(*wd.by(a[0])) is None:
                self.screen()
                raise Failed(f'assert failed: {a[0]}')
        elif cmd == 'fail':
            raise Failed(' '.join(a))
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
            # k.py's words where it found nothing to check, so that no state is read off them.
            self.log(f'  {a[0]!r} checked={state}' if state else f'  checkstate: no checkable node found for {a[0]!r}')
        elif cmd == 'devsaved':
            # The device's file written: its hash no longer the one given, and the same twice, 1 s
            # apart. The hash it settled on is ${DEVSHA}, for a later save of the same case.
            ctx['DEVSHA'] = self.stable(lambda: self.adb('shell', 'sha256sum', a[0]).split(' ')[0].strip(), a[1],
                                        float(a[2]), a[0])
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
        elif cmd == 'scrollto':
            # k.py's scrollto: the screen swiped up from (540, 1700) to (540, 900) in 0.5 s, 1.2 s
            # after each swipe, until something matches, at most n swipes.
            for i in range(int(a[1]) if len(a) > 1 else 8):
                if wd.find(*wd.by(a[0])) is not None:
                    self.log(f'  {a[0]} on screen after {i} swipe(s)')
                    return
                self.adb('shell', 'input', 'swipe', '540', '1700', '540', '900', '500')
                time.sleep(1.2)
            if wd.find(*wd.by(a[0])) is None:
                self.screen()
                raise Failed('scrollto: never showed ' + a[0])
        elif cmd == 'events':
            for ln in self.events(float(a[0]), a[1]):
                self.log('  | ' + ln)
        elif cmd == 'sleep':
            time.sleep(float(a[0]))
        elif cmd == 'log':
            self.log('  ' + ' '.join(a))
        else:
            raise Failed('unknown step ' + cmd)

    # ---- the events step (the module's comment)

    def notifications(self):
        """Every notification the device holds, as {key: (package, ticker text, title, text,
        posted)}, from `dumpsys notification --noredact`."""
        out, cur = {}, None
        for ln in self.adb('shell', 'dumpsys notification --noredact').splitlines():
            m = re.search(r'NotificationRecord\(\S+: pkg=(\S+) user=\S+ id=(\S+) tag=(\S+)', ln)
            if m:
                cur = f'{m.group(1)}|{m.group(2)}|{m.group(3)}'
                out[cur] = {'pkg': m.group(1)}
                continue
            if cur is None:
                continue
            for k, rx in (('ticker', r'^\s*tickerText=(.*)$'), ('title', r'android\.title=\S+ \((.*)\)$'),
                          ('text', r'android\.text=\S+ \((.*)\)$'), ('posted', r'^\s*(?:mUpdateTimeMs|postTime|when)=(\S+)')):
                v = re.search(rx, ln)
                if v and k not in out[cur]:
                    out[cur][k] = v.group(1).strip()
        return out

    def windows(self):
        """The accessibility windows as `dumpsys accessibility` prints them: (id, title, type,
        active, focused)."""
        got = []
        for ln in self.adb('shell', 'dumpsys accessibility').splitlines():
            if 'AccessibilityWindowInfo' not in ln and 'Window[' not in ln:
                continue
            t = re.search(r'title=(.*?), (?:displayId|id)=', ln)
            i = re.search(r'\bid=(\d+)', ln)
            ty = re.search(r'type=(\w+)', ln)
            act = re.search(r'active=(\w+)', ln)
            foc = re.search(r'focused=(\w+)', ln)
            got.append((i.group(1) if i else '', t.group(1) if t else '', ty.group(1) if ty else '',
                        act.group(1) if act else '', foc.group(1) if foc else ''))
        return got

    def front(self):
        """The window in front: its accessibility id and title, and the package of the window the
        window manager has focused."""
        app = [w for w in self.windows() if w[2] == 'TYPE_APPLICATION' and 'true' in (w[3], w[4])]
        focus = ' '.join(self.adb('shell', 'dumpsys window | grep mCurrentFocus').split())
        pkg = re.search(r'Window\{\S+ u\d+ ([\w.]+)/', focus)
        return (app[0][0], app[0][1]) if app else ('', ''), pkg.group(1) if pkg else ''

    def events(self, secs, label):
        """What events.sh would have printed over the next secs seconds: the module's comment.

        A window's state: the window in front when the watch begins, as events.sh's own connection
        made the device report it (measured: with nothing pressed, events.sh logged the window in
        front), and each window that comes to the front after, by its title, with the package the
        window manager has focused. A toast or a notification: every text the driver kept from a
        notification event, polled at least every 1.5 s of the 3.5 s it keeps such a text; its package
        the package of a notification of that text posted or updated meanwhile, else (a toast)
        the package in front."""
        t0 = time.monotonic()
        notes0 = self.notifications()
        raw, texts, lines = [], set(), set()
        last = None
        while True:
            (wid, title), pkg = self.front()
            if (last is None or (wid, title) != last) and title and title != 'null':
                lines.add(('TYPE_WINDOW_STATE_CHANGED', pkg, title))
            last = (wid, title)
            try:
                src = self.wd.source()
            except Exception as e:  # noqa: BLE001 - a poll that failed is logged and the watch goes on
                src = ''
                raw.append({'t': round(time.monotonic() - t0, 2), 'source error': str(e)[:200]})
            for m in re.finditer(r'<android\.widget\.Toast\b([^>]*)>', src):
                text = dict(re.findall(r'(\w[\w-]*)="([^"]*)"', m.group(1))).get('text', '')
                if text and text not in {t for t, _ in texts}:
                    texts.add((text, pkg))
            raw.append({'t': round(time.monotonic() - t0, 2), 'front': [wid, title, pkg], 'texts': sorted(texts)})
            if time.monotonic() - t0 >= secs:
                break
            time.sleep(0.3)
        notes1 = self.notifications()
        posted = {n.get('ticker'): n['pkg'] for k, n in notes1.items() if notes0.get(k) != n}
        for text, pkg in texts:
            lines.add(('TYPE_NOTIFICATION_STATE_CHANGED', posted.get(text, pkg), text))
        lines = {f'{t} PackageName: {p} Text: [{x}]' for t, p, x in lines}
        where = os.environ.get('KPG_EVENTS_RAW')
        if where:
            os.makedirs(where, exist_ok=True)
            with open(os.path.join(where, f'{label}-{now().replace(":", "")}.json'), 'w', encoding='utf-8') as f:
                json.dump({'label': label, 'secs': secs, 'notes0': notes0, 'notes1': notes1, 'polls': raw},
                          f, indent=1)
        return [f'events {label}: {x}' for x in sorted(lines)]
