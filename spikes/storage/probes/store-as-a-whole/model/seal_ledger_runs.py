"""ADDED (seal's ledger): the bridges of Seal again and of a store started again, with Seal again writing
its ledger, read with and without the ledgers that name nothing.

Run:  uv run --no-project python -I -X utf8 seal_ledger_runs.py empty, with SEAL_LEDGER set
      uv run --no-project python -I -X utf8 seal_ledger_runs.py shrunk, with SEAL_LEDGER set

The model's seal wrote a ledger even where it had nothing to name, which read.py takes for damage,
since a ledger has no strings then; the product's seal writes no ledger there. `empty` plays the
histories of `seal_runs.py bridge two 2000 71` and of `restart_runs.py bridge hand 2000 72` through
their own bridges twice: with every file as the Encoder writes it, and with every ledger that names
nothing left out of the file read.py reads, as the product would have written it. Each prints the
steps compared, the steps at which the model and read.py differ, and the readings in which a ledger
naming nothing was left out.

ADDED (empty ledger): the model writes no ledger where it would name nothing (`crdt_model.write_ledger`).
`shrunk` plays the shortest history at which the bridges differed, `del 0 (head new) 0 ; reseal 0`, and
holds read.py to the model at each step; it exits 1 where the two read otherwise.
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


# ADDED (empty ledger): the shortest history at which the bridges differed, a store whose only summary entry
# was deleted with no deletion record, then sealed
SHRUNK = [('del', 0, ('head', 'new'), 0), ('reseal', 0)]
NODES = {'root': 'aa' * 16, 'N': 'bb' * 16}


def part_shrunk():
    """ADDED (empty ledger): SHRUNK played in the configuration of the bridge of Seal again, every write saved
    at once as the hand sequences play (HAND_FLAGS), each step's file written by the Encoder and read by
    read.py beside the model's fold: whether each reads the store whole, the ledgers present and the names
    they hold. Exits 1 where the two read otherwise at any step."""
    if not M.seal_ledger():
        raise SystemExit('SEAL_LEDGER is not set')
    SR.setup()
    RD.ANSWERS, RD.JUDGE, RD.SEAL, S.HEX = True, 'lost', True, True
    M.STARTS = RD.STARTS = RD.ROOM = False
    S.KINDS = KINDS
    SR.ledger_read(RD, S)
    print('== %s, in the configuration of the bridge of Seal again with its ledger, every write saved at once:'
          ' each step\'s file read by read.py beside the model\'s fold' % ' ; '.join(SR.fmt(o) for o in SHRUNK))
    W = M.World(2, SR.HAND_FLAGS)
    enc = S.Encoder(W, NODES)
    differ = 0
    for k, op in enumerate(SHRUNK):
        applied = W.step(op)
        rep = W.view(op[1])
        v = W.fold(rep)
        r = RD.read(SR.file_of(rep, enc, NODES), history=True)
        leds = sorted(len(W.EL[u].after) for u, (eid, mt, ok) in rep.entries.items() if u == eid and W.EL[u].kind == 'led')
        same = (v['status'] == 'ok') == (r['status'] == 'ok')
        differ += not same
        print('   step %d, %s: %s; ledgers present %s; model %s; read.py %s%s; %s' % (
            k, SR.fmt(op), 'applied' if applied else 'did not apply',
            ', '.join('naming %d' % n for n in leds) or 'none', v['status'], r['status'],
            ' (%s)' % '; '.join(r['losses']['reasons']) if r['losses']['reasons'] else '',
            'alike' if same else 'DIFFER'))
    print('   %s' % ('the model and read.py read alike at every step' if not differ
                     else 'the model and read.py read otherwise at %d of %d steps' % (differ, len(SHRUNK))))
    return differ


def main():
    sys.stdout.reconfigure(newline='\n')
    if sys.argv[1] == 'empty':
        part_empty()
    elif sys.argv[1] == 'shrunk':      # ADDED (empty ledger)
        sys.exit(1 if part_shrunk() else 0)
    else:
        raise SystemExit('unknown part ' + sys.argv[1])


if __name__ == '__main__':
    main()
