# cspell:ignore cachemark cachesaved cachestable davlog davmark davrequest davroot devsaved
# cspell:ignore serversaved textre devsha dumpsys noredact logcat tapuntil longpressuntil appendto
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
  ('longpress', SPEC[, ms])      hold the element's center for ms (default 1200, k.py's), by adb
  ('key', NAME)                  adb's input keyevent KEYCODE_NAME (BACK, HOME, ...)
  ('gone', SPEC, secs)           wait until nothing matches, else fail
  ('assert', SPEC)               fail unless something matches now
  ('fail', TEXT)                 fail
  ('host', ARGV...)              run a command on this side, log its output, fail on non-zero
  ('adb', ARGV...)               adb ARGV, logged
  ('ifthen', SPEC, secs, STEPS)  run STEPS if SPEC appears within secs
  ('ifnot', SPEC, secs, STEPS)   run STEPS unless SPEC appears within secs
  ('scrollto', SPEC[, n])        swipe up as k.py's scrollto did until SPEC is on screen (n swipes)
  ('events', secs, LABEL)        watch secs for toasts, window titles and notifications (below)
  ('sleep', secs)                wait
  ('log', TEXT)

and the steps the KeePassDX measurements' flows take, each as their k.py did it:

  ('tapuntil', SPEC, TARGET, secs[, x])   tap SPEC (at x on its line) until TARGET shows, in
                                 k.py's order: SPEC waited for up to 10 s, then TARGET looked
                                 for, SPEC pressed only where it is not there; an x
                                 of `adb` taps its center by adb's input tap, as k.py pressed
  ('typepwdx', SPEC, TEXT)       k.py's typepwdx: the field emptied, TEXT typed by adb, the first
                                 "Show password" icon pressed, the field read back; five attempts
  ('longpressuntil', SPEC, TARGET, secs, ms, x)   hold SPEC's line at x for ms until TARGET shows
  ('drawer', TARGET)             the navigation drawer opened (an edge swipe or its button) until
                                 TARGET shows
  ('pick', NAME)                 the file NAME pressed in the system file picker
  ('mark', PATH)                 the device file's hash at this point, for waitchange
  ('waitchange', PATH, secs[, bound])   the file written (its hash other than the marked one's) and the same
                                 for 3 s; with a bound past secs, watched on to the bound (below)
  ('watch', PATH, bound)         the bounded watch alone, for an old flow that waited a fixed time
  ('append', SPEC, TEXT, VALUE)  k.py's append: the field pressed, the focus checked to be on it,
                                 the cursor at its end, TEXT typed by keys, and the field then
                                 holding VALUE; up to four attempts
  ('pull', OUT, PATH)            the device file's size, time and hash, and the file pulled to OUT
  ('raw', ARGV...)               adb ARGV, its output logged as k.py's `sh` and `adb` printed it,
                                 with no prefix

and the KeePassDroid flows' (RUN.md 18.11):

  ('clear', SPEC, TARGET, secs)  press what SPEC matches (a first-start notice's button) until
                                 TARGET shows
  ('tapxy', X, Y)                adb's input tap at X, Y
  ('tapor', SPEC, X, Y)          press the element where it has bounds, else tap at X, Y, as k.py did
                                 for a node its dump gave no bounds
  ('appendpw', SPEC, TEXT)       append for a password field, its text read as its length

A TARGET of `tapuntil`, `waitfor` and `clear` may be several specs joined by ` || `, any of which
shows (k.py's `(a|b)`). `append` with a fifth element `end` moves to the end of the whole text
(ctrl and MOVE_END) where k.py's MOVE_END went to the end of the line, for a field whose text wraps
(RUN.md 18.11).

The bounded watch of a merge that may never end (inventory G11): where the file has not changed when
the old flow's secs are over, k.py's line for that is logged (`UNCHANGED after <secs> s`) and the
watch goes on to the bound, polling the file every second, the screen in front and the program's
process (`top`) logged at 15, 60 and 150 s while nothing is written, and the program's own lines of
the device log at the end, as the KeePassDX measurement's watched flow logged them. The samples are
the watch's own lines, not `list` steps, so that a comparison of a case's listings reads the old
flow's listings alone.

With `kpy`, a press is logged as k.py logged it as well, `tapped (x, y) 'label'`, its center and the
first of its text, description and id: the KeePassDX measurement's check finds an answer by that
line. With `waits` as well, a wait (`ifthen`, `ifnot`) and a `checkstate` carrying the old flow's
line are logged in k.py's words alone, the old line's pattern and sub-flow named: `'Merge.changes'
is there: running k2a-bg-pending.flow`, `'fabAddNew' is not there: k2a-bg-second.flow skipped`,
`'^Always.merge.on.conflict$' checked=true`, by which the background measurement's check reads an
answer (RUN.md 18.12). A `checkstate` SPEC `textre:<regex>` finds its row by the regex, as k.py did.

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
and back after it (`scripts\\probe\\h1.py` measured both).

A long press is held for 1.2 s, as k.py held it: every starting state of a legacy case keeps touch
and hold at Android's default, 0.4 s, as the legacy runs had it (`run.prep`, RUN.md 18.14). Section
17's state sets 1.5 s, where 1.2 s would be a tap (`scripts\\probe\\h1.py`), and none of its cases
holds an element.

`pick` presses the file where the picker shows it; a picker that does not show it within 10 s is
taken to Download by the device's root first, as k.py's pick went by the device's root when the
picker was not already there.

With `pace` (a pace file's moments, `pace.py`), a step carrying an old flow's line waits before it
begins until as long has passed since the last paced step as passed in the record between the same
two steps, the wait logged as `paced: ...`, so that a case whose outcome is a race inside the
program runs at the record's pace, never faster (RUN.md 18.14). A step the record's log does not
have is not paced; the record's steps are matched in order, by their flow's line and command.

`events` stands for the old harness's `events.sh`, which read the device's accessibility events for
a number of seconds through a UiAutomation connection of its own, the connection the session's
driver holds (RUN.md 18.4). It reads what those events carried from what the session and adb see
while the driver holds it, polling until the seconds are over: a toast from the page source, where
the driver keeps a toast's text for 3.5 s; a window's title from the accessibility windows
(`dumpsys accessibility`); a notification from `dumpsys notification`, by the time it was posted.
Each is logged as a line in events.sh's form, `events <label>: <event type> PackageName: <package>
Text: [<text>]`, sorted and once each, as events.sh printed them (`scripts\\probe\\h2.py` measured it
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
# The steps made again once after the driver's "stale element reference", which a find followed by
# a press or a typing meets when the screen is laid out again between the two: each finds its
# element again and reads, presses once or sets a field's whole value, so that made again it presses
# or types nothing twice.
STALE_AGAIN = ('tap', 'maybe', 'waitfor', 'type', 'typepw', 'dialog', 'list', 'assert', 'gone', 'pick', 'tapor',
               'checkstate')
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
    def __init__(self, wd, adb, out, kpy=False, waits=False, pace=None):
        self.wd, self.adb, self.out, self.kpy, self.waits = wd, adb, out, kpy, waits
        self.old = None
        self.polls = (0, 0)
        # The record's moments (pace.py), the first moment a step may match, and the last paced
        # step's moment here and in the record.
        self.pace, self.pi, self.paced_at = pace, 0, None

    def paced(self, old):
        """The wait before a step carrying the old line `old`, to the record's interval since the
        last paced step (the module's comment)."""
        w = old.split()
        key = ' '.join(w[:2])
        hit = next((j for j in range(self.pi, min(len(self.pace), self.pi + 60)) if self.pace[j][1] == key), None)
        if hit is None:
            return
        rec = self.pace[hit][0]
        if self.paced_at is not None:
            due = self.paced_at[0] + rec - self.paced_at[1]
            wait = due - time.monotonic()
            if wait > 0:
                self.log(f'  paced: {wait:.2f} s waited, the record\'s interval {rec - self.paced_at[1]:.2f} s')
                time.sleep(wait)
        self.paced_at = (time.monotonic(), rec)
        self.pi = hit + 1

    def old_words(self):
        """The old flow's command words of the step running, when it carries its old line."""
        return self.old.split()[1:] if self.waits and self.old else None

    def where(self, el):
        """An element's center and its label as k.py named a node it pressed: its text, else its
        description, else its resource id."""
        r = self.wd.rect(el)
        label = ''
        for name in ('text', 'content-desc', 'resource-id'):
            try:
                label = self.wd.s('GET', f'/element/{el}/attribute/{name}') or ''
            except Exception:  # noqa: BLE001 - an attribute the element lacks
                label = ''
            if label:
                break
        return (r['x'] + r['width'] // 2, r['y'] + r['height'] // 2), label

    def pressed(self, el, spec, maybe=False):
        """A press on el: clicked through the session, logged in k.py's form with kpy."""
        if self.kpy:
            (x, y), label = self.where(el)
            self.wd.click(el)
            self.log(f'  {"maybe " if maybe else ""}tapped ({x}, {y}) {label!r}')
        else:
            self.wd.click(el)
            self.log(f'  {"maybe " if maybe else ""}tapped {spec}')

    def sha(self, path):
        """The device file's SHA-256, or None where adb answered no hash (an error, a file not
        there): an answer's words are never read as a hash (RUN.md 18.13)."""
        got = self.adb('shell', 'sha256sum', path).split(' ')[0].strip()
        return got if re.fullmatch(r'[0-9a-f]{64}', got) else None

    def expect(self, cmd, a, got):
        """An `adb` or `raw` step that produced nothing the case expects fails (RUN.md 18.13): a pull
        that left no file, a push adb did not answer as pushed, a hash that is not one."""
        if a[0] == 'pull' and len(a) > 2 and not (os.path.isfile(a[2]) and os.path.getsize(a[2])):
            raise Failed(f'{cmd} pull: nothing pulled to {a[2]}: {got.strip()[:160]}')
        if a[0] == 'push' and 'pushed' not in got:
            raise Failed(f'{cmd} push: {got.strip()[:160]}')
        if a[0] == 'shell' and str(a[1]).startswith('sha256sum') and not re.match(r'^[0-9a-f]{64}\s', got.strip()):
            raise Failed(f'{cmd} {a[1]}: no hash: {got.strip()[:160]}')

    def raw(self, text):
        """Output as k.py printed a command's, with no time and no prefix."""
        for ln in text.rstrip('\n').splitlines():
            self.out(ln.rstrip('\r'))

    def sample(self, secs):
        """The watch's sample at secs: the window in front, listed, and the program's process."""
        self.log(f'  watch {secs} s: the screen in front, then the process')
        self.screen(front=True)
        top = self.adb('shell', 'top -b -n 1 -o PID,USER,%CPU,S,TIME+,ARGS')
        for ln in top.splitlines():
            if 'kunzisoft' in ln or 'keepass2android' in ln or re.match(r'^\s*PID ', ln):
                self.log('  | ' + ln.strip())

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
            # The session's page source gives a progress bar its value as its text, which
            # `uiautomator dump` does not: KeePassDX's editor lists its password's strength bar
            # here and in no listing of the record (RUN.md 18.10).
            if (n.get('class') or n.tag).endswith('.ProgressBar') and re.fullmatch(r'[\d.]+', t):
                t = ''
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

    def find_any(self, spec):
        """The first element any of the specs joined by ` || ` matches, or None."""
        for one in spec.split(' || '):
            el = self.wd.find(*self.wd.by(one))
            if el is not None:
                return el
        return None

    def wait_any(self, spec, secs):
        if ' || ' not in spec:
            return self.wd.wait(spec, secs)
        end = time.monotonic() + secs
        while True:
            el = self.find_any(spec)
            if el is not None or time.monotonic() > end:
                return el
            time.sleep(0.2)

    def focused(self):
        return self.wd.find('-android uiautomator', 'new UiSelector().focused(true).className("android.widget.EditText")')

    def append(self, spec, text, value, where='line'):
        """k.py's append and appendto, its keys and its checks: KeePassDX's editor was seen to keep
        the focus on the title after a press on another field, and the keys then wrote the title
        (the first measurement's step 2), so the keys are typed only once the field pressed holds the
        focus, and the field must then hold `value`. The session's typing of a whole value (`type`)
        lost the field it typed into on KeePassDX's password field (scripts\\probe\\h3.py).

        `value` `*` takes whatever the field then holds, logged, for a field that reformats what is
        typed. `value` None is k.py's appendpw: a password field, whose text the session reads as one
        character for each of the password's, held to its length grown by the text's. `where`
        `end`: the cursor put at the end of the whole text by ctrl and MOVE_END, which a field whose
        text wraps needs (scripts\\probe\\h3b.py); MOVE_END alone goes to the end of the line. A text
        typed into a field that then holds something other than `value` is not typed again."""
        for attempt in range(4):
            el = self.wd.wait(spec, 15)
            if el is None:
                self.screen()
                raise Failed(f'append: no field {spec}')
            # The field pressed, known by its place or, the keyboard having moved it, its text.
            r, before = self.wd.rect(el), self.wd.text_of(el)
            self.wd.click(el)
            f = None
            for _ in range(5):
                time.sleep(0.5)
                f = self.focused()
                if f is not None and (self.wd.rect(f) == r or self.wd.text_of(f) == before):
                    break
                f = None
            if f is None:
                self.log(f'  append: {spec} never took the focus (attempt {attempt + 1})')
                continue
            if where == 'end':
                # KEYCODE_MOVE_END (123) with META_CTRL_ON and META_CTRL_LEFT_ON: the end of the text.
                self.wd.key(123, 0x3000)
            else:
                self.adb('shell', 'input', 'keyevent', 'KEYCODE_MOVE_END')
            time.sleep(0.3)
            self.adb('shell', 'input', 'text', text.replace(' ', '%s'))
            time.sleep(0.8)
            f = self.focused()
            got = self.wd.text_of(f) if f is not None else None
            if value == '*':
                # What the program made of the keys, taken as it is: a field that reformats what
                # is typed into it (KeePassDX's tags, RUN.md 18.11). A field holding what it held
                # before took none of them, which is no append (RUN.md 18.13).
                if got is not None and got != before:
                    self.log(f'  appended {text!r}: {got!r}')
                    return
                self.log(f'  append: the focused field holds {got!r}, as before the keys (attempt {attempt + 1})')
                continue
            if value is None:
                if got is not None and len(got) == len(before) + len(text):
                    self.log(f'  appended to the focused field (was {len(before)} characters)')
                    return
            elif got == value:
                self.log(f'  appended {text!r}: {got!r}')
                return
            self.log(f'  append: the focused field holds {got!r} (attempt {attempt + 1})')
            if got is not None and got != before:
                self.screen()
                raise Failed(f'append: {text!r} typed, the field holding {got!r}, not {value!r}')
        self.screen()
        raise Failed('append: gave up on ' + spec)

    def waitchange(self, path, secs, bound, ctx):
        """k.py's waitchange, and past it the bounded watch of the module's comment."""
        mark = ctx.get('MARKS', {}).get(path)
        start = time.monotonic()
        last, since, said, sampled, unread = None, None, False, set(), 0
        while True:
            t = time.monotonic() - start
            h = self.sha(path)
            if h is None:
                # adb answered no hash: nothing is read as a change (RUN.md 18.13).
                unread += 1
                if unread == 1:
                    self.log(f'  {path}: no hash read at {t:.1f} s, read again')
                h = last if last is not None else mark
            if h != mark:
                if h == last and since is not None and time.monotonic() - since >= 3:
                    self.log(f'  {"watch" if secs is None else "waitchange"}: {path} changed after '
                             f'{since - start:.1f} s, stable, sha256 {h[:16]}')
                    return
                if h != last:
                    last, since = h, time.monotonic()
            elif secs is None or bound > secs:
                for s in (15, 60, 150):
                    if s <= bound and t >= s and s not in sampled:
                        sampled.add(s)
                        self.sample(s)
            if secs is not None and t >= secs and not said:
                said = True
                self.log(f'  waitchange: {path} UNCHANGED after {secs:g} s' if last is None else
                         f'  waitchange: {path} still changing at {secs:g} s')
                if bound <= secs:
                    return
            if t >= bound:
                if 150 <= bound and 150 not in sampled and last is None:
                    sampled.add(150)
                    self.sample(150)
                self.log(f'  watch: {path} UNCHANGED after {bound:g} s, the bound' if last is None else
                         f'  watch: {path} still changing at {bound:g} s, the bound')
                for ln in self.adb('logcat', '-d', '-t', '300', '-s', 'DatabaseTaskNotificationService:*',
                                   'AndroidRuntime:*', 'ActivityManager:W').splitlines():
                    self.log('  | logcat: ' + ln.strip()[:220])
                return
            time.sleep(1)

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
            if old and self.pace:
                self.paced(old)
            st = self.sub(st, ctx) if st[0] not in ('ifthen', 'ifnot') else \
                (st[0],) + tuple(self.sub(list(st[1:3]), ctx)) + (st[3],)
            t0 = time.monotonic()
            shown = st[:2] + ('<the password>',) if st[0] in ('typepw', 'typepwdx') else st
            text = ' '.join(str(x) for x in shown if not isinstance(x, (list, tuple)))
            self.log(old or text)
            self.old = old
            try:
                try:
                    self.step(st, ctx)
                except Failed:
                    raise
                except RuntimeError as e:
                    # The driver's "stale element reference": the screen laid out again between a
                    # find and a press, so nothing was pressed or typed; the step made again, once
                    # (it stopped case 4's first run and adv-r2, RUN.md 18.12 and 18.13).
                    if 'stale element reference' not in str(e) or st[0] not in STALE_AGAIN:
                        raise
                    self.log(f'  stale element, the step made again: {str(e)[:120]}')
                    self.step(st, ctx)
            except Failed as e:
                # k.py named a target never reached as its flow wrote it, `tapuntil: never reached
                # add_button`, which the KeePassDX measurement's check reads (RUN.md 18.11), and a
                # press on nothing `tap: no node matches add_button` (RUN.md 18.14).
                w = (old or '').split()
                if st[0] in ('tapuntil', 'longpressuntil') and len(w) > 3 and w[1] == st[0] and \
                        str(e).startswith(st[0] + ': never reached '):
                    raise Failed(f'{st[0]}: never reached {w[3]}') from e
                if st[0] == 'tap' and len(w) > 2 and w[1] == 'tap' and str(e).startswith('tap: nothing matches '):
                    raise Failed(f'tap: no node matches {w[2]}') from e
                raise
            self.log(f'  ({time.monotonic() - t0:.2f} s' + (f': {text})' if old else ')'))

    def step(self, st, ctx):
        cmd, a = st[0], st[1:]
        wd = self.wd
        if cmd in ('tap', 'waitfor'):
            el = self.wait_any(a[0], float(a[1]) if len(a) > 1 else (15 if cmd == 'tap' else 30))
            if el is None:
                self.screen()
                raise Failed(f'{cmd}: nothing matches {a[0]}')
            if cmd == 'tap':
                self.pressed(el, a[0])
        elif cmd == 'maybe':
            el = wd.wait(a[0], float(a[1]))
            if el is None:
                self.log('  maybe: absent')
            else:
                self.pressed(el, a[0], maybe=True)
        elif cmd in ('tapuntil', 'longpressuntil'):
            # k.py's, in k.py's order: the element waited for (up to 10 s), the target then looked
            # for on the screen as it stands, the element pressed only where the target is not
            # there, and again every few seconds until the target shows. KeePassDX was seen to take
            # no notice of a press while a screen opens. The target looked for before the element
            # would end the step at once where k.py waited for the element first (the
            # write-protected opening's overflow menu, 10.3 s in the record), and would press an
            # element that came with its target (RUN.md 18.15).
            end = time.monotonic() + float(a[2])
            n = 0
            while True:
                el = wd.wait(a[0], 10)
                if self.find_any(a[1]) is not None:
                    self.log(f'  {a[1]} after {n} press(es)')
                    return
                try:
                    if el is not None:
                        if cmd == 'longpressuntil' or len(a) > 3:
                            (cx, y), label = self.where(el)
                            x = int(a[-1]) if len(a) > 3 and a[-1] != 'adb' else cx
                        if cmd == 'longpressuntil':
                            self.adb('shell', 'input', 'swipe', str(x), str(y), str(x), str(y), str(a[3]))
                            self.log(f'  long-pressed ({x}, {y}) for {a[3]} ms on the line of {label!r}')
                        elif len(a) > 3 and a[-1] == 'adb':
                            self.adb('shell', 'input', 'tap', str(x), str(y))
                            self.log(f'  tapped ({x}, {y}) {label!r}')
                        elif len(a) > 3:
                            self.adb('shell', 'input', 'tap', str(x), str(y))
                            self.log(f'  tapped ({x}, {y}) on the line of {label!r}')
                        else:
                            self.pressed(el, a[0])
                        n += 1
                except RuntimeError as e:
                    # The screen laid out again between the find and the press, which the look
                    # for the target between them makes likelier: nothing pressed, the next turn
                    # waits for the element again.
                    if 'stale element reference' not in str(e):
                        raise
                    self.log(f'  stale element, not pressed: {str(e)[:120]}')
                    if time.monotonic() <= end:
                        continue
                if self.wait_any(a[1], 5) is not None:
                    self.log(f'  {a[1]} after {n} press(es)')
                    return
                if time.monotonic() > end:
                    self.screen()
                    raise Failed(f'{cmd}: never reached {a[1]}')
        elif cmd == 'drawer':
            # k.py's: an edge swipe and the toolbar's drawer button in turn, either having been seen
            # to be ignored at times, until the target shows.
            for attempt in range(8):
                if attempt % 2 == 0:
                    self.adb('shell', 'input', 'swipe', '1', '1100', '750', '1100', '400')
                else:
                    el = wd.wait('desc:Navigation drawer open', 3)
                    if el is not None:
                        wd.click(el)
                if wd.wait(a[0], 4) is not None:
                    self.log(f'  drawer open after {attempt + 1} attempt(s)')
                    return
            self.screen()
            raise Failed('drawer: never showed ' + a[0])
        elif cmd == 'pick':
            # The file pressed in the system file picker, which the starting state left in
            # Download; k.py walked its list by keys, where the session's press reaches the row
            # (scripts\\probe\\h3.py). A picker elsewhere is taken to Download by the device's root
            # first, each press made again until its next screen shows, as run.picker_in_download
            # does (the module's comment).
            el = wd.wait('text:' + a[0], 10)
            if el is None:
                self.log('  the picker not in Download: by the device\'s root')
                for spec, then in (('desc:Show roots', 'textre:^sdk_gphone.*'), ('textre:^sdk_gphone.*', 'text:Download'),
                                   ('text:Download', 'text:' + a[0])):
                    self.step(('tapuntil', spec, then, 30), ctx)
                el = wd.wait('text:' + a[0], 20)
            if el is None:
                self.screen()
                raise Failed('pick: no ' + a[0])
            self.pressed(el, 'text:' + a[0])
        elif cmd == 'mark':
            h = self.sha(a[0])
            if h is None:
                raise Failed(f'mark: no hash of {a[0]}')
            ctx.setdefault('MARKS', {})[a[0]] = h
            self.log(f'  marked {a[0]} sha256 {h[:16]}')
        elif cmd == 'waitchange':
            self.waitchange(a[0], float(a[1]), float(a[2]) if len(a) > 2 else float(a[1]), ctx)
        elif cmd == 'watch':
            self.waitchange(a[0], None, float(a[1]), ctx)
        elif cmd == 'append':
            self.append(*a)
        elif cmd == 'appendpw':
            self.append(a[0], a[1], None)
        elif cmd == 'clear':
            # k.py's clear: a first-start notice's button pressed until the target shows.
            end = time.monotonic() + float(a[2])
            while self.find_any(a[1]) is None:
                el = wd.find(*wd.by(a[0]))
                if el is not None:
                    self.pressed(el, a[0])
                elif time.monotonic() > end:
                    self.screen()
                    raise Failed(f'clear: never reached {a[1]}')
                time.sleep(0.5)
        elif cmd == 'tapxy':
            self.adb('shell', 'input', 'tap', str(a[0]), str(a[1]))
            self.log(f'  tapped ({a[0]}, {a[1]})')
        elif cmd == 'tapor':
            # k.py's tapor: the element's center where its dump gave it bounds, else the place given
            # (KeePassDroid's bottom buttons, whose bounds the dump gave as [0,0][0,0]). An element
            # that never shows is a failure, not a press at the old place (RUN.md 18.13).
            el = wd.wait(a[0], 15)
            if el is None:
                self.screen()
                raise Failed(f'tapor: nothing matches {a[0]}')
            r = wd.rect(el)
            if r and r['width'] and r['height']:
                (x, y), label = self.where(el)
                wd.click(el)
                self.log(f'  tapped ({x}, {y}) {label!r}')
            else:
                self.adb('shell', 'input', 'tap', str(a[1]), str(a[2]))
                self.log(f'  tapped ({a[1]}, {a[2]}) for {a[0]!r} (no bounds)')
        elif cmd == 'pull':
            self.raw(self.adb('shell', 'stat', '-c', "'%s bytes, mtime %y'", a[1]))
            got = self.adb('shell', 'sha256sum', a[1])
            self.raw(got)
            self.expect('pull', ('shell', 'sha256sum ' + a[1]), got)
            got = self.adb('pull', a[1], a[0])
            self.raw(got)
            self.expect('pull', ('pull', a[1], a[0]), got)
            self.log(f'  pulled {a[1]} to {a[0]}')
        elif cmd == 'raw':
            got = self.adb(*a)
            self.raw(got)
            self.expect(cmd, a, got)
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
        elif cmd == 'typepwdx':
            # k.py's typepwdx, by adb as k.py typed: the field pressed, emptied with fifty deletes
            # from its end, the password typed by adb's input, the first "Show password" icon
            # pressed once, and the field read back whole; up to five attempts.
            eye = False
            for attempt in range(5):
                el = wd.wait(a[0], 20)
                if el is None:
                    self.screen()
                    raise Failed(f'typepwdx: no field {a[0]}')
                (x, y), _ = self.where(el)
                self.adb('shell', 'input', 'tap', str(x), str(y))
                time.sleep(1.0)
                self.adb('shell', 'input', 'keyevent', 'KEYCODE_MOVE_END')
                self.adb('shell', 'input', 'keyevent', *(['KEYCODE_DEL'] * 50))
                time.sleep(0.4)
                self.adb('shell', 'input', 'text', a[1].replace(' ', '%s'))
                time.sleep(1.0)
                if not eye:
                    icon = wd.find(*wd.by('rid:text_input_end_icon'))
                    if icon is not None:
                        (ix, iy), _ = self.where(icon)
                        self.adb('shell', 'input', 'tap', str(ix), str(iy))
                        eye = True
                        time.sleep(0.8)
                el = wd.wait(a[0], 5)
                got = (wd.text_of(el) if el is not None else '') or ''
                if got == a[1]:
                    self.log(f'  typed the password and read it back ({len(got)} characters)')
                    return
                self.log(f'  typepwdx: the field reads {len(got)} characters, not {len(a[1])} '
                         f'(attempt {attempt + 1})')
            raise Failed('typepwdx: gave up')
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
            ms = str(a[1]) if len(a) > 1 else '1200'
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
            got = self.adb(*a)
            for ln in got.splitlines():
                self.log('  | ' + ln)
            self.expect(cmd, a, got)
        elif cmd in ('ifthen', 'ifnot'):
            el = self.wait_any(a[0], float(a[1]))
            go = (el is None) == (cmd == 'ifnot')
            w = self.old_words()
            if w and len(w) > 3 and w[0] == cmd:
                # k.py's words, the pattern and the sub-flow as the old line names them.
                self.log(f'  {w[1]!r} is {"not " if el is None else ""}there: '
                         + (f'running {w[3]}' if go else f'{w[3]} skipped'))
            else:
                self.log(f'  {a[0]} is {"not " if el is None else ""}there')
            if el is None:
                self.screen()
            if go:
                self.run(a[2], ctx)
        elif cmd == 'checkstate':
            # The checkbox on the menu row holding the text, from the page source (logged only).
            import xml.etree.ElementTree as ET
            root = ET.fromstring(wd.source())
            parent = {c: p for p in root.iter() for c in p}
            state = None
            rx = re.compile(a[0][len('textre:'):]) if a[0].startswith('textre:') else None
            for n in root.iter():
                if (rx.search(n.get('text') or '') if rx else n.get('text') == a[0]):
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
            # k.py's words where it found nothing to check, so that no state is read off them; with
            # `waits`, the old line's pattern in place of the row's text.
            w = self.old_words()
            name = w[1] if w and len(w) > 1 and w[0] == 'checkstate' else a[0]
            self.log(f'  {name!r} checked={state}' if state else f'  checkstate: no checkable node found for {name!r}')
        elif cmd == 'devsaved':
            # The device's file written: its hash no longer the one given, and the same twice, 1 s
            # apart. The hash it settled on is ${DEVSHA}, for a later save of the same case.
            ctx['DEVSHA'] = self.stable(lambda: self.sha(a[0]), a[1], float(a[2]), a[0])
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
            # A poll that read no page source saw no toast: written in the step log, and a watch whose
            # every poll failed saw nothing at all, which fails (RUN.md 18.13).
            failed, polls = self.polls
            if failed:
                self.log(f'  events {a[1]}: {failed} of {polls} polls read no page source')
            if polls and failed == polls:
                raise Failed(f'events {a[1]}: no poll read the page source')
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
        self.polls = (sum('source error' in r for r in raw), sum('front' in r for r in raw))
        where = os.environ.get('KPG_EVENTS_RAW')
        if where:
            os.makedirs(where, exist_ok=True)
            with open(os.path.join(where, f'{label}-{now().replace(":", "")}.json'), 'w', encoding='utf-8') as f:
                json.dump({'label': label, 'secs': secs, 'notes0': notes0, 'notes1': notes1, 'polls': raw},
                          f, indent=1)
        return [f'events {label}: {x}' for x in sorted(lines)]
