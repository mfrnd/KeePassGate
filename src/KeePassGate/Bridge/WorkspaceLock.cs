using System;
using System.Threading;
using KeePass.Util;
using KeePassGate.Diagnostics;
using Timer = System.Windows.Forms.Timer;

namespace KeePassGate.Bridge
{
    /// <summary>
    /// Whether KeePass is about to lock its workspace, and the lock KeePass was asked for during
    /// this plugin's own save, which KeePass drops, made once the save is over.
    /// </summary>
    /// <remarks>
    /// **A lock comes about for two reasons**, and <see cref="Due"/> answers for both: a lock of
    /// this plugin's to make, below, or KeePass's own deadline having passed. KeePass compares its
    /// deadlines once a second and not inside a save, and it closes a database only when its
    /// thread is free, so a gate that served until the database closed could go on answering and
    /// saving past the deadline. A request is answered `locked` from the deadline on. Nothing
    /// is kept from one question to the next: a deadline KeePass moved, because somebody touched
    /// the mouse or a dialog opened, has requests served again at once.
    ///
    /// **KeePass locks on a Windows lock, a user switch, a suspend or a change of remote control
    /// only where the operator turned that on, and not while it blocks its own interaction**:
    /// `LockAllDocuments` then returns without locking and without noting that a lock was wanted.
    /// Every save blocks it, this plugin's among them, and this plugin saves whenever a client
    /// writes, so a lock asked for then was dropped for good while the gate went on serving the
    /// database. Windows has locked the screen already by then, since it waits for no program, so
    /// the lock made here afterwards is made behind it, or straight after a resume.
    ///
    /// **KeePass's own notifier, and KeePass's own lock.** The reason comes from a
    /// `SessionLockNotifier` of this plugin's, which turns Windows' events into reasons as
    /// KeePass's own notifier does; the setting asked is the setting `MainForm.OnSessionLock`
    /// reads for that reason; and the lock is `MainForm.LockAllDocuments`, so KeePass's own rules still decide: a
    /// dialog of KeePass's open still keeps the workspace unlocked, and exiting instead of locking
    /// still exits. KeePassXC does the same, retrying a lock asked for during a save until the save
    /// is over.
    ///
    /// **Tried once a second on KeePass's thread, as KeePass tries its own timed locks**, from the
    /// moment a lock is owed until it is made. No request has to arrive or end for it, and no
    /// connection waits for it.
    ///
    /// **At the second try that finds no save running.** A lock closes every connection the gate is
    /// holding, and the request whose save delayed it is still building its answer as the save
    /// ends, so a lock made at once could cut off the answer to a write that landed, and a client
    /// retrying a create it was never told about, without a create key, makes a second entry. The
    /// second try leaves that answer a second.
    ///
    /// **Only this plugin's saves, and only the session's events.** A lock KeePass drops during an
    /// operation of its own, which the operator started, is KeePass's behavior and stays so.
    /// `KeePass.exe --lock-all` and a minimize set to lock are dropped during this plugin's save as
    /// during any other, since neither reaches the notifier.
    /// </remarks>
    public sealed class WorkspaceLock : IDisposable
    {
        private readonly Func<bool> _saving;
        private readonly IWorkspaceLocking _workspace;
        private readonly GateIncidents _incidents;
        private readonly IGateLog _log;
        private readonly Timer _tries = new Timer { Interval = 1000 };

        /// <summary>The reason of the lock owed, as an integer, or -1 for none.</summary>
        private int _owed = None;

        /// <summary>Whether the try before found no save running.</summary>
        private bool _quiet;

        private SessionLockNotifier _notifier;

        private const int None = -1;

        /// <summary>Made on KeePass's thread, where the tries run.</summary>
        public WorkspaceLock(Func<bool> saving, IWorkspaceLocking workspace, GateIncidents incidents, IGateLog log)
        {
            if (saving == null)
            {
                throw new ArgumentNullException(nameof(saving));
            }

            if (workspace == null)
            {
                throw new ArgumentNullException(nameof(workspace));
            }

            _saving = saving;
            _workspace = workspace;
            _incidents = incidents;
            _log = log ?? NullGateLog.Instance;
            _tries.Tick += delegate { Guarded(Try); };
        }

        /// <summary>
        /// Whether KeePass is about to lock: every request is answered `locked` then, as it
        /// arrives and again at its turn. On KeePass's thread, or while that thread is held.
        /// </summary>
        /// <remarks>
        /// **Not on a deadline while KeePass blocks its own interaction**, as its own check does
        /// not lock then: a warning of a failed save can stand for an hour with a deadline long
        /// past, and nothing would lock.
        /// </remarks>
        public bool Due()
        {
            return Owed || (!_workspace.Blocked && _workspace.TimeUp);
        }

        /// <summary>Whether a lock KeePass dropped is still to be made.</summary>
        internal bool Owed
        {
            get { return Volatile.Read(ref _owed) != None; }
        }

        /// <summary>
        /// Listens for the events KeePass locks on. On KeePass's thread, which is where the
        /// notifier raises them.
        /// </summary>
        public void Start()
        {
            if (_notifier != null)
            {
                return;
            }

            var notifier = new SessionLockNotifier();
            notifier.Install(OnSessionLock);
            _notifier = notifier;
        }

        public void Dispose()
        {
            _tries.Dispose();

            var notifier = _notifier;
            _notifier = null;
            if (notifier != null)
            {
                notifier.Uninstall();
            }
        }

        /// <summary>
        /// Notes a lock KeePass was asked for, when it arrived during this plugin's own save and
        /// the operator asked KeePass to lock for it. On KeePass's thread.
        /// </summary>
        internal void Asked(SessionLockReason reason)
        {
            if (!_saving() || !_workspace.Asks(reason))
            {
                return;
            }

            Volatile.Write(ref _owed, (int)reason);
            _quiet = false;
            _tries.Start();
            _log.Info("KeePass was asked to lock for " + reason + " while the plugin was saving, which it does " +
                      "not do then, so the lock is made once the save is over");
        }

        /// <summary>
        /// Makes the lock owed where the try before this found no save running either and KeePass is
        /// not blocked, when it would drop the lock again. On KeePass's thread.
        /// </summary>
        internal void Try()
        {
            if (_saving() || _workspace.Blocked)
            {
                _quiet = false;
                return;
            }

            if (!_quiet)
            {
                // Counted afresh, since a tick that waited behind the save can be followed at once
                // by the next.
                _quiet = true;
                _tries.Stop();
                _tries.Start();
                return;
            }

            _tries.Stop();
            var reason = (SessionLockReason)Interlocked.Exchange(ref _owed, None);
            if (!_workspace.AnyOpen)
            {
                return;
            }

            _log.Info("locking, for " + reason + ", which KeePass was asked for while the plugin was saving");
            _workspace.LockAll();
        }

        private void OnSessionLock(object sender, SessionLockEventArgs e)
        {
            if (e != null)
            {
                Guarded(() => Asked(e.Reason));
            }
        }

        private void Guarded(Action step)
        {
            try
            {
                step();
            }
            // codeql[cs/catch-of-all-exceptions] a handler of KeePass's own events and of a timer on its thread, a kind of catch-all DESIGN.md §141 lists
            catch (Exception error)
            {
                // A kind of catch-all `DESIGN.md` §141 lists: both run on KeePass's thread with
                // nothing around them, from inside whatever is pumping there, which is this
                // plugin's own save when it matters. An escape would reach WinForms' own error
                // dialog in the middle of that save.
                if (_incidents != null)
                {
                    _incidents.Record("a lock KeePass was asked for could not be made", error);
                }
            }
        }
    }
}
