<#
.SYNOPSIS
    Runs the family store-as-a-whole: the recommended store in the design's model, and over real
    files through KeePassLib 2.62 and keepassxc-cli 2.4.2, 2.6.6, 2.7.12 and 2.8.0.

.DESCRIPTION
    Windows PowerShell 5.1, from the branch root or anywhere. Provides and checks KeePass 2.62 and
    the four KeePassXC releases through the branch's tools, empties `out\` and `work\`, then runs
    each part as a process of its own, at most -Parallel at a time, each writing what it prints
    into `out\<part>.txt`. The databases go into `work\`, which is not committed; nothing shows a
    window. Each part's time goes to `out\times.txt`. Then `compare.py` holds `out\` to `recorded\`.

      design-full          model\crdt_model.py full: the copy with every new switch at its default
      store-search         model\store_runs.py search: the design's search on the store
      store-search-noauth  the same, with no hand deletion or edit of the authority's entry
      store-ablations      the cost of each change taken by decision
      store-ext            the extended model of the survival critique, on the store
      store-scenarios      the design's 20 replays on the store
      store-section6       the sequences of EVALUATION.md section 6
      store-repair-closes  histories the repair of change 7 closes, and those it leaves
      b-growth             probe\growth.py: B.7
      b-merges             probe\cases.py merges: B.1, B.3, B.4
      b-slow               probe\cases.py slow: the KeePassXC cells under the slow derivation
      b-dedupe             probe\cases.py dedupe: B.2
      b-deletions          probe\cases.py deletions: B.5
      b-clear              probe\cases.py clear: every deletion record removed (desktop measurement)
      b-dupes              probe\cases.py dupes: maintenance commands (desktop measurement)
      b-repair             probe\cases.py repair: B.6, with the import cases (desktop measurement)
      b-random             probe\cases.py random 300 7: the bridge over random histories (C)

    With -Decided, the store as decided on 2026-11-16 instead: no repair after a Synchronize, and
    every file read under the history rule. Its parts write into `out\decided\` and are compared
    with `recorded-decided\`; the databases go into `work\d-<part>`:

      store-search         store_runs.py --decided search: the search with no repair
      store-search-noauth  the same, with no hand deletion or edit of the authority's entry
      store-ext            the extended model with no repair
      b-growth             growth.py --decided: B.7, read under the history rule
      b-merges, b-dedupe, b-deletions, b-clear, b-dupes, b-repair, b-random
                           cases.py --decided: the same parts with no repair and the history rule
      b-history            cases.py --decided history: each kind of store entry edited, the history
                           rule beside the plain stop, then merged both ways

    With -Rewrite (ADDED, two readings), the store as decided and an edited record written again at
    the plugin's next own write, in two forms: `backup` (the edited version put into the history, as
    an edit through KeePass's own path does) and `cleared` (the entry's history emptied). Output in
    `out\rewrite\`, compared with `recorded-rewrite\`; databases in `work\wb-*`, `work\wc-*` and
    `work\wn-*`:

      one, alternate, two, prune
                           readings.py --rewrite backup: the parts of reading 1
      b-random             cases.py --rewrite backup random 300 7
      one-cleared, alternate-cleared, two-cleared, prune-cleared, b-random-cleared
                           the same in the form `cleared`
      two-none, prune-none the control: the same two-gate sequences with nothing written again

    With -Copies (ADDED, two readings), the store as decided read with a record that can only take
    access away counted from a copy under another identifier, held to the completeness check like
    any record (`held`) and, in the parts ending in `-exempt`, not (`exempt`). Output in
    `out\copies\`, compared with `recorded-copies\`; databases in `work\ch-*` and `work\ce-*`:

      b-merges, b-dedupe, b-deletions, b-clear, b-dupes, b-repair, b-random
                           cases.py --copies held: the parts of the store as decided
      copies               readings.py --copies held copies: copies that are not an import
      the same names ending in -exempt
                           the same with --copies exempt

    With -Reading <level> (ADDED, copies extended), the store as decided read with a wider reading
    of a copy, rules per profile switched on: `nothing`, `profile`, `verb` or `cap`, which is how
    far a copied rule version limits the object it names (read.py's `ext`), or `cap-items`, which
    is `cap` with the items of a copied summary entry counted as well. Each is held to the
    completeness check and, in the parts ending in `-exempt`, exempt from it. Output in
    `out\reading-<level>\`, compared with `recorded-reading-<level>\`; databases in
    `work\x<first letter of the level>h-*` and `work\x<first letter of the level>e-*`, the
    letter `i` for `cap-items`:

      b-merges, b-dedupe, b-deletions, b-clear, b-dupes, b-repair, b-random
                           cases.py --reading <level> held: the parts of the store as decided,
                           `b-merges` with nine further histories, eight of them with rules per
                           profile
      copies               readings.py --reading <level> held copies
      kinds                readings.py --reading <level> held kinds: a retirement that settles, a
                           summary entry's items and a store key, each read from a copy or not
      the same names ending in -exempt
                           the same with exempt

    With -Rows (ADDED, rules per profile), the store as decided with a rule stored as a record for
    each node and profile and the node's switch "Refuse any profile not named here" as a record of
    its own. A removed row is written as decided (`empty`: an empty rule where the switch refuses)
    unless a part names `off` (the control: the rule taken off). Output in `out\rows\`, compared
    with `recorded-rows\`; databases in `work\pe-*` and `work\po-*`:

      b-merges, b-deletions, b-clear, b-history
                           cases.py --rows empty: the parts of the store as decided, per profile
      b-random             cases.py --rows empty random 300 7: the histories of the store as
                           decided, each file also played in the whole-rule form
      b-random-rows, b-random-rows-off
                           cases.py --rows empty|off random-rows 300 11: histories of rows and
                           switches, each merge held to what both copies gave before it
      store-search, store-search-acts
                           store_runs.py --rows empty [acts] search: the model's search, with the
                           acts on a row and on the switch in the alphabet in the second
      store-search-noauth  the same with those acts, and no hand deletion or edit of the
                           authority's entry
      beyond, beyond-again, beyond-off, beyond-whole
                           store_runs.py --rows empty|again|off|whole beyond 200000: how often a
                           merge in the model gives a letter neither copy gave just before it
      apart, same, states, switch, dels, growth
                           rows.py --rows empty: items 2 to 7 of measured-rules-per-profile.md

    With -Owed (ADDED, owed forms), rules per profile with a removed row written as decided, in the
    forms STORE.md 644 item 24 left owed. Output in `out\owed\`, compared with `recorded-owed\`;
    databases in `work\qo-*`:

      combine              store_runs.py --owed combine: versions of a row made apart, the full mask
      beyond-2-rw, beyond-4-rw, beyond-2-mask, beyond-4-mask, beyond-4-mask-3
                           store_runs.py --owed P L V beyond 200000 34: `beyond` with two or four
                           profiles, the letters read and write or the full mask, and two or three
                           levels, each merge held to both copies by letters and by capabilities
      afters, merges4, random4, levels, random3, offlist, tags
                           owed.py: items 1 to 5 of measured-rules-owed-forms.md on real files

    With -Answers (ADDED, renewal answers), the standing answers to a renewal of STORE.md 618 and
    S7: the store as decided with crdt_model.ANSWERS on, the reading of lost versions of
    measured-lost-settled, every certificate and client key in hexadecimal on files. Output in
    `out\answers\`, compared with `recorded-answers\`; databases in `work\an-*`; then the three files
    of vectors that `vectors.py --answers` prints, into `out\answers\vectors\`, held to
    `recorded-lost\vectors\` in `out\answers\vectors-compare.txt`:

      cells, losses, random
                           answers.py: A1 to A14 and the lost versions on real files, every merge
                           both ways, and 300 random histories of answers and merges on files
      model-hand, model-losses
                           answer_runs.py hand and losses: the same sequences in the model, under
                           both oracles, with the two orders of the writes made apart
      laws, exhaustive-4, exhaustive-5
                           answer_runs.py: the meet over the chain; every sequence of 4 steps of the
                           answers' alphabet with the deletions by hand, and of 5 without
      answers-two, answers-three, answers-hand, answers-long
                           answer_runs.py answers: 200,000 random histories of the answers' acts each
      search-2, search-3   answer_runs.py search: the design's twelve configurations over 2 and 3
                           files, 20,000 histories each, its seeds, the answers' acts in the alphabet
      bridge-two, bridge-hand
                           answer_runs.py bridge: every file of 2,000 histories read by read.py

    With -Seal (ADDED, seal again), Seal again as PLAN 3.1 of the pull request that builds it
    designs it: the configuration of -Answers with crdt_model.SEAL and read.py's listing of what a
    stopped store lost on. Output in `out\seal\`, compared with `recorded-seal\`; databases in
    `work\se-*`; then the three files of vectors that `vectors.py --seal` prints, into
    `out\seal\vectors\`, held to `recorded-answers\vectors\` in `out\seal\vectors-compare.txt`:

      cells, edits         seal.py: R1 to R21 on real files, every merge both ways; each kind of
                           record edited past the history limit, sealed, then merged both ways
      hand                 seal_runs.py hand: R1 to R21 in the model, Create on a stopped store with
                           the switch off, the seal beside an act, the seal composed as shown
      seal-two, seal-three, seal-long
                           seal_runs.py seal: random histories of the seal's alphabet
      damage               seal_runs.py damage: configurations F, I and K, a damaged version sealed
      exhaustive-4         seal_runs.py exhaustive 4: every sequence of 4 steps of a narrow alphabet
      search-2, search-3   seal_runs.py search: the design's twelve configurations over 2 and 3
                           files, 20,000 histories each, its seeds, the seal's acts in the alphabet
      bridge               seal_runs.py bridge: every file of 2,000 histories read by read.py, and
                           the seal read.py plans held to the seal the model writes

    With -Starts (ADDED, started again), the store started again of STORE.md 632 and the keys of
    649: the configuration of -Seal with crdt_model.STARTS on, the keep record and the version
    record on files and the room of 643 read there. Output in `out\starts\`; databases in
    `work\sa-*`:

      cells, random, room, dialog
                           restart.py: T1 to T16 on real files, every merge both ways; 300 random
                           histories of a store started again on files; the two stores at the
                           ceilings, started again; what Seal again's reading lists of a store a
                           start stopped, and the seal pressed over it
      model-hand, laws     restart_runs.py hand and laws: T1 to T16 in the model; the marking of
                           649 step 4 held to its laws and to read.py's
      exhaustive-4, exhaustive-4-noauth, exhaustive-5
                           restart_runs.py: every sequence of 4 steps of a small alphabet with the
                           deletions by hand, of 4 with a keep record's alone, and of 5 without
      starts-two, starts-three, starts-hand, starts-hand-noauth, starts-long
                           restart_runs.py starts: 200,000 random histories of the acts of a store
                           started again each
      search-2, search-3, search-noauth-2, search-noauth-3
                           restart_runs.py search: the design's twelve configurations over 2 and 3
                           files, 20,000 histories each, restart in the alphabet; again with no
                           entry that can carry a store key deleted or edited by hand
      bridge-two, bridge-hand
                           restart_runs.py bridge: every file of 2,000 histories read by read.py

    With -Keeps (ADDED, kept store), the choice of a store among several of STORE.md 649: the
    configuration of -Starts with crdt_model.KEEPS on, `room` in that of the compaction with the
    compaction at the plugin's own write. Output in `out\keeps\`, compared with `recorded-keeps\`;
    databases in `work\kp-*` and `work\kc-*`; then `compare_keeps.py` holds each part named
    earlier- to its record (`earlier.txt`) and prints the vectors of `vectors.py --keeps` into
    `out\keeps\vectors\`, held to tests\Shared at origin/master (`vectors-compare.txt`):

      cells, together, room, dialog, random
                           keep.py: K1 to K15 on real files, every merge both ways; K11, a keep and
                           an act in a single write; K10, the kept store at the ceilings; what the
                           chooser's list shows under each key alone; 300 random histories
      model-hand, laws     keep_runs.py hand and laws: K1 to K15 and K11 in the model; the marking
                           with the sixteenth hand set, and the law of a keep
      exhaustive-4, exhaustive-4-noauth, exhaustive-5
                           keep_runs.py exhaustive: -Starts' alphabets with a keep of either key
      keeps-two, keeps-three, keeps-hand, keeps-hand-noauth, keeps-long
                           keep_runs.py keeps: 200,000 random histories each, held as well to the
                           same history with every keep left out
      search-2, search-3, search-noauth-2, search-noauth-3
                           keep_runs.py search: the design's twelve configurations, keepstore in the
                           alphabet
      bridge-two, bridge-hand
                           keep_runs.py bridge: every file of 2,000 histories read by read.py, and
                           read.py's reading under each key alone held to the model's
      earlier-<part>       with KEEPS off: -Starts' cells, model-hand, laws and bridge-hand, and
                           compact_runs.py hand and auto_runs.py hand 3

    With -KeepStops (ADDED, kept store, stop), the parts of -Keeps but those named earlier-, with the
    keep writing a stop under each key it sets aside (the environment variable KEEP_STOPS set for
    every part but those named earlier-, crdt_model.KEEP_STOPS), the maintainer's answer 5. Output
    in `out\keeps-stop\`, compared with `recorded-keeps-stop\`; databases in `work\ks-*` and
    `work\kcs-*`; then `compare_keeps.py` holds each part named earlier- to `recorded-keeps\`
    (`earlier.txt`), prints the vectors of `vectors.py --keep-stops` into `out\keeps-stop\vectors\`,
    holds them to tests\Shared at origin/master (`vectors-compare.txt`) and to `recorded-keeps\vectors\`
    (`vectors-first.txt`). Besides the parts of -Keeps:

      k1d                  keep_runs.py k1d: the shrunk history of the kept key lost step by step
                           without and with the stop, and every history of the first run's class
                           (keeps-hand, exhaustive-4, search-2) drawn again and replayed with it
      cost                 keep_runs.py cost: what the stops cost with 2 to 32 keys, on files the
                           Encoder writes and read.py reads
      earlier-keeps-<part> with KEEP_STOPS off: -Keeps' cells, together, room, dialog, model-hand, laws,
                           bridge-hand and search-2, held to recorded-keeps\
      reach-<setup>-<n>    (ADDED, retirement under its own key) retire_runs.py reach: the design's search
                           over n files in the configuration of -Starts, of the compaction, of -Keeps and
                           of -KeepStops, every reading made with the correction and as first measured

    With -Restates (ADDED, seal restates), what a summary entry restates of a revocation, a
    retirement or a removal of a name that a deletion record alone tells of, under each form of
    crdt_model.SEAL_RESTATES: all (the control, the form every part above was run in), named (the
    product's form), ids (the form proposed) and hashes. Output in `out\restates\`, compared with
    `recorded-restates\`; databases in `work\rs-*`, `work\se-named-*`, `work\se-ids-*`,
    `work\sa-ids-*` and the same with `hashes`; then `compare_restates.py` holds each form's cells
    to the control's (`cells.txt`) and each part run under a form to its record (`against.txt`),
    and the three files of vectors that `vectors.py --restates` prints go into
    `out\restates\vectors\`, held to
    `recorded-starts\vectors\` in `out\restates\vectors-compare.txt`:

      hand                 restates_runs.py hand: R1 to R21 and F5 to F7r in the model under every
                           form, every merge both ways with and without the deletion records cleared
      seal-two, seal-three, seal-long, search-2, search-3
                           restates_runs.py random: the histories of seal_runs.py's parts, each under
                           every form beside the control
      exhaustive-seal-4, exhaustive-told-4
                           restates_runs.py exhaustive 4: seal_runs.py's alphabet, and the alphabet
                           after a decision a deletion record alone tells of, under every form
      bridge, bridge-hand  restates_runs.py bridge: every file read by read.py under every form
      cells-all, cells-named, cells-ids, cells-hashes
                           restates.py cells: R1 to R21 and F5 to F7r on real files under the form
      edits-named, edits-ids, hand-named, hand-ids, damage-named, damage-ids, seal-bridge-named,
      seal-bridge-ids      the parts of -Seal of those names (bridge for seal-bridge) under the form
      starts-<part>-ids    every part of -Starts under the form ids
      <part>-hashes        every part above whose name ends in -ids, under the form hashes

    With -SealLedger (ADDED, seal's ledger), Seal again writing the ledger of replaced entries of the
    compaction in the configurations measured before it: every part with SEAL_LEDGER set, which turns
    crdt_model.LEDGER and read.LEDGER on and keeps every alphabet as it was. Output in
    `out\seal-ledger\`, compared with `recorded-seal-ledger\`; databases in `work\sl-*`; then
    `compare_seal_ledger.py` holds each part to the record it was run for before the ledger
    (`against.txt`), and the files of vectors `vectors.py --seal-ledger --writes --split` writes go
    into `out\seal-ledger\vectors\`, held to `recorded-families\vectors\` in `vectors-compare.txt`:

      every part of -Restates, under the same names
      seal-<part>          every part of -Seal: exhaustive-4, cells, edits, search-3, search-2, seal-two,
                           seal-three, seal-long, damage, bridge, hand
      starts-<part>        the parts of -Starts that play Seal again on files and T1 to T16 in the
                           model: cells, random, dialog, model-hand
      empty-ledger         seal_ledger_runs.py empty: the bridges of Seal again and of a store started
                           again read with and without the ledgers that name nothing

    With -Drop (ADDED, drop), a single certificate taken away (STORE.md 648) in the model and the drop
    of the compaction's third pull request (crdt_model.CHAIN, DROP, ROOTS). Output in `out\drop\`,
    compared with `recorded-drop\`; nothing on files; then `compare_drop.py earlier` holds each part
    named earlier- to its record (`earlier.txt`):

      product              chain_runs.py product: the product's StoreAdmissionChainTests and
                           StoreAdmissionMergeTests replayed in the model
      d3                   drop_runs.py d3: D3, the attacker's renewal from a dropped certificate, and
                           its variants, every merge both ways
      d3-shrunk            drop_shrink.py: D3's histories that end beyond their ideal, shrunk
      earlier-<part>       parts of earlier configurations run again with the drop's switches off: the
                           design's model, the ledger's model parts and its random histories, and the
                           model parts of the store, the answers, Seal again, a store started again and
                           what the seal restates

    With -Auto (ADDED, auto compaction), the compaction at the plugin's own write, the fourth pull
    request of the compaction's chain (crdt_model.AUTO at a line of names each part names). Output in
    `out\auto\`, compared with `recorded-auto\`; databases in `work\au-*`; then `compare_auto.py
    earlier` holds each part named earlier- to its record (`earlier.txt`), and the files `vectors.py
    --auto` prints go into `out\auto\vectors\`, held to the records and to the product's tests\Shared
    (`vectors-compare.txt`):

      hand-3, hand-6       auto_runs.py hand: C1 to C16 in the model at the line of 3 and of 6 names
      merge                auto_runs.py merge: copies that write apart up to the line and then meet
      search-2, search-3   auto_runs.py search: the design's twelve configurations, the line at 2
      compact-<part>       auto_runs.py compact: the compaction's random histories as -Compaction draws
                           them, the line at 2; lines-<n>, the same at the line of n names
      exhaustive-4         auto_runs.py exhaustive 4: the narrow alphabet from the seeded store, line 2
      bridge               auto_runs.py bridge: every file read by read.py, the line at 2
      cells-3              probe\auto.py cells 3: C1 to C16 but C11 on real files at the line of 3
      merge-files          probe\auto.py merge: the merge at the plugin's ceilings, at 50% and 90%
      earlier-<part>       parts of earlier configurations run again with the line off: the design's
                           model, the ledger's parts in the model and on files, the drop's, and the
                           model parts of the store, the answers, Seal again, a store started again and
                           what the seal restates

    With -Carry (ADDED, carry), the statements of certificates taken away moved into the ledger at every
    compaction and seal, the redesigned third pull request (crdt_model.CHAIN and CARRY, read.CHAIN), the
    record moving as the maintainer's answer 11 has it. Output in `out\carry\`, compared with
    `recorded-carry\`; databases in `work\ca-*`. `d3s` and then `d3` run first and alone, and a failure of
    either stops the run there; then the rest; then `compare_carry.py earlier` holds each part named
    earlier- to its record (`earlier.txt`), and the files `vectors.py --carry` prints go into
    `out\carry\vectors\`, every file held today held to the records and to the product's tests\Shared
    and the family file of the carried statements checked (`vectors-compare.txt`):

      d3s, d3              carry_runs.py: the six shrunk cells of recorded-drop\d3-shrunk.txt, and D3, D3t,
                           D3g, D3n and D3ng, every merge both ways, each held to the same cell with no
                           compaction
      hand                 carry_runs.py hand: D1 to D15, D10 and D11 under answer 11 and under the control
      product              carry_runs.py product: the product's chain and merge tests with CARRY on, with a
                           ledger carrying each statement an item restated, and with copy 0 compacting
      breaks               carry_runs.py breaks: the model broken a rule at a time
      clock                carry_runs.py clock: every read of a gate's clock, by the operation it is read in
      search-2, search-3   carry_runs.py search: the design's twelve configurations with the acts of a
                           certificate taken away, Compact store and the clock in the alphabet
      chain-two, chain-three, chain-two-stays
                           carry_runs.py chain: the chain's alphabet, 200,000 histories over two copies and
                           100,000 over three; and the two copies again with the record staying (the control)
      exhaustive-chain, exhaustive-carried
                           carry_runs.py exhaustive 4: every sequence of 4 steps of a narrow alphabet from a
                           seeded chain of four certificates, and from the same with copy 0 compacted
      bridge               carry_runs.py bridge 2000 91: every file read by read.py, held to the model's fold
      cells                probe\carry.py cells: D3s, D3, D3g, D3ng, D1, D2, D4, D5, D9, D10 and D11 on real
                           files by KeePassLib's five methods and four keepassxc-cli releases, both ways
      growth               probe\carry.py growth 10000 500: ten clients renewing and giving up
      big                  probe\carry.py big 30000: read.py over a ledger carrying 30,000 statements
      earlier-<part>       parts of earlier configurations run again with the carry's switches off: the
                           design's model, the ledger's parts in the model and on files, the drop's, the
                           compaction at the plugin's own write in the model and on files, and the model
                           parts of the store, the answers, Seal again, a store started again and what the
                           seal restates

    With -Items (ADDED, items trigger), the compaction at the plugin's own write where the summary entry's
    items are past their line as well, with the statements carried in the ledger and the record of kind
    withdrawn staying where it is (crdt_model.AUTO_ITEMS and AUTO_ITEMS_FORM, CHAIN and CARRY, CARRY_RECORD
    stays): each part but the earlier ones runs with AUTO_ITEMS set to its items' line and form. Output in
    `out\items\`, compared with `recorded-items\`; then `compare_items.py earlier` holds each part named
    earlier- to its record (`earlier.txt`):

      fires                auto_runs.py fires: how often each form fires, from a start whose kept items
                           are below the items' line and from a start whose kept items are past it
      hand-3, hand-6       auto_runs.py hand: C1 to C16 at the names' line of 3 and 6
      carried-<line>       auto_runs.py carried: the sequences of measured-carry, at the names' line of 2
                           and off, and off in the forms kept and any, the controls
      search-2, search-3   auto_runs.py search: the design's twelve configurations, the names' line at 2
      compact-<part>, lines-<n>
                           auto_runs.py compact: -Auto's random parts with their seeds, the acts of a
                           certificate taken away in the alphabet
      items-<part>         auto_runs.py compact: the same with the names' line off, in each form
      chain-<part>         auto_runs.py chain: carry_runs.py's chain alphabet with its seeds
      exhaustive-4, items-exhaustive-4
                           auto_runs.py exhaustive 4: the narrow alphabet with the take-away from the
                           seeded store, the names' line at 2 and off
      earlier-<part>       parts of earlier configurations run again with AUTO_ITEMS unset: -Auto's hand,
                           merge, compact two and bridge, and -Carry's d3s, d3, hand, clock and the chain
                           with the record staying

    With -Trim (ADDED, trimmed lists), the versions' lists trimmed by the ledger (crdt_model.TRIM, read.TRIM),
    on the model as the product builds it: the ledger, the statements carried with the record staying and the
    compaction at the plugin's own write. Output in `out\trim\`, compared with `recorded-trim\`; then
    `compare_trim.py earlier` holds each part named earlier- to its record (`earlier.txt`), and
    `compare_trim.py print` and `vectors` print the vectors and hold every file held today to its record:

      hand                 model\trim_runs.py hand 400: L1 to L4 of PLAN 4.4 in the model, each step in the
                           trim, untrimmed and plain worlds, then every merge both ways
      search-<c>-<n>       model\trim_runs.py search: measured-lost-settled's alphabets (two, three, zero,
                           hand, long) over n copies with the compaction's acts, 20,000 histories each
      control-<c>-<n>      the same for hand and long with Seal again over a lost ledger writing a refusal
                           for every lost version (crdt_model.TRIM_SEAL refuse), the control
      bridge-hand, bridge-three
                           model\trim_runs.py bridge: every file read by read.py, held to the model's fold
      design-2, design-3   auto_runs.py search with TRIM set and AUTO_ITEMS 3: the design's twelve
                           configurations over two and three files
      cells                probe\trim.py cells: L1 to L4 on real files by KeePassLib's five methods and four
                           keepassxc-cli releases, both ways, in the three worlds
      growth-trim, growth-untrimmed
                           probe\trim.py growth: the growth run of b-growth with a compaction every 500 writes
                           to 10,000 writes, the lists trimmed and untrimmed
      big                  probe\trim.py big: 2,000 and 9,000 versions naming 400,000 and 360,000 renewals,
                           before and after a compaction and the renewal that trims them
      earlier-<part>       parts of earlier configurations run again with TRIM unset

    With -TrimRefuse (ADDED, refusing seal), the versions' lists trimmed as with -Trim, Seal again over a lost
    ledger writing a refusal for every object refusing for a lost version (crdt_model.TRIM_SEAL and
    read.TRIM_SEAL refuse). Output in `out\trim-refuse\`, compared with `recorded-trim-refuse\`; then
    `compare_trim_refuse.py earlier` holds each part named earlier- to `recorded-trim\` (`earlier.txt`),
    `control` holds the searches of hand and long to -Trim's control parts (`control.txt`), and `take`
    sets every search beside -Trim's search of the same seed, the seal taking the records (`against-take.txt`):

      hand                 model\trim_runs.py hand 400 refuse: L1 to L4, L2, L2s, L2e and L2d once more with
                           every object the seal left granting nothing set again after it
      search-<c>-<n>       model\trim_runs.py search ... refuse: the alphabets two, three, zero, hand, long and
                           handw (hand with Compact store, the ledger lost by hand and Seal again placed in each
                           history) over n copies, 20,000 histories each, every seal over a lost ledger counted
                           with its cost and set again on clones
      bridge-hand, bridge-three
                           model\trim_runs.py bridge ... refuse: every file read by read.py, held to the model
      design-2, design-3   auto_runs.py search with TRIM set, TRIM_SEAL refuse and AUTO_ITEMS 3
      cells                probe\trim.py cells 20 - refuse: L1 to L4 and the four sequences set again on real
                           files by KeePassLib's five methods and four keepassxc-cli releases, both ways
      earlier-<part>       parts of -Trim run again with the seal taking the records, held to recorded-trim\

    With -Prune (ADDED, pruned deletions), the store of -TrimRefuse with, at every compaction, the deletion
    records a ledger in force answers removed (crdt_model.PRUNE). Output in `out\prune\`, compared with
    `recorded-prune\`; then `compare_prune.py earlier` holds each part named earlier- to its record
    (`earlier.txt`) and `design` sets design-2 and design-3 beside -TrimRefuse's (`against-unpruned.txt`):

      hand                 model\prune_runs.py hand 200: P1 to P7 in three worlds (prune, trim, plain), every
                           merge both ways and a pairing
      search-<c>-<n>       model\prune_runs.py search: -TrimRefuse's alphabets and seeds, 20,000 histories each
      control-<c>-<n>      the same for hand and long in the form `held`: no deletion record for a name a
                           ledger holds, nothing removed (crdt_model.HELD_NO_RECORD)
      bridge-hand, bridge-three
                           model\prune_runs.py bridge: every file of the prune world read by read.py
      design-2, design-3   auto_runs.py search with TRIM, TRIM_SEAL refuse, AUTO_ITEMS 3 and PRUNE set
      records              probe\prune.py records: what each merge program does with deletion records
      cells                probe\prune.py cells 20: P1 to P7 on real files by KeePassLib's five methods and
                           four keepassxc-cli releases, both ways, in the three worlds
      growth-prune, growth-trim
                           probe\prune.py growth: the growth run of b-growth with a compaction every 500
                           writes to 10,000 writes, the deletion records pruned and kept
      big                  probe\prune.py big: the shapes of STORE.md 643 in real files, pruned and kept
      earlier-<part>       parts of -TrimRefuse and -Trim run again with PRUNE unset

    With -Bins (ADDED, bins), the recycle bin as a record of the store, review 4's T049: a version of the
    object bin:<group> out of reach, written at the plugin's writes for the current bin, and a bin made
    with the store at Create (probe\bins.py, model\bin_runs.py, read.BINS). Output in `out\bins\`,
    compared with `recorded-bins\`; databases in `work\bn-*`:

      stamps               probe\bins.py stamps: whether KeePass's own EnsureRecycleBin and keepassxc-cli rm
                           in four releases stamp RecycleBinChanged when they make a first bin
      programs             probe\bins.py programs: which bin each merge keeps, in both files, four series
      design               probe\bins.py design: the design on real files, every merge both ways
      parts                probe\bins.py parts: the summary entry, Seal again, the history rule, Compact
                           store, a release met by a version out of reach, an older plugin's reading
      model-hand           model\bin_runs.py hand: the cells of `design` in the model
      search-2, search-3   model\bin_runs.py search: 20,000 histories over 2 and 3 copies for each form

.PARAMETER Parts
    Which parts to run; every part by default.

.PARAMETER Parallel
    How many parts run at once.

.PARAMETER Decided
    Runs the store as decided rather than the recorded configuration with the repair.

.PARAMETER Rewrite
    Runs reading 1 of the store as decided: an edited record written again at the next own write.

.PARAMETER Copies
    Runs reading 2 of the store as decided: a record that takes access away read from a copy.

.PARAMETER Reading
    Runs a wider reading of a copy on the store as decided: nothing, profile, verb, cap or
    cap-items.

.EXAMPLE
    powershell.exe -NoProfile -ExecutionPolicy Bypass -File spikes\storage\probes\store-as-a-whole\run.ps1

.EXAMPLE
    powershell.exe -NoProfile -ExecutionPolicy Bypass -File spikes\storage\probes\store-as-a-whole\run.ps1 -Decided
#>
param([string[]] $Parts = @(), [int] $Parallel = 6, [switch] $Decided, [switch] $Rewrite, [switch] $Copies,
    [ValidateSet('', 'nothing', 'profile', 'verb', 'cap', 'cap-items')] [string] $Reading = '',
    [switch] $Rows,     # ADDED (rules per profile)
    [switch] $Owed,     # ADDED (owed forms)
    [switch] $S34,      # ADDED (S34 forms)
    [switch] $Answers,  # ADDED (renewal answers)
    [switch] $Seal,     # ADDED (seal again)
    [switch] $Starts,   # ADDED (started again)
    [switch] $Restates, # ADDED (seal restates)
    [switch] $Compaction,   # ADDED (compaction)
    [switch] $SealLedger,   # ADDED (seal's ledger)
    [switch] $Drop,         # ADDED (drop)
    [switch] $Auto,         # ADDED (auto compaction)
    [switch] $Carry,        # ADDED (carry)
    [switch] $Items,        # ADDED (items trigger)
    [switch] $Trim,         # ADDED (trimmed lists)
    [switch] $TrimRefuse,   # ADDED (refusing seal)
    [switch] $Prune,        # ADDED (pruned deletions)
    [switch] $Keeps,        # ADDED (kept store)
    [switch] $KeepStops,    # ADDED (kept store, stop)
    [switch] $Bins)         # ADDED (bins)
if (@($Decided.IsPresent, $Rewrite.IsPresent, $Copies.IsPresent, ($Reading -ne ''), $Rows.IsPresent, $Owed.IsPresent, $S34.IsPresent, $Answers.IsPresent, $Seal.IsPresent, $Starts.IsPresent, $Restates.IsPresent, $Compaction.IsPresent, $SealLedger.IsPresent, $Drop.IsPresent, $Auto.IsPresent, $Carry.IsPresent, $Items.IsPresent, $Trim.IsPresent, $TrimRefuse.IsPresent, $Prune.IsPresent, $Keeps.IsPresent, $KeepStops.IsPresent, $Bins.IsPresent | Where-Object { $_ }).Count -gt 1) {
    throw 'One of -Decided, -Rewrite, -Copies, -Reading, -Rows, -Owed, -S34, -Answers, -Seal, -Starts, -Restates, -Compaction, -SealLedger, -Drop, -Auto, -Carry, -Items, -Trim, -TrimRefuse, -Prune, -Keeps, -KeepStops, -Bins.'     # ADDED (two readings); -Reading (copies extended); -Rows (rules per profile); -Owed (owed forms); -S34 (S34 forms); -Answers (renewal answers); -Seal (seal again); -Starts (started again); -SealLedger (seal's ledger); -Drop (drop); -Auto (auto compaction); -Keeps (kept store); -KeepStops (kept store, stop); -Bins (bins)
}

$ErrorActionPreference = 'Stop'
$family = $PSScriptRoot
$root = (Resolve-Path (Join-Path $family '..\..\..\..')).Path
. (Join-Path $root 'tools\KeePass.ps1')
. (Join-Path $root 'tools\KeePassXC.ps1')
[void](Get-KeePassExe)
foreach ($version in '2.4.2', '2.6.6', '2.7.12', '2.8.0') { [void](Get-KeePassXCCli -Version $version) }

$model = Join-Path $family 'model'
$probe = Join-Path $family 'probe'
$all = [ordered]@{
    'design-full'         = @("$model\crdt_model.py", 'full')
    'store-search'        = @("$model\store_runs.py", 'search')
    'store-search-noauth' = @("$model\store_runs.py", 'search-noauth')
    'store-ablations'     = @("$model\store_runs.py", 'ablations')
    'store-ext'           = @("$model\store_runs.py", 'ext', '8000')
    'store-scenarios'     = @("$model\store_runs.py", 'scenarios')
    'store-section6'      = @("$model\store_runs.py", 'section6')
    'store-repair-closes' = @("$model\repair_closes.py", '20000')
    'b-growth'            = @("$probe\growth.py")
    'b-merges'            = @("$probe\cases.py", 'merges')
    'b-slow'              = @("$probe\cases.py", 'slow')
    'b-dedupe'            = @("$probe\cases.py", 'dedupe')
    'b-deletions'         = @("$probe\cases.py", 'deletions')
    'b-clear'             = @("$probe\cases.py", 'clear')
    'b-dupes'             = @("$probe\cases.py", 'dupes')
    'b-repair'            = @("$probe\cases.py", 'repair')
    'b-random'            = @("$probe\cases.py", 'random', '300', '7')
}
if ($Decided) {
    $all = [ordered]@{
        'store-search'        = @("$model\store_runs.py", '--decided', 'search')
        'store-search-noauth' = @("$model\store_runs.py", '--decided', 'search-noauth')
        'store-ext'           = @("$model\store_runs.py", '--decided', 'ext', '8000')
        'b-growth'            = @("$probe\growth.py", '--decided')
        'b-merges'            = @("$probe\cases.py", '--decided', 'merges')
        'b-dedupe'            = @("$probe\cases.py", '--decided', 'dedupe')
        'b-deletions'         = @("$probe\cases.py", '--decided', 'deletions')
        'b-clear'             = @("$probe\cases.py", '--decided', 'clear')
        'b-dupes'             = @("$probe\cases.py", '--decided', 'dupes')
        'b-repair'            = @("$probe\cases.py", '--decided', 'repair')
        'b-random'            = @("$probe\cases.py", '--decided', 'random', '300', '7')
        'b-history'           = @("$probe\cases.py", '--decided', 'history')
    }
}
# ADDED (two readings): the two readings, each a configuration of its own
$config = $null
if ($Rewrite) {
    $config = 'rewrite'
    $all = [ordered]@{}
    foreach ($form in 'backup', 'cleared') {
        $suffix = if ($form -eq 'backup') { '' } else { '-cleared' }
        foreach ($p in 'one', 'alternate', 'two', 'prune') {
            $all["$p$suffix"] = @("$probe\readings.py", '--rewrite', $form, $p)
        }
        $all["b-random$suffix"] = @("$probe\cases.py", '--rewrite', $form, 'random', '300', '7')
    }
    foreach ($p in 'two', 'prune') { $all["$p-none"] = @("$probe\readings.py", '--rewrite', 'none', $p) }
}
if ($Copies) {
    $config = 'copies'
    $all = [ordered]@{}
    foreach ($variant in 'held', 'exempt') {
        $suffix = if ($variant -eq 'held') { '' } else { '-exempt' }
        foreach ($p in 'merges', 'dedupe', 'deletions', 'clear', 'dupes', 'repair') {
            $all["b-$p$suffix"] = @("$probe\cases.py", '--copies', $variant, $p)
        }
        $all["b-random$suffix"] = @("$probe\cases.py", '--copies', $variant, 'random', '300', '7')
        $all["copies$suffix"] = @("$probe\readings.py", '--copies', $variant, 'copies')
    }
}
# ADDED (copies extended): a wider reading of a copy, a configuration of its own for each level
if ($Reading) {
    $config = "reading-$Reading"
    $all = [ordered]@{}
    foreach ($variant in 'held', 'exempt') {
        $suffix = if ($variant -eq 'held') { '' } else { '-exempt' }
        foreach ($p in 'merges', 'dedupe', 'deletions', 'clear', 'dupes', 'repair') {
            $all["b-$p$suffix"] = @("$probe\cases.py", '--reading', $Reading, $variant, $p)
        }
        $all["b-random$suffix"] = @("$probe\cases.py", '--reading', $Reading, $variant, 'random', '300', '7')
        $all["copies$suffix"] = @("$probe\readings.py", '--reading', $Reading, $variant, 'copies')
        $all["kinds$suffix"] = @("$probe\readings.py", '--reading', $Reading, $variant, 'kinds')
    }
}
# ADDED (rules per profile): a rule as a record for each node and profile
if ($Rows) {
    $config = 'rows'
    $all = [ordered]@{
        'store-search'       = @("$model\store_runs.py", '--rows', 'empty', 'search')
        'store-search-acts'  = @("$model\store_runs.py", '--rows', 'empty', 'acts', 'search')
        'store-search-noauth' = @("$model\store_runs.py", '--rows', 'empty', 'acts', 'search-noauth')
        'beyond'            = @("$model\store_runs.py", '--rows', 'empty', 'beyond', '200000')
        'beyond-again'       = @("$model\store_runs.py", '--rows', 'again', 'beyond', '200000')
        'beyond-off'         = @("$model\store_runs.py", '--rows', 'off', 'beyond', '200000')
        'beyond-whole'       = @("$model\store_runs.py", '--rows', 'whole', 'beyond', '200000')
        'b-merges'           = @("$probe\cases.py", '--rows', 'empty', 'merges')
        'b-random'           = @("$probe\cases.py", '--rows', 'empty', 'random', '300', '7')
        'b-clear'            = @("$probe\cases.py", '--rows', 'empty', 'clear')
        'b-deletions'        = @("$probe\cases.py", '--rows', 'empty', 'deletions')
        'b-history'          = @("$probe\cases.py", '--rows', 'empty', 'history')
        'b-random-rows'      = @("$probe\cases.py", '--rows', 'empty', 'random-rows', '300', '11')
        'b-random-rows-off'  = @("$probe\cases.py", '--rows', 'off', 'random-rows', '300', '11')
        'apart'              = @("$probe\rows.py", '--rows', 'empty', 'apart')
        'same'               = @("$probe\rows.py", '--rows', 'empty', 'same')
        'states'             = @("$probe\rows.py", '--rows', 'empty', 'states')
        'switch'             = @("$probe\rows.py", '--rows', 'empty', 'switch')
        'dels'               = @("$probe\rows.py", '--rows', 'empty', 'dels')
        'growth'             = @("$probe\rows.py", '--rows', 'empty', 'growth')
    }
}
# ADDED (owed forms): the forms STORE.md 644 item 24 left owed, the longest parts first
if ($Owed) {
    $config = 'owed'
    $all = [ordered]@{
        'afters'          = @("$probe\owed.py", 'afters')
        'beyond-4-mask-3' = @("$model\store_runs.py", '--owed', '4', 'crusdlap', '3', 'beyond', '200000', '34')
        'beyond-4-mask'   = @("$model\store_runs.py", '--owed', '4', 'crusdlap', '2', 'beyond', '200000', '34')
        'beyond-4-rw'     = @("$model\store_runs.py", '--owed', '4', 'rw', '2', 'beyond', '200000', '34')
        'beyond-2-mask'   = @("$model\store_runs.py", '--owed', '2', 'crusdlap', '2', 'beyond', '200000', '34')
        'beyond-2-rw'     = @("$model\store_runs.py", '--owed', '2', 'rw', '2', 'beyond', '200000', '34')
        'random4'         = @("$probe\owed.py", 'random4', '300', '13')
        'random3'         = @("$probe\owed.py", 'random3', '300', '17')
        'levels'          = @("$probe\owed.py", 'levels')
        'merges4'         = @("$probe\owed.py", 'merges4')
        'offlist'         = @("$probe\owed.py", 'offlist')
        'tags'            = @("$probe\owed.py", 'tags')
        'combine'         = @("$model\store_runs.py", '--owed', 'combine', '200000')
    }
}
# ADDED (S34 forms): the forms of S34-DESIGN.md, each beside the store as decided, the longest first
if ($S34) {
    $config = 's34'
    $all = [ordered]@{}
    foreach ($form in 'seen', 'above') {
        $all["search-acts-$form"] = @("$model\store_runs.py", '--depform', $form, '--rows', 'off', 'acts', 'search')
        $all["beyond-4-mask-3-$form"] = @("$model\store_runs.py", '--dep', $form, 'off', '4', 'crusdlap', '3', '200000', '34')
        $all["long-2-$form"] = @("$model\store_runs.py", '--dep', $form, 'off', '2', 'rw', '2', '200000', '34', '8-14')
        $all["moves-3-$form"] = @("$model\store_runs.py", '--dep', $form, 'off', '2', 'rw', '3', '200000', '34', 'moves')
        $all["beyond-4-mask-$form"] = @("$model\store_runs.py", '--dep', $form, 'off', '4', 'crusdlap', '2', '200000', '34')
        $all["beyond-2-mask-$form"] = @("$model\store_runs.py", '--dep', $form, 'off', '2', 'crusdlap', '2', '200000', '34')
        $all["beyond-4-rw-$form"] = @("$model\store_runs.py", '--dep', $form, 'off', '4', 'rw', '2', '200000', '34')
        foreach ($variant in 'off', 'again', 'empty') {
            $all["beyond-2-rw-$variant-$form"] = @("$model\store_runs.py", '--dep', $form, $variant, '2', 'rw', '2', '200000', '34')
        }
    }
    foreach ($variant in 'again', 'off') {
        $all["beyond-2-rw-$variant-none"] = @("$model\store_runs.py", '--dep', 'none', $variant, '2', 'rw', '2', '200000', '34')
    }
    $all['combine'] = @("$model\store_runs.py", '--dep', 'combine', '200000')
    foreach ($form in 'seen', 'above') {
        $all["subtree-$form"] = @("$model\store_runs.py", '--dep', 'subtree', $form)
        foreach ($p in 'switch', 'cells3', 'cells4', 'afters', 'moves', 'hand') {
            $all["$p-$form"] = @("$probe\s34.py", $p, $form)
        }
    }
}
# ADDED (renewal answers): the standing answers to a renewal, the longest parts first; each model part
# draws on four processes of its own
if ($Answers) {
    $config = 'answers'
    $all = [ordered]@{
        'exhaustive-5'  = @("$model\answer_runs.py", 'exhaustive', '5', 'none', '4')
        'cells'         = @("$probe\answers.py", 'cells')
        'random'        = @("$probe\answers.py", 'random', '300', '51')
        'losses'        = @("$probe\answers.py", 'losses')
        'exhaustive-4'  = @("$model\answer_runs.py", 'exhaustive', '4', 'faults', '4')
        'search-3'      = @("$model\answer_runs.py", 'search', '3', '20000', '4')
        'search-2'      = @("$model\answer_runs.py", 'search', '2', '20000', '4')
        'answers-long'  = @("$model\answer_runs.py", 'answers', 'two', '200000', '34', '8', '16', '4')
        'answers-three' = @("$model\answer_runs.py", 'answers', 'three', '200000', '32', '4', '12', '4')
        'answers-hand'  = @("$model\answer_runs.py", 'answers', 'hand', '200000', '33', '4', '12', '4')
        'answers-two'   = @("$model\answer_runs.py", 'answers', 'two', '200000', '31', '4', '12', '4')
        'bridge-two'    = @("$model\answer_runs.py", 'bridge', 'two', '2000', '41', '4')
        'bridge-hand'   = @("$model\answer_runs.py", 'bridge', 'hand', '2000', '42', '4')
        'model-hand'    = @("$model\answer_runs.py", 'hand')
        'model-losses'  = @("$model\answer_runs.py", 'losses')
        'laws'          = @("$model\answer_runs.py", 'laws', '20000', '7')
    }
}
# ADDED (seal again): Seal again, the longest parts first; each model part draws on four processes of
# its own
if ($Seal) {
    $config = 'seal'
    $all = [ordered]@{
        'exhaustive-4' = @("$model\seal_runs.py", 'exhaustive', '4', '4')
        'cells'        = @("$probe\seal.py", 'cells')
        'edits'        = @("$probe\seal.py", 'edits')
        'search-3'     = @("$model\seal_runs.py", 'search', '3', '20000', '4')
        'search-2'     = @("$model\seal_runs.py", 'search', '2', '20000', '4')
        'seal-two'     = @("$model\seal_runs.py", 'seal', 'two', '200000', '61', '4', '12', '4')
        'seal-three'   = @("$model\seal_runs.py", 'seal', 'three', '100000', '62', '4', '12', '4')
        'seal-long'    = @("$model\seal_runs.py", 'seal', 'two', '100000', '63', '8', '16', '4')
        'damage'       = @("$model\seal_runs.py", 'damage', '20000', '4')
        'bridge'       = @("$model\seal_runs.py", 'bridge', 'two', '2000', '71', '4')
        'hand'         = @("$model\seal_runs.py", 'hand')
    }
}
# ADDED (started again): the store started again, the longest parts first; each model part draws on
# four processes of its own
if ($Starts) {
    $config = 'starts'
    $all = [ordered]@{
        'exhaustive-5' = @("$model\restart_runs.py", 'exhaustive', '5', 'none', '4')
        'cells'        = @("$probe\restart.py", 'cells')
        'random'       = @("$probe\restart.py", 'random', '300', '81')
        'room'         = @("$probe\restart.py", 'room')
        'dialog'       = @("$probe\restart.py", 'dialog')
        'exhaustive-4' = @("$model\restart_runs.py", 'exhaustive', '4', 'faults', '4')
        'exhaustive-4-noauth' = @("$model\restart_runs.py", 'exhaustive', '4', 'noauth', '4')
        'search-3'     = @("$model\restart_runs.py", 'search', '3', '20000', '4')
        'search-2'     = @("$model\restart_runs.py", 'search', '2', '20000', '4')
        'search-noauth-3' = @("$model\restart_runs.py", 'search-noauth', '3', '20000', '4')
        'search-noauth-2' = @("$model\restart_runs.py", 'search-noauth', '2', '20000', '4')
        'starts-long'  = @("$model\restart_runs.py", 'starts', 'two', '200000', '64', '8', '16', '4')
        'starts-three' = @("$model\restart_runs.py", 'starts', 'three', '200000', '62', '4', '12', '4')
        'starts-hand'  = @("$model\restart_runs.py", 'starts', 'hand', '200000', '63', '4', '12', '4')
        'starts-hand-noauth' = @("$model\restart_runs.py", 'starts', 'hand-noauth', '200000', '65', '4', '12', '4')
        'starts-two'   = @("$model\restart_runs.py", 'starts', 'two', '200000', '61', '4', '12', '4')
        'bridge-two'   = @("$model\restart_runs.py", 'bridge', 'two', '2000', '71', '4')
        'bridge-hand'  = @("$model\restart_runs.py", 'bridge', 'hand', '2000', '72', '4')
        'model-hand'   = @("$model\restart_runs.py", 'hand')
        'laws'         = @("$model\restart_runs.py", 'laws', '20000', '7')
    }
}
# ADDED (seal restates): each form beside the control, the longest parts first; each model part draws
# on four processes of its own. A part in $formOf runs with SEAL_RESTATES set to its form, which
# setup() of seal_runs.py, restart_runs.py and bridge.py reads.
$formOf = @{}
if ($Restates -or $SealLedger) {     # ADDED (seal's ledger): -SealLedger runs every part of -Restates
    $config = 'restates'
    $all = [ordered]@{
        'exhaustive-seal-4' = @("$model\restates_runs.py", 'exhaustive', '4', 'seal', '4')
        'starts-exhaustive-5-ids' = @("$model\restart_runs.py", 'exhaustive', '5', 'none', '4')
        'cells-all'         = @("$probe\restates.py", 'cells', 'all')
        'cells-named'       = @("$probe\restates.py", 'cells', 'named')
        'cells-ids'         = @("$probe\restates.py", 'cells', 'ids')
        'cells-hashes'      = @("$probe\restates.py", 'cells', 'hashes')
        'search-3'          = @("$model\restates_runs.py", 'random', 'design', '3', '20000', '4')
        'search-2'          = @("$model\restates_runs.py", 'random', 'design', '2', '20000', '4')
        'seal-two'          = @("$model\restates_runs.py", 'random', 'seal', 'two', '200000', '61', '4', '12', '4')
        'seal-three'        = @("$model\restates_runs.py", 'random', 'seal', 'three', '100000', '62', '4', '12', '4')
        'seal-long'         = @("$model\restates_runs.py", 'random', 'seal', 'two', '100000', '63', '8', '16', '4')
        'exhaustive-told-4' = @("$model\restates_runs.py", 'exhaustive', '4', 'told', '4')
        'edits-named'       = @("$probe\seal.py", 'edits')
        'edits-ids'         = @("$probe\seal.py", 'edits')
        'starts-cells-ids'  = @("$probe\restart.py", 'cells')
        'starts-random-ids' = @("$probe\restart.py", 'random', '300', '81')
        'starts-room-ids'   = @("$probe\restart.py", 'room')
        'starts-dialog-ids' = @("$probe\restart.py", 'dialog')
        'starts-exhaustive-4-ids' = @("$model\restart_runs.py", 'exhaustive', '4', 'faults', '4')
        'starts-exhaustive-4-noauth-ids' = @("$model\restart_runs.py", 'exhaustive', '4', 'noauth', '4')
        'starts-search-3-ids' = @("$model\restart_runs.py", 'search', '3', '20000', '4')
        'starts-search-2-ids' = @("$model\restart_runs.py", 'search', '2', '20000', '4')
        'starts-search-noauth-3-ids' = @("$model\restart_runs.py", 'search-noauth', '3', '20000', '4')
        'starts-search-noauth-2-ids' = @("$model\restart_runs.py", 'search-noauth', '2', '20000', '4')
        'starts-starts-long-ids' = @("$model\restart_runs.py", 'starts', 'two', '200000', '64', '8', '16', '4')
        'starts-starts-three-ids' = @("$model\restart_runs.py", 'starts', 'three', '200000', '62', '4', '12', '4')
        'starts-starts-hand-ids' = @("$model\restart_runs.py", 'starts', 'hand', '200000', '63', '4', '12', '4')
        'starts-starts-hand-noauth-ids' = @("$model\restart_runs.py", 'starts', 'hand-noauth', '200000', '65', '4', '12', '4')
        'starts-starts-two-ids' = @("$model\restart_runs.py", 'starts', 'two', '200000', '61', '4', '12', '4')
        'starts-bridge-two-ids' = @("$model\restart_runs.py", 'bridge', 'two', '2000', '71', '4')
        'starts-bridge-hand-ids' = @("$model\restart_runs.py", 'bridge', 'hand', '2000', '72', '4')
        'starts-model-hand-ids' = @("$model\restart_runs.py", 'hand')
        'starts-laws-ids'   = @("$model\restart_runs.py", 'laws', '20000', '7')
        'bridge'            = @("$model\restates_runs.py", 'bridge', '2000', '71', '4')
        'bridge-hand'       = @("$model\restates_runs.py", 'bridge', '0', 'hand', '4')
        'hand-named'        = @("$model\seal_runs.py", 'hand')
        'hand-ids'          = @("$model\seal_runs.py", 'hand')
        'damage-named'      = @("$model\seal_runs.py", 'damage', '20000', '4')
        'damage-ids'        = @("$model\seal_runs.py", 'damage', '20000', '4')
        'seal-bridge-named' = @("$model\seal_runs.py", 'bridge', 'two', '2000', '71', '4')
        'seal-bridge-ids'   = @("$model\seal_runs.py", 'bridge', 'two', '2000', '71', '4')
        'hand'              = @("$model\restates_runs.py", 'hand')
    }
    # every part run under ids, under hashes as well, after every other part
    foreach ($p in @($all.Keys)) {
        # ADDED (seal's ledger): never over a part the table names already: cells-hashes was else run as
        # `restates.py cells ids`, beside cells-ids and in its databases
        if ($p.EndsWith('-ids') -and -not $all.Contains($p.Substring(0, $p.Length - 4) + '-hashes')) {
            $all[$p.Substring(0, $p.Length - 4) + '-hashes'] = $all[$p]
        }
    }
    foreach ($p in $all.Keys) {
        foreach ($form in 'named', 'ids', 'hashes') {
            if ($p.EndsWith("-$form")) { $formOf[$p] = $form }
        }
    }
}
# ADDED (seal's ledger): every part of -Restates, and the parts of -Seal and the sequences, the dialog and
# the random histories on files of -Starts, run with SEAL_LEDGER set, so that Seal again writes its ledger
# and every alphabet stays as it was; the longest parts first. compare_seal_ledger.py holds each to the
# record it was run for before the ledger.
if ($SealLedger) {
    $config = 'seal-ledger'
    $restatesParts = $all
    $all = [ordered]@{
        'exhaustive-seal-4'          = $restatesParts['exhaustive-seal-4']
        'starts-exhaustive-5-ids'    = $restatesParts['starts-exhaustive-5-ids']
        'starts-exhaustive-5-hashes' = $restatesParts['starts-exhaustive-5-hashes']
        'exhaustive-told-4'          = $restatesParts['exhaustive-told-4']
        'seal-exhaustive-4'          = @("$model\seal_runs.py", 'exhaustive', '4', '4')
        'seal-cells'                 = @("$probe\seal.py", 'cells')
    }
    foreach ($p in $restatesParts.Keys) { if (-not $all.Contains($p)) { $all[$p] = $restatesParts[$p] } }
    $more = [ordered]@{
        'seal-edits'      = @("$probe\seal.py", 'edits')
        'seal-search-3'   = @("$model\seal_runs.py", 'search', '3', '20000', '4')
        'seal-search-2'   = @("$model\seal_runs.py", 'search', '2', '20000', '4')
        'seal-seal-two'   = @("$model\seal_runs.py", 'seal', 'two', '200000', '61', '4', '12', '4')
        'seal-seal-three' = @("$model\seal_runs.py", 'seal', 'three', '100000', '62', '4', '12', '4')
        'seal-seal-long'  = @("$model\seal_runs.py", 'seal', 'two', '100000', '63', '8', '16', '4')
        'seal-damage'     = @("$model\seal_runs.py", 'damage', '20000', '4')
        'seal-bridge'     = @("$model\seal_runs.py", 'bridge', 'two', '2000', '71', '4')
        'seal-hand'       = @("$model\seal_runs.py", 'hand')
        'starts-cells'    = @("$probe\restart.py", 'cells')
        'starts-random'   = @("$probe\restart.py", 'random', '300', '81')
        'starts-dialog'   = @("$probe\restart.py", 'dialog')
        'starts-model-hand' = @("$model\restart_runs.py", 'hand')
        'empty-ledger'    = @("$model\seal_ledger_runs.py", 'empty')
    }
    foreach ($p in $more.Keys) { $all[$p] = $more[$p] }
}
# ADDED (compaction): the ledger of replaced entries, the longest parts first; each model part draws on four
# processes of its own. The parts named earlier- are parts of earlier configurations run again with the
# ledger's switches off, which compare_compaction.py holds to their records.
if ($Compaction) {
    $config = 'compaction'
    $all = [ordered]@{
        'earlier-design-full' = @("$model\crdt_model.py", 'full')
        'exhaustive-4'     = @("$model\compact_runs.py", 'exhaustive', '4', '4')
        'cells'            = @("$probe\compact.py", 'cells')
        'growth'           = @("$probe\compact.py", 'growth', '10000', '500')
        'search-3'         = @("$model\compact_runs.py", 'search', '3', '20000', '4')
        'search-2'         = @("$model\compact_runs.py", 'search', '2', '20000', '4')
        'compact-two'      = @("$model\compact_runs.py", 'compact', 'two', '200000', '61', '4', '12', 'design', '4')
        'compact-three'    = @("$model\compact_runs.py", 'compact', 'three', '100000', '62', '4', '12', 'design', '4')
        'compact-long'     = @("$model\compact_runs.py", 'compact', 'two', '100000', '63', '8', '16', 'design', '4')
        'compact-seeded'   = @("$model\compact_runs.py", 'compact', 'two', '200000', '64', '4', '12', 'seeded', '4')
        'compact-seeded-three' = @("$model\compact_runs.py", 'compact', 'three', '100000', '65', '4', '12', 'seeded', '4')
        'earlier-seal-cells' = @("$probe\seal.py", 'cells')
        'earlier-starts-cells' = @("$probe\restart.py", 'cells')
        'bridge'           = @("$model\compact_runs.py", 'bridge', '2000', '71', '4')
        'ceiling'          = @("$probe\compact.py", 'ceiling')
        'big'              = @("$probe\compact.py", 'big', '30000')
        'warning'          = @("$model\compact_runs.py", 'warning')
        'hand'             = @("$model\compact_runs.py", 'hand')
        'earlier-store-scenarios' = @("$model\store_runs.py", 'scenarios')
        'earlier-store-section6' = @("$model\store_runs.py", 'section6')
        'earlier-answers-hand' = @("$model\answer_runs.py", 'hand')
        'earlier-seal-hand' = @("$model\seal_runs.py", 'hand')
        'earlier-seal-bridge' = @("$model\seal_runs.py", 'bridge', 'two', '2000', '71', '4')
        'earlier-starts-hand' = @("$model\restart_runs.py", 'hand')
        'earlier-starts-bridge-hand' = @("$model\restart_runs.py", 'bridge', 'hand', '2000', '72', '4')
        'earlier-restates-hand' = @("$model\restates_runs.py", 'hand')
    }
}
# ADDED (drop): STORE.md 648 in the model and the drop, the longest parts first; the parts named earlier- are
# parts of earlier configurations run again with the drop's switches off, which compare_drop.py holds to their
# records. Nothing here runs on files.
if ($Drop) {
    $config = 'drop'
    $all = [ordered]@{
        'earlier-design-full' = @("$model\crdt_model.py", 'full')
        'earlier-compact-two' = @("$model\compact_runs.py", 'compact', 'two', '200000', '61', '4', '12', 'design', '4')
        'earlier-compact-three' = @("$model\compact_runs.py", 'compact', 'three', '100000', '62', '4', '12', 'design', '4')
        'earlier-compact-long' = @("$model\compact_runs.py", 'compact', 'two', '100000', '63', '8', '16', 'design', '4')
        'product'          = @("$model\chain_runs.py", 'product')
        'd3'               = @("$model\drop_runs.py", 'd3')
        'd3-shrunk'        = @("$model\drop_shrink.py")
        'earlier-bridge'   = @("$model\compact_runs.py", 'bridge', '2000', '71', '4')
        'earlier-warning'  = @("$model\compact_runs.py", 'warning')
        'earlier-hand'     = @("$model\compact_runs.py", 'hand')
        'earlier-store-scenarios' = @("$model\store_runs.py", 'scenarios')
        'earlier-store-section6' = @("$model\store_runs.py", 'section6')
        'earlier-answers-hand' = @("$model\answer_runs.py", 'hand')
        'earlier-seal-hand' = @("$model\seal_runs.py", 'hand')
        'earlier-seal-bridge' = @("$model\seal_runs.py", 'bridge', 'two', '2000', '71', '4')
        'earlier-starts-hand' = @("$model\restart_runs.py", 'hand')
        'earlier-starts-bridge-hand' = @("$model\restart_runs.py", 'bridge', 'hand', '2000', '72', '4')
        'earlier-restates-hand' = @("$model\restates_runs.py", 'hand')
    }
}
# ADDED (auto compaction): the compaction at the plugin's own write, the longest parts first; each model part
# but hand and merge draws on four processes of its own. The parts named earlier- are parts of earlier
# configurations run again with the line off, which compare_auto.py holds to their records.
if ($Auto) {
    $config = 'auto'
    $all = [ordered]@{
        'exhaustive-4'     = @("$model\auto_runs.py", 'exhaustive', '4', '2', '4')
        'earlier-design-full' = @("$model\crdt_model.py", 'full')
        'search-2'         = @("$model\auto_runs.py", 'search', '2', '20000', '2', '4')
        'search-3'         = @("$model\auto_runs.py", 'search', '3', '20000', '2', '4')
        'compact-seeded'   = @("$model\auto_runs.py", 'compact', 'two', '200000', '64', '4', '12', 'seeded', '2', '4')
        'earlier-compact-seeded' = @("$model\compact_runs.py", 'compact', 'two', '200000', '64', '4', '12', 'seeded', '4')
        'compact-seeded-three' = @("$model\auto_runs.py", 'compact', 'three', '100000', '65', '4', '12', 'seeded', '2', '4')
        'cells-3'          = @("$probe\auto.py", 'cells', '3')
        'earlier-cells'    = @("$probe\compact.py", 'cells')
        'compact-two'      = @("$model\auto_runs.py", 'compact', 'two', '200000', '61', '4', '12', 'design', '2', '4')
        'compact-three'    = @("$model\auto_runs.py", 'compact', 'three', '100000', '62', '4', '12', 'design', '2', '4')
        'compact-long'     = @("$model\auto_runs.py", 'compact', 'two', '100000', '63', '8', '16', 'design', '2', '4')
        'lines-3'          = @("$model\auto_runs.py", 'compact', 'two', '100000', '66', '4', '12', 'design', '3', '4')
        'lines-5'          = @("$model\auto_runs.py", 'compact', 'two', '100000', '67', '4', '12', 'design', '5', '4')
        'lines-3-seeded-three' = @("$model\auto_runs.py", 'compact', 'three', '50000', '68', '4', '12', 'seeded', '3', '4')
        'earlier-compact-two' = @("$model\compact_runs.py", 'compact', 'two', '200000', '61', '4', '12', 'design', '4')
        'earlier-compact-three' = @("$model\compact_runs.py", 'compact', 'three', '100000', '62', '4', '12', 'design', '4')
        'earlier-compact-long' = @("$model\compact_runs.py", 'compact', 'two', '100000', '63', '8', '16', 'design', '4')
        'merge-files'      = @("$probe\auto.py", 'merge')
        'bridge'           = @("$model\auto_runs.py", 'bridge', '2000', '71', '2', '4')
        'hand-3'           = @("$model\auto_runs.py", 'hand', '3')
        'hand-6'           = @("$model\auto_runs.py", 'hand', '6')
        'merge'            = @("$model\auto_runs.py", 'merge')
        'earlier-ceiling'  = @("$probe\compact.py", 'ceiling')
        'earlier-bridge'   = @("$model\compact_runs.py", 'bridge', '2000', '71', '4')
        'earlier-warning'  = @("$model\compact_runs.py", 'warning')
        'earlier-hand'     = @("$model\compact_runs.py", 'hand')
        'earlier-drop-product' = @("$model\chain_runs.py", 'product')
        'earlier-drop-d3'  = @("$model\drop_runs.py", 'd3')
        'earlier-drop-d3-shrunk' = @("$model\drop_shrink.py")
        'earlier-store-scenarios' = @("$model\store_runs.py", 'scenarios')
        'earlier-store-section6' = @("$model\store_runs.py", 'section6')
        'earlier-answers-hand' = @("$model\answer_runs.py", 'hand')
        'earlier-seal-hand' = @("$model\seal_runs.py", 'hand')
        'earlier-seal-bridge' = @("$model\seal_runs.py", 'bridge', 'two', '2000', '71', '4')
        'earlier-starts-hand' = @("$model\restart_runs.py", 'hand')
        'earlier-starts-bridge-hand' = @("$model\restart_runs.py", 'bridge', 'hand', '2000', '72', '4')
        'earlier-restates-hand' = @("$model\restates_runs.py", 'hand')
    }
}
# ADDED (carry): the statements of certificates taken away moved into the ledger, the longest parts first; the
# model's searches each draw on four processes of their own. d3s and d3 run first and alone (below). The parts
# named earlier- are parts of earlier configurations run again with the carry's switches off, which
# compare_carry.py holds to their records.
if ($Carry) {
    $config = 'carry'
    $all = [ordered]@{
        'd3s'              = @("$model\carry_runs.py", 'd3s')
        'd3'               = @("$model\carry_runs.py", 'd3')
        'exhaustive-chain' = @("$model\carry_runs.py", 'exhaustive', '4', 'chain', '4')
        'exhaustive-carried' = @("$model\carry_runs.py", 'exhaustive', '4', 'carried', '4')
        'growth'           = @("$probe\carry.py", 'growth', '10000', '500')
        'earlier-design-full' = @("$model\crdt_model.py", 'full')
        'chain-two'        = @("$model\carry_runs.py", 'chain', 'two', '200000', '81', '4', '12', '4')
        'chain-two-stays'  = @("$model\carry_runs.py", 'chain', 'two', '200000', '81', '4', '12', '4', 'stays')
        'chain-three'      = @("$model\carry_runs.py", 'chain', 'three', '100000', '82', '4', '12', '4')
        'search-2'         = @("$model\carry_runs.py", 'search', '2', '20000', '4')
        'search-3'         = @("$model\carry_runs.py", 'search', '3', '20000', '4')
        'cells'            = @("$probe\carry.py", 'cells')
        'earlier-cells'    = @("$probe\compact.py", 'cells')
        'earlier-auto-cells-3' = @("$probe\auto.py", 'cells', '3')
        'earlier-compact-two' = @("$model\compact_runs.py", 'compact', 'two', '200000', '61', '4', '12', 'design', '4')
        'earlier-compact-three' = @("$model\compact_runs.py", 'compact', 'three', '100000', '62', '4', '12', 'design', '4')
        'earlier-compact-long' = @("$model\compact_runs.py", 'compact', 'two', '100000', '63', '8', '16', 'design', '4')
        'bridge'           = @("$model\carry_runs.py", 'bridge', '2000', '91', '4')
        'earlier-bridge'   = @("$model\compact_runs.py", 'bridge', '2000', '71', '4')
        'earlier-auto-bridge' = @("$model\auto_runs.py", 'bridge', '2000', '71', '2', '4')
        'hand'             = @("$model\carry_runs.py", 'hand')
        'product'          = @("$model\carry_runs.py", 'product')
        'clock'            = @("$model\carry_runs.py", 'clock')
        'breaks'           = @("$model\carry_runs.py", 'breaks')
        'big'              = @("$probe\carry.py", 'big', '30000')
        'earlier-ceiling'  = @("$probe\compact.py", 'ceiling')
        'earlier-warning'  = @("$model\compact_runs.py", 'warning')
        'earlier-hand'     = @("$model\compact_runs.py", 'hand')
        'earlier-drop-product' = @("$model\chain_runs.py", 'product')
        'earlier-drop-d3'  = @("$model\drop_runs.py", 'd3')
        'earlier-drop-d3-shrunk' = @("$model\drop_shrink.py")
        'earlier-auto-hand-3' = @("$model\auto_runs.py", 'hand', '3')
        'earlier-auto-merge' = @("$model\auto_runs.py", 'merge')
        'earlier-store-scenarios' = @("$model\store_runs.py", 'scenarios')
        'earlier-store-section6' = @("$model\store_runs.py", 'section6')
        'earlier-answers-hand' = @("$model\answer_runs.py", 'hand')
        'earlier-seal-hand' = @("$model\seal_runs.py", 'hand')
        'earlier-seal-bridge' = @("$model\seal_runs.py", 'bridge', 'two', '2000', '71', '4')
        'earlier-starts-hand' = @("$model\restart_runs.py", 'hand')
        'earlier-starts-bridge-hand' = @("$model\restart_runs.py", 'bridge', 'hand', '2000', '72', '4')
        'earlier-restates-hand' = @("$model\restates_runs.py", 'hand')
    }
}
# ADDED (items trigger): the items trigger with the record staying, the longest parts first; each part draws on
# four processes of its own but fires, hand-<n> and carried-<line>. $itemsOf holds the items' line and form each
# part runs with (AUTO_ITEMS): the line of 3 in the form full, the product's rule, and in the controls kept and
# any for the parts named so; the parts named earlier- run with AUTO_ITEMS unset.
$itemsOf = @{}
if ($Items) {
    $config = 'items'
    $all = [ordered]@{
        'exhaustive-4'     = @("$model\auto_runs.py", 'exhaustive', '4', '2', '4')
        'items-exhaustive-4' = @("$model\auto_runs.py", 'exhaustive', '4', '1000000', '4')
        'search-3'         = @("$model\auto_runs.py", 'search', '3', '20000', '2', '4')
        'search-2'         = @("$model\auto_runs.py", 'search', '2', '20000', '2', '4')
        'compact-seeded'   = @("$model\auto_runs.py", 'compact', 'two', '200000', '64', '4', '12', 'seeded', '2', '4')
        'items-seeded'     = @("$model\auto_runs.py", 'compact', 'two', '200000', '64', '4', '12', 'seeded', '1000000', '4')
        'items-seeded-any' = @("$model\auto_runs.py", 'compact', 'two', '200000', '64', '4', '12', 'seeded', '1000000', '4')
        'items-seeded-kept' = @("$model\auto_runs.py", 'compact', 'two', '200000', '64', '4', '12', 'seeded', '1000000', '4')
        'compact-seeded-three' = @("$model\auto_runs.py", 'compact', 'three', '100000', '65', '4', '12', 'seeded', '2', '4')
        'chain-two'        = @("$model\auto_runs.py", 'chain', 'two', '200000', '81', '4', '12', '1000000', '4')
        'chain-two-any'    = @("$model\auto_runs.py", 'chain', 'two', '200000', '81', '4', '12', '1000000', '4')
        'chain-two-kept'   = @("$model\auto_runs.py", 'chain', 'two', '200000', '81', '4', '12', '1000000', '4')
        'chain-two-lines'  = @("$model\auto_runs.py", 'chain', 'two', '200000', '81', '4', '12', '2', '4')
        'chain-three'      = @("$model\auto_runs.py", 'chain', 'three', '100000', '82', '4', '12', '1000000', '4')
        'compact-two'      = @("$model\auto_runs.py", 'compact', 'two', '200000', '61', '4', '12', 'design', '2', '4')
        'items-two'        = @("$model\auto_runs.py", 'compact', 'two', '200000', '61', '4', '12', 'design', '1000000', '4')
        'items-two-any'    = @("$model\auto_runs.py", 'compact', 'two', '200000', '61', '4', '12', 'design', '1000000', '4')
        'items-two-kept'   = @("$model\auto_runs.py", 'compact', 'two', '200000', '61', '4', '12', 'design', '1000000', '4')
        'compact-three'    = @("$model\auto_runs.py", 'compact', 'three', '100000', '62', '4', '12', 'design', '2', '4')
        'compact-long'     = @("$model\auto_runs.py", 'compact', 'two', '100000', '63', '8', '16', 'design', '2', '4')
        'lines-3'          = @("$model\auto_runs.py", 'compact', 'two', '100000', '66', '4', '12', 'design', '3', '4')
        'lines-5'          = @("$model\auto_runs.py", 'compact', 'two', '100000', '67', '4', '12', 'design', '5', '4')
        'lines-3-seeded-three' = @("$model\auto_runs.py", 'compact', 'three', '50000', '68', '4', '12', 'seeded', '3', '4')
        'earlier-carry-chain-two-stays' = @("$model\carry_runs.py", 'chain', 'two', '200000', '81', '4', '12', '4', 'stays')
        'earlier-auto-compact-two' = @("$model\auto_runs.py", 'compact', 'two', '200000', '61', '4', '12', 'design', '2', '4')
        'earlier-auto-bridge' = @("$model\auto_runs.py", 'bridge', '2000', '71', '2', '4')
        'carried-2'        = @("$model\auto_runs.py", 'carried', '2')
        'carried-off'      = @("$model\auto_runs.py", 'carried', '1000000')
        'carried-off-any'  = @("$model\auto_runs.py", 'carried', '1000000')
        'carried-off-kept' = @("$model\auto_runs.py", 'carried', '1000000')
        'fires'            = @("$model\auto_runs.py", 'fires')
        'hand-3'           = @("$model\auto_runs.py", 'hand', '3')
        'hand-6'           = @("$model\auto_runs.py", 'hand', '6')
        'earlier-auto-hand-3' = @("$model\auto_runs.py", 'hand', '3')
        'earlier-auto-hand-6' = @("$model\auto_runs.py", 'hand', '6')
        'earlier-auto-merge' = @("$model\auto_runs.py", 'merge')
        'earlier-carry-d3s' = @("$model\carry_runs.py", 'd3s')
        'earlier-carry-d3' = @("$model\carry_runs.py", 'd3')
        'earlier-carry-hand' = @("$model\carry_runs.py", 'hand')
        'earlier-carry-clock' = @("$model\carry_runs.py", 'clock')
    }
    foreach ($p in $all.Keys) {
        if ($p.StartsWith('earlier-')) { continue }
        $itemsOf[$p] = if ($p.EndsWith('-any')) { '3:any' } elseif ($p.EndsWith('-kept')) { '3:kept' } else { '3' }
    }
}
# ADDED (trimmed lists): the versions' lists trimmed, the longest parts first; each model part draws on four
# processes of its own. $trimOf holds the items' line each part named design- runs with, TRIM set beside it; the
# parts named earlier- run with TRIM unset.
$trimOf = @{}
if ($Trim) {
    $config = 'trim'
    $all = [ordered]@{
        'design-3'           = @("$model\auto_runs.py", 'search', '3', '20000', '2', '4')
        'design-2'           = @("$model\auto_runs.py", 'search', '2', '20000', '2', '4')
        'search-long-3'      = @("$model\trim_runs.py", 'search', 'long', '3', '20000', '835', '2', '4')
        'search-long-2'      = @("$model\trim_runs.py", 'search', 'long', '2', '20000', '825', '2', '4')
        'search-three-3'     = @("$model\trim_runs.py", 'search', 'three', '3', '20000', '832', '2', '4')
        'search-three-2'     = @("$model\trim_runs.py", 'search', 'three', '2', '20000', '822', '2', '4')
        'search-hand-3'      = @("$model\trim_runs.py", 'search', 'hand', '3', '20000', '834', '2', '4')
        'search-hand-2'      = @("$model\trim_runs.py", 'search', 'hand', '2', '20000', '824', '2', '4')
        'search-two-3'       = @("$model\trim_runs.py", 'search', 'two', '3', '20000', '831', '2', '4')
        'search-two-2'       = @("$model\trim_runs.py", 'search', 'two', '2', '20000', '821', '2', '4')
        'search-zero-3'      = @("$model\trim_runs.py", 'search', 'zero', '3', '20000', '833', '2', '4')
        'search-zero-2'      = @("$model\trim_runs.py", 'search', 'zero', '2', '20000', '823', '2', '4')
        'control-long-3'     = @("$model\trim_runs.py", 'search', 'long', '3', '20000', '835', '2', '4', 'refuse')
        'control-long-2'     = @("$model\trim_runs.py", 'search', 'long', '2', '20000', '825', '2', '4', 'refuse')
        'control-hand-3'     = @("$model\trim_runs.py", 'search', 'hand', '3', '20000', '834', '2', '4', 'refuse')
        'control-hand-2'     = @("$model\trim_runs.py", 'search', 'hand', '2', '20000', '824', '2', '4', 'refuse')
        'growth-trim'        = @("$probe\trim.py", 'growth', 'trim', '10000', '500')
        'growth-untrimmed'   = @("$probe\trim.py", 'growth', 'untrimmed', '10000', '500')
        'cells'              = @("$probe\trim.py", 'cells')
        'big'                = @("$probe\trim.py", 'big')
        'hand'               = @("$model\trim_runs.py", 'hand', '400')
        'bridge-hand'        = @("$model\trim_runs.py", 'bridge', 'hand', '2', '2000', '841', '2', '4')
        'bridge-three'       = @("$model\trim_runs.py", 'bridge', 'three', '3', '2000', '842', '2', '4')
        'earlier-lost-hand'  = @("$model\lost_runs.py", 'hand')
        'earlier-compaction-hand' = @("$model\compact_runs.py", 'hand')
        'earlier-auto-hand-3' = @("$model\auto_runs.py", 'hand', '3')
        'earlier-carry-hand' = @("$model\carry_runs.py", 'hand')
        'earlier-carry-d3'   = @("$model\carry_runs.py", 'd3')
        'earlier-auto-bridge' = @("$model\auto_runs.py", 'bridge', '2000', '71', '2', '4')
    }
    $trimOf['design-3'] = '3'
    $trimOf['design-2'] = '3'
}
# ADDED (refusing seal): the lists trimmed with Seal again over a lost ledger writing the refusals; the searches with
# -Trim's seeds, handw with seeds of its own; the parts named earlier- are -Trim's with the seal taking the records.
# $sealOf holds the seal's form each part named design- runs with, TRIM and AUTO_ITEMS beside it.
$sealOf = @{}
if ($TrimRefuse) {
    $config = 'trim-refuse'
    $all = [ordered]@{
        'design-3'           = @("$model\auto_runs.py", 'search', '3', '20000', '2', '4')
        'design-2'           = @("$model\auto_runs.py", 'search', '2', '20000', '2', '4')
        'hand'               = @("$model\trim_runs.py", 'hand', '400', 'refuse')
        'search-long-3'      = @("$model\trim_runs.py", 'search', 'long', '3', '20000', '835', '2', '4', 'refuse')
        'search-long-2'      = @("$model\trim_runs.py", 'search', 'long', '2', '20000', '825', '2', '4', 'refuse')
        'search-handw-3'     = @("$model\trim_runs.py", 'search', 'handw', '3', '20000', '836', '2', '4', 'refuse')
        'search-handw-2'     = @("$model\trim_runs.py", 'search', 'handw', '2', '20000', '826', '2', '4', 'refuse')
        'search-three-3'     = @("$model\trim_runs.py", 'search', 'three', '3', '20000', '832', '2', '4', 'refuse')
        'search-three-2'     = @("$model\trim_runs.py", 'search', 'three', '2', '20000', '822', '2', '4', 'refuse')
        'search-hand-3'      = @("$model\trim_runs.py", 'search', 'hand', '3', '20000', '834', '2', '4', 'refuse')
        'search-hand-2'      = @("$model\trim_runs.py", 'search', 'hand', '2', '20000', '824', '2', '4', 'refuse')
        'search-two-3'       = @("$model\trim_runs.py", 'search', 'two', '3', '20000', '831', '2', '4', 'refuse')
        'search-two-2'       = @("$model\trim_runs.py", 'search', 'two', '2', '20000', '821', '2', '4', 'refuse')
        'search-zero-3'      = @("$model\trim_runs.py", 'search', 'zero', '3', '20000', '833', '2', '4', 'refuse')
        'search-zero-2'      = @("$model\trim_runs.py", 'search', 'zero', '2', '20000', '823', '2', '4', 'refuse')
        'cells'              = @("$probe\trim.py", 'cells', '20', '-', 'refuse')
        'bridge-hand'        = @("$model\trim_runs.py", 'bridge', 'hand', '2', '2000', '841', '2', '4', 'refuse')
        'bridge-three'       = @("$model\trim_runs.py", 'bridge', 'three', '3', '2000', '842', '2', '4', 'refuse')
        'earlier-trim-search-long-2' = @("$model\trim_runs.py", 'search', 'long', '2', '20000', '825', '2', '4')
        'earlier-trim-search-zero-2' = @("$model\trim_runs.py", 'search', 'zero', '2', '20000', '823', '2', '4')
        'earlier-trim-cells'         = @("$probe\trim.py", 'cells')
        'earlier-trim-bridge-hand'   = @("$model\trim_runs.py", 'bridge', 'hand', '2', '2000', '841', '2', '4')
    }
    foreach ($p in 'design-3', 'design-2') { $trimOf[$p] = '3'; $sealOf[$p] = 'refuse' }
}
# ADDED (pruned deletions): -TrimRefuse's store with the deletion records a ledger in force answers removed at every
# compaction; the searches with -TrimRefuse's seeds; $pruneOf names the parts run with PRUNE set in the environment
$pruneOf = @{}
if ($Prune) {
    $config = 'prune'
    $all = [ordered]@{
        'design-3'           = @("$model\auto_runs.py", 'search', '3', '20000', '2', '4')
        'design-2'           = @("$model\auto_runs.py", 'search', '2', '20000', '2', '4')
        'hand'               = @("$model\prune_runs.py", 'hand', '200')
        'growth-prune'       = @("$probe\prune.py", 'growth', 'prune', '10000', '500')
        'growth-trim'        = @("$probe\prune.py", 'growth', 'trim', '10000', '500')
        'big'                = @("$probe\prune.py", 'big')
        'search-long-3'      = @("$model\prune_runs.py", 'search', 'long', '3', '20000', '835', '2', '4')
        'search-long-2'      = @("$model\prune_runs.py", 'search', 'long', '2', '20000', '825', '2', '4')
        'search-handw-3'     = @("$model\prune_runs.py", 'search', 'handw', '3', '20000', '836', '2', '4')
        'search-handw-2'     = @("$model\prune_runs.py", 'search', 'handw', '2', '20000', '826', '2', '4')
        'search-three-3'     = @("$model\prune_runs.py", 'search', 'three', '3', '20000', '832', '2', '4')
        'search-three-2'     = @("$model\prune_runs.py", 'search', 'three', '2', '20000', '822', '2', '4')
        'search-hand-3'      = @("$model\prune_runs.py", 'search', 'hand', '3', '20000', '834', '2', '4')
        'search-hand-2'      = @("$model\prune_runs.py", 'search', 'hand', '2', '20000', '824', '2', '4')
        'search-two-3'       = @("$model\prune_runs.py", 'search', 'two', '3', '20000', '831', '2', '4')
        'search-two-2'       = @("$model\prune_runs.py", 'search', 'two', '2', '20000', '821', '2', '4')
        'search-zero-3'      = @("$model\prune_runs.py", 'search', 'zero', '3', '20000', '833', '2', '4')
        'search-zero-2'      = @("$model\prune_runs.py", 'search', 'zero', '2', '20000', '823', '2', '4')
        'control-long-3'     = @("$model\prune_runs.py", 'search', 'long', '3', '20000', '835', '2', '4', 'held')
        'control-long-2'     = @("$model\prune_runs.py", 'search', 'long', '2', '20000', '825', '2', '4', 'held')
        'control-hand-3'     = @("$model\prune_runs.py", 'search', 'hand', '3', '20000', '834', '2', '4', 'held')
        'control-hand-2'     = @("$model\prune_runs.py", 'search', 'hand', '2', '20000', '824', '2', '4', 'held')
        'cells'              = @("$probe\prune.py", 'cells', '20')
        'records'            = @("$probe\prune.py", 'records')
        'bridge-hand'        = @("$model\prune_runs.py", 'bridge', 'hand', '2', '2000', '841', '2', '4')
        'bridge-three'       = @("$model\prune_runs.py", 'bridge', 'three', '3', '2000', '842', '2', '4')
        'earlier-search-long-2'   = @("$model\trim_runs.py", 'search', 'long', '2', '20000', '825', '2', '4', 'refuse')
        'earlier-search-handw-2'  = @("$model\trim_runs.py", 'search', 'handw', '2', '20000', '826', '2', '4', 'refuse')
        'earlier-bridge-hand'     = @("$model\trim_runs.py", 'bridge', 'hand', '2', '2000', '841', '2', '4', 'refuse')
        'earlier-cells'           = @("$probe\trim.py", 'cells', '20', '-', 'refuse')
        'earlier-compaction-hand' = @("$model\compact_runs.py", 'hand')
        'earlier-auto-hand-3'     = @("$model\auto_runs.py", 'hand', '3')
    }
    foreach ($p in 'design-3', 'design-2') { $trimOf[$p] = '3'; $sealOf[$p] = 'refuse'; $pruneOf[$p] = '1' }
}
# ADDED (kept store): the choice of a store among several over the store started again, the longest parts first; each
# model part draws on four processes of its own; the parts named earlier- run with the choice off and are held to
# their records
if ($Keeps) {
    $config = 'keeps'
    $all = [ordered]@{
        'exhaustive-5'       = @("$model\keep_runs.py", 'exhaustive', '5', 'none', '4')
        'exhaustive-4'       = @("$model\keep_runs.py", 'exhaustive', '4', 'faults', '4')
        'keeps-long'         = @("$model\keep_runs.py", 'keeps', 'two', '200000', '94', '8', '16', '4')
        'keeps-three'        = @("$model\keep_runs.py", 'keeps', 'three', '200000', '92', '4', '12', '4')
        'keeps-hand'         = @("$model\keep_runs.py", 'keeps', 'hand', '200000', '93', '4', '12', '4')
        'keeps-hand-noauth'  = @("$model\keep_runs.py", 'keeps', 'hand-noauth', '200000', '95', '4', '12', '4')
        'keeps-two'          = @("$model\keep_runs.py", 'keeps', 'two', '200000', '91', '4', '12', '4')
        'exhaustive-4-noauth' = @("$model\keep_runs.py", 'exhaustive', '4', 'noauth', '4')
        'search-3'           = @("$model\keep_runs.py", 'search', '3', '20000', '4')
        'search-2'           = @("$model\keep_runs.py", 'search', '2', '20000', '4')
        'search-noauth-3'    = @("$model\keep_runs.py", 'search-noauth', '3', '20000', '4')
        'search-noauth-2'    = @("$model\keep_runs.py", 'search-noauth', '2', '20000', '4')
        'cells'              = @("$probe\keep.py", 'cells')
        'random'             = @("$probe\keep.py", 'random', '300', '87')
        'room'               = @("$probe\keep.py", 'room')
        'dialog'             = @("$probe\keep.py", 'dialog')
        'together'           = @("$probe\keep.py", 'together')
        'bridge-two'         = @("$model\keep_runs.py", 'bridge', 'two', '2000', '73', '4')
        'bridge-hand'        = @("$model\keep_runs.py", 'bridge', 'hand', '2000', '74', '4')
        'model-hand'         = @("$model\keep_runs.py", 'hand')
        'laws'               = @("$model\keep_runs.py", 'laws', '20000', '7')
        'earlier-starts-cells'       = @("$probe\restart.py", 'cells')
        'earlier-starts-model-hand'  = @("$model\restart_runs.py", 'hand')
        'earlier-starts-laws'        = @("$model\restart_runs.py", 'laws', '20000', '7')
        'earlier-starts-bridge-hand' = @("$model\restart_runs.py", 'bridge', 'hand', '2000', '72', '4')
        'earlier-compaction-hand'    = @("$model\compact_runs.py", 'hand')
        'earlier-auto-hand-3'        = @("$model\auto_runs.py", 'hand', '3')
    }
}
# ADDED (kept store, stop): the parts of -Keeps with the keep writing a stop under each key it sets aside (KEEP_STOPS set
# for every part not named earlier-), the replay of K1d and the stops' cost; the parts named earlier-keeps- run the keep
# with no stop and are held to recorded-keeps
if ($KeepStops) {
    $config = 'keeps-stop'
    $all = [ordered]@{
        'exhaustive-5'       = @("$model\keep_runs.py", 'exhaustive', '5', 'none', '4')
        'k1d'                = @("$model\keep_runs.py", 'k1d', '4')
        'exhaustive-4'       = @("$model\keep_runs.py", 'exhaustive', '4', 'faults', '4')
        'keeps-long'         = @("$model\keep_runs.py", 'keeps', 'two', '200000', '94', '8', '16', '4')
        'keeps-three'        = @("$model\keep_runs.py", 'keeps', 'three', '200000', '92', '4', '12', '4')
        'keeps-hand'         = @("$model\keep_runs.py", 'keeps', 'hand', '200000', '93', '4', '12', '4')
        'keeps-hand-noauth'  = @("$model\keep_runs.py", 'keeps', 'hand-noauth', '200000', '95', '4', '12', '4')
        'keeps-two'          = @("$model\keep_runs.py", 'keeps', 'two', '200000', '91', '4', '12', '4')
        'exhaustive-4-noauth' = @("$model\keep_runs.py", 'exhaustive', '4', 'noauth', '4')
        'search-3'           = @("$model\keep_runs.py", 'search', '3', '20000', '4')
        'search-2'           = @("$model\keep_runs.py", 'search', '2', '20000', '4')
        'search-noauth-3'    = @("$model\keep_runs.py", 'search-noauth', '3', '20000', '4')
        'search-noauth-2'    = @("$model\keep_runs.py", 'search-noauth', '2', '20000', '4')
        'cells'              = @("$probe\keep.py", 'cells')
        'random'             = @("$probe\keep.py", 'random', '300', '87')
        'room'               = @("$probe\keep.py", 'room')
        'dialog'             = @("$probe\keep.py", 'dialog')
        'together'           = @("$probe\keep.py", 'together')
        'bridge-two'         = @("$model\keep_runs.py", 'bridge', 'two', '2000', '73', '4')
        'bridge-hand'        = @("$model\keep_runs.py", 'bridge', 'hand', '2000', '74', '4')
        'model-hand'         = @("$model\keep_runs.py", 'hand')
        'laws'               = @("$model\keep_runs.py", 'laws', '20000', '7')
        'cost'               = @("$model\keep_runs.py", 'cost')
        # ADDED (retirement under its own key): where the correction reaches, in each configuration it can reach
        'reach-starts-2'     = @("$model\retire_runs.py", 'reach', 'starts', '2', '20000', '61', '4')
        'reach-starts-3'     = @("$model\retire_runs.py", 'reach', 'starts', '3', '20000', '62', '4')
        'reach-compaction-2' = @("$model\retire_runs.py", 'reach', 'compaction', '2', '20000', '63', '4')
        'reach-compaction-3' = @("$model\retire_runs.py", 'reach', 'compaction', '3', '20000', '64', '4')
        'reach-keeps-2'      = @("$model\retire_runs.py", 'reach', 'keeps', '2', '20000', '65', '4')
        'reach-keeps-3'      = @("$model\retire_runs.py", 'reach', 'keeps', '3', '20000', '66', '4')
        'reach-keeps-stop-2' = @("$model\retire_runs.py", 'reach', 'keeps-stop', '2', '20000', '67', '4')
        'reach-keeps-stop-3' = @("$model\retire_runs.py", 'reach', 'keeps-stop', '3', '20000', '68', '4')
        'earlier-keeps-cells'       = @("$probe\keep.py", 'cells')
        'earlier-keeps-search-2'    = @("$model\keep_runs.py", 'search', '2', '20000', '4')
        'earlier-keeps-room'        = @("$probe\keep.py", 'room')
        'earlier-keeps-dialog'      = @("$probe\keep.py", 'dialog')
        'earlier-keeps-together'    = @("$probe\keep.py", 'together')
        'earlier-keeps-bridge-hand' = @("$model\keep_runs.py", 'bridge', 'hand', '2000', '74', '4')
        'earlier-keeps-model-hand'  = @("$model\keep_runs.py", 'hand')
        'earlier-keeps-laws'        = @("$model\keep_runs.py", 'laws', '20000', '7')
    }
}
# ADDED (bins): the recycle bin as a record of the store; the parts on files first, each model search on four
# processes of its own
if ($Bins) {
    $config = 'bins'
    $all = [ordered]@{
        'design'     = @("$probe\bins.py", 'design')
        'programs'   = @("$probe\bins.py", 'programs')
        'search-3'   = @("$model\bin_runs.py", 'search', '3', '20000', '8', '4')
        'search-2'   = @("$model\bin_runs.py", 'search', '2', '20000', '7', '4')
        'parts'      = @("$probe\bins.py", 'parts')
        'stamps'     = @("$probe\bins.py", 'stamps')
        'model-hand' = @("$model\bin_runs.py", 'hand')
    }
}
# Through -File a list arrives as one string, so commas are split here.
$Parts = @($Parts | ForEach-Object { $_ -split ',' } | ForEach-Object { $_.Trim() } | Where-Object { $_ })
if ($Parts.Count -eq 0) { $Parts = @($all.Keys) }
foreach ($p in $Parts) { if (-not $all.Contains($p)) { throw "No part named $p." } }

$out = Join-Path $family 'out'
$work = Join-Path $family 'work'
if ($Decided) { $out = Join-Path $out 'decided' }
if ($config) { $out = Join-Path $out $config }      # ADDED (two readings)
if ($Parts.Count -eq $all.Count) {
    if ($config) {
        # ADDED (two readings): the configuration's own output and databases only
        if (Test-Path -LiteralPath $out) { Remove-Item -LiteralPath $out -Recurse -Force }
        $prefixes = if ($Rewrite) { 'wb-*', 'wc-*', 'wn-*' } elseif ($Copies) { 'ch-*', 'ce-*' } elseif ($Rows) { 'pe-*', 'po-*' } elseif ($Owed) { 'qo-*' } elseif ($S34) { 'qss-*', 'qsa-*' } elseif ($Answers) { 'an-*' } elseif ($Seal) { 'se-*' } elseif ($Starts) { 'sa-*' } elseif ($Restates) { 'rs-*', 'se-named-*', 'se-ids-*', 'se-hashes-*', 'sa-ids-*', 'sa-hashes-*' } elseif ($Compaction) { 'cp-*', 'se-c*', 'sa-c*' } elseif ($SealLedger) { 'sl-*' } elseif ($Drop) { 'dr-*' } elseif ($Auto) { 'au-*' } elseif ($Carry) { 'ca-*' } elseif ($Items) { 'it-*' } elseif ($Trim) { 'tr-*' } elseif ($TrimRefuse) { 'trr-*' } elseif ($Prune) { 'pr-*', 'trr-*' } elseif ($Keeps) { 'kp-*', 'kc-*', 'sa-*' } elseif ($KeepStops) { 'ks-*', 'kcs-*', 'kp-*', 'kc-*' } elseif ($Bins) { 'bn-*' } else {     # ADDED (bins): bn-*; ADDED (kept store, stop): ks-*, kcs-*; (pruned deletions): pr-*; (auto compaction): au-*; (owed forms): qo-*; (S34 forms): qss-* and qsa-*; (renewal answers): an-*; (seal again): se-*; (started again): sa-*; (drop): dr-*, which no part makes
            $letter = if ($Reading -eq 'cap-items') { 'i' } else { $Reading[0] }     # ADDED (copies extended)
            "x${letter}h-*", "x${letter}e-*"
        }
        if (Test-Path -LiteralPath $work) {
            foreach ($f in $prefixes) { Get-ChildItem -LiteralPath $work -Directory -Filter $f | Remove-Item -Recurse -Force }
        }
    } elseif ($Decided) {
        # the decided parts' own output and databases only
        if (Test-Path -LiteralPath $out) { Remove-Item -LiteralPath $out -Recurse -Force }
        if (Test-Path -LiteralPath $work) {
            Get-ChildItem -LiteralPath $work -Directory -Filter 'd-*' | Remove-Item -Recurse -Force
        }
    } else {
        foreach ($dir in $out, $work) {
            if (Test-Path -LiteralPath $dir) { Remove-Item -LiteralPath $dir -Recurse -Force }
        }
    }
}
foreach ($dir in $out, $work) {
    if (-not (Test-Path -LiteralPath $dir)) { [void](New-Item -ItemType Directory -Path $dir -Force) }
}
# A part named alone replaces only its own output; each part's databases are in a directory of
# its own under work\, which the part empties itself.
foreach ($p in $Parts) {
    foreach ($ext in '.txt', '.err') {
        $f = Join-Path $out "$p$ext"
        if (Test-Path -LiteralPath $f) { Remove-Item -LiteralPath $f -Force }
    }
}

if ($SealLedger) { $env:SEAL_LEDGER = '1' }     # ADDED (seal's ledger): every part, and every worker it starts
$running = @{}
$times = New-Object System.Collections.Generic.List[string]
$queue = New-Object System.Collections.Queue
# ADDED (carry): d3s and then d3 first and alone, each stopping the run where it fails
if ($Carry) {
    foreach ($p in @('d3s', 'd3')) {
        if ($Parts -notcontains $p) { continue }
        $started = Get-Date
        $argv = @('run', '--no-project', 'python', '-I', '-X', 'utf8') + $all[$p]
        $proc = Start-Process -FilePath 'uv' -ArgumentList $argv -NoNewWindow -PassThru -Wait `
            -RedirectStandardOutput (Join-Path $out "$p.txt") -RedirectStandardError (Join-Path $out "$p.err")
        $line = '{0}: {1:N0} s, exit {2}' -f $p, ((Get-Date) - $started).TotalSeconds, $proc.ExitCode
        $times.Add($line)
        Write-Host $line
        if ($proc.ExitCode -ne 0) {
            $times | Add-Content -Encoding UTF8 (Join-Path $out 'times.txt')
            throw "$p fails: the run stops here."
        }
    }
}
foreach ($p in $Parts) { if (-not ($Carry -and $p -in @('d3s', 'd3'))) { $queue.Enqueue($p) } }
while ($queue.Count -gt 0 -or $running.Count -gt 0) {
    while ($queue.Count -gt 0 -and $running.Count -lt $Parallel) {
        $p = $queue.Dequeue()
        $argv = @('run', '--no-project', 'python', '-I', '-X', 'utf8') + $all[$p]
        if ($formOf.Contains($p)) { $env:SEAL_RESTATES = $formOf[$p] }     # ADDED (seal restates)
        if ($itemsOf.Contains($p)) { $env:AUTO_ITEMS = $itemsOf[$p] }     # ADDED (items trigger)
        if ($trimOf.Contains($p)) { $env:TRIM = '1'; $env:AUTO_ITEMS = $trimOf[$p] }     # ADDED (trimmed lists)
        if ($sealOf.Contains($p)) { $env:TRIM_SEAL = $sealOf[$p] }     # ADDED (refusing seal)
        if ($pruneOf.Contains($p)) { $env:PRUNE = $pruneOf[$p] }     # ADDED (pruned deletions)
        if ($KeepStops -and -not $p.StartsWith('earlier-')) { $env:KEEP_STOPS = '1' }     # ADDED (kept store, stop)
        $proc = Start-Process -FilePath 'uv' -ArgumentList $argv -NoNewWindow -PassThru `
            -RedirectStandardOutput (Join-Path $out "$p.txt") -RedirectStandardError (Join-Path $out "$p.err")
        Remove-Item Env:SEAL_RESTATES -ErrorAction SilentlyContinue     # ADDED (seal restates)
        Remove-Item Env:AUTO_ITEMS -ErrorAction SilentlyContinue     # ADDED (items trigger)
        Remove-Item Env:TRIM -ErrorAction SilentlyContinue     # ADDED (trimmed lists)
        Remove-Item Env:TRIM_SEAL -ErrorAction SilentlyContinue     # ADDED (refusing seal)
        Remove-Item Env:PRUNE -ErrorAction SilentlyContinue     # ADDED (pruned deletions)
        Remove-Item Env:KEEP_STOPS -ErrorAction SilentlyContinue     # ADDED (kept store, stop)
        [void]$proc.Handle     # so that ExitCode is kept once the process has gone
        $running[$p] = @{ Process = $proc; Started = Get-Date }
        Write-Host "started $p"
    }
    Start-Sleep -Seconds 5
    foreach ($p in @($running.Keys)) {
        $r = $running[$p]
        if ($r.Process.HasExited) {
            $line = '{0}: {1:N0} s, exit {2}' -f $p, ((Get-Date) - $r.Started).TotalSeconds, $r.Process.ExitCode
            $times.Add($line)
            Write-Host $line
            $running.Remove($p)
        }
    }
}
$times | Add-Content -Encoding UTF8 (Join-Path $out 'times.txt')
if ($Rows) {     # ADDED (rules per profile): each cell of three parts against the store as decided's record
    & uv run --no-project python -I -X utf8 (Join-Path $family 'compare.py') --rows-against-decided |
        Set-Content -Encoding UTF8 (Join-Path $out 'against-decided.txt')
}
if ($Answers -and $Parts.Count -eq $all.Count) {     # ADDED (renewal answers): the vectors, and how they hold
    $vectors = Join-Path $out 'vectors'
    & uv run --no-project python -I -X utf8 (Join-Path $family 'compare_answers.py') print $vectors |
        Set-Content -Encoding UTF8 (Join-Path $out 'vectors-print.txt')
    & uv run --no-project python -I -X utf8 (Join-Path $family 'compare_answers.py') vectors $vectors (Join-Path $family 'recorded-lost\vectors') |
        Set-Content -Encoding UTF8 (Join-Path $out 'vectors-compare.txt')
}
if ($Seal -and $Parts.Count -eq $all.Count) {     # ADDED (seal again): the vectors, and how they hold
    $vectors = Join-Path $out 'vectors'
    & uv run --no-project python -I -X utf8 (Join-Path $family 'compare_seal.py') print $vectors |
        Set-Content -Encoding UTF8 (Join-Path $out 'vectors-print.txt')
    & uv run --no-project python -I -X utf8 (Join-Path $family 'compare_seal.py') vectors $vectors (Join-Path $family 'recorded-answers\vectors') |
        Set-Content -Encoding UTF8 (Join-Path $out 'vectors-compare.txt')
}
if ($Starts -and $Parts.Count -eq $all.Count) {     # ADDED (started again): the vectors, and how they hold
    $vectors = Join-Path $out 'vectors'
    & uv run --no-project python -I -X utf8 (Join-Path $family 'compare_starts.py') print $vectors |
        Set-Content -Encoding UTF8 (Join-Path $out 'vectors-print.txt')
    & uv run --no-project python -I -X utf8 (Join-Path $family 'compare_starts.py') vectors $vectors (Join-Path $family 'recorded-seal\vectors') |
        Set-Content -Encoding UTF8 (Join-Path $out 'vectors-compare.txt')
}
if ($Restates -and $Parts.Count -eq $all.Count) {     # ADDED (seal restates): the forms held to the control
    & uv run --no-project python -I -X utf8 (Join-Path $family 'compare_restates.py') cells $out |
        Set-Content -Encoding UTF8 (Join-Path $out 'cells.txt')
    & uv run --no-project python -I -X utf8 (Join-Path $family 'compare_restates.py') against $out |
        Set-Content -Encoding UTF8 (Join-Path $out 'against.txt')
    $vectors = Join-Path $out 'vectors'
    & uv run --no-project python -I -X utf8 (Join-Path $family 'compare_restates.py') print $vectors |
        Set-Content -Encoding UTF8 (Join-Path $out 'vectors-print.txt')
    & uv run --no-project python -I -X utf8 (Join-Path $family 'compare_restates.py') vectors $vectors (Join-Path $family 'recorded-starts\vectors') |
        Set-Content -Encoding UTF8 (Join-Path $out 'vectors-compare.txt')
}
if ($Compaction -and $Parts.Count -eq $all.Count) {     # ADDED (compaction): the earlier parts and the vectors
    & uv run --no-project python -I -X utf8 (Join-Path $family 'compare_compaction.py') earlier $out |
        Set-Content -Encoding UTF8 (Join-Path $out 'earlier.txt')
    $vectors = Join-Path $out 'vectors'
    & uv run --no-project python -I -X utf8 (Join-Path $family 'compare_compaction.py') print $vectors |
        Set-Content -Encoding UTF8 (Join-Path $out 'vectors-print.txt')
    & uv run --no-project python -I -X utf8 (Join-Path $family 'compare_compaction.py') vectors $vectors (Join-Path $family 'recorded-restates\vectors') |
        Set-Content -Encoding UTF8 (Join-Path $out 'vectors-compare.txt')
}
if ($Drop -and $Parts.Count -eq $all.Count) {     # ADDED (drop): the earlier parts against their records
    & uv run --no-project python -I -X utf8 (Join-Path $family 'compare_drop.py') earlier $out |
        Set-Content -Encoding UTF8 (Join-Path $out 'earlier.txt')
}
if ($Auto -and $Parts.Count -eq $all.Count) {     # ADDED (auto compaction): the earlier parts and the vectors
    & uv run --no-project python -I -X utf8 (Join-Path $family 'compare_auto.py') earlier $out |
        Set-Content -Encoding UTF8 (Join-Path $out 'earlier.txt')
    $vectors = Join-Path $out 'vectors'
    & uv run --no-project python -I -X utf8 (Join-Path $family 'compare_auto.py') print $vectors |
        Set-Content -Encoding UTF8 (Join-Path $out 'vectors-print.txt')
    & uv run --no-project python -I -X utf8 (Join-Path $family 'compare_auto.py') vectors $vectors |
        Set-Content -Encoding UTF8 (Join-Path $out 'vectors-compare.txt')
}
if ($Carry -and $Parts.Count -eq $all.Count) {     # ADDED (carry): the earlier parts and the vectors
    & uv run --no-project python -I -X utf8 (Join-Path $family 'compare_carry.py') earlier $out |
        Set-Content -Encoding UTF8 (Join-Path $out 'earlier.txt')
    $vectors = Join-Path $out 'vectors'
    & uv run --no-project python -I -X utf8 (Join-Path $family 'compare_carry.py') print $vectors |
        Set-Content -Encoding UTF8 (Join-Path $out 'vectors-print.txt')
    & uv run --no-project python -I -X utf8 (Join-Path $family 'compare_carry.py') vectors $vectors |
        Set-Content -Encoding UTF8 (Join-Path $out 'vectors-compare.txt')
}
if ($Items -and $Parts.Count -eq $all.Count) {     # ADDED (items trigger): the earlier parts against their records
    & uv run --no-project python -I -X utf8 (Join-Path $family 'compare_items.py') earlier $out |
        Set-Content -Encoding UTF8 (Join-Path $out 'earlier.txt')
}
if ($Trim -and $Parts.Count -eq $all.Count) {     # ADDED (trimmed lists): the earlier parts and the vectors
    & uv run --no-project python -I -X utf8 (Join-Path $family 'compare_trim.py') earlier $out |
        Set-Content -Encoding UTF8 (Join-Path $out 'earlier.txt')
    $vectors = Join-Path $out 'vectors'
    & uv run --no-project python -I -X utf8 (Join-Path $family 'compare_trim.py') print $vectors |
        Set-Content -Encoding UTF8 (Join-Path $out 'vectors-print.txt')
    & uv run --no-project python -I -X utf8 (Join-Path $family 'compare_trim.py') vectors $vectors |
        Set-Content -Encoding UTF8 (Join-Path $out 'vectors-compare.txt')
}
if ($TrimRefuse -and $Parts.Count -eq $all.Count) {     # ADDED (refusing seal): the earlier parts, the control, the seal taking
    foreach ($what in 'earlier', 'control', 'take') {
        $name = @{ earlier = 'earlier.txt'; control = 'control.txt'; take = 'against-take.txt' }[$what]
        & uv run --no-project python -I -X utf8 (Join-Path $family 'compare_trim_refuse.py') $what $out |
            Set-Content -Encoding UTF8 (Join-Path $out $name)
    }
    # ADDED (refusing seal's vectors): the family file with the seal writing the refusals, and how it holds
    $vectors = Join-Path $out 'vectors'
    & uv run --no-project python -I -X utf8 (Join-Path $family 'compare_trim_refuse.py') print $vectors |
        Set-Content -Encoding UTF8 (Join-Path $out 'vectors-print.txt')
    & uv run --no-project python -I -X utf8 (Join-Path $family 'compare_trim_refuse.py') vectors $vectors |
        Set-Content -Encoding UTF8 (Join-Path $out 'vectors-compare.txt')
    # ADDED (refusing seal's vectors): every vector printed in the form the product builds, held to tests\Shared
    $written = Join-Path $out 'trimmed-writes'
    & uv run --no-project python -I -X utf8 (Join-Path $family 'compare_trim_refuse.py') print-trimmed-writes $written |
        Set-Content -Encoding UTF8 (Join-Path $out 'trimmed-writes-print.txt')
    & uv run --no-project python -I -X utf8 (Join-Path $family 'compare_trim_refuse.py') trimmed-writes $written |
        Set-Content -Encoding UTF8 (Join-Path $out 'trimmed-writes-compare.txt')
}
if ($Prune -and $Parts.Count -eq $all.Count) {     # ADDED (pruned deletions): the earlier parts, the design beside -TrimRefuse
    & uv run --no-project python -I -X utf8 (Join-Path $family 'compare_prune.py') earlier $out |
        Set-Content -Encoding UTF8 (Join-Path $out 'earlier.txt')
    & uv run --no-project python -I -X utf8 (Join-Path $family 'compare_prune.py') design $out |
        Set-Content -Encoding UTF8 (Join-Path $out 'against-unpruned.txt')
}
if ($Keeps -and $Parts.Count -eq $all.Count) {     # ADDED (kept store): the earlier parts and the vectors
    & uv run --no-project python -I -X utf8 (Join-Path $family 'compare_keeps.py') earlier $out |
        Set-Content -Encoding UTF8 (Join-Path $out 'earlier.txt')
    $vectors = Join-Path $out 'vectors'
    & uv run --no-project python -I -X utf8 (Join-Path $family 'compare_keeps.py') print $vectors |
        Set-Content -Encoding UTF8 (Join-Path $out 'vectors-print.txt')
    # ADDED (retirement under its own key): held to tests\Shared at 5bf93a23, and to the record before the correction
    & uv run --no-project python -I -X utf8 (Join-Path $family 'compare_keeps.py') vectors $vectors 5bf93a23 |
        Set-Content -Encoding UTF8 (Join-Path $out 'vectors-compare.txt')
    & uv run --no-project python -I -X utf8 (Join-Path $family 'compare_keeps.py') changed $vectors 370da4f4 recorded-keeps |
        Set-Content -Encoding UTF8 (Join-Path $out 'vectors-changed.txt')
}
if ($KeepStops -and $Parts.Count -eq $all.Count) {     # ADDED (kept store, stop): the earlier parts and the vectors
    & uv run --no-project python -I -X utf8 (Join-Path $family 'compare_keeps.py') earlier-stop $out |
        Set-Content -Encoding UTF8 (Join-Path $out 'earlier.txt')
    $vectors = Join-Path $out 'vectors'
    & uv run --no-project python -I -X utf8 (Join-Path $family 'compare_keeps.py') print-stop $vectors |
        Set-Content -Encoding UTF8 (Join-Path $out 'vectors-print.txt')
    # ADDED (retirement under its own key): held to tests\Shared at 5bf93a23, and to the record before the correction
    & uv run --no-project python -I -X utf8 (Join-Path $family 'compare_keeps.py') vectors $vectors 5bf93a23 |
        Set-Content -Encoding UTF8 (Join-Path $out 'vectors-compare.txt')
    & uv run --no-project python -I -X utf8 (Join-Path $family 'compare_keeps.py') first $vectors |
        Set-Content -Encoding UTF8 (Join-Path $out 'vectors-first.txt')
    & uv run --no-project python -I -X utf8 (Join-Path $family 'compare_keeps.py') changed $vectors 370da4f4 recorded-keeps-stop |
        Set-Content -Encoding UTF8 (Join-Path $out 'vectors-changed.txt')
}
if ($SealLedger) { Remove-Item Env:SEAL_LEDGER -ErrorAction SilentlyContinue }     # ADDED (seal's ledger)
if ($SealLedger -and $Parts.Count -eq $all.Count) {     # ADDED (seal's ledger): the parts against their records, and the vectors
    & uv run --no-project python -I -X utf8 (Join-Path $family 'compare_seal_ledger.py') against $out |
        Set-Content -Encoding UTF8 (Join-Path $out 'against.txt')
    $vectors = Join-Path $out 'vectors'
    & uv run --no-project python -I -X utf8 (Join-Path $family 'compare_seal_ledger.py') print $vectors |
        Set-Content -Encoding UTF8 (Join-Path $out 'vectors-print.txt')
    & uv run --no-project python -I -X utf8 (Join-Path $family 'compare_seal_ledger.py') families $vectors (Join-Path $family 'recorded-families\vectors') |
        Set-Content -Encoding UTF8 (Join-Path $out 'vectors-compare.txt')
    & uv run --no-project python -I -X utf8 (Join-Path $family 'compare_families.py') $vectors (Join-Path $out 'StoreWriteVectors.json') |
        Set-Content -Encoding UTF8 (Join-Path $out 'families-compare.txt')
}
if ($config) {     # ADDED (two readings)
    & uv run --no-project python -I -X utf8 (Join-Path $family 'compare.py') "--$config"
} elseif ($Decided) {
    & uv run --no-project python -I -X utf8 (Join-Path $family 'compare.py') --decided
} else {
    & uv run --no-project python -I -X utf8 (Join-Path $family 'compare.py')
}
