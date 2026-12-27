using System;
using System.Collections.Generic;
using System.Diagnostics;
using KeePass.App.Configuration;
using KeePass.Util;
using KeePassGate.Bridge;
using KeePassGate.Diagnostics;
using NUnit.Framework;

namespace KeePassGate.Host.Tests
{
    /// <summary>
    /// A lock KeePass was asked for during this plugin's own save, which KeePass drops, made once
    /// the save is over.
    /// </summary>
    /// <remarks>
    /// Against a workspace this fixture answers for, because the lock itself is KeePass's and the
    /// end to end tier drives it whole: `LiveSessionLockTests`. In this tier because the reasons
    /// are KeePass's own type.
    /// </remarks>
    [TestFixture]
    public sealed class WorkspaceLockTests
    {
        private FakeWorkspace _workspace;
        private bool _saving;
        private WorkspaceLock _lock;

        [SetUp]
        public void SetUp()
        {
            _workspace = new FakeWorkspace();
            _saving = false;
            _lock = new WorkspaceLock(() => _saving, _workspace, null, NullGateLog.Instance);
        }

        [TearDown]
        public void TearDown()
        {
            _lock.Dispose();
        }

        [Test]
        public void A_lock_asked_for_during_the_plugins_save_is_made_once_the_save_is_over()
        {
            _saving = true;
            _lock.Asked(SessionLockReason.Lock);
            _lock.Try();
            _lock.Try();

            Assert.That(_lock.Owed, Is.True);
            Assert.That(_workspace.Locks, Is.Zero, "nothing is locked while the save is still running");

            _saving = false;
            _lock.Try();

            Assert.That(_workspace.Locks, Is.Zero, "the write whose save it was may still be waiting for its answer");

            _lock.Try();

            Assert.That(_workspace.Locks, Is.EqualTo(1));
            Assert.That(_lock.Owed, Is.False);
        }

        [Test]
        public void A_save_that_begins_between_two_tries_gives_its_answer_a_try_of_its_own()
        {
            Owe(SessionLockReason.Lock);
            _lock.Try();

            _saving = true;
            _lock.Try();
            _saving = false;
            _lock.Try();

            Assert.That(_workspace.Locks, Is.Zero);

            _lock.Try();

            Assert.That(_workspace.Locks, Is.EqualTo(1));
        }

        [Test, Apartment(System.Threading.ApartmentState.STA)]
        public void The_tries_come_by_themselves_with_no_request_arriving_or_ending()
        {
            Owe(SessionLockReason.Lock);

            var waited = Stopwatch.StartNew();
            while (_lock.Owed && waited.Elapsed < TimeSpan.FromSeconds(20))
            {
                System.Windows.Forms.Application.DoEvents();
                System.Threading.Thread.Sleep(10);
            }

            Assert.That(_workspace.Locks, Is.EqualTo(1));
            Assert.That(waited.Elapsed, Is.GreaterThan(TimeSpan.FromSeconds(1)), "the first try left the write's answer a second");
        }

        [Test]
        public void A_lock_asked_for_outside_the_plugins_save_is_left_to_KeePass()
        {
            // KeePass is not blocked by anything of this plugin's then, so it locks by itself.
            _lock.Asked(SessionLockReason.Lock);

            Assert.That(_lock.Owed, Is.False);
        }

        [Test]
        public void A_lock_the_operator_did_not_ask_KeePass_for_is_not_made()
        {
            _workspace.Asked.Remove(SessionLockReason.Suspend);
            Owe(SessionLockReason.Suspend);

            Assert.That(_lock.Owed, Is.False);
        }

        [Test]
        public void A_lock_owed_waits_while_KeePass_is_busy_again()
        {
            Owe(SessionLockReason.UserSwitch);

            _workspace.Blocked = true;
            _lock.Try();
            _lock.Try();

            Assert.That(_workspace.Locks, Is.Zero, "made now, KeePass would drop it again");
            Assert.That(_lock.Owed, Is.True);

            _workspace.Blocked = false;
            _lock.Try();
            _lock.Try();

            Assert.That(_workspace.Locks, Is.EqualTo(1));
        }

        [Test]
        public void A_lock_owed_is_let_go_where_KeePass_locked_in_the_meantime()
        {
            Owe(SessionLockReason.Lock);
            _workspace.AnyOpen = false;

            _lock.Try();
            _lock.Try();

            Assert.That(_workspace.Locks, Is.Zero);
            Assert.That(_lock.Owed, Is.False, "so an unlock later is not followed by a lock nobody asked for then");
        }

        [Test]
        public void A_lock_is_due_from_the_moment_it_is_asked_for_until_it_is_made()
        {
            Assert.That(_lock.Due(), Is.False);

            _workspace.Blocked = true;
            Owe(SessionLockReason.Lock);

            Assert.That(_lock.Due(), Is.True, "whatever KeePass is blocked by, the lock comes after it");

            _workspace.Blocked = false;
            _lock.Try();
            _lock.Try();

            Assert.That(_workspace.Locks, Is.EqualTo(1));
            Assert.That(_lock.Due(), Is.False, "KeePass decided, and a dialog it left open is served under");
        }

        [Test]
        public void A_lock_is_due_while_a_deadline_of_KeePass_has_passed_and_nothing_is_remembered()
        {
            _workspace.TimeUp = true;
            Assert.That(_lock.Due(), Is.True);

            _workspace.Blocked = true;
            Assert.That(_lock.Due(), Is.False, "KeePass locks at no deadline while it blocks its interaction");

            _workspace.Blocked = false;
            _workspace.TimeUp = false;
            Assert.That(_lock.Due(), Is.False, "somebody came back before KeePass compared its deadline");
        }

        [TestCase(SessionLockReason.Lock, "session switch")]
        [TestCase(SessionLockReason.Ending, "session switch")]
        [TestCase(SessionLockReason.UserSwitch, "session switch")]
        [TestCase(SessionLockReason.Suspend, "suspend")]
        [TestCase(SessionLockReason.RemoteControlChange, "remote control change")]
        public void Each_reason_asks_the_setting_KeePass_asks_for_it(SessionLockReason reason, string setting)
        {
            // Read off `MainForm.OnSessionLock` in KeePass 2.61.1, which `KeePassContractTests`
            // holds to the same three settings.
            var locking = new AceWorkspaceLocking();
            Assert.That(MainWindowLocking.Asks(locking, reason), Is.False, "every trigger is off by default");

            locking.LockOnSessionSwitch = setting == "session switch";
            locking.LockOnSuspend = setting == "suspend";
            locking.LockOnRemoteControlChange = setting == "remote control change";

            Assert.That(MainWindowLocking.Asks(locking, reason), Is.True);

            locking.LockOnSessionSwitch = setting != "session switch";
            locking.LockOnSuspend = setting != "suspend";
            locking.LockOnRemoteControlChange = setting != "remote control change";

            Assert.That(MainWindowLocking.Asks(locking, reason), Is.False, "and no other setting answers for it");
        }

        [Test]
        public void An_unknown_reason_asks_for_no_lock()
        {
            var locking = new AceWorkspaceLocking
            {
                LockOnSessionSwitch = true,
                LockOnSuspend = true,
                LockOnRemoteControlChange = true,
            };

            Assert.That(MainWindowLocking.Asks(locking, SessionLockReason.Unknown), Is.False);
        }

        /// <summary>A lock asked for during a save that is over by now.</summary>
        private void Owe(SessionLockReason reason)
        {
            _saving = true;
            _lock.Asked(reason);
            _saving = false;
        }

        private sealed class FakeWorkspace : IWorkspaceLocking
        {
            public HashSet<SessionLockReason> Asked { get; } = new HashSet<SessionLockReason>
            {
                SessionLockReason.Lock, SessionLockReason.Ending, SessionLockReason.UserSwitch,
                SessionLockReason.Suspend, SessionLockReason.RemoteControlChange,
            };

            public bool Blocked { get; set; }

            public bool TimeUp { get; set; }

            public bool AnyOpen { get; set; } = true;

            public int Locks { get; private set; }

            public bool Asks(SessionLockReason reason)
            {
                return Asked.Contains(reason);
            }

            public void LockAll()
            {
                Locks++;
            }
        }
    }
}
