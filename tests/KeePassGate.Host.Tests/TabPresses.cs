using System.Windows.Forms;
using KeePassGate.Audit;
using KeePassGate.Bridge;
using KeePassGate.Diagnostics;
using KeePassGate.Pairing;
using KeePassGate.Pipeline;
using KeePassGate.Ui;
using KeePassLib;

namespace KeePassGate.Host.Tests
{
    /// <summary>
    /// A press on the KPG tab of a database settings dialog over a real database, and the dialog's
    /// OK, through the factory the plugin builds and the writer given, so that what the OK does to
    /// the plugin's memory is done as the plugin does it.
    /// </summary>
    /// <remarks>
    /// **Over a plain form**, as `TabOkBesideOwnSaveTests` attaches the tab to a plain form:
    /// KeePass's own settings dialog cannot be shown in this process, and a form never shown
    /// raises no `FormClosed` of its own, so the OK is <see cref="KeePassDialogs.Accept"/>.
    /// </remarks>
    internal static class TabPresses
    {
        /// <summary>
        /// Start store again on the Certificate Authority page, confirmed, then OK, with the
        /// approvals held for a retry the plugin's one book.
        /// </summary>
        public static void StartStoreAgainAndOk(PwDatabase database, DatabaseWriter writer, ApprovalBook approvals)
        {
            var factory = new AuthorityPanelFactory(
                new TheDatabase(new OpenDatabase(database, null, writer, NullGateLog.Instance)),
                new AgreeingPrompt(),
                NullGateLog.Instance,
                null,
                null,
                null,
                new AdmissionAudit(NullGateAudit.Instance),
                new SessionRefusals(),
                approvals);

            using (var dialog = new Form())
            using (var panel = (AuthorityPanel)factory.CreatePanel(dialog))
            {
                panel.StartStoreAgain();
                KeePassDialogs.Accept(dialog);
            }
        }
    }

    /// <summary>Answers the same database whatever the dialog.</summary>
    internal sealed class TheDatabase : IGateDatabaseSource
    {
        private readonly IGateDatabase _database;

        public TheDatabase(IGateDatabase database)
        {
            _database = database;
        }

        public IGateDatabase ForDialog(Form dialog)
        {
            return _database;
        }
    }

    /// <summary>An operator who agrees to every question the KPG tab asks.</summary>
    internal sealed class AgreeingPrompt : IOperatorPrompt
    {
        public bool Confirm(string title, string question)
        {
            return true;
        }

        public void Tell(string title, string news)
        {
        }
    }
}
