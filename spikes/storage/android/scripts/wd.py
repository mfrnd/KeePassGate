# cspell:ignore appium textre metastate
"""A WebDriver client of the standard library alone, for the Appium server's UiAutomator2 driver.

Enough for the cases here: a session, finding an element by id, text or a UiSelector, waiting for
one, clicking, typing, reading text, the page source, and keys. Every call is logged with its
time when a log function is given.
"""
import json
import time
import urllib.error
import urllib.request

W3C = 'element-6066-11e4-a4ca-26b4eb24ab20'


class WebDriverError(RuntimeError):
    pass


class Session:
    def __init__(self, url, caps, log=None):
        self.url = url.rstrip('/')
        self.log = log or (lambda m: None)
        r = self._call('POST', '/session', {'capabilities': {'alwaysMatch': caps, 'firstMatch': [{}]}})
        self.id = r['sessionId'] if 'sessionId' in r else r['value']['sessionId']

    def _call(self, method, path, body=None, timeout=120):
        data = None if body is None else json.dumps(body).encode()
        req = urllib.request.Request(self.url + path, data=data, method=method,
                                     headers={'Content-Type': 'application/json'})
        try:
            with urllib.request.urlopen(req, timeout=timeout) as resp:
                out = json.loads(resp.read().decode() or '{}')
        except urllib.error.HTTPError as e:
            out = json.loads(e.read().decode() or '{}')
            v = out.get('value', {})
            raise WebDriverError(f"{method} {path}: {v.get('error')}: {str(v.get('message'))[:300]}") from None
        return out.get('value', out) if path != '/session' else out

    def s(self, method, path, body=None, timeout=120):
        return self._call(method, f'/session/{self.id}{path}', body, timeout)

    def quit(self):
        try:
            self._call('DELETE', f'/session/{self.id}')
        except (WebDriverError, OSError):
            pass

    # ---- finding
    def find(self, using, value):
        """The first element, or None."""
        r = self.s('POST', '/elements', {'using': using, 'value': value})
        if not r:
            return None
        return r[0].get(W3C) or r[0].get('ELEMENT')

    def by(self, spec):
        """`id:<full resource id>`, `rid:<id after :id/, any package>`, `text:<exact>`,
        `textre:<regex>`, `desc:<exact>`, `ui:<UiSelector>`. A `textre` matches the whole text and
        must hold no backslash: the driver's selector parser keeps one escaped here as two."""
        kind, _, v = spec.partition(':')
        if kind == 'id':
            return 'id', v
        if kind == 'rid':
            return '-android uiautomator', f'new UiSelector().resourceIdMatches({json.dumps(".*:id/" + v)})'
        if kind == 'text':
            return '-android uiautomator', f'new UiSelector().text({json.dumps(v)})'
        if kind == 'textre':
            return '-android uiautomator', f'new UiSelector().textMatches({json.dumps(v)})'
        if kind == 'desc':
            return 'accessibility id', v
        if kind == 'ui':
            return '-android uiautomator', v
        raise ValueError(spec)

    def wait(self, spec, secs=30.0, poll=0.2):
        using, value = self.by(spec)
        start = time.monotonic()
        end = start + secs
        refreshed = start
        while True:
            el = self.find(using, value)
            if el is not None:
                return el
            if time.monotonic() > end:
                return None
            # A find was seen to miss for 20 s an element the page source then showed, once, on the
            # screen after a first start: reading the page source every 3 s of misses refreshes
            # what the finds see.
            if time.monotonic() - refreshed > 3:
                self.source()
                refreshed = time.monotonic()
            time.sleep(poll)

    def gone(self, spec, secs=30.0, poll=0.3):
        using, value = self.by(spec)
        end = time.monotonic() + secs
        while self.find(using, value) is not None:
            if time.monotonic() > end:
                return False
            time.sleep(poll)
        return True

    # ---- acting
    def click(self, el):
        self.s('POST', f'/element/{el}/click', {})

    def text_of(self, el):
        return self.s('GET', f'/element/{el}/text')

    def type(self, el, text):
        self.s('POST', f'/element/{el}/value', {'text': text})

    def clear(self, el):
        self.s('POST', f'/element/{el}/clear', {})

    def rect(self, el):
        """{'x', 'y', 'width', 'height'} of an element on the screen."""
        return self.s('GET', f'/element/{el}/rect')

    def settings(self, **values):
        """The driver's settings, as `enableMultiWindows` (every window searched, or the one in
        front only)."""
        self.s('POST', '/appium/settings', {'settings': values})

    def source(self):
        return self.s('GET', '/source')

    def key(self, code, meta=0):
        """A key pressed through the driver, with the meta state given (as ctrl), which adb's
        input keyevent cannot send."""
        self.s('POST', '/appium/device/press_keycode', {'keycode': code, 'metastate': meta} if meta else
               {'keycode': code})
