using System;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace KeePassGate.Ui
{
    /// <summary>
    /// The base of the pairing dialog and the renewal dialog, which somebody else's program raises:
    /// neither takes the focus, and no key the operator meant for something else answers one with a
    /// yes.
    /// </summary>
    /// <remarks>
    /// `PAIRING.md` §303 and §312. A client chooses when either dialog comes up, and the operator
    /// may be typing into KeePass at that moment, which is the whole hazard: a dialog that takes
    /// the focus takes the next keystroke too, and a Tab, a word and an Enter meant for an entry's
    /// password field were measured approving a renewal with every profile checked. The operator's
    /// ruling is that taking the focus is the most severe part of that, because it is what lets
    /// the typing land on the dialog at all.
    ///
    /// - **It comes up on top without being activated**, and KeePass's taskbar entry flashes until
    ///   the operator activates it, by clicking it or the taskbar. `TopMost` is not set, because
    ///   showing a form that has it focuses the form's first control, and focusing a window of this
    ///   thread activates it; the window is made topmost by its style instead.
    /// - **Enter and Escape refuse**, wherever the focus is on it, unless an open list or an open
    ///   menu takes them first, as a list or a menu does everywhere. A focused button would
    ///   otherwise become the default button and take Enter for itself.
    /// - **For its first second Approve is disabled and no other key does anything**,
    ///   <see cref="HeldBack"/>. Refusing is the safe side, so it is held back at no time.
    /// - **Approve is <see cref="ApproveButton"/>**: no mnemonic, never the default button, and
    ///   after Refuse in the tab order. A click or Space on it while it has the focus is what
    ///   approves, and nothing else does.
    /// </remarks>
    public abstract class ApprovalDialog : Form
    {
        /// <summary>
        /// The name UI automation reads for the table of facts about the request.
        /// </summary>
        /// <remarks>
        /// **Every part of an approval dialog that UI automation reads has a name of its own**, or
        /// is hidden: a part with none is read by the name of the part before it, so the table of
        /// facts was read as the line above it and the footer as the line above the table.
        /// </remarks>
        internal const string DetailsRead = "Details";

        /// <summary>
        /// The name UI automation reads for the row of the countdown and the buttons.
        /// </summary>
        internal const string AnswerRead = "Answer";

        /// <summary>The name UI automation reads for the buttons.</summary>
        internal const string ButtonsRead = "Buttons";

        private const int TopmostStyle = 0x00000008;

        /// <summary>
        /// The time Approve stays disabled once an approval dialog comes up: twice the 500
        /// milliseconds that Windows takes by default for the two presses of a double click.
        /// </summary>
        /// <remarks>
        /// **A dialog can come up where another stood, just after that was answered**, for the same
        /// request shown again or for the next request waiting, so a press still on its way, the
        /// second press of a double click or a press made as the first dialog closed, would land on
        /// the same place and answer the later dialog unread. Fixed rather than read from the
        /// system's double click setting, so that the moment is the same on every desk.
        /// </remarks>
        public static readonly TimeSpan HeldBack = TimeSpan.FromMilliseconds(1000);

        /// <summary>Ends the moment held back once <see cref="HeldBack"/> has passed.</summary>
        private readonly Timer _arming;

        private ApproveButton _approve;

        private bool _held;

        protected ApprovalDialog()
        {
            _arming = new Timer { Interval = (int)HeldBack.TotalMilliseconds };
            _arming.Tick += (sender, e) =>
                WindowHandlers.Run("Approve on an approval dialog could not be enabled", EndHeldBack);
        }

        /// <summary>
        /// Takes the button that approves. It is held back from here on, and <see cref="HeldBack"/>
        /// runs from when the dialog comes up.
        /// </summary>
        protected void HoldBack(ApproveButton approve)
        {
            _approve = approve;
            Held = true;
        }

        /// <summary>
        /// Whether Approve is held back: it is disabled, its caption tells so, and no key but Enter
        /// and Escape does anything.
        /// </summary>
        protected bool Held
        {
            get { return _held; }
            private set
            {
                _held = value;
                _approve.Enabled = !value && Approves;
                if (!value)
                {
                    // As wide as the longer caption made it, so that nothing in the row moves.
                    _approve.MinimumSize = _approve.Size;
                }

                _approve.Text = value ? GateTab.ApproveCooldownText : GateTab.ApproveButtonText;
            }
        }

        /// <summary>Whether Approve takes a press while it is not held back.</summary>
        protected virtual bool Approves
        {
            get { return true; }
        }

        /// <summary>The window whose taskbar entry is flashing, or nothing.</summary>
        private IntPtr _flashing;

        /// <summary>
        /// The window this dialog last asked the taskbar to flash, so a test can see which.
        /// </summary>
        internal IntPtr Flashed { get; private set; }

        /// <summary>
        /// The size of the countdown at its widest while the dialog stands, its words in this format
        /// with as many digits as the seconds it starts from, each the widest digit of its font,
        /// at most this wide; the countdown is held at that size.
        /// </summary>
        /// <remarks>
        /// **Held, and never sized by its words**: a label sized by its words lays the whole dialog
        /// out at every change of them, every second, and a layout of the dialog has WinForms bring
        /// the control holding the focus into view, which drew the view of the table's rows again
        /// round a box holding the focus, every second, with nothing changed.
        /// </remarks>
        internal static System.Drawing.Size CountdownSize(Label countdown, string format, TimeSpan timeout, int widest)
        {
            if (countdown == null)
            {
                throw new ArgumentNullException(nameof(countdown));
            }

            var words = countdown.Text;
            var digits = ((int)Math.Max(0, Math.Ceiling(timeout.TotalSeconds))).ToString(CultureInfo.InvariantCulture).Length;
            var size = System.Drawing.Size.Empty;
            foreach (var digit in "0123456789")
            {
                countdown.Text = string.Format(CultureInfo.InvariantCulture, format, new string(digit, digits));
                var measured = countdown.GetPreferredSize(new System.Drawing.Size(widest, 0));
                size = new System.Drawing.Size(Math.Max(size.Width, measured.Width), Math.Max(size.Height, measured.Height));
            }

            countdown.Text = words;
            return size;
        }

        /// <summary>Shown without taking the activation from whatever has it.</summary>
        protected override bool ShowWithoutActivation
        {
            get { return true; }
        }

        /// <summary>
        /// Topmost by its style rather than by <see cref="Form.TopMost"/>, as the remarks describe.
        /// </summary>
        protected override CreateParams CreateParams
        {
            get
            {
                var parameters = base.CreateParams;
                parameters.ExStyle |= TopmostStyle;
                return parameters;
            }
        }

        /// <summary>Refuses, as Enter and Escape do; what refusing means is the dialog's own.</summary>
        protected abstract void RefuseByKey();

        /// <summary>
        /// Closes the dialog as unanswered because KeePass locked, or because the database it is
        /// about closed, unless it was answered first.
        /// </summary>
        /// <remarks>
        /// On KeePass's thread, from inside this dialog's own modal loop, which is where a lock or
        /// a close arrives while it stands: the loop ends once the handler returns. `PAIRING.md`
        /// §308 holds what the client is told.
        /// </remarks>
        /// <param name="databaseClosed">
        /// True for a close of the dialog's database, whose answer names the close, and false for
        /// a lock.
        /// </param>
        /// <returns>
        /// Whether it was still unanswered, so that the withdrawal is its answer, and false for a
        /// dialog the operator answered first, whose answer stands.
        /// </returns>
        internal abstract bool Withdraw(bool databaseClosed);

        /// <summary>
        /// Enter and Escape refuse, with Shift or without it, whatever has the focus.
        /// </summary>
        /// <remarks>
        /// Asked only once a control has declined the key, so an open list still picks with Enter
        /// and closes with Escape. This takes away the form's own handling, which presses the
        /// default button, and the default button is whichever button has the focus.
        /// </remarks>
        protected override bool ProcessDialogKey(Keys keyData)
        {
            return WindowHandlers.Run("a key on an approval dialog could not be handled", () =>
            {
                if (Refusing(keyData))
                {
                    RefuseByKey();
                    return true;
                }

                return base.ProcessDialogKey(keyData);
            }, true);
        }

        /// <summary>
        /// Holds Approve back again, from now for <see cref="HeldBack"/>, as what the dialog shows
        /// or the control that has the focus changed under a press: a second press would answer
        /// rows the operator has not yet seen change, or check one of them.
        /// </summary>
        protected void Hold()
        {
            Held = true;
            _arming.Stop();
            _arming.Start();
        }

        /// <summary>
        /// Ends the moment held back now, as its timer does once <see cref="HeldBack"/> has passed,
        /// and takes no focus.
        /// </summary>
        /// <remarks>
        /// Internal so that a test of what follows the moment does not wait the moment out: the
        /// timer still ends a moment no test ends, and a test of the moment's own length waits
        /// for it.
        /// </remarks>
        internal void EndHeldBack()
        {
            _arming.Stop();
            Held = false;
        }

        /// <summary>
        /// Every key but Enter and Escape goes nowhere while Approve is held back: asked here before
        /// the key reaches the window it is typed on, so that no key checks a row, scrolls the table
        /// or moves the focus.
        /// </summary>
        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            var message = msg;
            var answered = WindowHandlers.Run(
                "a key held back on an approval dialog could not be handled",
                () => (Held && !Refusing(keyData)) || base.ProcessCmdKey(ref message, keyData),
                true);
            msg = message;
            return answered;
        }

        /// <summary>
        /// Whether a key is Enter or Escape, with Shift or without it and with neither Alt nor
        /// Control, which refuse.
        /// </summary>
        private static bool Refusing(Keys keyData)
        {
            var key = keyData & Keys.KeyCode;
            return (keyData & (Keys.Alt | Keys.Control)) == Keys.None && (key == Keys.Enter || key == Keys.Escape);
        }

        /// <summary>Kept out of screen captures when KeePass keeps its own windows out.</summary>
        protected override void OnHandleCreated(EventArgs e)
        {
            WindowHandlers.Run("an approval dialog could not be kept out of screen captures", () =>
            {
                base.OnHandleCreated(e);
                CaptureGuard.Apply(this);
            });
        }

        protected override void OnShown(EventArgs e)
        {
            WindowHandlers.Run("an approval dialog could not flash KeePass on the taskbar", () =>
            {
                base.OnShown(e);
                _arming.Start();

                // KeePass's entry rather than this dialog's own, because KeePass is what the
                // operator is looking for on the taskbar: the root of whatever owns this, which
                // `ShowDialog` with no owner makes the window that was active. A dialog with no
                // owner flashes its own entry.
                var owner = NativeMethods.GetWindow(Handle, OwnerWindow);
                var root = owner == IntPtr.Zero ? IntPtr.Zero : NativeMethods.GetAncestor(owner, RootOwner);
                Flash(root == IntPtr.Zero ? Handle : root);
            });
        }

        protected override void OnActivated(EventArgs e)
        {
            WindowHandlers.Run("an approval dialog could not stop flashing", () =>
            {
                base.OnActivated(e);
                StopFlashing();
            });
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            WindowHandlers.Run("an approval dialog could not stop flashing as it closed", () =>
            {
                StopFlashing();
                base.OnFormClosed(e);
            });
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _arming.Dispose();
            }

            base.Dispose(disposing);
        }

        private void Flash(IntPtr window)
        {
            _flashing = window;
            Flashed = window;
            Send(window, FlashTray | FlashUntilStopped);
        }

        private void StopFlashing()
        {
            if (_flashing != IntPtr.Zero)
            {
                Send(_flashing, FlashStop);
                _flashing = IntPtr.Zero;
            }
        }

        private static void Send(IntPtr window, uint flags)
        {
            var info = new NativeMethods.FlashInfo
            {
                Size = (uint)Marshal.SizeOf<NativeMethods.FlashInfo>(),
                Window = window,
                Flags = flags,
                Count = 0,
                Timeout = 0
            };

            NativeMethods.FlashWindowEx(ref info);
        }

        private const uint FlashStop = 0;
        private const uint FlashTray = 2;
        private const uint FlashUntilStopped = 4;
        private const uint OwnerWindow = 4;
        private const uint RootOwner = 3;
    }
}
