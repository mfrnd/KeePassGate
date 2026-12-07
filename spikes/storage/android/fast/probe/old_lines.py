# cspell:ignore textre sname
"""Holds the old flows' lines the cases' steps carry (steps.py) to the record's step lines, before
any run: each batch line's case unrolled to the lines its steps would log, the steps inside an
`ifthen` taken where the record's log has the wait answered, and held line by line, in order, to
the step lines of the recorded log of the same tag (`<flow>.flow:<n> <command>`), the record's
password written `<the password>` as the cases write it and Keepass2Android's old open flows'
start of the program (`sh monkey`, `clear ^OK$`) set aside, since a case starts from the
snapshot's start screen (RUN.md 18.9). The KeePassDX cases (`kpdx_cases.py`, RUN.md 18.10) and
KeePassDroid's (`kpd_cases.py`, 18.11) keep their open flow's start, and a chain ported to its last
counted step is held up to that step.

    uv run --no-project python -I -X utf8 old_lines.py <batch file>...

Prints a line per case, the lines that differ under a case that differs, and exits 0 when every
case's lines are the record's.
"""
import difflib
import os
import re
import sys

FAST = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
sys.path.insert(0, FAST)
import k2a_bg_cases
import k2a_cases
import kpd_cases
import kpdx_cases
import steps

REC = os.path.join(os.path.dirname(FAST), 'recorded')
SKIP = re.compile(r'^(k2a-(sy-)?open\.flow:(4|5)|k2a-sftp-open\.flow:(3|4)) ')
CASES = {**k2a_cases.CASES, **k2a_bg_cases.CASES, **kpdx_cases.CASES, **kpd_cases.CASES}
SY = ('sy', 'sftp')


def record_of(case, tag):
    if case in kpd_cases.CASES:
        # KeePassDroid's (RUN.md 18.11): the first measurement's runs (op), its attempt not counted
        # that a case makes as meant, and the overwrite measurement's (ow).
        if kpd_cases.CASES[case][0] == 'ow':
            return os.path.join(REC, 'overwrite', 'logs', 'runs', 'kpd', tag + '.log')
        counted = os.path.join(REC, 'logs', 'runs', 'kpd', tag + '.log')
        return counted if os.path.exists(counted) else os.path.join(REC, 'logs', 'runs', 'kpd', 'not-counted', tag + '.log')
    if case in kpdx_cases.CASES:
        # The first measurement's KeePassDX runs (op), the KeePassDX measurement's merge paths (B),
        # its other runs (ow), and Keepass2Android's on its files (state none).
        kind, state, _ = kpdx_cases.CASES[case]
        if state == 'none':
            return os.path.join(REC, 'keepassdx', 'logs', 'runs', 'k2a', tag + '.log')
        if kind == 'B':
            return os.path.join(REC, 'keepassdx', 'logs', 'B', 'kpdx', tag + '.log')
        if kind == 'ow':
            return os.path.join(REC, 'keepassdx', 'logs', 'runs', 'kpdx', tag + '.log')
        return os.path.join(REC, 'logs', 'runs', 'kpdx', tag + '.log')
    if CASES[case][0] in SY:
        # The background measurement's runs (RUN.md 16) or the synchronize measurement's (12).
        bg = os.path.join(REC, 'k2a-background', 'logs', 'sync', tag + '.log')
        return bg if os.path.exists(bg) else os.path.join(REC, 'k2a-synchronize', 'logs', 'sync', tag + '.log')
    if tag.startswith('x-'):
        return os.path.join(REC, 'overwrite', 'logs', 'explore', 'k2a-' + tag[2:] + '.log')
    if re.search(r'-attempt\d+$', tag):
        return os.path.join(REC, 'overwrite', 'logs', 'not-counted', 'k2a-' + tag + '.log')
    return os.path.join(REC, 'overwrite', 'logs', 'runs', 'k2a', tag + '.log')


def unroll(seq, ctx, there):
    r = steps.Runner(None, None, None)
    out = []
    for st in seq:
        if st and isinstance(st[0], str) and steps.OLD_LINE.match(st[0]):
            out.append(r.sub(st[0], ctx))
            st = st[1:]
        if st and st[0] in ('ifthen', 'ifnot') and there and there.pop(0) == (st[0] == 'ifthen'):
            out += unroll(st[3], ctx, there)
    return out


def main(argv):
    bad = n = 0
    for batch in argv:
        with open(batch, encoding='utf-8') as fh:
            batch_lines = fh.read().splitlines()
        for ln in batch_lines:
            if not ln.strip() or ln.startswith('#'):
                continue
            w = ln.split()
            case, _, arriving, tag = w[:4]
            kind, state, flow = CASES[case]
            if kind not in ('ow', *SY) and case != 'x-webdav' and case not in kpdx_cases.CASES and \
                    case not in kpd_cases.CASES:
                continue
            given = dict(x.split('=', 1) for x in w[4:])
            prog = 'kpd' if case in kpd_cases.CASES else 'kpdx' if case in kpdx_cases.CASES and state != 'none' else 'k2a'
            name = given.get('NAME') or (f'kpg-{tag}' if kind in SY else f'{prog}-{tag}')
            ctx = {'NAME': name, 'SNAME': name + '.kdbx', 'TAG': tag, 'ARRIVING': arriving, 'ENTRY': 'phone-entry',
                   'PKG': 'keepass2android.keepass2android', **given}
            with open(record_of(case, tag), encoding='utf-8', errors='replace') as fh:
                lines = fh.read().splitlines()
            want = [re.sub(r'dummy-password-for-a-throwaway-file|<invented>', '<the password>', m.group(1))
                    for m in (re.match(r'^\[[^]]+\] (\S+\.flow:\d+ .*)$', x) for x in lines) if m]
            want = [x for x in want if not SKIP.search(x)]
            there = [not re.search(r'is not there', lines[i + 1]) for i, x in enumerate(lines)
                     if re.match(r'^\[[^]]+\] \S+\.flow:\d+ if(then|not) ', x) and i + 1 < len(lines)]
            got = unroll(flow(ctx) if callable(flow) else flow, ctx, there)
            # A recorded case that failed stopped at its failing step, as the case stops at it; a
            # case that ports a failed run's counted steps alone (a chain) stops at its last.
            if any('FAILED' in x for x in lines) and want and want[-1] in got:
                got = got[:got.index(want[-1]) + 1]
            elif any('FAILED' in x for x in lines) and got and got[-1] in want:
                want = want[:want.index(got[-1]) + 1]
            diff = [d for d in difflib.unified_diff(want, got, lineterm='', n=0)
                    if not d.startswith(('---', '+++', '@@'))]
            n += 1
            bad += bool(diff)
            print(f'{"DIFFERS " if diff else "same    "} {case} {tag}: {len(got)} lines, the record {len(want)}')
            for d in diff:
                print('    ' + d[:170])
    print(f'{n} cases, {n - bad} the same, {bad} not')
    return 0 if n and not bad else 1


if __name__ == '__main__':
    sys.exit(main(sys.argv[1:]))
