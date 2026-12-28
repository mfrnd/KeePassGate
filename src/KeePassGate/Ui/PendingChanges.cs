using System;
using System.Collections.Generic;
using System.Linq;
using KeePassGate.Acl;
using KeePassGate.Authority;
using KeePassGate.Diagnostics;
using KeePassGate.Pairing;
using KeePassGate.Store;

namespace KeePassGate.Ui
{
    /// <summary>
    /// A database that is holding changes until the dialog they were made on is accepted.
    /// </summary>
    /// <remarks>
    /// Asked by the one screen that has to care. Everything else on the tab reads and writes as
    /// though the database were the database, which is the point of the decorator; the clients page
    /// is different because what it invites somebody into is answered by the gate, out of the live
    /// file, and the gate cannot see anything that is still waiting here.
    /// </remarks>
    public interface IPendingChanges
    {
        /// <summary>Whether anything at all is waiting for the dialog's OK.</summary>
        bool Waiting { get; }

        /// <summary>Whether an act about a profile name is waiting: a name added or removed.</summary>
        bool ProfilesWaiting { get; }

        /// <summary>
        /// Whether an act of the authority's is waiting on the plugin's store: an authority made,
        /// replaced or deleted. A client revoked is not such an act, since it leaves the authority
        /// a pairing is answered by as it is.
        /// </summary>
        bool AuthorityWaiting { get; }

        /// <summary>Whether a store started again is waiting on the plugin's store, `STORE.md` §632.</summary>
        bool StartWaiting { get; }

        /// <summary>
        /// Whether a seal of the store is waiting, `STORE.md` §625, and no act beside it makes,
        /// replaces or deletes an authority: what the clients page names as waiting then.
        /// </summary>
        bool SealWaiting { get; }

        /// <summary>Whether a store kept is waiting on the plugin's store, `STORE.md` §649.</summary>
        bool KeepWaiting { get; }

        /// <summary>
        /// The reason a store is not kept and not sealed again now, or null where it can be: each
        /// is the first press on the dialog, `STORE.md` §625 and §649.
        /// </summary>
        string WithheldFirst { get; }

        /// <summary>
        /// The store a press of Compact store would be composed over at OK, read for the caller to
        /// let go, or null where a press would write nothing at OK, `STORE.md` §643.
        /// </summary>
        /// <remarks>
        /// **The database's own store, and not the store as the acts held leave it**: a
        /// compaction is written before every act held, `PendingRecords`, and composed again at OK
        /// over the store as it stands then. Read with the acts beside it, the summary entry their
        /// write would add names the live summary entry as replaced, which the write at OK never
        /// makes. **None where a compaction, a seal or a start waits**: a second compaction takes
        /// the place of the first, and the seal's write and the start's leave a compaction out.
        /// </remarks>
        StoreReading ReadCompactionGround();
    }

    /// <summary>
    /// A database whose changes are held until the dialog they were made on is accepted.
    /// </summary>
    /// <remarks>
    /// **This reverses a decision, and the reason is what an operator expects a dialog to mean.**
    /// Every button on the KPG tab used to write at once and mark the database as having something
    /// to save. That was safe, because KeePass's database settings dialog keeps no copy of anything
    /// the tab wrote and therefore never undid any of it, and it was wrong anyway: a dialog with OK
    /// and Cancel on it tells the operator that nothing has happened yet, and a tab inside it that
    /// has already acted is lying about the buttons around it. Cancel now means Cancel.
    ///
    /// **A decorator rather than a change to the pages**, so that nothing above this knows. Each
    /// page reads and writes exactly as it did, through the same seams; what it is holding is a
    /// buffer, and the dialog's result decides whether it is applied or dropped. Nothing on the tab
    /// changes the tree, so its groups and entries are read straight through.
    ///
    /// **Everything the tab writes is the plugin's store's**, `STORE.md` §615 to §618: the
    /// authority, the admissions, the revocations, the profile names and the lifts of a standing
    /// answer to a renewal, written by the acts the buffer holds. Each act is composed again at OK
    /// against the store as it stands, so a pairing that landed while the dialog was open, a name
    /// it added and an answer the renewal dialog wrote under the dialog are each kept, and a
    /// Recreate, a Delete and a revocation delete in their own write every admission they refuse,
    /// `STORE.md` §627. A lift names what the page showed at its press and nothing else, so a
    /// refusal that arrived under the dialog stands at OK.
    /// </remarks>
    public sealed class PendingDatabase : IGateDatabase, IPendingChanges
    {
        private readonly IGateDatabase _database;
        private readonly PendingRecords _records;
        private readonly IGateLog _log;

        public PendingDatabase(IGateDatabase database, IGateLog log)
        {
            if (database == null)
            {
                throw new ArgumentNullException(nameof(database));
            }

            _database = database;
            _log = log ?? NullGateLog.Instance;

            // The store is asked for on every access rather than taken once here. A database that
            // is locked and opened again while this dialog is up comes back with a different root
            // group behind the same handle, and a store captured in a constructor would go on
            // reading and writing the group that was replaced. `OpenDatabaseTargets` rebuilds its
            // own per read for the same reason.
            _records = new PendingRecords(() => database.Store);
        }

        public bool IsOpen
        {
            get { return _database.IsOpen; }
        }

        public string Name
        {
            get { return _database.Name; }
        }

        /// <summary>The plugin's store with the acts pressed on the dialog beside it.</summary>
        public IGateStore Store
        {
            get { return _records; }
        }

        /// <summary>
        /// The live tree, read through: nothing on the tab changes a group or an entry of the
        /// operator's.
        /// </summary>
        public IRuledNodes Nodes
        {
            get { return _database.Nodes; }
        }

        /// <summary>The live database's history limit, read through: nothing on the tab writes it.</summary>
        public int? HistoryLimit
        {
            get { return _database.HistoryLimit; }
        }

        /// <summary>The live database's history size limit, read through: nothing on the tab writes it.</summary>
        public long? HistorySizeLimit
        {
            get { return _database.HistorySizeLimit; }
        }

        /// <summary>The limits the dialog shows, read through: nothing on the tab writes them.</summary>
        public HistoryLimits ShownHistory
        {
            get { return _database.ShownHistory; }
        }

        /// <summary>Whether anything is waiting for the dialog's OK.</summary>
        public bool Waiting
        {
            get { return _records.Waiting; }
        }

        /// <summary>Whether an act about a profile name is waiting on the plugin's store.</summary>
        public bool ProfilesWaiting
        {
            get { return _records.Acts.Any(act => ProfileActs.About(act) != null); }
        }

        /// <summary>
        /// Whether an act of the authority's is waiting on the plugin's store: an act holding an
        /// authority or a retirement among its records.
        /// </summary>
        public bool AuthorityWaiting
        {
            get
            {
                // The seal as well: a code made while it waits would pair against a store the
                // gate does not serve until OK, `STORE.md` §625.
                return _records.Acts.Any(act => act.Seals || act.Keeps || Changes(act));
            }
        }

        /// <summary>
        /// Whether a store kept is waiting on the plugin's store, `STORE.md` §649: a code made
        /// while it waits would pair against a store the gate does not serve until OK.
        /// </summary>
        public bool KeepWaiting
        {
            get { return _records.Acts.Any(act => act.Keeps); }
        }

        /// <summary>
        /// The reason no store is kept and none is sealed again while acts wait, or null.
        /// </summary>
        public string WithheldFirst
        {
            get { return _records.WithheldFirst; }
        }

        /// <summary>
        /// Whether a seal is waiting on the plugin's store, `STORE.md` §625, and no act holding an
        /// authority or a retirement beside it.
        /// </summary>
        public bool SealWaiting
        {
            get
            {
                var acts = _records.Acts;
                return acts.Any(act => act.Seals) && !acts.Any(Changes);
            }
        }

        /// <summary>Whether an act holds an authority or a retirement among its records.</summary>
        private static bool Changes(StoreAct act)
        {
            return act.Records.Any(record => record.Kind == StoreKinds.Authority || record.Kind == StoreKinds.Retired);
        }

        /// <summary>Whether a store started again is waiting on the plugin's store, `STORE.md` §632.</summary>
        public bool StartWaiting
        {
            get { return _records.Acts.Any(act => act.Starts); }
        }

        /// <summary>
        /// The database's own store, or null where a compaction, a seal or a start waits, as
        /// <see cref="IPendingChanges.ReadCompactionGround"/> has it.
        /// </summary>
        public StoreReading ReadCompactionGround()
        {
            return _records.Acts.Any(act => act.Compacts || act.Seals || act.Starts) ? null : _database.Store.Read();
        }

        /// <summary>Whether an act of this name is waiting on the plugin's store.</summary>
        public bool ActWaiting(string name)
        {
            return _records.Acts.Any(act => string.Equals(act.Name, name, StringComparison.Ordinal));
        }

        /// <summary>
        /// The acts the last <see cref="Apply"/> wrote into the plugin's store, in the order they
        /// were pressed; none where it wrote nothing: what the audit of the dialog's OK is
        /// written from.
        /// </summary>
        public IReadOnlyList<StoreAct> Landed { get; private set; } = Array.Empty<StoreAct>();

        /// <summary>
        /// The result of the seal the last <see cref="Apply"/> wrote, for the audit's line, or null
        /// where it wrote no seal, `STORE.md` §625.
        /// </summary>
        public SealLanded Sealed { get; private set; }

        /// <summary>
        /// The result of the start the last <see cref="Apply"/> wrote, for the audit's line, or
        /// null where it wrote no start, `STORE.md` §632.
        /// </summary>
        public StoreStarted Started { get; private set; }

        /// <summary>
        /// The result of the keep the last <see cref="Apply"/> wrote, with the keys it set aside,
        /// for the audit's line, or null where it wrote no keep, `STORE.md` §649.
        /// </summary>
        public StoreKeptStore Kept { get; private set; }

        /// <summary>
        /// The result of the compaction the last <see cref="Apply"/> wrote, with the counts of what
        /// it named, for the audit's line, or null where it wrote no compaction, `STORE.md` §643.
        /// </summary>
        public StoreCompacted Compacted { get; private set; }

        /// <summary>
        /// The names of the Adds held that OK would leave out now, because a removal of the name
        /// that the press did not see stands in the database, `STORE.md` §627, in the order
        /// pressed; none where the database is gone. Found as <see cref="Apply"/> finds them, by
        /// the acts composed against the store as it stands, and by reading alone.
        /// </summary>
        /// <remarks>
        /// The Profiles page's line gives this as the reason a name the last press added does not
        /// show, `DatabaseProfiles.Overtaken`: an addition never overrules a removal made apart.
        /// </remarks>
        public IReadOnlyList<string> OvertakenNow()
        {
            if (!_database.IsOpen || !_records.Waiting)
            {
                return Array.Empty<string>();
            }

            var held = _records.Acts;
            var composed = _records.Composed();
            var found = new List<string>();
            using (var live = _database.Store.Read())
            {
                for (var at = 0; at < composed.Count; at++)
                {
                    if (composed[at] == null && ProfileActs.Overtaken(live, held[at]))
                    {
                        found.Add(ProfileActs.About(held[at]));
                    }
                }
            }

            return found;
        }

        /// <summary>
        /// Ignored rather than deferred. A change marks the database when it actually reaches it,
        /// in <see cref="Apply"/>, because a database marked for a change that was then canceled is
        /// a database asking to be saved for nothing.
        /// </summary>
        /// <remarks>
        /// **A Cancel therefore leaves nothing to save.** On OK, KeePass's own handler for the
        /// settings dialog marks the database changed whatever the tab did, after the tab has
        /// applied what it held, so an OK that changed nothing still asks for a save.
        /// </remarks>
        public void MarkModified()
        {
            // Deliberately nothing. Only what `Apply` actually writes reaches the database, whoever
            // asked for a mark.
        }

        /// <summary>
        /// Writes everything that was waiting, and marks the database if anything landed.
        /// </summary>
        /// <param name="landed">
        /// Runs once the plugin's store holds what this wrote into it, and only where the store's
        /// write wrote anything: the audit lines of what the clients page ended are written there.
        /// An exception it throws reaches the caller once the buffer is let go. Null to run
        /// nothing.
        /// </param>
        /// <returns>True when the database now holds something it did not before.</returns>
        public bool Apply(Action landed = null)
        {
            Landed = Array.Empty<StoreAct>();
            Sealed = null;
            Started = null;
            Kept = null;
            Compacted = null;
            if (!_database.IsOpen)
            {
                // The database went away while the dialog was open, which is a locked or closed
                // KeePass. There is nothing to write to and nothing to be done about it.
                _log.Warn("the " + GateName.Product + " tab had changes to apply and the database was gone");
                Discard();
                return false;
            }

            // The plugin's store first, through the writer, `STORE.md` §627: each act held to the
            // store as it stands now. An act left out is named by the store's writer, and a write
            // refused is named here with the acts it held, a write the writer's guard refuses
            // among them, and adds nothing. A save of the plugin's own is never what the guard
            // meets here: an OK pressed while such a save pumps under the dialog is handled inside
            // that pump, and the dialog's close, which runs this, is raised by the dialog's own
            // loop once the save has returned.
            var changed = false;
            var wrote = false;
            try
            {
                if (_records.Waiting)
                {
                    // Composed against the store as it stands now, on KeePass's thread with no
                    // other write between. An act with nothing left to write writes nothing, and
                    // the log names it: an act pressed over a store whose key no longer stands; a
                    // certificate taken away by then, by its client or in a
                    // copy merged in, or with no record left in force under a client the store
                    // does not take away, as after a revocation held before it or a record deleted
                    // by hand; a name already where the press would put it; an Add that a
                    // removal of its name the press did not see overtook; a lift or a release
                    // every version of whose press was replaced since; and a release of a group
                    // the database names as its recycle bin by then, as the Recycle Bin tab's choice
                    // of bin, which KeePass's OK writes first, leaves it.
                    var held = _records.Acts;
                    var composed = _records.Composed();
                    if (composed.Contains(null))
                    {
                        using (var live = _database.Store.Read())
                        {
                            // The store the acts are written to: the store a keep leaves, or the
                            // store as it stands.
                            var keep = composed.FirstOrDefault(act => act != null && act.Keeps);
                            var key = keep != null ? keep.KeyName : live.InForce == null ? null : live.InForce.Key.Name;
                            for (var at = 0; at < composed.Count; at++)
                            {
                                if (composed[at] != null)
                                {
                                    continue;
                                }

                                if (held[at].Again != null && key != null && !string.Equals(held[at].KeyName, key, StringComparison.Ordinal))
                                {
                                    _log.Warn(Described(held[at]) + ": not written at OK, since it was pressed over the store "
                                              + CertificateDigest.Shorten(held[at].KeyName) + " and the store "
                                              + CertificateDigest.Shorten(key) + " stands now");
                                }
                                else if (ProfileActs.Overtaken(live, held[at]))
                                {
                                    _log.Warn(Described(held[at]) + ": not written at OK, since a removal of the name "
                                              + "that the press did not see stands in the database");
                                }
                                else if (held[at].Seals)
                                {
                                    CameToNothing(live);
                                }
                                else if (held[at].Compacts)
                                {
                                    CompactionCameToNothing(live);
                                }
                                else if (held[at].Keeps)
                                {
                                    _log.Warn(Described(held[at]) + ": not written at OK, since "
                                              + (StoreWrite.KeepRefused(live, held[at]) ?? "the store as it stands takes no keep"));
                                }
                                else if (RenewalActs.About(held[at]) != null)
                                {
                                    _log.Warn(Described(held[at]) + ": not written at OK, since every answer to the "
                                              + "client's renewals that the press was shown was replaced since");
                                }
                                else if (BinActs.Released(held[at]) != null)
                                {
                                    _log.Warn(Described(held[at]) + ": not written at OK, since "
                                              + (BinActs.IsTheBin(live, BinActs.Released(held[at]))
                                                  ? "that group is the database's recycle bin now"
                                                  : "every version of the bin that the press was shown was replaced since"));
                                }
                                else
                                {
                                    _log.Info(Described(held[at]) + ": nothing was left to write at OK");
                                }
                            }
                        }
                    }

                    var acts = composed.Where(act => act != null).ToList();
                    var written = acts.Count == 0 ? null : _database.Store.Write(acts);

                    // The line telling what the write came to as soon as that is known, before the
                    // audit lines and letting the buffer go, so that a defect in either leaves a
                    // line telling what landed.
                    if (written != null && written.Taken)
                    {
                        wrote = written.Wrote;
                        changed = wrote;
                        // A compaction the write made first at the store's line is no act the tab
                        // held, and the writer tells of it, `STORE.md` §643.
                        Landed = wrote ? written.Acts.Where(act => !act.Automatic).ToList() : (IReadOnlyList<StoreAct>)Array.Empty<StoreAct>();
                        if (wrote)
                        {
                            _log.Info("the plugin's store holds what the " + GateName.Product + " tab held: "
                                      + string.Join(", ", Landed.Select(Described)));
                            Seal(Landed.FirstOrDefault(act => act.Seals), written.Sealed);
                            Start(Landed.FirstOrDefault(act => act.Starts), written.Started);
                            Keep(Landed.FirstOrDefault(act => act.Keeps), written.Kept);
                            Compact(Landed.FirstOrDefault(act => act.Compacts), written.Compacted);
                        }
                    }
                    else if (written != null)
                    {
                        _log.Warn("the changes the " + GateName.Product
                                  + " tab held for the plugin's store were not written ("
                                  + string.Join(", ", acts.Select(Described)) + "): " + written.Reason
                                  + (written.LeftOut.Count == 0 ? string.Empty : "; " + string.Join("; ", written.LeftOut)));
                    }
                }

                // The lines as soon as the store holds what was written, before the mark below
                // redraws KeePass's window for every plugin listening. A defect writing them
                // reaches the catch-all above once the buffer is let go, and the caller's own steps
                // after this run whatever the lines came to.
                try
                {
                    if (wrote && landed != null)
                    {
                        landed();
                    }

                    // After the lines, since this reads the store again for a warning alone.
                    if (wrote)
                    {
                        StillRefused(Landed);
                    }
                }
                finally
                {
                    // On what was written, not on what was asked for. A create and a delete on the
                    // same tab cancel out, and nothing is marked for them here. KeePass marks the
                    // database on the settings dialog's OK in any case, `MarkModified` gives the
                    // reason that is not undone here, so what `changed` decides beyond this is the
                    // factory's log line about what landed.
                    if (changed)
                    {
                        _database.MarkModified();
                    }
                }
            }
            finally
            {
                // The buffer last, whatever the write and the lines came to,
                // a write that throws among it: the acts held and composed, the store key each
                // holds overwritten, and the reading they leave.
                _records.Discard();
            }

            return changed;
        }

        /// <summary>
        /// Logs the seal that landed, and keeps its result for the audit's line, `STORE.md` §625.
        /// The log names the stop's reason, each version granting nothing by its object, each
        /// object that refuses after the seal, and each version left out. It names each key the
        /// store was set aside for, over which the seal now keeps this store, by the first
        /// characters of the key's name, and each damaged entry deleted, by the first characters of
        /// its identifier. The entries the write deleted and the stop it lifted are the write's
        /// own, so a merge between the buffer's last reading and the write changes nothing the line
        /// names.
        /// </summary>
        private void Seal(StoreAct seal, StoreSealed lifted)
        {
            if (seal == null)
            {
                return;
            }

            var reason = lifted == null ? null : lifted.Stopped;
            var deleted = lifted == null ? new List<string>() : lifted.Deleted.ToList();
            var refusing = lifted == null ? new List<string>() : lifted.Refusing.ToList();
            Sealed = new SealLanded(reason, seal.Records.Where(record => record.Kind != StoreKinds.Replaced).Select(record => record.Hex).ToList(), deleted);
            _log.Info(SealActs.Name + ": the store was stopped: " + (reason ?? "unknown")
                      + "; versions granting nothing for " + Listed(seal.Records.Where(record => record.Kind == StoreKinds.Version).Select(record => record.Member(StoreKinds.ObjectMember)))
                      + "; kept over the keys it was set aside for " + Listed(seal.Records.Where(record => record.Kind == StoreKinds.Kept).Select(record => CertificateDigest.Shorten(record.Member(StoreKinds.Key))))
                      + "; damaged entries deleted " + Listed(deleted.Select(CertificateDigest.Shorten))
                      + "; still refusing " + Listed(refusing.Concat(seal.LeftOut)));
        }

        /// <summary>
        /// Logs the store started again that landed, and keeps it for the audit's line: the name of
        /// the new key and of each key set aside, each by its first characters, and how many clients
        /// the store admitted, `STORE.md` §632. All of it is the write's own, so a merge between the
        /// buffer's last reading and the write changes nothing of what the lines name, and OK reads
        /// the store no second time before the write.
        /// </summary>
        private void Start(StoreAct start, StoreStarted started)
        {
            if (start == null || started == null)
            {
                return;
            }

            Started = started;
            _log.Info(Described(start) + ": the store was started again under the key " + CertificateDigest.Shorten(started.Key)
                      + "; keys set aside " + Listed(started.SetAside.Select(CertificateDigest.Shorten)));
        }

        /// <summary>
        /// Logs the store kept that landed, and keeps it for the audit's line, as a start is,
        /// `STORE.md` §649.
        /// </summary>
        private void Keep(StoreAct keep, StoreKeptStore kept)
        {
            if (keep == null || kept == null)
            {
                return;
            }

            Kept = kept;
            _log.Info("store " + CertificateDigest.Shorten(kept.Key) + " kept, keys set aside: "
                      + kept.SetAside.Count.ToString(System.Globalization.CultureInfo.InvariantCulture));
        }

        /// <summary>
        /// Logs the compaction that landed, and keeps it for the audit's line: how many summary
        /// entries replaced its ledger took the names of, the count the dialog showed where nothing
        /// changed under it, how many names its ledger took in all, and each ledger it folded by
        /// the first characters of its identifier, `STORE.md` §643. All are the write's own, so a
        /// merge between the buffer's last reading and the write changes nothing of what the line
        /// names.
        /// </summary>
        private void Compact(StoreAct compaction, StoreCompacted compacted)
        {
            if (compaction == null || compacted == null || compacted.Automatic)
            {
                return;
            }

            Compacted = compacted;
            _log.Info(CompactActs.Told(compacted));
        }

        /// <summary>
        /// Logs a seal held that came to nothing at OK, naming the state the store is in: a store
        /// that is whole, frozen or not, has nothing to seal, and any other is named by its word
        /// and why, a stopped store with no item left by its room once its statements are moved,
        /// which no seal lifts, `STORE.md` §643.
        /// </summary>
        private void CameToNothing(StoreReading live)
        {
            if (live.IsWhole)
            {
                _log.Info(SealActs.Name + ": nothing was left to seal at OK, the store being whole");
                return;
            }

            var why = live.State == StoreState.Stopped && live.InForce != null && live.InForce.Room.ItemsLeftCompacted == 0
                ? live.InForce.Room.Reason
                : live.Reason;
            _log.Warn(SealActs.Name + ": not written at OK, the store being "
                      + (StoreWords.Of(live.State) ?? "without a store key") + (why == null ? string.Empty : ": " + why));
        }

        /// <summary>
        /// Logs a compaction held that came to nothing at OK, naming why, as the compaction is
        /// refused over the store as it stands: nothing left to compact, as after a compaction
        /// merged in from another copy under the dialog, or a store that is not whole, which only
        /// the seal writes into, `STORE.md` §643.
        /// </summary>
        private void CompactionCameToNothing(StoreReading live)
        {
            string refused;
            var act = CompactActs.Compact(live, out refused);
            if (act != null)
            {
                act.Forget();
            }

            if (refused == null || refused == CompactActs.Nothing)
            {
                _log.Info(CompactActs.Name + ": nothing was left to compact at OK");
                return;
            }

            _log.Warn(CompactActs.Name + ": not written at OK, since " + refused);
        }

        /// <summary>A list for the log, or `none`.</summary>
        private static string Listed(IEnumerable<string> items)
        {
            var listed = items.ToList();
            return listed.Count == 0 ? "none" : string.Join(", ", listed);
        }

        /// <summary>
        /// Warns of each lift written beside which a refusal of its client still stands: an answer
        /// the renewal dialog wrote under this dialog, or a copy merged in brought, which the press
        /// was not shown and so did not name, `STORE.md` §627. Read with no clock: whether the
        /// refusal stands is asked, and not whether it refuses at this moment.
        /// </summary>
        private void StillRefused(IEnumerable<StoreAct> landed)
        {
            var lifts = landed.Select(RenewalActs.About).Where(client => client != null).ToList();
            if (lifts.Count == 0)
            {
                return;
            }

            using (var live = _database.Store.Read())
            {
                foreach (var client in lifts.Where(lifted => StoredRenewals.AnswerOf(live.InForce, lifted) != null))
                {
                    _log.Warn(RenewalActs.LiftName + " " + CertificateDigest.Shorten(client) + ": written at OK, "
                              + "and an answer the press was not shown still stands");
                }
            }
        }

        /// <summary>
        /// An act as the log names it: its name, and the profile name, or the clients and
        /// certificates its records are about, each by the first characters of its key.
        /// </summary>
        internal static string Described(StoreAct act)
        {
            var name = ProfileActs.About(act);
            if (name != null)
            {
                return act.Name + " " + name;
            }

            var lifted = RenewalActs.About(act);
            if (lifted != null)
            {
                return act.Name + " " + CertificateDigest.Shorten(lifted);
            }

            var released = BinActs.Released(act);
            if (released != null)
            {
                return act.Name + " " + released;
            }

            var about = act.Records
                .Select(record => record.Member(StoreKinds.Certificate) ?? record.Member(StoreKinds.ClientMember))
                .Where(CertificateDigest.IsDigest)
                .Distinct(StringComparer.Ordinal)
                .Select(CertificateDigest.Shorten)
                .ToList();
            return about.Count == 0 ? act.Name : act.Name + " " + string.Join(" ", about);
        }

        /// <summary>Throws away everything that was waiting, which is what Cancel means.</summary>
        public void Discard()
        {
            _records.Discard();
        }
    }

    /// <summary>
    /// The result of a seal written at the settings dialog's OK, `STORE.md` §625: the reason the
    /// store was stopped, and the identifiers of what the seal wrote and of the damaged entries it
    /// deleted.
    /// </summary>
    public sealed class SealLanded
    {
        public SealLanded(string stopped, IReadOnlyList<string> written, IReadOnlyList<string> deleted)
        {
            Stopped = stopped;
            Written = written;
            Deleted = deleted;
        }

        /// <summary>
        /// The reason the store was stopped, as given by the store the write was planned over.
        /// </summary>
        public string Stopped { get; private set; }

        /// <summary>
        /// The identifiers of the versions granting nothing and the keep records the seal wrote,
        /// without its ledger.
        /// </summary>
        public IReadOnlyList<string> Written { get; private set; }

        /// <summary>The identifiers of the entries the seal deleted as damage.</summary>
        public IReadOnlyList<string> Deleted { get; private set; }
    }

    /// <summary>
    /// The renewals refused in this session as one settings dialog sees them, by client, with the
    /// answers its clients page lifted held back until the dialog is accepted.
    /// </summary>
    /// <remarks>
    /// **Beside the buffer rather than in it**, because an answer for this session is no record of
    /// any database: it is the plugin's memory, `PAIRING.md` §312. This class follows the same rule
    /// as the buffer and the whole tab: nothing happens until OK. The page reads through this
    /// class, so an answer lifted here stops showing at once, but only <see cref="Apply"/> lifts it
    /// in the plugin's own set. Cancel is <see cref="Discard"/>, and the gate goes on refusing.
    ///
    /// One per dialog, for the reason the buffer is: two settings dialogs open at once each hold
    /// their own pending changes, and each one's OK applies what was pressed on it.
    /// </remarks>
    public sealed class PendingSessionRefusals
    {
        private readonly SessionRefusals _session;

        /// <summary>Every client whose answer was lifted on the page.</summary>
        private readonly HashSet<string> _lifted = new HashSet<string>(StringComparer.Ordinal);

        public PendingSessionRefusals(SessionRefusals session)
        {
            if (session == null)
            {
                throw new ArgumentNullException(nameof(session));
            }

            _session = session;
        }

        /// <summary>
        /// The answer the plugin's memory holds about this client's renewals, as OK would leave
        /// it: an answer for this session, or null.
        /// </summary>
        public RenewalRefusal Answer(string clientKey)
        {
            return Holds(clientKey) ? RenewalRefusal.ThisSession() : null;
        }

        /// <summary>
        /// Lifts the plugin's memory of an answer about a client when the dialog is accepted,
        /// answering with whether there was an answer.
        /// </summary>
        public bool Lift(string clientKey)
        {
            if (!Holds(clientKey))
            {
                return false;
            }

            _lifted.Add(clientKey);
            return true;
        }

        /// <summary>
        /// Lifts every answer that was lifted on the page, which is what OK means, and answers
        /// with the clients it lifted.
        /// </summary>
        public IReadOnlyList<string> Apply()
        {
            var lifted = new List<string>(_lifted);
            foreach (var clientKey in lifted)
            {
                _session.Lift(clientKey);
            }

            _lifted.Clear();
            return lifted;
        }

        /// <summary>Forgets the answers lifted on the page, which is what Cancel means.</summary>
        public void Discard()
        {
            _lifted.Clear();
        }

        /// <summary>
        /// Whether the plugin's memory holds an answer about this client's renewals, as OK would
        /// leave it.
        /// </summary>
        private bool Holds(string clientKey)
        {
            return !string.IsNullOrEmpty(clientKey) && !_lifted.Contains(clientKey) && _session.Refuses(clientKey);
        }
    }
}
