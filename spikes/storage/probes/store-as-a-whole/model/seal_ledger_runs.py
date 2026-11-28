"""ADDED (seal's ledger): the bridges of Seal again and of a store started again, with Seal again writing
its ledger, read with and without the ledgers that name nothing.

Run:  uv run --no-project python -I -X utf8 seal_ledger_runs.py empty, with SEAL_LEDGER set

The model's seal writes a ledger even where it has nothing to name, which read.py takes for damage,
since a ledger has no strings then; the product's seal writes no ledger there. `empty` plays the
histories of `seal_runs.py bridge two 2000 71` and of `restart_runs.py bridge hand 2000 72` through
their own bridges twice: with every file as the Encoder writes it, and with every ledger that names
nothing left out of the file read.py reads, as the product would have written it. Each prints the
steps compared, the steps at which the model and read.py differ, and the readings in which a ledger
naming nothing was left out.
"""
import json
import os
import sys
import time

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
sys.path.insert(0, os.path.join(os.path.dirname(HERE), 'probe'))
import crdt_model as M  # noqa: E402
import read as RD  # noqa: E402
import restart_runs as RR  # noqa: E402
import seal_runs as SR  # noqa: E402
import store as S  # noqa: E402

READ = RD.read
KINDS = S.KINDS
LEFT = [0]


def naming_nothing(e):
    """A ledger with no strings: content holding nonce alone, or v and nonce, and no KPG.S string."""
    s = e['strings']
    if any(k.startswith('KPG.S.') for k in s) or 'KPG.Data' not in s:
        return False
    try:
        d = json.loads(s['KPG.Data'])
    except ValueError:
        return False
    return isinstance(d, dict) and set(d) in ({'nonce'}, {'v', 'nonce'})


def read_left_out(d, **kw):
    """read.py over the file with every ledger naming nothing left out."""
    gone = [u for u, e in d['entries'].items() if naming_nothing(e)]
    if gone:
        LEFT[0] += 1
        d = dict(d, entries={u: e for u, e in d['entries'].items() if u not in gone})
    return READ(d, **kw)


def bridges(left_out):
    RD.read = read_left_out if left_out else READ
    LEFT[0] = 0
    out = []
    per, count = 100, 2000
    for name, chunk, config, seed in (('Seal again, two copies, seed 71', SR.bridge_chunk, 'two', 71),
                                      ('a store started again, hand, seed 72', RR.bridge_chunk, 'hand', 72)):
        if chunk is SR.bridge_chunk:    # the configuration of Seal again, as its own process would hold it
            M.STARTS = RD.STARTS = RD.ROOM = False
            S.KINDS = KINDS
        compared = differ = 0
        first = None
        for c in range((count + per - 1) // per):
            res = chunk((config, seed * 100003 + c, min(per, count - c * per), 4, 12))
            compared += res[0]
            differ += len(res[1])
            if res[1] and first is None:
                first = res[1][0]
        out.append((name, compared, differ, first))
    RD.read = READ
    return out, LEFT[0]


def part_empty():
    t0 = time.time()
    if not M.seal_ledger():
        raise SystemExit('SEAL_LEDGER is not set')
    print('== the bridges of Seal again and of a store started again, 2000 histories each, with Seal again writing'
          ' its ledger: the files as the Encoder writes them, then with every ledger that names nothing left out'
          ' of the file read.py reads')
    for left_out in (False, True):
        res, left = bridges(left_out)
        print('   %s:' % ('every ledger naming nothing left out, in %d readings' % left if left_out
                         else 'the files as written'))
        for name, compared, differ, first in res:
            print('      %s: steps compared %d, steps that differ %d' % (name, compared, differ))
            if first:
                print('         first: %s, at %s' % (' ; '.join(SR.fmt(o) for o in first[0]), SR.fmt(first[1])))
    print('== %.0f s' % (time.time() - t0))


def main():
    sys.stdout.reconfigure(newline='\n')
    if sys.argv[1] == 'empty':
        part_empty()
    else:
        raise SystemExit('unknown part ' + sys.argv[1])


if __name__ == '__main__':
    main()
