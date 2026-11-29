"""ADDED (drop): STORE.md 648 in the model, held to the product's own sequences before anything of the drop
is run, as the bridge of measured-seal 6 held read.py to the model.

Run:  uv run --no-project python -I -X utf8 chain_runs.py PART, its output into out\\drop

Parts:
  product    every test of the product's StoreAdmissionChainTests and every sequence of its
             StoreAdmissionMergeTests (origin/master b9320be1), replayed in the model with crdt_model.CHAIN
             on: the composed stores of the first built element by element as the test composes them, the
             sequences of the second played by the model's acts in two copies and merged by each method the
             model holds both ways; each answer the test asserts printed beside the model's, every
             disagreement marked DIFFERS

The store is the configuration of the compaction (compact_runs.py: a store started again, the standing
answers to a renewal, Seal again, the ledger), with crdt_model.CHAIN on; DROP is off, and with it on every
answer here is the same, since nothing here compacts.
"""
import itertools
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import crdt_model as M  # noqa: E402
import compact_runs as CR  # noqa: E402

FLAGS = CR.HAND_FLAGS
SERVED = 'a0'
MAX_ITEMS = 9999        # StoreFormat.MaxItems


def setup(drop=False):
    CR.setup()
    M.CHAIN = True
    M.DROP = drop
    M.ROOTS = True


def key(n):
    return 'k%d' % n


# ------------------------------------------------------------------ composed stores, StoreAdmissionChainTests
class Chained:
    """The records, deletion records and items of a store, composed afresh for each reading with the
    authority served and a single summary entry over every item, as the test's own class composes them."""

    def __init__(self):
        self.W = M.World(1, FLAGS)
        self.records, self.deleted, self.items, self.refs = [], [], [], []

    def add(self, e):
        self.records.append(e)
        return e

    def drop(self, e):
        self.records = [x for x in self.records if x.id != e.id]

    def admission(self, n, client=None, frm=None, issuer=None):
        W = self.W
        W.n += 1
        e = M.El('rec:%s#%d' % (key(n), W.n), 'rec', key(n), data=(issuer or SERVED, frozenset(['ops'])))
        e.frm = key(frm) if frm is not None else None
        e.carry = key(client if client is not None else 0)
        W.EL[e.id] = e
        return e

    def statement(self, n, renewed, frm):
        e = self.W.mk('wd', key(n))
        e.ren, e.frm = frozenset(key(x) for x in renewed), (key(frm) if frm is not None else None)
        return e

    def restating(self, e):
        self.items.append((e.id, e.obj, e.ren, e.frm, e.na))

    def take_away(self, n, renewed, frm, by):
        e = self.statement(n, renewed, frm)
        if by == 'a record':
            self.add(e)
            self.restating(e)
        elif by == 'an item':
            self.restating(e)
        else:
            self.deleted.append(e.id)
        return e

    def revoke(self, client):
        e = self.W.mk('ref', key(client), data=('revoked', key(client)))
        self.add(e)
        self.refs.append(('revoked', key(client)))

    def read(self):
        W = self.W
        rep = M.Rep()
        rep.nodes = dict(W.reps[0].nodes)
        rep.entries['auth:a0'] = ['auth:a0', 1, True]
        for e in self.records:
            rep.entries[e.id] = [e.id, 2, True]
        for u in self.deleted:
            rep.dels[u] = 3
        W.n += 1
        h = M.El('H001.%d' % W.n, 'head', 'store', height=1,
                 data={'ref': frozenset(self.refs), 'prem': frozenset(), 'regs': frozenset(), 'wd': frozenset(self.items)})
        W.EL[h.id] = h
        rep.entries[h.id] = [h.id, 2, True]
        return W.fold(rep)


def admitted(v, n):
    return v['status'] == 'ok' and key(n) in v['adm']


class Checks:
    def __init__(self):
        self.n, self.bad = 0, []

    def that(self, test, what, got, want):
        self.n += 1
        mark = '' if got == want else '   DIFFERS'
        if mark:
            self.bad.append('%s: %s' % (test, what))
        print('   %-12s %-58s model %-9s product %s%s' % ('', what, got, want, mark))


def chain_tests(ck):
    def t(name):
        print('## StoreAdmissionChainTests.%s' % name)
        return name

    for by in ('a record', 'an item'):
        n = t('A_renewal_a_statement_names_is_admitted_and_a_renewal_it_does_not_name_is_not(%s)' % by)
        s = Chained()
        s.add(s.admission(1, frm=0))
        s.add(s.admission(2, frm=0))
        s.take_away(0, [1], None, by)
        v = s.read()
        ck.that(n, 'whole', v['status'], 'ok')
        ck.that(n, 'named, admitted', admitted(v, 1), True)
        ck.that(n, 'not named, admitted', admitted(v, 2), False)

    n = t('A_renewal_onward_from_a_renewal_that_does_not_count_is_not_admitted_also_once_the_certificate_between_was_given_up')
    s = Chained()
    s.take_away(0, [], None, 'a record')
    between = s.add(s.admission(1, frm=0))
    s.add(s.admission(2, frm=1))
    ck.that(n, '1 admitted', admitted(s.read(), 1), False)
    ck.that(n, '2 admitted', admitted(s.read(), 2), False)
    s.drop(between)
    s.take_away(1, [2], 0, 'a record')
    ck.that(n, '2 admitted once 1 given up', admitted(s.read(), 2), False)

    for between_first in (True, False):
        n = t('Certificates_taken_away_in_either_order_leave_the_renewal_after_them_admitted(%s)' % between_first)
        W = M.World(1, FLAGS)
        W.maxclients = 6
        ops = [('renewcert', 0, 'c0', 'c0', 'c0.b'), ('renewcert', 0, 'c0', 'c0.b', 'c0.n')]
        ops += [('takeaway', 0, x) for x in (('c0.b', 'c0') if between_first else ('c0', 'c0.b'))]
        ok = [W.step(op) for op in ops]
        v = W.fold(W.reps[0])
        ck.that(n, 'every act applies', all(ok), True)
        ck.that(n, 'newest admitted', v['status'] == 'ok' and 'c0.n' in v['adm'], True)
        ck.that(n, 'between admitted', 'c0.b' in v['adm'], False)
        ck.that(n, 'paired admitted', 'c0' in v['adm'], False)

    print('## StoreAdmissionChainTests.A_renewal_onward_from_a_certificate_whose_record_does_not_read_stays_refused_'
          'once_that_certificate_is_taken_away: not replayed, the model holds no record that does not read')

    n = t('A_renewal_from_a_certificate_only_a_deletion_record_tells_of_is_not_admitted')
    s = Chained()
    s.add(s.admission(1, frm=0))
    s.take_away(0, [], None, 'a deletion record')
    v = s.read()
    ck.that(n, '0 taken away by the deletion record', key(0) in v['stm']['taken'], True)
    ck.that(n, '1 admitted', admitted(v, 1), False)

    n = t('A_deletion_record_of_a_record_an_item_restates_changes_nothing')
    s = Chained()
    s.add(s.admission(1, frm=0))
    r = s.statement(0, [1], None)
    s.restating(r)
    s.deleted.append(r.id)
    ck.that(n, '1 admitted', admitted(s.read(), 1), True)

    n = t('An_admission_whose_certificate_of_origin_is_nowhere_is_not_admitted')
    s = Chained()
    s.add(s.admission(1, frm=9))
    ck.that(n, '1 admitted, its origin nowhere', admitted(s.read(), 1), False)
    s.add(s.admission(9))
    ck.that(n, '1 admitted, its origin admitted', admitted(s.read(), 1), True)

    n = t('Statements_of_a_certificate_holding_other_origins_let_a_renewal_count_only_where_each_origin_passes')
    s = Chained()
    s.add(s.admission(0))
    s.add(s.admission(2, frm=1))
    s.take_away(1, [2], 0, 'a record')
    s.take_away(1, [2], 5, 'a record')
    ck.that(n, '2 admitted, an origin nowhere', admitted(s.read(), 2), False)
    s.add(s.admission(5))
    ck.that(n, '2 admitted, each origin admitted', admitted(s.read(), 2), True)

    n = t('Where_several_statements_took_a_certificate_away_a_renewal_each_names_counts_and_a_renewal_any_does_not_name_does_not_in_every_order')
    base = Chained()
    recs = [base.admission(1, frm=0), base.admission(2, frm=0), base.statement(0, [1, 2], None), base.statement(0, [1], None)]
    agree = True
    for order in itertools.permutations(recs):
        base.records, base.items = [], []
        for e in order:
            base.add(e)
            if e.kind == 'wd':
                base.restating(e)
        v = base.read()
        agree = agree and v['status'] == 'ok' and admitted(v, 1) and not admitted(v, 2)
    ck.that(n, 'in all 24 orders: whole, 1 admitted, 2 refused', agree, True)

    n = t('A_certificate_taken_away_while_its_admission_is_in_force_is_asked_of_both_origins')
    s = Chained()
    s.add(s.admission(0))
    s.add(s.admission(1, frm=9))
    s.add(s.admission(2, frm=1))
    s.take_away(1, [2], 0, 'a record')
    ck.that(n, 'asked: 2 admitted', admitted(s.read(), 2), False)
    s = Chained()
    s.add(s.admission(0))
    s.add(s.admission(1, frm=0))
    s.add(s.admission(2, frm=1))
    s.take_away(1, [2], 0, 'a record')
    ck.that(n, 'agreeing: 2 admitted', admitted(s.read(), 2), True)
    s = Chained()
    s.add(s.admission(0))
    s.add(s.admission(2, frm=1))
    s.take_away(1, [2], 0, 'a record')
    ck.that(n, 'deleted: 2 admitted', admitted(s.read(), 2), True)

    n = t('A_chain_that_leads_back_into_itself_admits_nobody')
    s = Chained()
    s.add(s.admission(1, frm=2))
    s.add(s.admission(2, frm=1))
    ck.that(n, 'admissions: 1 admitted', admitted(s.read(), 1), False)
    ck.that(n, 'admissions: 2 admitted', admitted(s.read(), 2), False)
    s = Chained()
    s.add(s.admission(2, frm=1))
    s.take_away(1, [2], 2, 'a record')
    ck.that(n, 'through a statement\'s origin: 2 admitted', admitted(s.read(), 2), False)

    n = t('A_renewal_from_a_certificate_several_admissions_name_and_that_was_not_taken_away_is_not_admitted_in_every_order')
    s = Chained()
    recs = [s.admission(0), s.admission(0, client=8), s.admission(1, frm=0)]
    agree = True
    for order in itertools.permutations(recs):
        s.records = list(order)
        agree = agree and not admitted(s.read(), 1)
    ck.that(n, 'in all 6 orders: 1 refused', agree, True)

    n = t('A_renewal_from_a_certificate_several_admissions_name_that_was_taken_away_is_answered_by_the_statements')
    s = Chained()
    first = s.add(s.admission(0))
    second = s.add(s.admission(0, client=8))
    s.add(s.admission(1, frm=0))
    s.take_away(0, [1], None, 'a record')
    ck.that(n, 'before the write: 1 admitted', admitted(s.read(), 1), True)
    s.drop(first)
    s.drop(second)
    ck.that(n, 'after it: 1 admitted', admitted(s.read(), 1), True)

    n = t('A_chain_of_admissions_several_times_longer_than_the_ceiling_on_items_is_answered_without_recursion')
    length = 3 * MAX_ITEMS
    s = Chained()
    s.add(s.admission(0))
    for at in range(1, length + 1):
        s.add(s.admission(at, frm=at - 1))
    ck.that(n, '%d admitted' % length, admitted(s.read(), length), True)
    s.add(s.admission(0, client=8))
    ck.that(n, 'its first listed twice: %d admitted' % length, admitted(s.read(), length), False)

    n = t('A_renewal_from_a_certificate_admitted_under_another_authority_is_not_admitted')
    s = Chained()
    s.add(s.admission(0, issuer='b'))
    s.add(s.admission(1, frm=0))
    ck.that(n, '1 admitted', admitted(s.read(), 1), False)

    n = t('A_renewal_from_a_certificate_whose_client_was_revoked_is_not_admitted')
    s = Chained()
    s.add(s.admission(0, client=8))
    s.add(s.admission(1, frm=0))
    s.revoke(8)
    v = s.read()
    ck.that(n, 'whole', v['status'], 'ok')
    ck.that(n, '1 admitted', admitted(v, 1), False)

    n = t('A_chain_through_as_many_statements_as_a_summary_entry_holds_is_answered_at_each_step')
    length = MAX_ITEMS - 2
    named, broken = Chained(), Chained()
    for s in (named, broken):
        s.add(s.admission(0))
        s.add(s.admission(length + 1, frm=length))
    for at in range(1, length + 1):
        named.take_away(at, [at + 1], at - 1, 'an item')
        broken.take_away(at, [] if at == length // 2 else [at + 1], at - 1, 'an item')
    v = named.read()
    ck.that(n, 'whole', v['status'], 'ok')
    ck.that(n, 'each statement names the next: %d admitted' % (length + 1), admitted(v, length + 1), True)
    ck.that(n, 'a statement in the middle names none: admitted', admitted(broken.read(), length + 1), False)

    n = t('A_statement_whose_renewed_is_absent_names_no_renewal')
    s = Chained()
    s.add(s.admission(1, frm=0))
    s.take_away(0, [], None, 'an item')
    v = s.read()
    ck.that(n, 'whole', v['status'], 'ok')
    ck.that(n, '1 admitted', admitted(v, 1), False)

    for failing in ('nowhere', 'a loop', 'listed twice', 'further back'):
        n = t('The_page_reads_a_renewal_whose_chain_fails_as_the_gate_does(%s)' % failing)
        s = Chained()
        if failing == 'nowhere':
            s.add(s.admission(2, frm=9))
        elif failing == 'a loop':
            s.add(s.admission(1, frm=2))
            s.add(s.admission(2, frm=1))
        elif failing == 'listed twice':
            s.add(s.admission(0))
            s.add(s.admission(0, client=8))
            s.add(s.admission(2, frm=0))
        else:
            s.take_away(0, [], None, 'a record')
            s.add(s.admission(1, frm=0))
            s.add(s.admission(2, frm=1))
        ck.that(n, '2 admitted', admitted(s.read(), 2), False)


# ------------------------------------------------------------------ StoreAdmissionMergeTests
PAIRED, RENEWED, ELSEWHERE, ONWARD = 'c0', 'c0.r', 'c0.e', 'c0.o'
LABEL = {PAIRED: 'paired', RENEWED: 'renewed', ELSEWHERE: 'renewed elsewhere', ONWARD: 'onward'}
METHODS = [('Synchronize', 'kp_sync'), ('Overwrite if newer, Overwrite existing, Keep existing', 'kp_other'),
           ('Create new IDs', 'import')]


def renew(i, frm, to):
    return ('renewcert', i, 'c0', frm, to)


def answers(*pairs):
    return dict((pairs[k], pairs[k + 1]) for k in range(0, len(pairs), 2))


def merge_sequences():
    """(name, before, first, second, after the second, expected(prog, into_first), stops(prog, into_first),
    after the merge), as the product's tests have them; 'D' for the copy a step is made in."""
    out = []
    out.append(('A_renewal_and_the_old_certificate_given_up_in_a_copy_meet_a_copy_from_before', [],
                [renew(0, PAIRED, RENEWED), ('giveup', 0, PAIRED)], [], [],
                lambda p, f: answers(PAIRED, False, RENEWED, True), None, []))
    out.append(('A_renewal_made_meanwhile_in_the_other_copy_and_a_renewal_onward_from_it_are_refused', [],
                [renew(0, PAIRED, RENEWED), ('giveup', 0, PAIRED)],
                [renew(1, PAIRED, ELSEWHERE), renew(1, ELSEWHERE, ONWARD)], [],
                lambda p, f: answers(PAIRED, False, RENEWED, True, ELSEWHERE, False, ONWARD, False), None, []))
    out.append(('A_renewal_onward_is_refused_also_once_the_certificate_between_was_given_up_there', [],
                [renew(0, PAIRED, RENEWED), ('giveup', 0, PAIRED)],
                [renew(1, PAIRED, ELSEWHERE), renew(1, ELSEWHERE, ONWARD), ('giveup', 1, ELSEWHERE)], [],
                lambda p, f: answers(PAIRED, False, RENEWED, True, ELSEWHERE, False, ONWARD, False), None, []))
    out.append(('The_same_certificate_taken_away_in_both_copies_each_having_read_another_renewal_admits_neither', [],
                [renew(0, PAIRED, RENEWED), ('giveup', 0, PAIRED)],
                [renew(1, PAIRED, ELSEWHERE), ('giveup', 1, PAIRED)], [],
                lambda p, f: answers(PAIRED, False, RENEWED, False, ELSEWHERE, False), None, []))
    out.append(('The_operator_s_single_removal_in_a_copy_refuses_a_renewal_made_in_the_other', [],
                [('takeaway', 0, PAIRED)], [renew(1, PAIRED, ELSEWHERE)], [],
                lambda p, f: answers(PAIRED, False, ELSEWHERE, False), None, []))
    out.append(('A_renewal_given_up_in_a_copy_after_the_other_took_its_origin_away_refuses_what_was_renewed_onward_from_it', [],
                [('takeaway', 0, PAIRED)],
                [renew(1, PAIRED, ELSEWHERE), renew(1, ELSEWHERE, ONWARD), ('giveup', 1, ELSEWHERE)], [],
                lambda p, f: answers(PAIRED, False, ELSEWHERE, False, ONWARD, False), None, []))
    out.append(('A_certificate_taken_away_after_a_statement_of_the_other_copy_arrived_names_what_that_statement_was_renewed_from_it', [],
                [], [renew(1, PAIRED, ELSEWHERE), renew(1, ELSEWHERE, ONWARD), ('giveup', 1, ELSEWHERE)], [],
                lambda p, f: answers(PAIRED, False, ELSEWHERE, False, ONWARD, True), None, [('takeaway', 'D', PAIRED)]))
    out.append(('A_statement_written_after_a_merge_about_an_origin_still_admitted_leaves_what_the_other_copy_renewed_refused',
                [renew(0, PAIRED, RENEWED)],
                [('takeaway', 0, RENEWED)],
                [renew(1, RENEWED, ELSEWHERE), renew(1, ELSEWHERE, ONWARD), ('giveup', 1, ELSEWHERE)], [],
                lambda p, f: answers(PAIRED, False, RENEWED, False, ELSEWHERE, False, ONWARD, False), None,
                [('takeaway', 'D', PAIRED)]))
    out.append(('The_operator_s_statement_and_the_holder_s_give_ups_in_the_other_copy_refuse_every_certificate_renewed_from_it', [],
                [('takeaway', 0, PAIRED)],
                [renew(1, PAIRED, ELSEWHERE), renew(1, ELSEWHERE, ONWARD), ('giveup', 1, ELSEWHERE), ('giveup', 1, PAIRED)], [],
                lambda p, f: answers(PAIRED, False, ELSEWHERE, False, ONWARD, False), None, []))
    out.append(('A_record_both_copies_hold_edited_in_a_copy_counts_by_the_version_written_or_stops_the_store_past_the_limit(0, false)',
                [renew(0, PAIRED, RENEWED), ('giveup', 0, PAIRED)], [], [], [],
                lambda p, f: answers(PAIRED, False, RENEWED, True), None, []))
    out.append(('A_record_both_copies_hold_edited_in_a_copy_counts_by_the_version_written_or_stops_the_store_past_the_limit(10, false)'
                ' (Synchronize and Overwrite if newer: the version written lost both ways)',
                [renew(0, PAIRED, RENEWED), ('giveup', 0, PAIRED)], [('edit', 0, ('wd',))], [], [],
                lambda p, f: answers(PAIRED, False, RENEWED, False), lambda p, f: True, []))
    out.append(('A_record_both_copies_hold_deleted_for_good_in_a_copy_still_refuses_in_both',
                [renew(0, PAIRED, RENEWED), ('giveup', 0, PAIRED)], [('del', 0, ('wd',), 1)], [], [],
                lambda p, f: answers(PAIRED, False, RENEWED, True), None, []))
    out.append(('A_record_taking_a_certificate_away_deleted_for_good_is_still_restated_by_its_summary_entry', [],
                [renew(0, PAIRED, RENEWED), ('giveup', 0, PAIRED), ('del', 0, ('wd',), 1)],
                [renew(1, PAIRED, ELSEWHERE)], [],
                lambda p, f: answers(PAIRED, False, RENEWED, True, ELSEWHERE, False), None, []))
    out.append(('A_record_taking_a_certificate_away_deleted_for_good_with_its_summary_entry_reaches_only_what_Synchronize_carries', [],
                [renew(0, PAIRED, RENEWED), ('giveup', 0, PAIRED), ('del', 0, ('wd',), 1), ('del', 0, ('head', 'new'), 1)],
                [renew(1, PAIRED, ELSEWHERE)], [],
                lambda p, f: (answers(PAIRED, False, RENEWED, False, ELSEWHERE, False) if f or p == 'kp_sync'
                              else answers(PAIRED, True, RENEWED, True, ELSEWHERE, True)),
                lambda p, f: f or p == 'kp_sync', []))
    out.append(('A_record_taking_a_certificate_away_edited_to_name_another_renewal_counts_by_the_version_written'
                ' (an edit within the history limit, which the model holds as no edit)', [],
                [renew(0, PAIRED, RENEWED), ('giveup', 0, PAIRED)], [renew(1, PAIRED, ELSEWHERE)], [],
                lambda p, f: answers(PAIRED, False, RENEWED, True, ELSEWHERE, False), None, []))
    out.append(('A_record_taking_a_certificate_away_edited_past_the_history_limit_admits_nobody', [],
                [renew(0, PAIRED, RENEWED), ('giveup', 0, PAIRED)], [renew(1, PAIRED, ELSEWHERE)], [('edit', 0, ('wd',))],
                lambda p, f: answers(PAIRED, False, RENEWED, False, ELSEWHERE, False), lambda p, f: True, []))
    out.append(('An_admission_whose_admission_of_origin_was_deleted_by_hand_counts_only_where_its_origin_does', [],
                [renew(0, PAIRED, RENEWED), ('del', 0, ('rec', PAIRED), 1)], [], [],
                lambda p, f: (answers(PAIRED, False, RENEWED, False) if f or p == 'kp_sync'
                              else answers(PAIRED, True, RENEWED, True)), None, []))
    out.append(('A_revocation_of_the_client_beside_a_certificate_taken_away_refuses_every_certificate_of_it', [],
                [renew(0, PAIRED, RENEWED), ('giveup', 0, PAIRED)], [('revoke', 1, 'c0')], [],
                lambda p, f: answers(PAIRED, False, RENEWED, False), None, []))
    return out


def answers_of(W, i, certs):
    v = W.fold(W.reps[i])
    a = M.at_clock(W, v, i)['adm'] if v['status'] == 'ok' and v['served'] else {}
    return dict((c, c in a) for c in certs), v['status']


def merge_tests(ck):
    certs = (PAIRED, RENEWED, ELSEWHERE, ONWARD)
    for name, before, first, second, after2, expected, stops, after_merge in merge_sequences():
        print('## StoreAdmissionMergeTests.%s' % name)
        W = M.World(2, FLAGS)
        W.maxclients = 6
        for op in before:
            assert W.step(op), op
        if before:
            assert W.step(('merge', 'kp_sync', 1, 0))
        for op in first + second + after2:
            if not W.step(op):
                print('   %s does not apply' % CR.fmt(op))
                ck.bad.append('%s: %s does not apply' % (name, CR.fmt(op)))
        for label, prog in METHODS:
            for into_first in (True, False):
                d, s = (0, 1) if into_first else (1, 0)
                X = W.clone()
                X.maxclients = 6
                as_before, _ = answers_of(X, d, certs)
                X.step(CR.AR.merge_of(prog, d, s))
                if prog != 'import':
                    for op in after_merge:
                        op = tuple(d if x == 'D' else x for x in op)
                        if X.fold(X.reps[d])['status'] == 'ok':
                            if not X.step(op):
                                print('   %s after the merge does not apply' % CR.fmt(op))
                        else:
                            ck.bad.append('%s, %s: the store is not whole after the merge' % (name, label))
                got, status = answers_of(X, d, certs)
                want = as_before if prog == 'import' else expected(prog, into_first)
                where = '%s, into the %s copy' % (label, 'first' if into_first else 'second')
                for c, w in sorted(want.items()):
                    ck.that(name, '%s: %s admitted' % (where, LABEL[c]), got[c], w)
                if prog != 'import' and stops is not None and stops(prog, into_first):
                    ck.that(name, '%s: stopped' % where, status != 'ok', True)
                if status == 'ok':
                    X.step(('pair', d))
                    got2, _ = answers_of(X, d, certs)
                    for c, w in sorted(want.items()):
                        ck.that(name, '%s, after the next write: %s admitted' % (where, LABEL[c]), got2[c], w)
    print('## StoreAdmissionMergeTests: the sequences with an edit made within the second the record was written'
          ' (sameSecond) and with Overwrite existing and Keep existing apart from Overwrite if newer are not replayed:'
          ' the model holds no time finer than the step and merges the three methods as one')


def part_product():
    setup()
    ck = Checks()
    print('== StoreAdmissionChainTests and StoreAdmissionMergeTests of origin/master b9320be1, replayed in the model'
          ' with crdt_model.CHAIN on: what each test asserts beside what the model answers')
    chain_tests(ck)
    merge_tests(ck)
    print('== answers compared %d; differing %d' % (ck.n, len(ck.bad)))
    for b in ck.bad:
        print('   DIFFERS: %s' % b)


def main():
    sys.stdout.reconfigure(newline='\n')
    part = sys.argv[1]
    if part == 'product':
        part_product()
    else:
        raise SystemExit('unknown part ' + part)


if __name__ == '__main__':
    main()
