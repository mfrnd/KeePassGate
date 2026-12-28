using System.Windows.Forms;

namespace KeePassGate.Ui
{
    /// <summary>
    /// Asking the person in front of the screen to confirm something they cannot undo.
    /// </summary>
    /// <remarks>
    /// An interface so that a test can answer without a human, and so that the one place a dialog
    /// is raised stays visible. These prompts are never reached from an API request; the two
    /// requests that do put a window up, pairing and renewal, go through `PairingApprovalPrompt`,
    /// `DESIGN.md` §119. These are reached from something the operator has just done, a standing
    /// answer given on the renewal dialog that was not kept as given among it, or once at startup
    /// when the gate could not take its port.
    /// </remarks>
    public interface IOperatorPrompt
    {
        /// <summary>True when the operator agrees. Anything else, including closing the box, is no.</summary>
        bool Confirm(string title, string question);

        /// <summary>
        /// Tells the operator something there is no answer to, and waits for them to acknowledge it.
        /// </summary>
        /// <remarks>
        /// For an outcome that lasts and that no answer given here would change, such as a port the
        /// gate could not take or a choice of the operator's that could not be kept. A line in the
        /// log alone would not reach the operator, who is in front of the screen.
        /// </remarks>
        void Tell(string title, string news);
    }

    /// <summary>The real one.</summary>
    public sealed class MessageBoxPrompt : IOperatorPrompt
    {
        public bool Confirm(string title, string question)
        {
            // Owned by whatever is in front, the way KeePass's own `MessageService` does it. An
            // ownerless box raised from inside a modal dialog can be ordered behind it, leaving the
            // operator with a dialog that will not respond and nothing to explain it.
            return MessageBox.Show(
                Form.ActiveForm,
                question,
                title,
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning,
                MessageBoxDefaultButton.Button2) == DialogResult.Yes;
        }

        public void Tell(string title, string news)
        {
            // Owned for the reason `Confirm` gives. With nothing in front, which is a KeePass that
            // is minimized or in the tray, the owner is null and the box is a window of its own.
            MessageBox.Show(Form.ActiveForm, news, title, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }
}
