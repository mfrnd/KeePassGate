using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using KeePassLib;
using KeePassGate.Audit;
using KeePassGate.Authority;
using KeePassGate.Diagnostics;
using KeePassGate.Gate;
using KeePassGate.Store;
using KeePassGate.Ui;

namespace KeePassGate.Bridge
{
    /// <summary>
    /// Asks the operator which authority to keep, the first time the plugin sees a database holding
    /// more than one, and which store to keep, where records of the plugin's store stand under more
    /// than one store key, `STORE.md` §649.
    /// </summary>
    /// <remarks>
    /// **The store's question comes first**, since a split store judges no authority: a database
    /// whose store is split is asked which store to keep, whatever number of authorities answer the
    /// store's word, and the store kept may then hold several authorities, which is asked next.
    /// Both questions are this class's, with everything below about timing, locks and answers held
    /// to what was listed. **A store's question dismissed is asked again at the next open, unlock or
    /// save of that database**, since no page of the KPG tab asks it: a round started by anything
    /// else passes it, the open, unlock or save of another database among them.
    ///
    /// **When the plugin first sees it**: a database opened or unlocked, and a save, which is how
    /// KeePass ends a synchronize. Each of those is an event on KeePass's own thread, and the
    /// question is posted from there rather than asked there, so that it arrives once KeePass has
    /// finished what it was doing: a modal box raised inside an open or a synchronize would sit in
    /// the middle of an operation that has not finished writing its own state. A connection never
    /// raises it. One that meets the state answers `503 undecided` and nothing more.
    ///
    /// **Posting does not always arrive after the operation, so the question also waits for the
    /// writer's own answer about KeePass**, `IWriterState.Interrupting`, which is what the write
    /// of the answer is refused on. A synchronize shown in KeePass's status dialog, as every
    /// synchronize a trigger starts while KeePass opens its first database is, pumps with its
    /// progress window open before it blocks interaction, and the post made at the open is
    /// delivered there. Asked about KeePass's two signals alone, the question was put over a
    /// synchronize that had not merged, with no main window on the screen, for an answer the
    /// writer then refused.
    ///
    /// **Once per database at a time, and once per state.** `OpenDatabaseTargets.Unasked` marks a
    /// state as asked when it hands the database out, so a Cancel is not answered by the same
    /// question a moment later; and a database already being asked about is not asked twice at
    /// once. Cancel serves nothing, and the tab's authority page is where the question can be
    /// asked again. A defect asking about one database is not caught here and still reaches
    /// `Unattended`, and the databases the round had not reached are asked a moment later rather
    /// than left marked.
    ///
    /// **A choice goes through `DatabaseWriter`**, whose guard refuses it while an entry dialog
    /// holds an entry the write deletes, sets back or protects, the summary entry among them,
    /// `STORE.md` §626, and marks the database modified without saving it.
    ///
    /// **An answer is about the authorities the question listed.** The chooser is not registered
    /// with `GlobalWindowManager`, so KeePass runs a periodic trigger under it, and a synchronize
    /// there can bring an authority or a retirement while the question stands. The answer
    /// carries what was listed to the writer, which refuses it for a database holding any other
    /// set, and the question is put again about the authorities the database holds by then. The
    /// round that noticed them could ask nothing on top of the question standing, so it gives
    /// the mark back and comes round again until that question is over.
    ///
    /// **A lock closes the question unanswered**, as it closes a pairing or a renewal dialog,
    /// and for their reasons: the chooser is not registered with `GlobalWindowManager`, so
    /// KeePass's own lock goes through under it, and left standing it went on listing every
    /// authority's clients, their profiles and when they last connected over a locked KeePass,
    /// modal over the window the operator has to unlock in. An answer given as the lock lands is
    /// not written. The unlock asks again, since the lock let go of the state that was asked about.
    /// </remarks>
    public sealed class AuthorityChooser : IDisposable, IApprovalScreen
    {
        /// <summary>The wait before asking again while KeePass is busy with something.</summary>
        public static readonly TimeSpan Retry = TimeSpan.FromSeconds(1);

        /// <summary>
        /// The time limit for retrying a choice the writer refused for a reason that does not end
        /// by itself, before the operator is told to choose again.
        /// </summary>
        /// <remarks>
        /// The operator's rulings of 2026-10-14 and 2026-11-08. **Another write holding the writer
        /// is waited out, however long it takes**, since it lets go once its save ends and a save is
        /// a whole-database write: eight seconds and more were measured for one, and 80.6 for a
        /// database of 201 MiB of attachments, so a few seconds told the operator their answer was
        /// not kept for a wait that would have ended by itself a moment later. **The bound applies
        /// to a refusal that does not end by itself**, an entry dialog left open on an entry the
        /// choice deletes, sets back or protects, the summary entry among them, or KeePass busy
        /// with an operation of its own, counted from the last time another write held the writer,
        /// and told once it has passed. **Told, though, only once KeePass is no longer part way
        /// through something**, <see cref="NotKept"/>: the answer is given up when the bound
        /// passes, as the rulings have it, and the message about it waits.
        /// </remarks>
        public static readonly TimeSpan KeepTrying = TimeSpan.FromSeconds(3);

        /// <summary>The interval between two tries at keeping a choice.</summary>
        public static readonly TimeSpan KeepEvery = TimeSpan.FromMilliseconds(250);

        private readonly IDatabaseEvents _events;
        private readonly OpenDatabaseTargets _targets;
        private readonly DatabaseWriter _writer;
        private readonly Control _owner;
        private readonly Func<string> _auditPath;
        private readonly IOperatorPrompt _prompt;
        private readonly GateIncidents _incidents;
        private readonly IGateLog _log;

        /// <summary>
        /// The databases whose store's question was dismissed, each asked again at the next open,
        /// unlock or save of that database.
        /// </summary>
        private readonly HashSet<PwDatabase> _dismissed = new HashSet<PwDatabase>();

        private readonly HashSet<Timer> _shortly = new HashSet<Timer>();

        private Timer _later;

        /// <summary>
        /// The question standing, and the work on its answer still waiting for a timer, counted:
        /// nothing else is asked until both are over.
        /// </summary>
        private int _asking;

        /// <summary>The reason the last round waited for, logged once for as long as it lasts.</summary>
        private string _waitsFor;

        private bool _started;
        private bool _disposed;

        /// <summary>The database a question is standing for, or null when none is.</summary>
        private PwDatabase _standing;

        /// <summary>The dialog standing, when the question is the real one rather than a test's.</summary>
        private Form _showing;

        /// <summary>Whether the question standing was closed by a lock or a close.</summary>
        private bool _withdrawn;

        public AuthorityChooser(
            IDatabaseEvents events,
            OpenDatabaseTargets targets,
            DatabaseWriter writer,
            Control owner,
            Func<string> auditPath,
            IOperatorPrompt prompt,
            GateIncidents incidents,
            IGateLog log)
        {
            if (events == null)
            {
                throw new ArgumentNullException(nameof(events));
            }

            if (targets == null)
            {
                throw new ArgumentNullException(nameof(targets));
            }

            if (writer == null)
            {
                throw new ArgumentNullException(nameof(writer));
            }

            if (owner == null)
            {
                throw new ArgumentNullException(nameof(owner));
            }

            _events = events;
            _targets = targets;
            _writer = writer;
            _owner = owner;
            _auditPath = auditPath;
            _prompt = prompt ?? new MessageBoxPrompt();
            _log = log ?? NullGateLog.Instance;
            AskToKeepAuthority = ShowChooser;
            AskToKeepStore = ShowStoreChooser;
            After = Shortly;
            var running = System.Diagnostics.Stopwatch.StartNew();
            Elapsed = () => running.Elapsed;
            _incidents = incidents ?? new GateIncidents(_log);
        }

        /// <summary>Watches for a database opened, unlocked or saved, once however often it is asked.</summary>
        /// <remarks>
        /// Subscribing adds a handler to an event of the plugin's own, which throws nothing, so
        /// nothing here is caught and nothing is answered.
        /// </remarks>
        public void Start()
        {
            if (_started)
            {
                return;
            }

            _events.Opened += OnChanged;
            _events.Saved += OnChanged;
            _started = true;
        }

        public void Dispose()
        {
            _disposed = true;

            if (_started)
            {
                _started = false;
                _events.Opened -= OnChanged;
                _events.Saved -= OnChanged;
            }

            if (_later != null)
            {
                _later.Dispose();
                _later = null;
            }

            // And every retry still waiting, which would otherwise tick the next time KeePass
            // pumps, try to keep an authority for a plugin KeePass has let go, and tell the
            // operator it was not kept.
            foreach (var timer in _shortly)
            {
                timer.Dispose();
            }

            _shortly.Clear();
        }

        /// <summary>
        /// Asks about every open database that holds several authorities and has not been asked
        /// about yet. On the user interface thread, and posted there rather than called from an
        /// event, which is what the remark above is about.
        /// </summary>
        public void AskAll()
        {
            var busy = Busy();
            if (busy != null)
            {
                // Asked again shortly rather than now. An answer given while KeePass is part way
                // through something would be refused for exactly that, and a question over an
                // approval dialog would hold the dialog's answer and its countdown.
                if (!string.Equals(busy, _waitsFor, StringComparison.Ordinal))
                {
                    _log.Info("the authority chooser waits, because " + busy);
                }

                _waitsFor = busy;
                Later();
                return;
            }

            _waitsFor = null;

            // Nothing is asked on top of a question standing, of an answer still being tried or of
            // a message about either, whichever database each is about.
            var unasked = _targets.Unasked();
            var next = 0;
            try
            {
                while (next < unasked.Count && _asking == 0)
                {
                    var database = unasked[next++];
                    if (_dismissed.Contains(database))
                    {
                        // A store's question the operator dismissed: its mark back, and asked again
                        // at the next open, unlock or save, which clears this.
                        _targets.AskAgain(new[] { database });
                        continue;
                    }

                    Ask(database);
                }
            }
            finally
            {
                // The databases not reached were marked with the others, so they get the mark back
                // and are asked a moment from now: an earlier question has yet to end, or a defect
                // ended the round. Nothing catches the defect here: it reaches `Unattended`, which counts
                // it, and the database it was about waits for its state to change, as a Cancel does.
                if (next < unasked.Count)
                {
                    _targets.AskAgain(unasked.Skip(next));
                    Later();
                }
            }
        }

        /// <summary>
        /// The reason nothing is put in front of the operator now, or null: the writer's own question
        /// about KeePass, the progress window among its answers, so that a question is held back for
        /// the reason its answer would be refused for, and an approval dialog.
        /// </summary>
        private string Busy()
        {
            return ((IWriterState)_writer).Interrupting() ?? Approving?.Invoke();
        }

        /// <summary>
        /// Whether a pairing or a renewal is in front of the operator, as a reason to wait, or null.
        /// Settable since the prompt is no part of what a test of the chooser is about.
        /// </summary>
        internal Func<string> Approving { get; set; }

        /// <summary>
        /// Asks about one database, and writes the answer through the writer.
        /// </summary>
        /// <returns>The outcome, or null when nothing was chosen or nothing was asked.</returns>
        public AuthorityChange Ask(PwDatabase database)
        {
            if (database == null || !database.IsOpen || _asking > 0)
            {
                return null;
            }

            _asking++;
            try
            {
                IReadOnlyList<string> offered;
                bool store;
                var chosen = Choose(database, out offered, out store);
                if (chosen == null)
                {
                    return null;
                }

                var kept = Kept(database, chosen, offered, store);
                if (store && kept.Succeeded)
                {
                    AuthoritiesNext(database);
                }

                if (kept.IsOvertaken)
                {
                    PutAgain(database, chosen, store);
                }
                else if (!kept.Succeeded)
                {
                    // Tried again rather than told at once: the writer refuses while another write
                    // holds it or KeePass is busy, and neither is something the operator should
                    // have to choose again for. The question counts as standing until then, so that
                    // nothing is asked in the meantime.
                    _log.Info(Because(store, "the " + Subject(store) + " the operator chose could not be kept yet, so it is tried again", kept));
                    TryAgain(database, chosen, offered, store, kept, Elapsed());
                }

                return kept;
            }
            finally
            {
                _asking--;
            }
        }

        /// <summary>More work on an answer a moment from now, the question standing until it ran.</summary>
        private void AfterAWhile(Action work)
        {
            _asking++;
            After(KeepEvery, () =>
            {
                try
                {
                    work();
                }
                finally
                {
                    _asking--;
                }
            });
        }

        /// <summary>
        /// Runs some work on KeePass's thread once a delay has passed. Settable so that a test can
        /// run it where it stands rather than wait for a timer nobody pumps.
        /// </summary>
        internal Action<TimeSpan, Action> After { get; set; }

        /// <summary>
        /// The time since a fixed moment, which <see cref="KeepTrying"/> is counted on. Settable so
        /// that a test can move it as far as its own <see cref="After"/> waits, rather than wait.
        /// </summary>
        internal Func<TimeSpan> Elapsed { get; set; }

        /// <summary>
        /// Tries once more to keep the authority the operator chose, until it is kept, its
        /// database closes, or a refusal that does not end by itself has outlasted
        /// <see cref="KeepTrying"/>, and then tells the operator. A try refused because the
        /// authorities changed meanwhile ends the trying as well, and has the question put again.
        /// </summary>
        /// <param name="since">
        /// The moment on <see cref="Elapsed"/> that the bound counts from.
        /// </param>
        private void TryAgain(
            PwDatabase database,
            string chosen,
            IReadOnlyList<string> offered,
            bool store,
            AuthorityChange last,
            TimeSpan since)
        {
            if (last.IsBehindAnotherWrite)
            {
                // Waited out, and the bound counts from the moment the writer is free.
                since = Elapsed();
            }

            if (!database.IsOpen || Elapsed() - since >= KeepTrying)
            {
                NotKept(database, last, store, false);
                return;
            }

            AfterAWhile(() =>
            {
                var kept = database.IsOpen ? Kept(database, chosen, offered, store) : last;
                if (kept.Succeeded)
                {
                    _log.Info("the " + Subject(store) + " the operator chose was kept once the writer was free");
                    if (store)
                    {
                        AuthoritiesNext(database);
                    }

                    return;
                }

                if (kept.IsOvertaken)
                {
                    PutAgain(database, chosen, store);
                    return;
                }

                TryAgain(database, chosen, offered, store, kept, since);
            });
        }

        /// <summary>
        /// After a store kept, the database's mark given back and a round a moment from now, so that
        /// the store kept is asked about in its turn where it holds several authorities, without
        /// waiting for the next open, unlock or save, `STORE.md` §649.
        /// </summary>
        private void AuthoritiesNext(PwDatabase database)
        {
            _targets.AskAgain(new[] { database });
            Later();
        }

        /// <summary>The answer written through the writer: a store kept, or an authority kept.</summary>
        private AuthorityChange Kept(PwDatabase database, string chosen, IReadOnlyList<string> offered, bool store)
        {
            return store ? _writer.KeepStore(database, chosen, offered) : _writer.Keep(database, chosen, offered);
        }

        /// <summary>The subject of a question, as the log names it.</summary>
        private static string Subject(bool store)
        {
            return store ? "store" : "authority";
        }

        /// <summary>
        /// A line of the log about an answer not kept, and the writer's words: a store's refusal
        /// is a sentence naming the store, `AuthorityService.KeepStore`, which follows the line
        /// whole, and an authority's follows it as the reason.
        /// </summary>
        private static string Because(bool store, string line, AuthorityChange kept)
        {
            return line + (store ? ". " : ": ") + kept.Message;
        }

        /// <summary>
        /// Lets go of an answer the writer refused because the database no longer holds the
        /// authorities the question listed, and has the database asked about again.
        /// </summary>
        /// <remarks>
        /// Not tried again, since the same answer is refused for as long as the database holds
        /// what it holds now, and for a database still holding several nothing is told: the
        /// question that follows lists what changed.
        ///
        /// **A database decided meanwhile is not asked about, and the operator is told what it
        /// serves.** That is another copy's answer arriving in a synchronize while the question
        /// stood. Tried again like any refusal, the answer here was refused every time, each try
        /// logged as an error, and then reported with the sentence that nothing is served, over
        /// a database serving the authority the other copy kept and with nothing left on the tab
        /// to choose. Nothing is told where the authority served is the authority chosen, since
        /// the database is then as the operator asked for it.
        /// </remarks>
        private void PutAgain(PwDatabase database, string chosen, bool store)
        {
            if (store)
            {
                PutStoreAgain(database, chosen);
                return;
            }

            string served;
            using (var reading = new AuthorityService(new KdbxStore(database, GateVersion.Current, _log), _log).Read())
            {
                if (reading.Presence == AuthorityPresence.Undecided)
                {
                    _log.Info("the authorities changed under the question of which to keep, so the answer " +
                              "was not written and the question is put again");
                    _targets.AskAgain(new[] { database });
                    Later();
                    return;
                }

                served = reading.IsPresent ? reading.Material.AuthorityDigest : null;
            }

            if (string.Equals(served, chosen, StringComparison.Ordinal))
            {
                _log.Info("the database came to serve the authority the operator chose while the question " +
                          "stood, so there was nothing left to write");
                return;
            }

            _log.Warn("the authority the operator chose was not kept, because the database was decided " +
                      "while the question stood: " +
                      (served == null ? "it serves nothing" : "it serves authority " + AuthorityShown.Of(served)));
            _prompt.Tell(
                GateName.Full,
                "The authority was not kept: a synchronize changed which authorities this database holds " +
                "while the question was open." + Environment.NewLine + Environment.NewLine +
                (served == null
                    ? "Nothing is served for this database. "
                    : "The database now serves authority " + AuthorityShown.Of(served) + ". ") +
                "The " + GateName.OnATab + " tab of the database settings shows what it holds.");
        }

        /// <summary>
        /// Lets go of an answer about stores the writer refused because the database holds other
        /// keys than the question listed, or is whole by then: asked again where it is still split,
        /// and otherwise the operator is told what the database serves, as for an authority.
        /// </summary>
        /// <remarks>
        /// Nothing is told where the store that stands is the store chosen, since the database is
        /// then as the operator asked for it.
        /// </remarks>
        private void PutStoreAgain(PwDatabase database, string chosen)
        {
            string served;
            using (var reading = new KdbxStore(database, GateVersion.Current, _log).Read())
            {
                if (reading.State == StoreState.Split)
                {
                    _log.Info("the store keys changed under the question of which store to keep, so the answer " +
                              "was not written and the question is put again");
                    _targets.AskAgain(new[] { database });
                    Later();
                    return;
                }

                if (reading.Standing.Count == 1 && reading.Standing[0] == chosen)
                {
                    _log.Info("the database came to hold the store the operator chose alone while the question " +
                              "stood, so there was nothing left to write");
                    AuthoritiesNext(database);
                    return;
                }

                served = StoreAuthorities.Served(reading);
            }

            _log.Warn("the store the operator chose was not kept, because the database was decided while the " +
                      "question stood: " + (served == null ? "it serves nothing" : "it serves authority " + AuthorityShown.Of(served)));
            _prompt.Tell(
                GateName.Full,
                "The store was not kept: a synchronize changed which stores this database holds while the " +
                "question was open." + Environment.NewLine + Environment.NewLine +
                (served == null
                    ? "Nothing is served for this database. "
                    : "The database serves authority " + AuthorityShown.Of(served) + ". ") +
                "The " + GateName.OnATab + " tab of the database settings shows what the database holds.");
        }

        /// <summary>
        /// Tells the operator their choice was not kept, and lets the database be asked about again.
        /// </summary>
        /// <remarks>
        /// **Told once KeePass is no longer part way through something, and not from the tick
        /// that gave the answer up.** A retry's tick is delivered wherever KeePass's thread is
        /// pumping, the middle of a save or a synchronize included, and a message box raised there
        /// is a modal loop inside that operation: measured, a save stood still under the box for
        /// as long as it was left, and the file was written the moment it was closed. So the
        /// message waits, asking the writer's own question about KeePass every
        /// <see cref="KeepEvery"/>. Nothing is tried again meanwhile: the answer was given up when
        /// <see cref="KeepTrying"/> passed, and the question counts as standing until the operator
        /// has been told, so that no other question comes up over the message.
        /// </remarks>
        /// <param name="waiting">
        /// Whether this is a later look at a message already held back.
        /// </param>
        private void NotKept(PwDatabase database, AuthorityChange kept, bool store, bool waiting)
        {
            if (database.IsOpen && Busy() != null)
            {
                if (!waiting)
                {
                    _log.Info(Because(
                        store,
                        "the " + Subject(store) + " the operator chose could not be kept, which the operator is " +
                        "told once KeePass is out of the middle of something",
                        kept));
                }

                AfterAWhile(() => NotKept(database, kept, store, true));
                return;
            }

            if (!database.IsOpen)
            {
                // Locked or closed while the choice was being tried again. A box sending the
                // operator to the tab would be about a question the unlock puts again by itself.
                _log.Info("the database closed before the " + Subject(store) + " the operator chose could be kept, " +
                          "so it is asked about again when it is open");
                return;
            }

            _log.Warn(Because(store, "the " + Subject(store) + " the operator chose could not be kept", kept));
            if (store)
            {
                // No page of the KPG tab asks which store to keep, so the question is put again
                // at the next open, unlock or save. The writer's refusal names the store.
                Dismissed(database);
                _prompt.Tell(
                    GateName.Full,
                    kept.Message + Environment.NewLine + Environment.NewLine +
                    "Nothing is served for this database until a store is kept. KeePass asks again at the next " +
                    "open, unlock or save of the database.");
                return;
            }

            _prompt.Tell(
                GateName.Full,
                "The authority was not kept: " + kept.Message + Environment.NewLine +
                Environment.NewLine + "Nothing is served for this database until an authority is kept. " +
                "Choose again from the " + GateName.OnATab + " tab of the database settings.");
        }

        /// <summary>A one-shot timer on KeePass's thread, whose tick goes through `Unattended`.</summary>
        /// <remarks>
        /// Kept until it ticks so that `Dispose` can stop it, and the work it posts asks again
        /// whether this has been disposed, since a tick can post just before `Dispose` and run just
        /// after it.
        /// </remarks>
        private void Shortly(TimeSpan delay, Action work)
        {
            if (_disposed)
            {
                return;
            }

            var timer = new Timer { Interval = Math.Max(1, (int)delay.TotalMilliseconds) };
            _shortly.Add(timer);
            timer.Tick += delegate
            {
                _shortly.Remove(timer);
                timer.Dispose();
                try
                {
                    Unattended.Post(
                        _owner,
                        delegate
                        {
                            if (!_disposed)
                            {
                                work();
                            }
                        },
                        error => _incidents.Record("an answer could not be kept", error));
                }
                catch (Exception error) when (Expected.OfUserInterface(error))
                {
                    _log.Error("an answer of the operator's could not be tried again", error);
                }
            };
            timer.Start();
        }

        /// <summary>The digest the operator kept, or null.</summary>
        /// <remarks>
        /// Null as well when nobody was asked, because the database was decided since it was
        /// noticed, so the line about the operator keeping nothing is written here, where the two
        /// are told apart: written for both, it reported a database being served as one still
        /// not served, by an operator who had never been asked.
        /// </remarks>
        /// <param name="offered">
        /// The digest of every authority the question listed, which the answer is about, or null
        /// when nobody was asked.
        /// </param>
        /// <param name="store">Whether the question was which store to keep, rather than which authority.</param>
        private string Choose(PwDatabase database, out IReadOnlyList<string> offered, out bool store)
        {
            offered = null;
            store = false;
            var authorities = new KdbxStore(database, GateVersion.Current, _log);

            // Asked once the readings are let go, which overwrites the keys they hold.
            AuthorityChoice choice = null;
            StoreChoice stores = null;
            StoreReading stored;
            using (var reading = new AuthorityService(authorities, _log).Read(out stored))
            using (stored)
            {
                // A split store first, `STORE.md` §649: a question about keys, whatever number of
                // authorities answer its word.
                if (stored != null && stored.State == StoreState.Split && stored.Judged)
                {
                    store = true;
                    stores = StoreChoice.From(stored, authorities.Line, LastSeen, _log);
                }

                // Asked only of a store that is whole: several store keys are a store to keep, and
                // a store that holds the gate back takes no answer, `STORE.md` §614. Decided since
                // it was noticed is no question either, by the tab or by another save.
                else if (stored != null && stored.IsWhole && reading.Presence == AuthorityPresence.Undecided)
                {
                    choice = AuthorityChoice.From(reading, candidate => StoreAdmissions.Listing(stored, candidate), LastSeen, _log);
                }
            }

            if (store)
            {
                return ChooseStore(database, stores, out offered);
            }

            if (choice == null)
            {
                return null;
            }

            offered = choice.Offered;
            var chosen = Answered(database, false, name => AskToKeepAuthority(choice, name));
            if (chosen == null && !_withdrawn)
            {
                _log.Info("the operator kept no authority, so the database is still not served");
            }

            return chosen;
        }

        /// <summary>
        /// The answer to a question put about this database, or null where the operator gave none
        /// or a lock or a close took the question away.
        /// </summary>
        /// <remarks>
        /// **A question taken away gives the database's mark back**, since the lock that took it
        /// need not have locked this database: KeePass leaves a database open whose save question
        /// was canceled or whose save failed, and nothing else would ask about it again.
        /// </remarks>
        private string Answered(PwDatabase database, bool store, Func<string, string> ask)
        {
            string chosen;
            _standing = database;
            _withdrawn = false;
            try
            {
                chosen = ask(new OpenDatabase(database).Name);
            }
            finally
            {
                _standing = null;
            }

            if (!_withdrawn)
            {
                return chosen;
            }

            _targets.AskAgain(new[] { database });
            _log.Info("the question of which " + Subject(store) + " to keep was closed by a lock or a close, " +
                      "so it is asked again at the next open, unlock or save");
            return null;
        }

        /// <summary>
        /// The name of the store key the operator kept, or null: the question over a split store,
        /// each key that stands listed with what lets its store be recognized, `StoreChoice`.
        /// </summary>
        private string ChooseStore(PwDatabase database, StoreChoice choice, out IReadOnlyList<string> offered)
        {
            offered = choice.Listed;
            _log.Info("the store chooser asks which of " + choice.Options.Count.ToString(System.Globalization.CultureInfo.InvariantCulture) + " stores to keep");

            var chosen = Answered(database, true, name => AskToKeepStore(choice, name));
            if (chosen == null && !_withdrawn)
            {
                Dismissed(database);
                _log.Info("the operator kept no store, so the database is still not served; it is asked again " +
                          "at the next open, unlock or save");
            }

            return chosen;
        }

        /// <summary>
        /// A store's question left unanswered: the database's mark given back, so that every round
        /// hands it out again, and passed over until the next open, unlock or save clears it.
        /// </summary>
        /// <remarks>
        /// **The mark is given back here, not only held back by a round**: the round that asked
        /// marked the database, and the same keys found again keep the mark, so without this no
        /// later round handed the database out and a save asked nothing.
        /// </remarks>
        private void Dismissed(PwDatabase database)
        {
            _dismissed.Add(database);
            _targets.AskAgain(new[] { database });
        }

        /// <summary>
        /// KeePass locked: the question standing closes unanswered, and an answer it gave as the
        /// lock landed is not written.
        /// </summary>
        void IApprovalScreen.Locked()
        {
            Withdraw();
        }

        /// <summary>
        /// A database was closed: the question standing for it closes unanswered, as at a lock.
        /// </summary>
        void IApprovalScreen.Closed(IReadOnlyCollection<string> databaseIds)
        {
            if (_standing != null && !_standing.IsOpen)
            {
                Withdraw();
            }
        }

        private void Withdraw()
        {
            if (_standing == null)
            {
                return;
            }

            _withdrawn = true;
            if (_showing != null)
            {
                _showing.Close();
            }
        }

        /// <summary>
        /// Shows the dialog and answers with the digest kept, or null. Settable so that a test can
        /// answer for the operator rather than put up a modal window nobody is there to close.
        /// </summary>
        internal Func<AuthorityChoice, string, string> AskToKeepAuthority { get; set; }

        /// <summary>
        /// Shows the dialog over a split store and answers with the name of the store key kept,
        /// or null. Settable for the reason <see cref="AskToKeepAuthority"/> is.
        /// </summary>
        internal Func<StoreChoice, string, string> AskToKeepStore { get; set; }

        private string ShowStoreChooser(StoreChoice choice, string databaseName)
        {
            using (var form = new StoreChooserForm(choice, databaseName))
            {
                _showing = form;
                try
                {
                    WindowEnabling.ShowDialog(form, _owner, _owner);
                }
                finally
                {
                    _showing = null;
                }

                return form.Chosen;
            }
        }

        private string ShowChooser(AuthorityChoice choice, string databaseName)
        {
            using (var form = new AuthorityChooserForm(choice, databaseName))
            {
                _showing = form;
                try
                {
                    // Held disabled under the question, since a synchronize KeePass's periodic
                    // trigger runs inside it ends by enabling the window: `WindowEnabling`.
                    WindowEnabling.ShowDialog(form, _owner, _owner);
                }
                finally
                {
                    _showing = null;
                }

                return form.Chosen;
            }
        }

        private IDictionary<string, DateTimeOffset> LastSeen(ICollection<string> clients)
        {
            return JsonLinesAudit.LastSeen(_auditPath == null ? null : _auditPath(), clients);
        }

        /// <summary>Asks again once, a moment from now.</summary>
        private void Later()
        {
            if (_later != null)
            {
                return;
            }

            _later = new Timer { Interval = (int)Retry.TotalMilliseconds };
            _later.Tick += delegate
            {
                var timer = _later;
                _later = null;
                timer.Dispose();

                // Posted rather than run, so that the one catch that has to cover everything is
                // the one `Unattended` already carries, rather than a second copy in a tick.
                OnChanged(this, EventArgs.Empty);
            };
            _later.Start();
        }

        private void OnChanged(object sender, EventArgs e)
        {
            // An open, an unlock or a save asks the store's question of that database again, if it
            // was dismissed; a round this class starts itself carries no database and asks none.
            // The database is found by itself rather than by its file, since every database never
            // saved names the same empty path. A database closed or locked since it was dismissed
            // is let go here as well.
            var announced = e as GateDatabaseEventArgs;
            if (announced != null)
            {
                _dismissed.RemoveWhere(database => !database.IsOpen || ReferenceEquals(database, announced.Database));
            }

            try
            {
                Unattended.Post(_owner, AskAll, error => _incidents.Record("the authority chooser could not ask", error));
            }
            catch (Exception error) when (Expected.OfUserInterface(error))
            {
                _log.Error("the authority chooser could not be posted", error);
            }
        }
    }
}
