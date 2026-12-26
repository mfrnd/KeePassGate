using System;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace KeePassGate.Ui
{
    /// <summary>
    /// What the pairing dialog and the renewal dialog share about being raised by somebody else's
    /// program: neither takes the focus, and no key the operator meant for something else answers
    /// one with a yes.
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
    /// - **Approve is <see cref="ApproveButton"/>**: no mnemonic, never the default button, and
    ///   after Refuse in the tab order. A click or Space on it while it has the focus is what
    ///   approves, and nothing else does.
    /// </remarks>
    public abstract class ApprovalDialog : Form
    {
        /// <summary>What UI automation reads as the table of facts about the request.</summary>
        /// <remarks>
        /// **Every part of an approval dialog that UI automation reads has a name of its own**, or
        /// is hidden: a part with none is read by the name of the part before it, so the table of
        /// facts was read as the line above it and the footer as the line above the table.
        /// </remarks>
        internal const string DetailsRead = "Details";

        /// <summary>What UI automation reads as the row of the countdown and the buttons.</summary>
        internal const string AnswerRead = "Answer";

        /// <summary>What UI automation reads as the buttons.</summary>
        internal const string ButtonsRead = "Buttons";

        private const int TopmostStyle = 0x00000008;

        /// <summary>
        /// How long Approve stays disabled once a dialog shown again comes up: twice the 500
        /// milliseconds that Windows takes by default for the two presses of a double click.
        /// </summary>
        /// <remarks>
        /// **A dialog shown again comes up where the dialog before stood, just after Approve on it
        /// was pressed**, so a press still on its way, the second press of a double click or a
        /// press made as the first dialog closed, would land on the same place and answer the
        /// dialog shown again unread. Held back for this moment, such a press lands on a button
        /// that takes none. Fixed rather than read from the system's double click setting, so that
        /// the moment is the same on every desk; Refuse stays enabled, Enter refuses wherever the
        /// focus is, as on every approval dialog, and no focus is taken when Approve is enabled.
        /// </remarks>
        public static readonly TimeSpan ApproveHeldBack = TimeSpan.FromMilliseconds(1000);

        /// <summary>Ends the moment held back once <see cref="ApproveHeldBack"/> has passed, <see cref="Hold"/>.</summary>
        private readonly Timer _arming;

        protected ApprovalDialog()
        {
            _arming = new Timer { Interval = (int)ApproveHeldBack.TotalMilliseconds };
            _arming.Tick += (sender, e) =>
                WindowHandlers.Run("Approve on an approval dialog could not be enabled", EndHold);
        }

        /// <summary>
        /// Whether presses are held back: Approve is disabled, and no key but Enter and Escape
        /// does anything. Set before the dialog comes up, the moment starts as it comes up.
        /// </summary>
        protected bool Held { get; set; }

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

        /// <summary>Topmost by its style rather than by <see cref="Form.TopMost"/>, as the remarks say.</summary>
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
        /// and closes with Escape. What this takes away is the form's own handling, which presses
        /// the default button, and the default button is whichever button has the focus.
        /// </remarks>
        protected override bool ProcessDialogKey(Keys keyData)
        {
            return WindowHandlers.Run("a key on an approval dialog could not be handled", () =>
            {
                if ((keyData & (Keys.Alt | Keys.Control)) == Keys.None)
                {
                    var key = keyData & Keys.KeyCode;
                    if (key == Keys.Enter || key == Keys.Escape)
                    {
                        RefuseByKey();
                        return true;
                    }
                }

                return base.ProcessDialogKey(keyData);
            }, true);
        }

        /// <summary>
        /// Holds Approve and every key press back for <see cref="ApproveHeldBack"/> from now: after
        /// a Refresh, and after the focus was moved off a control being disabled.
        /// </summary>
        /// <remarks>
        /// **A press made for the control that was there lands on what is there now**: a Space
        /// that pressed Refresh, pressed again, would refuse or toggle a row where the focus went,
        /// and a press on Approve as it is enabled again would approve rows the operator has not
        /// yet seen change. Held back for this moment, such a press does nothing.
        /// </remarks>
        protected void Hold()
        {
            Held = true;
            _arming.Stop();
            _arming.Start();
        }

        /// <summary>Ends the moment held back, and takes no focus.</summary>
        private void EndHold()
        {
            _arming.Stop();
            Held = false;
            HeldBackOver();
        }

        /// <summary>Enables Approve, as far as the dialog lets it.</summary>
        protected virtual void HeldBackOver()
        {
        }

        /// <summary>
        /// Ends a moment held back now, as its timer does once <see cref="ApproveHeldBack"/> has
        /// passed, and does nothing while no moment is held back.
        /// </summary>
        /// <remarks>
        /// Internal so that a test of what follows the moment does not wait the moment out: the
        /// timer still ends a moment no test ends, and a test of the moment's own length waits
        /// for it.
        /// </remarks>
        internal void EndHeldBack()
        {
            if (_arming.Enabled)
            {
                EndHold();
            }
        }

        /// <summary>
        /// Every key pressed on the dialog goes nowhere while a press is held back,
        /// <see cref="Hold"/>, but Enter and Escape: asked here before the key reaches the window
        /// it is typed on, so that no letter, with Alt or without, presses a button by its
        /// mnemonic, and neither Tab nor an arrow moves the focus.
        /// </summary>
        /// <remarks>
        /// **Enter and Escape refuse, as they do wherever the focus is**, <see cref="ProcessDialogKey"/>:
        /// a         /// refusal grants nothing, and either key refuses whatever the dialog shows, so that a
        /// press of either means on the dialog now what it meant on the dialog before. A list
        /// opened in that moment by a click, which takes either key for itself, takes neither
        /// until the moment has passed, <see cref="ProcessKeyPreview"/>.
        /// </remarks>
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
        /// A letter the dialog would answer as a mnemonic, typed on a control that leaves letters
        /// to the dialog, goes nowhere while a press is held back: the letter of Refuse refused
        /// there, and the letter of Refresh pressed Refresh, typed on a focused button or with Alt.
        /// </summary>
        protected override bool ProcessDialogChar(char charCode)
        {
            return WindowHandlers.Run(
                "a letter held back on an approval dialog could not be handled",
                () => Held || base.ProcessDialogChar(charCode),
                true);
        }

        /// <summary>
        /// Every key that reaches the window it is typed on goes nowhere while a press is held
        /// back, <see cref="Hold"/>: Space on a button or a box among them.
        /// </summary>
        protected override bool ProcessKeyPreview(ref Message m)
        {
            if (Held && KeyMessages.Contains(m.Msg))
            {
                return true;
            }

            return base.ProcessKeyPreview(ref m);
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

        /// <summary>
        /// The messages of a key reaching a window: a key down and up, and the letter it types,
        /// each with Alt or without it.
        /// </summary>
        private static readonly int[] KeyMessages = { 0x0100, 0x0101, 0x0102, 0x0104, 0x0105, 0x0106 };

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
                if (Held)
                {
                    _arming.Start();
                }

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
