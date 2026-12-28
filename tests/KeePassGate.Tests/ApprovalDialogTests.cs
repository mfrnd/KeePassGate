using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using KeePassGate.Authority;
using KeePassGate.Pairing;
using KeePassGate.Testing;
using KeePassGate.Tests.Fakes;
using KeePassGate.Ui;
using NUnit.Framework;

namespace KeePassGate.Tests
{
    /// <summary>
    /// The pairing and renewal dialogs against keystrokes nobody meant for them: shown without
    /// taking the focus, and refusing every key path but a click or Space on Approve.
    /// </summary>
    /// <remarks>
    /// Every key is posted through a real message loop, because which control the loop decides a
    /// key belongs to is the question, and a key handed straight to a handler skips it. Both
    /// dialogs, case by case, because they share <see cref="ApprovalDialog"/> and the hazard.
    /// </remarks>
    [TestFixture("pairing")]
    [TestFixture("renewal")]
    [Apartment(ApartmentState.STA)]
    [NonParallelizable]
    [Desktop]
    public sealed class ApprovalDialogTests
    {
        private static readonly TimeSpan Timeout = TimeSpan.FromMinutes(2);

        private const int WmKeyDown = 0x0100;
        private const int WmKeyUp = 0x0101;
        private const int WmChar = 0x0102;
        private const int WmSysKeyDown = 0x0104;
        private const int WmSysChar = 0x0106;

        /// <summary>The bit of a key message that Alt was down with it.</summary>
        private const int AltContext = 1 << 29;

        private const int ExStyle = -20;
        private const int TopmostStyle = 0x00000008;

        private readonly string _kind;

        public ApprovalDialogTests(string kind)
        {
            _kind = kind;
        }

        [Test]
        public void It_comes_up_on_top_without_taking_the_focus_and_flashes_the_window_that_had_it()
        {
            // The operator may be typing into KeePass when a client raises this, and the dialog
            // that took the focus took the next keystroke too. Shown modally, as the prompt shows
            // it, over a window holding the focus in a text box.
            using (var owner = OffScreenForm.New())
            using (var dialog = New())
            {
                var box = new TextBox { Name = "KpgTestTyping" };
                owner.Controls.Add(box);
                owner.Show();
                OffScreenForm.Pump();
                TestNativeMethods.SetActiveWindow(owner.Handle);
                box.Focus();
                OffScreenForm.Pump();

                // An assertion rather than an assumption, as `RenewalApprovalFormTests` gives
                // the reason for: this is the one test of a dialog never taking the focus, and an
                // assumption that never holds leaves it measuring nothing without a word.
                Assert.That(TestNativeMethods.GetActiveWindow(), Is.EqualTo(owner.Handle),
                    "the owner did not become active, so nothing below is measured");

                Place(dialog);

                IntPtr active = IntPtr.Zero;
                bool dialogHasFocus = true;
                bool boxHasFocus = false;
                int style = 0;
                using (var timer = new System.Windows.Forms.Timer { Interval = 200 })
                {
                    timer.Tick += delegate
                    {
                        timer.Stop();
                        active = TestNativeMethods.GetActiveWindow();
                        dialogHasFocus = dialog.ContainsFocus;
                        boxHasFocus = TestNativeMethods.GetFocus() == box.Handle;
                        style = TestNativeMethods.GetWindowLong(dialog.Handle, ExStyle);
                        dialog.Close();
                    };

                    timer.Start();
                    dialog.ShowDialog();
                }

                Assert.That(active, Is.EqualTo(owner.Handle), "the window that was active stays active");
                Assert.That(dialogHasFocus, Is.False, "the dialog took no focus");
                Assert.That(boxHasFocus, Is.True, "the text box kept it");
                Assert.That(style & TopmostStyle, Is.EqualTo(TopmostStyle), "and the dialog is on top all the same");
                Assert.That(dialog.TopMost, Is.False, "by its style, since the property focuses on showing");
                Assert.That(dialog.Flashed, Is.EqualTo(owner.Handle), "the taskbar entry flashed is its owner's");
            }
        }

        [Test]
        public void The_focus_starts_somewhere_other_than_Approve()
        {
            using (var dialog = Shown())
            {
                Assert.That(Approve(dialog).Focused, Is.False);
            }
        }

        [Test]
        public void Refuse_comes_before_Approve_in_the_tab_order()
        {
            using (var dialog = New())
            {
                var refuse = ControlTree.FindByName<Button>(dialog, GateTab.RefuseButtonName);
                var approve = Approve(dialog);

                Assert.That(refuse.Parent, Is.SameAs(approve.Parent));
                Assert.That(refuse.TabIndex, Is.LessThan(approve.TabIndex));
            }
        }

        [TestCase(Keys.Enter)]
        [TestCase(Keys.Escape)]
        public void A_key_on_a_focused_Approve_refuses(Keys key)
        {
            // A focused button becomes the form's default button, so Enter on Approve used to
            // approve whatever AcceptButton was set to.
            using (var dialog = Shown())
            {
                var approve = Focus(Approve(dialog));

                Press(approve, key);

                Assert.That(Decision(dialog), Is.EqualTo(PairingDecision.Refused));
            }
        }

        [TestCase(Keys.Enter)]
        [TestCase(Keys.Escape)]
        public void A_key_on_the_profile_list_refuses(Keys key)
        {
            using (var dialog = Shown())
            {
                var list = Focus(Profiles(dialog));

                Press(list, key);

                Assert.That(Decision(dialog), Is.EqualTo(PairingDecision.Refused));
            }
        }

        [TestCase(WmChar, "a bare letter")]
        [TestCase(WmSysChar, "Alt and the letter")]
        public void The_letter_of_Approve_approves_nothing_on_either_button(int message, string how)
        {
            // Approve carried a mnemonic, and a button that has the focus hands a bare letter to the
            // dialog's mnemonics: an 'a' typed while either button had the focus approved.
            foreach (var name in new[] { GateTab.ApproveButtonName, GateTab.RefuseButtonName })
            {
                using (var dialog = Shown())
                {
                    var button = Focus(ControlTree.FindByName<Button>(dialog, name));

                    TestNativeMethods.PostMessage(button.Handle, message, (IntPtr)'a', IntPtr.Zero);
                    OffScreenForm.Pump();

                    Assert.That(Decision(dialog), Is.Not.EqualTo(PairingDecision.Approved),
                        how + " on " + name + " approved");
                    Assert.That(dialog.Visible, Is.True, how + " on " + name + " ended the dialog");
                }
            }
        }

        [Test]
        public void Approve_is_never_drawn_as_the_default_button()
        {
            using (var dialog = Shown())
            {
                var approve = Focus(Approve(dialog));

                Assert.That(dialog.AcceptButton, Is.Not.SameAs(approve));
                Assert.That(approve.UseMnemonic, Is.False);
                Assert.That(approve.Text, Does.Not.Contain("&"));
            }
        }

        [Test]
        public void Space_on_a_focused_Approve_is_the_one_key_that_approves()
        {
            // The deliberate act left to a keyboard: Tab to the button, then Space, which no
            // dialog key and no letter can stand in for.
            using (var dialog = Shown())
            {
                var approve = Focus(Approve(dialog));

                Press(approve, Keys.Space);

                Assert.That(Decision(dialog), Is.EqualTo(PairingDecision.Approved));
            }
        }

        [Test]
        public void For_its_first_second_Approve_takes_no_press_and_its_caption_tells_so()
        {
            // The dialog can come up where another stood, just after Approve on that was pressed:
            // the second press of a double click would approve a request nobody read. Held back by
            // a timer on the dialog's own loop, and waited out here.
            using (var dialog = New())
            {
                var since = new System.Diagnostics.Stopwatch();
                dialog.Shown += delegate { since.Start(); };
                ShownHeldBack(dialog);

                Assert.That(Approve(dialog).Enabled, Is.False);
                Assert.That(Approve(dialog).Text, Is.EqualTo("Approve (cooldown...)"));
                Approve(dialog).PerformClick();
                Assert.That(Decision(dialog), Is.EqualTo(PairingDecision.TimedOut));

                Assert.That(PumpUntil(() => Approve(dialog).Enabled, TimeSpan.FromSeconds(10)), Is.True);
                Assert.That(since.Elapsed, Is.GreaterThanOrEqualTo(ApprovalDialog.HeldBack - TimeSpan.FromMilliseconds(50)));
                Assert.That(Approve(dialog).Text, Is.EqualTo("Approve"));
                Assert.That(Approve(dialog).Focused, Is.False, "enabling it takes no focus");
            }
        }

        [TestCase(1f)]
        [TestCase(1.25f)]
        [TestCase(1.5f)]
        [TestCase(2f)]
        public void The_caption_of_Approve_changes_with_nothing_moved_and_nothing_cut(float scaling)
        {
            using (var font = new Font(Control.DefaultFont.FontFamily, Control.DefaultFont.Size * scaling))
            using (var dialog = New(Timeout, font, "ops"))
            {
                ShownHeldBack(dialog);
                var approve = Approve(dialog);
                var row = approve.Parent.Parent.Controls.Cast<Control>().Concat(new Control[] { approve, Refuse(dialog) }).ToList();
                var held = row.Select(control => control.Bounds).ToList();
                var size = dialog.Size;
                Assert.That(approve.Width, Is.GreaterThanOrEqualTo(TextRenderer.MeasureText(approve.Text, approve.Font).Width), "the caption is cut");
                var edge = approve.Parent.Parent.ClientRectangle;
                Assert.That(row.Take(2).All(control => edge.Contains(control.Bounds)), Is.True, "the row is cut");
                Assert.That(row[0].Bounds.IntersectsWith(row[1].Bounds), Is.False, "the countdown and the buttons overlap");

                dialog.EndHeldBack();
                OffScreenForm.Pump();

                Assert.That(row.Select(control => control.Bounds), Is.EqualTo(held));
                Assert.That(dialog.Size, Is.EqualTo(size));
                TestContext.Out.WriteLine(_kind + " at " + scaling + ": dialog " + dialog.ClientSize.Width + ", row " + edge.Width
                    + ", countdown " + row[0].Width + ", buttons " + row[1].Width + ", Approve " + approve.Size);
            }
        }

        [TestCase("Refuse")]
        [TestCase("the box that closes the window")]
        [TestCase("Enter")]
        [TestCase("Escape")]
        public void For_its_first_second_the_dialog_refuses_as_at_any_other_time(string by)
        {
            using (var dialog = New())
            {
                ShownHeldBack(dialog);
                Assert.That(Approve(dialog).Enabled, Is.False, "Approve is not held back");

                switch (by)
                {
                    case "Refuse":
                        Refuse(dialog).PerformClick();
                        break;
                    case "the box that closes the window":
                        TestNativeMethods.SendMessage(dialog.Handle, WmSysCommand, (IntPtr)ScClose, IntPtr.Zero);
                        break;
                    default:
                        PressAny(ControlTree.FindByName<ComboBox>(dialog, GateTab.ApprovalLifetimeName), by == "Enter" ? Keys.Enter : Keys.Escape);
                        break;
                }

                Assert.That(dialog.Visible, Is.False);
                Assert.That(Decision(dialog), Is.EqualTo(PairingDecision.Refused));
            }
        }

        [TestCase(Keys.Enter)]
        [TestCase(Keys.Escape)]
        public void For_its_first_second_an_open_list_takes_Enter_and_Escape_for_itself(Keys key)
        {
            using (var dialog = New())
            {
                ShownHeldBack(dialog);
                var lifetime = ControlTree.FindByName<ComboBox>(dialog, GateTab.ApprovalLifetimeName);
                lifetime.DroppedDown = true;
                OffScreenForm.Pump();

                PressAny(lifetime, key);

                Assert.That(Approve(dialog).Enabled, Is.False, "the key came too late to measure");
                Assert.That(lifetime.DroppedDown, Is.False, "the key closes the list");
                Assert.That(dialog.Visible, Is.True);
                Assert.That(Decision(dialog), Is.EqualTo(PairingDecision.TimedOut));
            }
        }

        [TestCase(Keys.Alt | Keys.R)]
        [TestCase(Keys.Space)]
        public void For_its_first_second_no_other_key_presses_Refuse(Keys key)
        {
            using (var dialog = New())
            {
                ShownHeldBack(dialog);

                PressAny(Refuse(dialog), key);

                Assert.That(Approve(dialog).Enabled, Is.False, "the key came too late to measure");
                Assert.That(dialog.Visible, Is.True);
                Assert.That(Decision(dialog), Is.EqualTo(PairingDecision.TimedOut));
            }
        }

        [Test]
        public void Refuse_pressed_twice_refuses_two_requests_and_Approve_pressed_twice_approves_the_first_alone()
        {
            foreach (var approving in new[] { false, true })
            {
                using (var first = Shown())
                using (var next = New())
                {
                    (approving ? Approve(first) : Refuse(first)).PerformClick();
                    ShownHeldBack(next);
                    (approving ? Approve(next) : Refuse(next)).PerformClick();

                    Assert.That(Decision(first), Is.EqualTo(approving ? PairingDecision.Approved : PairingDecision.Refused));
                    Assert.That(Decision(next), Is.EqualTo(approving ? PairingDecision.TimedOut : PairingDecision.Refused));
                    Assert.That(next.Visible, Is.EqualTo(approving));
                }
            }
        }

        [Test]
        public void A_click_on_Approve_approves()
        {
            using (var dialog = Shown())
            {
                Approve(dialog).PerformClick();

                Assert.That(Decision(dialog), Is.EqualTo(PairingDecision.Approved));
            }
        }

        [TestCase(Keys.Down)]
        [TestCase(Keys.Up)]
        [TestCase(Keys.End)]
        [TestCase(Keys.Home)]
        [TestCase(Keys.PageDown)]
        public void A_key_on_the_closed_lifetime_list_does_not_change_it(Keys key)
        {
            using (var dialog = Shown())
            {
                var lifetime = Focus(ControlTree.FindByName<ComboBox>(dialog, GateTab.ApprovalLifetimeName));
                var before = lifetime.SelectedIndex;

                Press(lifetime, key);

                Assert.That(lifetime.SelectedIndex, Is.EqualTo(before));
            }
        }

        [TestCase('3')]
        [TestCase('1')]
        [TestCase('d')]
        public void A_character_on_the_closed_lifetime_list_does_not_change_it(char typed)
        {
            // '3' on "30 days (asked)" chose "365 days": twelve times what the client asked.
            using (var dialog = Shown())
            {
                var lifetime = Focus(ControlTree.FindByName<ComboBox>(dialog, GateTab.ApprovalLifetimeName));
                var before = lifetime.SelectedIndex;

                TestNativeMethods.PostMessage(lifetime.Handle, WmChar, (IntPtr)typed, IntPtr.Zero);
                OffScreenForm.Pump();

                Assert.That(lifetime.SelectedIndex, Is.EqualTo(before));
            }
        }

        [Test]
        public void A_letter_on_the_profile_list_checks_nothing_and_Space_does()
        {
            // The first box has the focus when the dialog is first activated, and a letter on it
            // reached the dialog's mnemonics without Alt, as on a button: "r" refused and spent the
            // invitation. On a box a letter does nothing, and Space then toggles the box in front
            // of the operator.
            using (var dialog = Shown(New(Timeout, "ops", "reader")))
            {
                var box = Focus(Profiles(dialog));
                Assert.That(Checks(dialog), Is.EqualTo(new[] { true, true }), "the profiles were not checked, so nothing below is measured");

                foreach (var letter in new[] { 'r', 'f', 'o' })
                {
                    TestNativeMethods.PostMessage(box.Handle, WmChar, (IntPtr)letter, IntPtr.Zero);
                    OffScreenForm.Pump();
                }

                Assert.That(dialog.Visible, Is.True, "a letter ended the dialog");
                Assert.That(Decision(dialog), Is.EqualTo(PairingDecision.TimedOut), "a letter answered the dialog");
                Assert.That(box.Focused, Is.True, "a letter moved the focus");
                Assert.That(Checks(dialog), Is.EqualTo(new[] { true, true }), "a letter changed a check");

                Press(box, Keys.Space);
                Assert.That(Checks(dialog), Is.EqualTo(new[] { false, true }), "Space toggled a box other than the box focused");
                TestNativeMethods.PostMessage(box.Handle, WmChar, (IntPtr)' ', IntPtr.Zero);
                OffScreenForm.Pump();
                Assert.That(Checks(dialog), Is.EqualTo(new[] { false, true }), "Space still toggles, once");
            }
        }

        [Test]
        public void A_dialog_nobody_touches_has_timed_out_rather_than_agreed()
        {
            using (var dialog = New())
            {
                Assert.That(Decision(dialog), Is.EqualTo(PairingDecision.TimedOut));
            }
        }

        [TestCase(Keys.Enter)]
        [TestCase(Keys.Escape)]
        public void A_key_pressed_on_the_closed_lifetime_list_still_reaches_the_refusal(Keys key)
        {
            // A closed list claims neither key, so the loop hands both to the dialog's own buttons,
            // and both of those refuse. Posted through a real loop, because the question is which
            // control the loop decides a key belongs to, and a key sent straight to a window has
            // skipped that question. A renewal refused by a key is refused once.
            using (var dialog = Shown())
            {
                var lifetime = Focus(ControlTree.FindByName<ComboBox>(dialog, GateTab.ApprovalLifetimeName));

                Press(lifetime, key);

                Assert.That(Decision(dialog), Is.EqualTo(PairingDecision.Refused));
                Assert.That(Standing(dialog), Is.Null, "refused once");
            }
        }

        /// <summary>The message that the close box and Alt with F4 send.</summary>
        private const int WmSysCommand = 0x0112;

        private const int ScClose = 0xF060;

        /// <summary>
        /// The message the window menu and the taskbar send straight to the window.
        /// </summary>
        private const int WmClose = 0x0010;

        /// <summary>Windows asking every window whether the session may end.</summary>
        private const int WmQueryEndSession = 0x0011;

        [TestCase(WmSysCommand, ScClose, "the close box, and Alt with F4")]
        [TestCase(WmClose, 0, "the window menu and the taskbar")]
        public void Dismissing_the_dialog_rather_than_answering_it_refuses(int message, int command, string how)
        {
            // A dialog dismissed unread used to answer that nobody had been at the screen, because
            // only Escape and Enter reach the refusal and none of these reaches a button at all.
            // That answer throws away the decision somebody just made: the invitation is not spent,
            // so the client that was turned away presents it again, and goes on presenting it until
            // the token runs out, raising this dialog every time. A renewal dismissed is refused
            // once.
            //
            // Driven at the window, because a button is precisely what is not being pressed here.
            using (var dialog = New())
            {
                var window = Windowed(dialog);

                TestNativeMethods.SendMessage(window, message, (IntPtr)command, IntPtr.Zero);

                Assert.That(Decision(dialog), Is.EqualTo(PairingDecision.Refused),
                    "somebody was at the screen, and what they did with " + how + " was refuse");
                Assert.That(Standing(dialog), Is.Null, "refused once");
            }
        }

        [Test]
        public void A_dialog_Windows_closes_to_end_the_session_is_left_unanswered()
        {
            // A restart, a remote shutdown or a sign-out needs nobody at this dialog. KeePass
            // closing its databases then withdraws the dialog, which has no answer yet.
            using (var dialog = New())
            {
                TestNativeMethods.SendMessage(Windowed(dialog), WmQueryEndSession, IntPtr.Zero, IntPtr.Zero);

                Assert.That(Decision(dialog), Is.EqualTo(PairingDecision.TimedOut));
                Assert.That(dialog.Withdraw(databaseClosed: false), Is.True, "still unanswered");
            }
        }

        [Test]
        public void A_dialog_the_countdown_closes_has_timed_out_rather_than_refused()
        {
            // The trap in reading `CloseReason` instead of what was answered: `Form.Close` reports
            // `UserClosing` whoever called it, so the clock's own close is indistinguishable from a
            // press on the close box. Reading that as a refusal would spend the invitation of an
            // operator who was never at the screen, which is the one thing a timeout exists not to
            // do.
            //
            // **On the dialog's own timer, and with time to count down.** The tests of what a tick
            // does move the countdown on by `TickASecondOn`, which moves it whatever the stopwatch
            // reads, and a dialog given no time at all closes at its first tick whatever it counts,
            // so this is where the time left is seen to fall with the clock: a countdown that
            // stopped reading its stopwatch never closes here. The clock below starts before the
            // dialog is made, so it reads at least what the dialog's stopwatch reads, and holds the
            // close to no earlier than the time allowed.
            var allowed = TimeSpan.FromSeconds(1.5);
            var clock = System.Diagnostics.Stopwatch.StartNew();
            using (var dialog = New(allowed, "ops"))
            {
                var closed = false;
                var closedAt = TimeSpan.Zero;
                dialog.FormClosed += delegate
                {
                    closed = true;
                    closedAt = clock.Elapsed;
                };
                Windowed(dialog);

                Assert.That(PumpUntil(() => closed, TimeSpan.FromSeconds(10)), Is.True,
                    "the countdown closes the dialog it is counting down");
                Assert.That(closedAt, Is.GreaterThanOrEqualTo(allowed),
                    "and not before its time has run out");
                Assert.That(Decision(dialog), Is.EqualTo(PairingDecision.TimedOut));
            }
        }

        [Test]
        public void A_lock_closes_it_as_unanswered()
        {
            using (var dialog = Shown())
            {
                dialog.Withdraw(databaseClosed: false);
                OffScreenForm.Pump();

                Assert.That(Decision(dialog), Is.EqualTo(PairingDecision.Locked));
                Assert.That(Reason(dialog), Is.EqualTo(PairingApproval.LockedReason));
                Assert.That(dialog.Visible, Is.False);
            }
        }

        [Test]
        public void A_lock_after_an_answer_leaves_the_answer()
        {
            using (var dialog = Shown())
            {
                Approve(dialog).PerformClick();
                dialog.Withdraw(databaseClosed: false);

                Assert.That(Decision(dialog), Is.EqualTo(PairingDecision.Approved));
            }
        }

        [Test]
        public void A_close_of_its_database_closes_it_as_unanswered_and_names_the_close()
        {
            // The operator's ruling of 2026-11-08: a close takes the dialog with the database, as
            // a lock does, and its answer reads as the close it was.
            using (var dialog = Shown())
            {
                dialog.Withdraw(databaseClosed: true);
                OffScreenForm.Pump();

                Assert.That(Decision(dialog), Is.EqualTo(PairingDecision.Locked));
                Assert.That(Reason(dialog), Is.EqualTo(PairingApproval.ClosedReason));
                Assert.That(dialog.Visible, Is.False);
            }
        }

        [Test]
        public void A_close_after_a_lock_leaves_the_lock_s_answer()
        {
            using (var dialog = Shown())
            {
                dialog.Withdraw(databaseClosed: false);
                dialog.Withdraw(databaseClosed: true);

                Assert.That(Reason(dialog), Is.EqualTo(PairingApproval.LockedReason), "the first answer wins");
            }
        }

        private ApprovalDialog New()
        {
            return New(Timeout, "ops");
        }

        [Test]
        public void Every_control_on_it_carries_a_name()
        {
            using (var form = New(TimeSpan.FromMinutes(1), "reader", "ops"))
            {
                Assert.That(Unnamed.On(form), Is.Empty);
            }
        }

        /// <summary>
        /// The dialog of this kind, counting down from this timeout, about these profiles.
        /// </summary>
        private ApprovalDialog New(TimeSpan timeout, params string[] profiles)
        {
            return New(timeout, null, profiles);
        }

        private ApprovalDialog New(TimeSpan timeout, Font font, params string[] profiles)
        {
            if (_kind == "pairing")
            {
                return new PairingApprovalForm(PairingRequests.Shown(PairingRequests.Listing(profiles), profiles), timeout, font);
            }

            var today = new DateTime(2026, 10, 3);
            return new RenewalApprovalForm(
                new RenewalRequest(
                    "aaaabbbbccccdddd",
                    "Invented Vault",
                    "agent-fictitious",
                    new DateTimeOffset(2026, 4, 1, 9, 0, 0, TimeSpan.Zero),
                    new DateTimeOffset(today.AddDays(40).AddHours(12), TimeSpan.Zero),
                    profiles,
                    Array.Empty<string>(),
                    "127.0.0.1:60001",
                    null),
                timeout,
                font,
                today,
                null);
        }

        private static PairingDecision Decision(ApprovalDialog dialog)
        {
            var pairing = dialog as PairingApprovalForm;
            return pairing != null ? pairing.Answer().Decision : ((RenewalApprovalForm)dialog).Answer().Decision;
        }

        /// <summary>
        /// The refusal a renewal's answer leaves standing after this request. A pairing's refusal
        /// leaves nothing standing.
        /// </summary>
        private static RenewalRefusal Standing(ApprovalDialog dialog)
        {
            var renewal = dialog as RenewalApprovalForm;
            return renewal != null ? renewal.Answer().Standing : null;
        }

        /// <summary>The reason the log is to give for the dialog's answer.</summary>
        private static string Reason(ApprovalDialog dialog)
        {
            var pairing = dialog as PairingApprovalForm;
            return pairing != null ? pairing.Answer().Reason : ((RenewalApprovalForm)dialog).Answer().Reason;
        }

        /// <summary>The dialog shown where nobody sees it.</summary>
        private ApprovalDialog Shown()
        {
            return Shown(New());
        }

        private static ApprovalDialog Shown(ApprovalDialog dialog)
        {
            ShownHeldBack(dialog);
            dialog.EndHeldBack();
            return dialog;
        }

        /// <summary>The dialog shown where nobody sees it, in its first second.</summary>
        private static void ShownHeldBack(ApprovalDialog dialog)
        {
            Place(dialog);
            dialog.Show();
            OffScreenForm.Pump();
        }

        private static void TickASecondOn(ApprovalDialog dialog)
        {
            var pairing = dialog as PairingApprovalForm;
            if (pairing != null)
            {
                pairing.TickASecondOn();
                return;
            }

            ((RenewalApprovalForm)dialog).TickASecondOn();
        }

        /// <summary>
        /// The dialog's window, forced into existence without the dialog being shown, with the
        /// second the dialog is held back over.
        /// </summary>
        /// <remarks>
        /// A form with no window of its own is disposed by `Close` rather than closed by it, so
        /// nothing about closing such a form can be seen without this.
        /// </remarks>
        private static IntPtr Windowed(ApprovalDialog dialog)
        {
            dialog.CreateControl();
            dialog.EndHeldBack();

            var window = dialog.Handle;

            Assert.That(window, Is.Not.EqualTo(IntPtr.Zero));
            Assert.That(dialog.IsHandleCreated, Is.True);

            return window;
        }

        /// <summary>
        /// Runs the message loop until it has happened, or long enough to be sure it did not.
        /// </summary>
        private static bool PumpUntil(Func<bool> happened, TimeSpan patience)
        {
            var until = DateTime.UtcNow + patience;
            while (DateTime.UtcNow < until)
            {
                if (happened())
                {
                    return true;
                }

                Application.DoEvents();
                Thread.Sleep(10);
            }

            return happened();
        }

        private static void Place(Form dialog)
        {
            dialog.StartPosition = FormStartPosition.Manual;
            dialog.Location = new Point(-4000, -4000);
            dialog.ShowInTaskbar = false;
        }

        private static T Focus<T>(T control)
            where T : Control
        {
            control.Focus();
            OffScreenForm.Pump();
            Assert.That(control.Focused, Is.True, "the key has to start where an operator would press it");
            return control;
        }

        private static Button Refuse(Control dialog)
        {
            return ControlTree.FindByName<Button>(dialog, GateTab.RefuseButtonName);
        }

        private static Button Approve(Control dialog)
        {
            var approve = ControlTree.FindByName<Button>(dialog, GateTab.ApproveButtonName);
            Assert.That(approve, Is.InstanceOf<ApproveButton>());
            return approve;
        }

        /// <summary>
        /// The box the keyboard reaches among the profiles: the first of the table.
        /// </summary>
        private static CheckBox Profiles(Control dialog)
        {
            var boxes = Boxes(dialog);
            Assert.That(boxes, Is.Not.Empty, "no box in the table");
            return boxes[0];
        }

        /// <summary>Whether each box of the table is checked, in the order of the rows.</summary>
        private static bool[] Checks(Control dialog)
        {
            return Boxes(dialog).Select(box => box.Checked).ToArray();
        }

        private static IReadOnlyList<CheckBox> Boxes(Control dialog)
        {
            var name = dialog is PairingApprovalForm ? GateTab.ApprovalProfilesListName : GateTab.RenewalProfilesListName;
            return ProfileRows.Boxes(ProfileRows.Table(dialog, name));
        }

        /// <summary>
        /// A key, or a key with Alt as the message Windows makes of it, with the letter it types.
        /// </summary>
        private static void PressAny(Control control, Keys key)
        {
            if ((key & Keys.Alt) == Keys.None)
            {
                Press(control, key);
                return;
            }

            // Posted for the loop to type the letter from, as a keyboard's own press is.
            TestNativeMethods.PostMessage(control.Handle, WmSysKeyDown, (IntPtr)(int)(key & Keys.KeyCode), (IntPtr)AltContext);
            OffScreenForm.Pump();
        }

        private static void Press(Control control, Keys key)
        {
            TestNativeMethods.PostMessage(control.Handle, WmKeyDown, (IntPtr)(int)key, IntPtr.Zero);
            TestNativeMethods.PostMessage(control.Handle, WmKeyUp, (IntPtr)(int)key, IntPtr.Zero);
            OffScreenForm.Pump();
        }
    }
}
