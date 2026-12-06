#!/usr/bin/env python3
# cspell:ignore ktime
"""Runs k.py unchanged, timing it: every adb call (by kind), every sleep and every flow line.

  python3 ktime.py <dir of k.py> <events file> run <flow> [VAR=value ...]

The events file gets one JSON object per line: {"e": "line", "t", "msg"} for each flow line k.py
logs, {"e": "adb", "k": kind, "t0", "t1"} for each adb call, {"e": "sleep", "t0", "s"} for each
sleep. Nothing k.py does is changed: the three functions are wrapped, not replaced.
"""
import json
import sys
import time

sys.path.insert(0, sys.argv[1])
import k  # noqa: E402

EV = open(sys.argv[2], 'a', encoding='utf-8')
_mono = time.monotonic
_sleep = time.sleep
_adb = k.adb
_log = k.log


def emit(o):
    EV.write(json.dumps(o) + '\n')
    EV.flush()


def kind(a):
    if a[:3] == ('exec-out', 'uiautomator', 'dump'):
        return 'dump'
    if a[:2] == ('shell', 'input'):
        return 'input'
    if a[:1] == ('shell',):
        return 'shell'
    return 'adb-' + (a[0] if a else '?')


def adb(*a):
    t0 = _mono()
    try:
        return _adb(*a)
    finally:
        emit({'e': 'adb', 'k': kind(a), 't0': t0, 't1': _mono()})


def sleep(s):
    emit({'e': 'sleep', 't0': _mono(), 's': s})
    _sleep(s)


def log(msg):
    emit({'e': 'line', 't': _mono(), 'msg': msg})
    _log(msg)


k.adb = adb
k.log = log
time.sleep = sleep
emit({'e': 'start', 't': _mono()})
sys.argv = [sys.argv[0]] + sys.argv[3:]
rc = k.main()
emit({'e': 'end', 't': _mono()})
sys.exit(rc)
