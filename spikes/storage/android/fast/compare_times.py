# cspell:ignore amcoff amcon notifs
"""Holds the background measurement's times (`measured-k2a-background.md`) on a fresh record by
their order and by bounds, as the maintainer ruled for the port (RUN.md 18.12): each time read off a
fresh run's step log as `checks\\k2a_background.py` reads it off the record's, from the event's own
line to the first `watch` line showing the change, and held to the paper's number with a tolerance
of 4 s, two of `watch.sh`'s polls; beside it the recorded run's time of the same tag. A time the
paper states as "within N s" holds when the fresh time is at most N + 4 s, one it states as "N s"
when the fresh time is within 4 s of N; the order holds when the change came after its event and
inside the window watched. A miss is printed as one, and the paper is not changed.

    uv run --no-project python -I -X utf8 compare_times.py <fresh background part> <recorded background part>

Both are a background measurement's record (`runs\\`, `logs\\sync\\`, `base\\`), the fresh one as
`layout.py` writes it. A run the record holds and the fresh record does not is named as missing and
fails, so that a time is never passed for want of its run. Prints a line per time and exits 0 when
every time holds and no run is missing.

What it can tell apart (RUN.md 18.13): each time is held to the paper's number, not to the recorded
run's, under a tolerance of 4 s, so a fresh run whose time is another run's of the same kind, or a
time moved by less than the tolerance, holds; the order (after the event, inside its window) is held
in every run.
"""
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(os.path.dirname(HERE), 'checks'))
from k2a_background import ON, SYNCING, WAITING, Ctx, after, merged_at

TOLERANCE = 4.0


def show(v):
    return 'none' if v is None else f'{v:.1f} s'


def thaw_to_merge(x, t):
    lg = x.log(t)
    th, _ = lg.thaw()
    w = merged_at(lg.watch('unattended'), x.snew12())
    return (after(th, w['t']) if th and w else None), 45


def unlock_to_merge(x, t):
    lg = x.log(t)
    unlock = lg.tapped('Unlock', lg.step(r'include k2a-bg-return-c\.flow$'))
    w = merged_at(lg.watch('after-unlock'), x.snew12())
    return (after(lg.time(unlock), w['t']) if unlock > 0 and w else None), 20


def thaw_to_waiting(x, t):
    lg = x.log(t)
    th, _ = lg.thaw()
    w = next((w for w in lg.watch('unattended') if WAITING in [n for s, n in w['notifs'] if s == SYNCING]), None)
    return (after(th, w['t']) if th and w else None), 45


def thaw_to_question(x, t):
    lg = x.log(t)
    th, _ = lg.thaw()
    first = lg.merge_dialogs()
    return (after(th, lg.time(first[0])) if th and first else None), None


def second_cache_to_server(x, t):
    lg = x.log(t)
    before = x.dump(t, 'server-after-return').sha[:12]
    ws = lg.watch('second-save')
    c = next((w for w in ws if w['version'][:12] != before), None)
    s = next((w for w in ws if w['server'] and w['server'] != before), None)
    return (after(c['t'], s['t']) if c and s else None), 30


def turn2_save_to_merge(x, t):
    lg = x.log(t)
    save = lg.tapped('Save', lg.step(r'include k2a-sy-pw-P2\.flow$'))
    ws = lg.watch('turn-2')
    w = next((w for w in ws if w['server'] and w['server'] == w['version'][:12] and w['server'] != x.sold12()), None)
    return (after(lg.time(save), w['t']) if save > 0 and w else None), None


# (what, the paper's words, the runs, the measure, the paper's number, "within" or "about").
TIMES = [
    ('the merge after the thaw', 'within 3 s of the thaw', ON['a'] + ON['b'], thaw_to_merge, 3, 'within'),
    ('the merge after the thaw', 'within 5 s, screen off', ON['d'], thaw_to_merge, 5, 'within'),
    ('the merge after the press on Unlock', 'within 5 s of Unlock (prose 4 s)', ON['c'], unlock_to_merge, 5, 'within'),
    ('"User interaction required" after the thaw', 'within 3 s', ['bg-b-amcoff-r1'], thaw_to_waiting, 3, 'within'),
    ('"User interaction required" after the thaw', 'within 2 s', ['bg-d-amcoff-r1'], thaw_to_waiting, 2, 'within'),
    ('"Merge changes?" after the thaw', 'at the first look, 49 s after the thaw', ['bg-a-amcoff-r1'], thaw_to_question,
     49, 'about'),
    ('the second save, the cache to the server', 'within 3 s', ['bg-a-amcon-r1', 'bg-b-amcon-r1', 'bg-b-amcon-r2'],
     second_cache_to_server, 3, 'within'),
    ('turn 2 merged after the press on Save', 'by the first look, 29 s after Save', ['adv-r1'], turn2_save_to_merge,
     29, 'about'),
]


def main(argv):
    fresh, rec = Ctx(os.path.abspath(argv[0])), Ctx(os.path.abspath(argv[1]))
    n = bad = missing = 0
    for what, words, tags, fn, number, how in TIMES:
        for t in tags:
            if not os.path.exists(os.path.join(fresh.root, 'logs', 'sync', t + '.log')):
                if os.path.exists(os.path.join(rec.root, 'logs', 'sync', t + '.log')):
                    print(f'MISSING {t:<20} {what}: the record holds the run, the fresh record does not')
                    missing += 1
                continue
            n += 1
            try:
                got, window = fn(fresh, t)
            except (OSError, IndexError, KeyError, TypeError, AttributeError) as e:
                got, window = None, None
                print(f'  ({t}: {type(e).__name__}: {e})')
            try:
                was, _ = fn(rec, t)
            except (OSError, IndexError, KeyError, TypeError, AttributeError):
                was = None
            order = got is not None and got > 0 and (window is None or got <= window + 2.5)
            bound = got is not None and (got <= number + TOLERANCE if how == 'within' else abs(got - number) <= TOLERANCE)
            ok = order and bound
            bad += not ok
            held = f'at most {number + TOLERANCE:g} s' if how == 'within' else \
                f'{number - TOLERANCE:g} to {number + TOLERANCE:g} s'
            print(f'{"holds  " if ok else "MISSES "} {t:<20} {what}: fresh {show(got)}, recorded {show(was)}; '
                  f'the paper {words}, held to {held}; order {"held" if order else "NOT held"}')
    print(f'{n} times, {n - bad} hold, {bad} miss; {missing} runs missing')
    return 0 if n and not bad and not missing else 1


if __name__ == '__main__':
    sys.exit(main(sys.argv[1:]))
