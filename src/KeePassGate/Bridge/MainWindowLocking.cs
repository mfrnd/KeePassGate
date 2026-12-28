using System;
using System.Linq;
using System.Reflection;
using KeePass.App.Configuration;
using KeePass.Forms;
using KeePass.UI;
using KeePass.Util;

namespace KeePassGate.Bridge
{
    /// <summary>
    /// KeePass's own answers about locking its workspace, from its main window and its
    /// configuration.
    /// </summary>
    /// <remarks>
    /// **`MainForm.OnSessionLock` decides which setting answers for which reason**, read off
    /// KeePass 2.61.1: a change of remote control asks `LockOnRemoteControlChange`; a Windows lock,
    /// a session ending and a user switch ask `LockOnSessionSwitch`; a suspend asks
    /// `LockOnSuspend`. `KeePassContractTests` pins that it still reads those three and still locks
    /// through `LockAllDocuments`, which still refuses while interaction is blocked.
    ///
    /// **The deadlines are private fields of the main window**, read by name as `GroupDialogs`
    /// reads the fields of KeePass's dialogs: after KeePass inactivity, and after global user
    /// inactivity. `MainForm.OnTimerMainTick` compares both once a second and moves both, so the
    /// plugin compares the same two values and keeps no clock of its own. A KeePass without both
    /// fields is a KeePass the plugin does not write in, `GroupDialogs.Start`, and the deadline it
    /// still has is compared.
    /// </remarks>
    public sealed class MainWindowLocking : IWorkspaceLocking
    {
        private readonly MainForm _mainWindow;
        private readonly FieldInfo[] _deadlines;

        public MainWindowLocking(MainForm mainWindow)
        {
            if (mainWindow == null)
            {
                throw new ArgumentNullException(nameof(mainWindow));
            }

            _mainWindow = mainWindow;
            _deadlines = KeePassContract.MainFormLockDeadlineFields.Select(Deadline).Where(field => field != null).ToArray();
        }

        /// <summary>The field of the main window's that holds this deadline, or null.</summary>
        internal static FieldInfo Deadline(string name)
        {
            var field = typeof(MainForm).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
            return field != null && field.FieldType == typeof(DateTime) ? field : null;
        }

        public bool Asks(SessionLockReason reason)
        {
            return Asks(KeePass.Program.Config.Security.WorkspaceLocking, reason);
        }

        /// <summary>Whether these settings ask KeePass to lock for this reason.</summary>
        internal static bool Asks(AceWorkspaceLocking locking, SessionLockReason reason)
        {
            if (locking == null)
            {
                return false;
            }

            switch (reason)
            {
                case SessionLockReason.RemoteControlChange:
                    return locking.LockOnRemoteControlChange;
                case SessionLockReason.Lock:
                case SessionLockReason.Ending:
                case SessionLockReason.UserSwitch:
                    return locking.LockOnSessionSwitch;
                case SessionLockReason.Suspend:
                    return locking.LockOnSuspend;
                default:
                    return false;
            }
        }

        public bool Blocked
        {
            get { return _mainWindow.UIIsInteractionBlocked(); }
        }

        public bool TimeUp
        {
            get
            {
                var now = DateTime.UtcNow;
                return _deadlines.Any(field => now >= (DateTime)field.GetValue(_mainWindow))
                    && GlobalWindowManager.CanCloseAllWindows;
            }
        }

        public bool AnyOpen
        {
            get { return _mainWindow.IsAtLeastOneFileOpen(); }
        }

        public void LockAll()
        {
            _mainWindow.LockAllDocuments();
        }
    }
}
