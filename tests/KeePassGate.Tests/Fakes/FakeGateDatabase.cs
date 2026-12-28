using System.Windows.Forms;
using KeePassGate.Ui;

namespace KeePassGate.Tests.Fakes
{
    /// <summary>A database for the panel to work on, with no KeePass behind it.</summary>
    internal sealed class FakeGateDatabase : IGateDatabase
    {
        public FakeGateDatabase()
        {
            IsOpen = true;
            Name = "Invented Vault";
        }

        public bool IsOpen { get; set; }

        /// <summary>The number of times the database was marked as modified.</summary>
        /// <remarks>
        /// The count moves for a panel handed this database itself, and when
        /// `PendingDatabase.Apply` replays a dialog's OK onto it. It never moves for a panel behind
        /// the `PendingDatabase` the factory gives it, whose own mark does nothing.
        /// </remarks>
        public int MarkedModifiedCount { get; private set; }

        /// <summary>The plugin's store, in memory.</summary>
        public MemoryStore Records { get; } = new MemoryStore();

        public KeePassGate.Store.IGateStore Store
        {
            get { return Records; }
        }

        /// <summary>
        /// The name a screen shows for the database. Invented, like everything else in a test.
        /// </summary>
        public string Name { get; set; }

        /// <summary>
        /// The nodes the rules are counted over. Settable, because most tests have no tree at all
        /// and the ones that do are about what is counted in it.
        /// </summary>
        public KeePassGate.Acl.IRuledNodes Nodes { get; set; }

        /// <summary>The database's history limit, KeePass's own default of 10 unless a test sets another.</summary>
        public int? HistoryLimit { get; set; } = 10;

        /// <summary>The database's history size limit, KeePass's own default of 6 MB unless a test sets another.</summary>
        public long? HistorySizeLimit { get; set; } = 6 * 1024 * 1024;

        /// <summary>The limits a dialog shows, or null, the default, for a database open on none.</summary>
        public HistoryLimits ShownHistory { get; set; }

        /// <summary>
        /// The exception that marking the database as modified throws, or null for a mark that
        /// works. It stands for the failure nobody predicted, which the handlers that catch
        /// everything have to count.
        /// </summary>
        public System.Exception MarkThrows { get; set; }

        public void MarkModified()
        {
            if (MarkThrows != null)
            {
                throw MarkThrows;
            }

            MarkedModifiedCount++;
        }
    }

    /// <summary>Hands the same database to every dialog, or none at all.</summary>
    internal sealed class FakeDatabaseSource : IGateDatabaseSource
    {
        private readonly IGateDatabase _database;

        public FakeDatabaseSource(IGateDatabase database)
        {
            _database = database;
        }

        public IGateDatabase ForDialog(Form dialog)
        {
            return _database;
        }
    }

    /// <summary>An operator who always gives the same answer, and remembers being asked.</summary>
    internal sealed class FakePrompt : IOperatorPrompt
    {
        private readonly bool _answer;

        public FakePrompt(bool answer)
        {
            _answer = answer;
        }

        public int Asked { get; private set; }

        public string LastQuestion { get; private set; }

        /// <summary>
        /// The news of the last <see cref="Tell"/>, or null when nothing has been told.
        /// </summary>
        public string LastNews { get; private set; }

        /// <summary>The number of times <see cref="Tell"/> was called.</summary>
        public int Told { get; private set; }

        public bool Confirm(string title, string question)
        {
            Asked++;
            LastQuestion = question;
            return _answer;
        }

        public void Tell(string title, string news)
        {
            Told++;
            LastNews = news;
        }
    }
}
