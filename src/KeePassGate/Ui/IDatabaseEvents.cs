using System;

namespace KeePassGate.Ui
{
    /// <summary>
    /// Identifies the database an event is about by the file it came from, and by the database
    /// itself where the event has it.
    /// </summary>
    public sealed class GateDatabaseEventArgs : EventArgs
    {
        private readonly string _path;
        private readonly bool _locking;
        private readonly object _database;

        public GateDatabaseEventArgs(string path, bool locking)
            : this(path, locking, null)
        {
        }

        public GateDatabaseEventArgs(string path, bool locking, object database)
        {
            _path = path ?? string.Empty;
            _locking = locking;
            _database = database;
        }

        /// <summary>
        /// The database opened, unlocked or saved, compared by reference alone, or null for a close.
        /// </summary>
        /// <remarks>
        /// **This tells apart two databases that name no file.** A database never saved has the
        /// empty path, which every such database shares, so what is owed to one database of them is
        /// found by the database itself. Typed as an object so that nothing of this seam names
        /// KeePass. A close carries none, for the reason <see cref="Path"/> gives.
        /// </remarks>
        public object Database
        {
            get { return _database; }
        }

        /// <summary>
        /// The file, which is the only thing both halves of a lock have in common.
        /// </summary>
        /// <remarks>
        /// Not the database object. By the time KeePass reports that a file has closed, the
        /// database it closed has been cleared, and the path is what is left to recognize it by
        /// when the same file is opened again.
        /// </remarks>
        public string Path
        {
            get { return _path; }
        }

        /// <summary>
        /// True when this close is a lock, false when the database is really being closed.
        /// </summary>
        /// <remarks>
        /// The difference is everything here. A lock keeps the gate key and the responder so the
        /// gate can answer, and a close drops both because there is nothing left to answer for.
        /// </remarks>
        public bool IsLocking
        {
            get { return _locking; }
        }
    }

    /// <summary>
    /// KeePass opening, locking and closing databases, without KeePass in the signature.
    /// </summary>
    /// <remarks>
    /// The seam that lets lock and unlock be tested without a password manager, and the same shape
    /// as <see cref="IWindowEventSource"/>. All four events arrive on the user interface thread.
    /// </remarks>
    public interface IDatabaseEvents
    {
        /// <summary>A database was opened, which is also what an unlock is.</summary>
        event EventHandler<GateDatabaseEventArgs> Opened;

        /// <summary>
        /// A database is about to be closed or locked, and can still be read.
        /// </summary>
        /// <remarks>
        /// Carries nothing, because what it is for is reading every open database once more, and
        /// which of them is going does not change that. It may be followed by nothing at all:
        /// KeePass lets the close be canceled after this.
        /// </remarks>
        event EventHandler Closing;

        /// <summary>A database was closed, which is also what a lock is.</summary>
        event EventHandler<GateDatabaseEventArgs> Closed;

        /// <summary>
        /// A database was saved, which is also where a synchronize ends.
        /// </summary>
        /// <remarks>
        /// A merge can bring content into a database that is already open, and KeePass announces a
        /// synchronize only by the save it finishes with. So this is the first moment the plugin
        /// hears that its store may hold something it did not before. It names the file of the
        /// database saved and carries the database itself, so that what is owed to a single
        /// database is settled for that database alone, a database never saved among them.
        /// </remarks>
        event EventHandler<GateDatabaseEventArgs> Saved;
    }
}
