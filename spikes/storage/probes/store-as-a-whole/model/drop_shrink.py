"""ADDED (drop): D3's histories that end beyond their ideal, each with the merge that ends it, replayed by
crdt_model.run, shrunk by removing every step whose removal keeps the property failing, and replayed step
by step; then each shrunk history played again with the amended rule 4 off (ROOTS, the control) and with
no compaction.

Run:  uv run --no-project python -I -X utf8 drop_shrink.py
"""
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import crdt_model as M  # noqa: E402
import compact_runs as CR  # noqa: E402
import drop_runs as DR  # noqa: E402

FLAGS = DR.FLAGS


def view(W, i, watch):
    return DR.line(W, W.fold(W.reps[i]), i, watch)


def replay(ops, watch):
    W = M.World(2, FLAGS)
    W.maxclients = 6
    for k, op in enumerate(ops):
        ok = W.step(op)
        print('      %2d. %-34s%s copy 0: %s | copy 1: %s' % (
            k + 1, DR.fmt(op), '' if ok else ' (does not apply)', view(W, 0, watch), view(W, 1, watch)))
        if ok:
            for i in (0, 1):
                I = M.at_clock(W, W.ideal(i), i)
                w = M.narrower(M.at_clock(W, W.fold(W.reps[i]), i), I, W.reps[i].nodes)
                if w:
                    print('          copy %d beyond its own ideal: %s' % (i, w))


def shrink(ops, prop, detail):
    """Greedy, as compact_runs.shrink, keeping the property and the copy and certificate it names: a step
    goes where the same copy still fails it for the same certificate."""
    changed = True
    while changed:
        changed = False
        for k in range(len(ops)):
            cand = ops[:k] + ops[k + 1:]
            if any(f[0] == prop and f[2] == detail for f in M.run(cand, 2, FLAGS, check_conv=False)):
                ops, changed = cand, True
                break
    return ops


def main():
    sys.stdout.reconfigure(newline='\n')
    DR.setup()
    hs = dict((h[0], h) for h in DR.d3_histories())
    cases = [('D3', ('merge', 'kp_other', 1, 0)), ('D3', ('merge', 'xc', 1, 0)),
             ('D3g', ('merge', 'kp_sync', 0, 1)), ('D3g', ('merge', 'kp_sync', 1, 0)), ('D3g', ('merge', 'xc', 0, 1)),
             ('D3t', ('merge', 'xc', 1, 0))]
    print('== D3\'s histories with the merge that ends each beyond its ideal, run by crdt_model.run, shrunk, replayed')
    for name, merge in cases:
        ops = list(hs[name][2]) + [merge]
        watch = hs[name][3]
        fails = [f for f in M.run(ops, 2, FLAGS, check_conv=False) if M.ends(f[0])]
        print('## %s, then %s: %s' % (name, DR.fmt(merge), ', '.join('%s at %d (%s)' % f for f in fails) or 'no failure'))
        if not fails:
            continue
        prop, detail = fails[0][0], fails[0][2]
        small = shrink(ops, prop, detail)
        print('   shrunk to %d steps: %s' % (len(small), ' ; '.join(DR.fmt(op) for op in small)))
        replay(small, watch)
        for label, roots, plain in (('the amended rule 4 off (ROOTS, the control)', False, False),
                                    ('with no compaction', True, True)):
            M.ROOTS = roots
            seq = [op for op in small if not (plain and op[0] == 'compact')]
            f2 = [f for f in M.run(seq, 2, FLAGS, check_conv=False) if M.ends(f[0])]
            W = M.World(2, FLAGS)
            W.maxclients = 6
            for op in seq:
                W.step(op)
            d = merge[2]
            print('   %s: copy %d %s; %s' % (label, d, view(W, d, watch),
                                           ', '.join('%s at %d (%s)' % f for f in f2) or 'no failure'))
            M.ROOTS = True


if __name__ == '__main__':
    main()
