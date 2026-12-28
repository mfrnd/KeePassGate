using System;
using KeePass.Forms;
using KeePassLib;
using KeePassLib.Serialization;

namespace KeePassGate.Bridge
{
    /// <summary>
    /// The plugin's own save of a database through KeePass, with what KeePass reports of it: the
    /// save landed or not, and the database was changed by anybody else while it ran.
    /// </summary>
    /// <remarks>
    /// **KeePass answers neither.** `MainForm.SaveDatabase` returns nothing, and
    /// `PwDatabase.Modified` answers both questions with one flag: it is down after a save that
    /// landed, whatever was changed behind the point the save had reached, and up after a save
    /// that landed where a trigger or another plugin changed the database once it was written.
    ///
    /// **So the flag is lowered as KeePass opens the file to write it, and raised by nobody but
    /// others until the save ends.** Until then it stays up, for the triggers and the other plugins
    /// KeePass raises its events to before it writes, and a change made that early is in the file.
    /// Found up afterwards, inside the save or at its end, the flag means that something else
    /// changed the database: a command chosen from a KeePass menu that was open as the save began,
    /// a dialog's OK handled while the save pumps, a trigger, another plugin's handler. KeePass
    /// raises `UIStateUpdated` for its own commands, and that is where the flag is read while the
    /// save runs, since the write of the file lowers it again. A command that raises no event is
    /// not seen here, and the dialog of the one that is known is watched, `GroupDialogs`. An event
    /// before the write counts where the save did not land, since no file holds that change, but for
    /// the one KeePass raises at the end of every save, just before `FileSaved`.
    ///
    /// **The first file KeePass opens to write is taken for the database's**, `IOAccessPre`: a
    /// transaction writes it under a name of its own. Another file written first, by a trigger,
    /// lowers the flag earlier and costs a trigger after it the condition on unsaved changes.
    ///
    /// **It landed where the database holds a new hash of its file**, read as KeePass reports a
    /// save, `FileSaved`, before it closes the database, which takes the hash away, and at the end.
    /// A copy saved to another file is reported alike and puts the hash back; a synchronize KeePass
    /// runs in place of the save, and a save whose end threw before KeePass could report it, are
    /// reported by nothing.
    ///
    /// **Raised again before KeePass closes the database**, unless the save landed by then and
    /// nothing else changed it, so that a trigger with Close active database has KeePass ask about
    /// the changes as it always does.
    ///
    /// On KeePass's thread throughout, and none of the handlers can throw.
    /// </remarks>
    public sealed class OwnSave : IOwnSave
    {
        private readonly MainForm _window;
        private readonly Action<PwDatabase> _save;
        private PwDatabase _saving;
        private int _thread;
        private byte[] _hash;
        private bool _writing;
        private int _updates;

        /// <summary>A save made through KeePass's main window.</summary>
        /// <param name="window">The window whose events report on the save.</param>
        /// <param name="save">Saves a database through that window.</param>
        public OwnSave(MainForm window, Action<PwDatabase> save)
        {
            if (window == null)
            {
                throw new ArgumentNullException(nameof(window));
            }

            if (save == null)
            {
                throw new ArgumentNullException(nameof(save));
            }

            _window = window;
            _save = save;
        }

        public bool Landed { get; private set; }

        public bool Changed { get; private set; }

        private bool Written
        {
            get { return _saving.IsOpen && !ReferenceEquals(_saving.HashOfFileOnDisk, _hash); }
        }

        /// <summary>
        /// Saves the database, and leaves its modified flag up only where the save did not land.
        /// </summary>
        public void Save(PwDatabase database)
        {
            if (database == null)
            {
                throw new ArgumentNullException(nameof(database));
            }

            Landed = false;
            Changed = false;
            _saving = database;
            _hash = database.HashOfFileOnDisk;
            _thread = Environment.CurrentManagedThreadId;
            _writing = false;
            _updates = 0;

            IOConnection.IOAccessPre += OnAccess;
            _window.UIStateUpdated += OnUpdated;
            _window.FileSaved += OnSaved;
            _window.FileClosingPre += OnClosing;
            try
            {
                _save(database);
            }
            finally
            {
                IOConnection.IOAccessPre -= OnAccess;
                _window.UIStateUpdated -= OnUpdated;
                _window.FileSaved -= OnSaved;
                _window.FileClosingPre -= OnClosing;

                if (database.IsOpen)
                {
                    Landed |= Written;
                    Changed |= Landed ? database.Modified : _updates > 0 || (_writing && database.Modified);
                    database.Modified = !Landed;
                }

                _saving = null;
            }
        }

        /// <summary>Raised on whichever thread opens a file.</summary>
        private void OnAccess(object sender, IOAccessEventArgs e)
        {
            if (Environment.CurrentManagedThreadId == _thread && !_writing && e.Type == IOAccessType.Write)
            {
                _writing = true;
                _saving.Modified = false;
            }
        }

        private void OnUpdated(object sender, EventArgs e)
        {
            if (_writing)
            {
                Changed |= _saving.Modified;
            }
            else
            {
                _updates++;
            }
        }

        private void OnSaved(object sender, FileSavedEventArgs e)
        {
            Landed |= ReferenceEquals(e.Database, _saving) && Written;
            if (!_writing)
            {
                // The redraw of the save that ended here, and nobody's change.
                _updates--;
            }
        }

        private void OnClosing(object sender, FileClosingEventArgs e)
        {
            if (ReferenceEquals(e.Database, _saving))
            {
                Landed |= Written;
                _saving.Modified |= !Landed || Changed;
            }
        }
    }
}
