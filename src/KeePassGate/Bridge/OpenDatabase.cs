using System;
using System.Collections.Generic;
using System.Reflection;
using System.Windows.Forms;
using KeePassLib;
using KeePassGate.Authority;
using KeePassGate.Diagnostics;
using KeePassGate.Store;
using KeePassGate.Ui;

namespace KeePassGate.Bridge
{
    /// <summary>One open KeePass database, as the plugin's screens see it.</summary>
    public sealed class OpenDatabase : IGateDatabase
    {
        private readonly PwDatabase _database;
        private readonly Action _changed;
        private readonly DatabaseWriter _writer;
        private readonly IGateLog _log;

        public OpenDatabase(PwDatabase database)
            : this(database, null)
        {
        }

        /// <summary>
        /// The same, and able to tell the host that the database has changed.
        /// </summary>
        /// <param name="changed">
        /// Run after the database is marked, to let the host show it on screen. Optional, because
        /// everything above this interface is testable without a window to repaint.
        /// </param>
        public OpenDatabase(PwDatabase database, Action changed)
            : this(database, changed, null, null)
        {
        }

        /// <summary>The same, and able to write into the plugin's store through the writer.</summary>
        /// <param name="writer">
        /// The writer every write into the store goes through, or null for a database the plugin
        /// only reads: a write is then refused.
        /// </param>
        public OpenDatabase(PwDatabase database, Action changed, DatabaseWriter writer, IGateLog log)
            : this(database, changed, writer, log, null)
        {
        }

        /// <summary>The same, open on this Database Settings dialog, whose Advanced tab <see cref="ShownHistory"/> reads.</summary>
        public OpenDatabase(PwDatabase database, Action changed, DatabaseWriter writer, IGateLog log, Form dialog)
        {
            if (database == null)
            {
                throw new ArgumentNullException(nameof(database));
            }

            _database = database;
            _changed = changed;
            _writer = writer;
            _log = log ?? NullGateLog.Instance;
            _dialog = dialog;
        }

        private readonly Form _dialog;

        /// <summary>
        /// The plugin's store in this database, read afresh and written through the writer's
        /// questions, `STORE.md` §627, and refused where this was given no writer.
        /// </summary>
        /// <remarks>
        /// Built on each read rather than remembered, so a database locked and opened again is read
        /// as it is now.
        /// </remarks>
        public IGateStore Store
        {
            get
            {
                var holding = _writer == null ? null : new Func<PwEntry, string>(_writer.Holding);
                return new Through(_database, new KdbxStore(_database, GateVersion.Current, _log, holding), _writer);
            }
        }

        public bool IsOpen
        {
            get { return _database.IsOpen && _database.RootGroup != null; }
        }

        /// <summary>
        /// KeePass's name for this database: the name it was given, or the file it came from when
        /// it was given none. A screen naming a database by its fingerprint alone is asking the
        /// operator to recognize sixteen hexadecimal characters.
        /// </summary>
        /// <remarks>
        /// The file's name as every other place naming a database takes it,
        /// <see cref="KeePassPaths.FileName"/>. `System.IO.Path` refuses a character Windows
        /// forbids in a path, and a URL KeePass opens over WebDAV or FTP may hold one: the name
        /// threw, and the authority chooser asking about that database failed as an incident
        /// without asking anybody.
        /// </remarks>
        public string Name
        {
            get
            {
                if (!string.IsNullOrEmpty(_database.Name))
                {
                    return _database.Name;
                }

                var path = _database.IOConnectionInfo == null ? null : _database.IOConnectionInfo.Path;
                return string.IsNullOrEmpty(path) ? string.Empty : KeePassPaths.FileName(path);
            }
        }

        /// <summary>Every group and entry, for the one count that is not about a single node.</summary>
        public Acl.IRuledNodes Nodes
        {
            get { return new DatabaseNodes(_database); }
        }

        /// <summary>
        /// `PwDatabase.HistoryMaxItems` as KeePass applies it: every value below 0 keeps every
        /// item, and 0 keeps none, `OpenDatabaseTests`.
        /// </summary>
        /// <remarks>
        /// **Read at every asking**, so that a limit changed on the Advanced tab of Database
        /// Settings shows at the Store page's next drawing once that dialog's OK has written it,
        /// which for a limit switched off is -1.
        /// </remarks>
        public int? HistoryLimit
        {
            get { return _database.HistoryMaxItems < 0 ? (int?)null : _database.HistoryMaxItems; }
        }

        /// <summary>
        /// `PwDatabase.HistoryMaxSize` as KeePass applies it: every value below 0 keeps any size,
        /// and 0 keeps no item, `OpenDatabaseTests`. Read at every asking, as the item limit is.
        /// </summary>
        public long? HistorySizeLimit
        {
            get { return _database.HistoryMaxSize < 0 ? (long?)null : _database.HistoryMaxSize; }
        }

        /// <summary>
        /// The limits the dialog's Advanced tab shows, as its OK would write them, or null where
        /// this is open on no dialog or a control is not found, `IGateDatabase.ShownHistory`.
        /// </summary>
        /// <remarks>
        /// **Read and never changed, and nothing is subscribed to them.** A check box answers
        /// `Checked` with no side effect. A number box is read by its `Text`, never its `Value`:
        /// asking `Value` while an edit is pending commits it, raising `ValueChanged` and putting the
        /// box's own form of the number back over what is typed, measured on .NET Framework 4.8,
        /// `FINDINGS.md`. The text is read as the box itself reads it, a decimal number in the
        /// current culture held to its minimum and maximum, and cut to a whole number as the
        /// dialog's OK casts it; a text that does not read leaves that limit on the database's own
        /// setting, since what OK would make of it is the box's last value, which only `Value`
        /// answers. A limit typed, left and then cleared is therefore missed: OK writes the value
        /// typed. The size limit is in whole MB of 1,048,576 bytes, as OK writes it.
        /// </remarks>
        public HistoryLimits ShownHistory
        {
            get
            {
                if (_dialog == null)
                {
                    return null;
                }

                var itemsOn = Control<CheckBox>(KeePassContract.DatabaseSettingsFormHistoryItemsCheckField);
                var items = Control<NumericUpDown>(KeePassContract.DatabaseSettingsFormHistoryItemsNumberField);
                var sizeOn = Control<CheckBox>(KeePassContract.DatabaseSettingsFormHistorySizeCheckField);
                var size = Control<NumericUpDown>(KeePassContract.DatabaseSettingsFormHistorySizeNumberField);
                if (itemsOn == null || items == null || sizeOn == null || size == null)
                {
                    return null;
                }

                var typedItems = Typed(items);
                var typedSize = Typed(size);
                return new HistoryLimits(
                    !itemsOn.Checked ? null : typedItems == null ? HistoryLimit : (int?)(int)typedItems.Value,
                    !sizeOn.Checked ? null : typedSize == null ? HistorySizeLimit : (long?)((long)typedSize.Value * Megabyte));
            }
        }

        private const long Megabyte = 1024 * 1024;

        /// <summary>A control of the dialog's by the name of the field KeePass holds it in, or null where there is none of that type.</summary>
        private T Control<T>(string field)
            where T : Control
        {
            try
            {
                var found = _dialog.GetType().GetField(field, BindingFlags.NonPublic | BindingFlags.Instance);
                return found == null ? null : found.GetValue(_dialog) as T;
            }
            catch (Exception error) when (Expected.OfReflection(error))
            {
                _log.Error("the settings dialog's " + field + " could not be read", error);
                return null;
            }
        }

        /// <summary>
        /// The number typed into a number box, held to the box's bounds and cut to a whole number,
        /// or null where the text is not a number.
        /// </summary>
        private static decimal? Typed(NumericUpDown box)
        {
            decimal typed;
            if (!decimal.TryParse(box.Text, System.Globalization.NumberStyles.Number, System.Globalization.CultureInfo.CurrentCulture, out typed))
            {
                return null;
            }

            return decimal.Truncate(Math.Max(box.Minimum, Math.Min(box.Maximum, typed)));
        }

        /// <summary>
        /// Record that the database has changed, and let the host show it.
        /// </summary>
        /// <remarks>
        /// **Setting the flag is not enough, and the gap is the whole defect.** KeePass paints its
        /// title bar and its toolbar from what it last knew, so a database this plugin marked
        /// looked exactly like one with nothing to save. An operator reading that window
        /// reasonably concludes the change is already on disk, and closes without saving.
        ///
        /// This still does not save. It stops the window from disagreeing with the database behind
        /// it, which is what makes the notice on the tab worth reading.
        /// </remarks>
        public void MarkModified()
        {
            _database.Modified = true;

            if (_changed != null)
            {
                _changed();
            }
        }
    }

    /// <summary>
    /// A database's store, read as it stands and written only through the writer, which asks
    /// first what every write asks, `STORE.md` §627.
    /// </summary>
    internal sealed class Through : IGateStore
    {
        private readonly PwDatabase _database;
        private readonly KdbxStore _store;
        private readonly DatabaseWriter _writer;

        public Through(PwDatabase database, KdbxStore store, DatabaseWriter writer)
        {
            _database = database;
            _store = store;
            _writer = writer;
        }

        public StoreReading Read()
        {
            return _store.Read();
        }

        public StoreWritten Write(IReadOnlyList<StoreAct> acts)
        {
            return _writer == null
                ? StoreWritten.Refused(NoWriter)
                : _writer.ByOperator(_database, () => _store.Write(acts));
        }

        /// <summary>
        /// The reason the writer refuses every write of the operator's in this session, or null.
        /// </summary>
        public string Unwritable
        {
            get { return _writer == null ? NoWriter : _writer.Unwritable; }
        }

        public int Line
        {
            get { return _store.Line; }
        }

        private const string NoWriter = "this database is open without a way to write to it";
    }

    /// <summary>
    /// Finds the database behind KeePass's database settings dialog.
    /// </summary>
    /// <remarks>
    /// Through reflection, deliberately. The plugin then degrades to "no database" on a KeePass
    /// that has renamed the property, rather than failing to load at all, and the host tests assert
    /// the name against the KeePass actually installed so the degradation is never a surprise.
    /// </remarks>
    public sealed class DialogDatabases : IGateDatabaseSource
    {
        private readonly IGateLog _log;
        private readonly Action _changed;
        private readonly DatabaseWriter _writer;

        public DialogDatabases(IGateLog log)
            : this(log, null, null)
        {
        }

        /// <summary>
        /// The same, and finding databases able to tell the host that they have changed, and to
        /// write into their stores through the writer.
        /// </summary>
        /// <param name="changed">Handed to every database found, so a change shows on screen.</param>
        /// <param name="writer">
        /// The writer every write into a database's store goes through, or null.
        /// </param>
        public DialogDatabases(IGateLog log, Action changed, DatabaseWriter writer)
        {
            _log = log ?? NullGateLog.Instance;
            _changed = changed;
            _writer = writer;
        }

        public IGateDatabase ForDialog(Form dialog)
        {
            if (dialog == null)
            {
                return null;
            }

            try
            {
                var property = dialog.GetType().GetProperty(
                    KeePassContract.DatabaseSettingsFormDatabaseProperty,
                    BindingFlags.Public | BindingFlags.Instance);

                if (property == null)
                {
                    _log.Warn("the settings dialog has no " +
                              KeePassContract.DatabaseSettingsFormDatabaseProperty + " property");
                    return null;
                }

                var database = property.GetValue(dialog, null) as PwDatabase;
                if (database == null)
                {
                    _log.Warn("the settings dialog is not editing a database");
                    return null;
                }

                return new OpenDatabase(database, _changed, _writer, _log, dialog);
            }
            catch (Exception error) when (Expected.OfReflection(error))
            {
                _log.Error("the dialog's database could not be reached", error);
                return null;
            }
        }
    }
}
