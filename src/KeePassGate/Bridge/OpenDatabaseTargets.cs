using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography.X509Certificates;
using System.Threading;
using KeePassLib;
using KeePassLib.Utility;
using KeePassGate.Acl;
using KeePassGate.Authority;
using KeePassGate.Diagnostics;
using KeePassGate.Vault;
using KeePassGate.Gate;
using KeePassGate.Store;
using KeePassGate.Ui;

namespace KeePassGate.Bridge
{
    /// <summary>
    /// The open KeePass databases that carry an authority, as the gate needs them.
    /// </summary>
    /// <remarks>
    /// Read on the connection's own thread, with KeePass's thread held still for each read, which
    /// is what `DESIGN.md` §119 sets out: KeePass's object model documents no thread affinity for
    /// reads, and what it does not answer for is its own thread changing the tree underneath one.
    /// Nothing here mutates a database.
    ///
    /// The certificates are cached per database and rebuilt only when what stands changes,
    /// compared by the store's state and the entries and versions of the authorities standing,
    /// `Signature`, rather than by parsing them. Nothing is written anywhere by a rebuild, now that
    /// the TLS is managed code, so this is only about not parsing a PKCS#12 and a pair of
    /// certificates on every connection. A document that does not read is held to its signature
    /// the same way, with nothing cached, so it is parsed once for each change too, `MaterialOf`.
    /// </remarks>
    public sealed class OpenDatabaseTargets : IGateTargets, ILockableTargets, IDisposable
    {
        private readonly Func<IEnumerable<PwDatabase>> _openDatabases;
        private readonly DatabaseWriter _writer;
        private readonly IReadHold _hold;
        private readonly IGateLog _log;
        private readonly object _cacheLock = new object();
        private readonly Dictionary<PwDatabase, CachedTarget> _cache =
            new Dictionary<PwDatabase, CachedTarget>();

        /// <summary>
        /// The open databases whose store is split between keys found and judged, `STORE.md` §649,
        /// each with the keys and whether the operator was asked about them: kept apart from the
        /// entries, since a split store with no authority to answer with has none.
        /// </summary>
        private readonly Dictionary<PwDatabase, SplitMark> _splits = new Dictionary<PwDatabase, SplitMark>();

        /// <summary>The keys a split store was found under, and whether the operator was asked about them.</summary>
        private sealed class SplitMark
        {
            public SplitMark(ISet<string> keys)
            {
                Keys = keys;
            }

            public ISet<string> Keys { get; private set; }

            public bool Asked { get; set; }
        }

        /// <summary>
        /// The databases that are locked rather than closed, by the file they came from.
        /// </summary>
        /// <remarks>
        /// Keyed on the path rather than on the `PwDatabase`, because KeePass clears that object
        /// when it closes it and the path is the only thing a lock and the unlock after it have in
        /// common. Compared as KeePass compares paths, which is <see cref="KeePassPaths"/>.
        /// </remarks>
        private readonly Dictionary<string, LockedTarget> _locked;

        /// <summary>
        /// What a database that has gone away would be locked with, held until the event arrives
        /// that says whether it was locked or closed.
        /// </summary>
        /// <remarks>
        /// KeePass clears the `PwDatabase` first and raises `FileClosed` afterwards, so a
        /// connection arriving in between finds the database shut and `DropClosed` stops serving
        /// it. Everything a lock needs used to go with it, and the lock that followed found
        /// nothing to build a `LockedTarget` from: the database that should have gone on answering
        /// `503 locked` answered nothing at all, which is the one case `PAIRING.md` §308 exists to
        /// remove.
        ///
        /// **Nothing in here is served.** Until the event arrives the plugin has not been told
        /// which transition this was, and answering `locked` for a database that is being closed
        /// would be saying something nobody said. What it does is keep the answer available for
        /// the lock that may be about to arrive.
        ///
        /// Only the responder and the gate key are kept, which is exactly what a locked database
        /// is left with: the authority and the normal host key go the moment the database does,
        /// whichever transition this turns out to be.
        /// </remarks>
        private readonly Dictionary<string, LockedTarget> _closing;

        /// <summary>How two paths are told to be one database, taken as the plugin starts.</summary>
        private readonly KeePassPaths _paths = new KeePassPaths();

        // The readings of each open database's store, kept for as long as it is open, whatever is
        // served from it: STORE.md §620.
        private readonly Dictionary<PwDatabase, HeldReadings> _readings = new Dictionary<PwDatabase, HeldReadings>();

        public OpenDatabaseTargets(Func<IEnumerable<PwDatabase>> openDatabases, IGateLog log)
            : this(openDatabases, null, log)
        {
        }

        /// <summary>
        /// The same, with the one writer pairing goes through. Without it a database can be served
        /// and read, and nothing can be admitted to it, which is what a plugin with no user
        /// interface amounts to.
        /// </summary>
        public OpenDatabaseTargets(
            Func<IEnumerable<PwDatabase>> openDatabases, DatabaseWriter writer, IGateLog log)
            : this(openDatabases, writer, CurrentThread.Instance, log)
        {
        }

        /// <summary>
        /// The same, holding KeePass's thread still for every read a connection makes of these
        /// databases, which is how the plugin builds it.
        /// </summary>
        public OpenDatabaseTargets(
            Func<IEnumerable<PwDatabase>> openDatabases, DatabaseWriter writer, IReadHold hold, IGateLog log)
        {
            if (openDatabases == null)
            {
                throw new ArgumentNullException(nameof(openDatabases));
            }

            if (hold == null)
            {
                throw new ArgumentNullException(nameof(hold));
            }

            _openDatabases = openDatabases;
            _writer = writer;
            _hold = hold;
            _log = log ?? NullGateLog.Instance;
            _locked = new Dictionary<string, LockedTarget>(_paths);
            _closing = new Dictionary<string, LockedTarget>(_paths);
        }

        /// <summary>The databases being served now, one target for each, read as one step.</summary>
        /// <remarks>
        /// **Held before the cache lock is taken, and never asked for inside it.** KeePass's thread
        /// takes that lock too, at a lock, an unlock and a close, so a connection holding it while
        /// it waited its turn on that thread would be waiting on a thread that is waiting on it.
        /// Held this way round, KeePass's thread cannot be inside the lock when the hold begins,
        /// since it is handed out only when that thread is idle.
        /// </remarks>
        public IReadOnlyList<IGateTarget> Current()
        {
            return _hold.Hold(OpenNow);
        }

        private IReadOnlyList<IGateTarget> OpenNow()
        {
            var open = new List<PwDatabase>();
            try
            {
                var databases = _openDatabases();
                if (databases != null)
                {
                    foreach (var database in databases.Where(
                        database => database != null && database.IsOpen && database.RootGroup != null))
                    {
                        open.Add(database);
                    }
                }
            }
            catch (Exception error) when (Expected.OfCustomData(error))
            {
                _log.Error("the open databases could not be listed", error);
                return new List<IGateTarget>();
            }

            var targets = new List<IGateTarget>();

            var handedOver = false;

            lock (_cacheLock)
            {
                DropClosed(open);

                try
                {
                    foreach (var cached in open.Select(TargetOrNone).Where(cached => cached != null))
                    {
                        // One reference per caller, taken while the cache still holds its own,
                        // so that nothing can release the material between here and the
                        // connection. A database holding several authorities hands out one
                        // target per candidate, each answering that nothing is served.
                        targets.AddRange(cached.Hand());
                    }

                    handedOver = true;
                }
                finally
                {
                    // A later database that cannot be read leaves the references already taken held
                    // by nobody: the count never reaches zero, so the gate key and the host PKCS#12
                    // of a database that was perfectly readable are never wiped. Given back here
                    // rather than in a `catch`, so the throw goes on to the resolver untouched and
                    // this is no kind of catch-all `DESIGN.md` §141 lists.
                    if (!handedOver)
                    {
                        // codeql[cs/missed-using-statement] disposed only when it is not kept, which no `using` can do
                        foreach (var taken in targets)
                        {
                            taken.Dispose();
                        }
                    }
                }

                // A locked database is still served, by a responder that can say so and nothing
                // else. Without this the gate resolves no name for it and a client gets a bare
                // connection failure, which is what `PAIRING.md` §308 exists to avoid.
                //
                // **Not once KeePass has opened it again**, which is before `FileOpened` lifts the
                // lock: KeePass puts the database back into its document and then asks its own
                // questions, a master key due for a change, weak key derivation, duplicate
                // identifiers, before it announces the open. Handed out beside the database it was
                // standing in for, the responder answered to the same name, and every connection
                // was dropped for a name two databases answer to, for as long as the operator took
                // to answer. Kept until the unlock all the same, which is what lets it go.
                var reopened = new HashSet<string>(
                    open.Select(PathOf).Where(path => !string.IsNullOrEmpty(path)), _paths);
                foreach (var locked in _locked.Where(pair => !reopened.Contains(pair.Key)).Select(pair => pair.Value))
                {
                    // One reference per caller, exactly as above. Handing this out bare meant the
                    // first caller to give it back destroyed it for every later connection.
                    locked.Retain();
                    targets.Add(locked);
                }
            }

            return targets;
        }

        public void Dispose()
        {
            lock (_cacheLock)
            {
                foreach (var cached in _cache.Values)
                {
                    cached.Dispose();
                }

                _cache.Clear();
                _splits.Clear();
                LetGoReadings((database, held) => true);

                foreach (var locked in _locked.Values)
                {
                    locked.Dispose();
                }

                _locked.Clear();

                foreach (var kept in _closing.Values)
                {
                    kept.Dispose();
                }

                _closing.Clear();
            }
        }

        /// <summary>
        /// A database was locked. What is privileged goes; what answers a connection stays.
        /// </summary>
        /// <remarks>
        /// The authority and the host certificate are inside the `AuthorityReading` this disposes,
        /// which overwrites the stored PKCS#12 and releases the handles of both certificates. Their
        /// two keys, the authority's, which issues, and the host's, which the TLS server signs
        /// with, are not overwritten: each goes when the last reference to it does, which is all
        /// that happens to it, because a BouncyCastle key is an immutable `BigInteger`. `CA.md`
        /// §208 is where what that is and is not worth is set down. The
        /// admission records were never here to drop: they are read from the live database on every
        /// connection, and locking cuts them off by closing the database rather than by clearing
        /// anything. The gate key is copied out before the material goes, because disposing it
        /// zeroes the key, and the responder is minted here, from the reading the cache still
        /// holds, before that reading is disposed, and is held on its own: see `Answering`.
        ///
        /// A lock that finds nothing cached is not necessarily a database nobody served: a
        /// connection may have found it shut before this arrived, in which case what it will
        /// answer with is in <see cref="_closing"/> rather than in the cache.
        /// </remarks>
        public bool Lock(string path)
        {
            if (string.IsNullOrEmpty(path))
            {
                return false;
            }

            lock (_cacheLock)
            {
                PwDatabase found = null;
                CachedTarget cached = null;

                foreach (var pair in _cache)
                {
                    // The path the entry last saw, which `TargetFor` keeps level with the file and
                    // `Refresh` brings level just before every lock, since a Save As moves it with
                    // no connection to notice. Read live here it would be empty: a lock arrives
                    // after the database is closed.
                    if (_paths.Equals(pair.Value.Path, path))
                    {
                        found = pair.Key;
                        cached = pair.Value;
                        break;
                    }
                }

                // What the store's readings keep goes at the lock, whatever was served, and so does
                // whether its split store was asked about: the unlock asks again.
                LetGoReadings((database, held) => database == found || _paths.Equals(held.Path, path));
                ForgetSplits(database => database == found || !database.IsOpen);

                if (cached == null)
                {
                    // A connection may have found the database shut before this event arrived, in
                    // which case what it will answer with was kept then rather than dropped.
                    LockedTarget kept;
                    if (_closing.TryGetValue(path, out kept))
                    {
                        _closing.Remove(path);
                        Replace(path, kept);
                        _log.Info("locked, answering with the responder kept when it closed: " +
                                  CertificateDigest.Shorten(kept.DatabaseId));
                        return true;
                    }

                    // Never served: no authority, or locked before anything reached it. There is
                    // nothing to answer with and nothing to drop. Said out loud, because a
                    // database that answers nothing while it is locked says nothing else about
                    // why. By the file name alone, as `DatabaseName` names one: the log is a file
                    // anybody reading a support request may be sent, and a path says where
                    // somebody keeps their passwords.
                    _log.Info("locked, but nothing was being served for it: " + UrlUtil.GetFileName(path));
                    return false;
                }

                var answering = Answering(cached);
                if (answering != null)
                {
                    Replace(path, answering);
                    _log.Info("locked, answering with the responder: " +
                              CertificateDigest.Shorten(answering.DatabaseId));
                }
                else
                {
                    // No responder was minted, so there is nothing to answer with. `CA.md`
                    // §208 names this case and accepts it: the connection really is a bare
                    // failure until somebody unlocks.
                    // `Release` rather than `Forget`: the cache entry is disposed below, and
                    // `Forget` would drop it here as well, releasing one reference for two.
                    Release(path);
                    _log.Warn("locked with no responder, so nothing answers for this database");
                }

                cached.Dispose();
                _cache.Remove(found);
                return true;
            }
        }

        /// <summary>
        /// Whether the database with this authority is served unlocked now.
        /// </summary>
        /// <remarks>
        /// For the approval dialogs, asked on KeePass's thread just before one is shown. A lock
        /// takes the database out of the cache on that same thread, so a request that waited for
        /// the screen while KeePass locked finds it gone and is answered as locked, never shown.
        /// </remarks>
        public bool Serving(string databaseId)
        {
            if (string.IsNullOrEmpty(databaseId))
            {
                return false;
            }

            lock (_cacheLock)
            {
                foreach (var cached in _cache.Values)
                {
                    if (cached.Target != null
                        && string.Equals(cached.Target.DatabaseId, databaseId, StringComparison.Ordinal))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        /// <summary>
        /// What this database answers with once it is locked, built from what is cached for it.
        /// Null when there is no responder to answer with at all. Called with the lock held.
        /// </summary>
        /// <remarks>
        /// **Minted here rather than reused, so its life is spent on the lock.** The one minted
        /// when the database was first served has already spent however long the session lasted,
        /// and a certificate that expires mid-lock is one `PAIRING.md` §304 requires the client to
        /// refuse: the operator then gets the bare handshake failure the responder exists to
        /// replace. Nothing re-mints on a timer and nothing can once the authority is gone, so the
        /// only moment worth minting at is the last one where it is still possible, and this is it
        /// whether the lock announced itself or a connection got there first.
        ///
        /// The one from the cache is the fallback, and only while it is still valid: minting fails
        /// for an authority whose own dates have passed, which is reported rather than thrown, and
        /// an aged responder answers nothing anyway.
        /// </remarks>
        private LockedTarget Answering(CachedTarget cached)
        {
            if (cached.Target == null)
            {
                // Several authorities and none chosen, so no responder was minted: minting one
                // would be choosing. A lock answers nothing, which `CA.md` §208 accepts for a
                // database with no responder.
                return null;
            }

            var responder = Responder(cached.Target.Reading);
            if (responder == null && cached.Responder != null && StillCurrent(cached.Responder))
            {
                _log.Info("a fresh responder could not be minted, so the lock answers with the one held");
                responder = cached.Responder;
            }

            if (responder == null)
            {
                return null;
            }

            // Into a local and zeroed afterwards. The property hands out a fresh copy of the gate
            // key each time it is read, and `LockedTarget` takes a copy of its own.
            var gateKey = cached.Target.GateKey;
            try
            {
                return new LockedTarget(cached.Target.DatabaseId, gateKey, responder);
            }
            finally
            {
                Array.Clear(gateKey, 0, gateKey.Length);
            }
        }

        /// <summary>
        /// Keeps what a lock would answer with, for a database KeePass has closed without yet
        /// saying why. Called with the lock held.
        /// </summary>
        /// <remarks>
        /// Built now rather than when the lock arrives, because building it needs the authority and
        /// this is the last moment the authority is here: the material is let go as soon as this
        /// returns. A close that follows takes it away again, having answered nothing in the
        /// meantime.
        /// </remarks>
        private void Keep(CachedTarget cached)
        {
            var path = cached.Path;
            if (string.IsNullOrEmpty(path))
            {
                // Nothing to recognize it by, so no lock could ask for it. A database served before
                // it was ever written to a file is the case, and KeePass has no file to lock it
                // from either.
                return;
            }

            var answering = Answering(cached);
            if (answering == null)
            {
                return;
            }

            LockedTarget existing;
            if (_closing.TryGetValue(path, out existing))
            {
                existing.Dispose();
            }

            _closing[path] = answering;
        }

        /// <summary>
        /// Whether a responder minted earlier is still usable, read off its own bytes.
        /// </summary>
        /// <remarks>
        /// `CertificateValidity` reads a Windows certificate, so this makes one from the DER to
        /// ask. That costs a fraction of a millisecond once per lock, against a certificate a
        /// client is required to reject if it has expired.
        /// </remarks>
        private static bool StillCurrent(CertifiedKey responder)
        {
            try
            {
                using (var certificate = new X509Certificate2(responder.CertificateDer))
                {
                    return CertificateValidity.IsCurrent(certificate, DateTimeOffset.UtcNow);
                }
            }
            catch (Exception error) when (Expected.OfCryptography(error))
            {
                // Unreadable is not current, and minting another is the safe answer either way.
                return false;
            }
        }

        /// <summary>
        /// A database was opened or unlocked. Anything held for it while it was locked goes, and it
        /// is read in full again straight away.
        /// </summary>
        /// <remarks>
        /// **Straight away rather than on the next connection**, and that is the whole reason this
        /// method does more than forget. Reading every database is what puts a cache entry there,
        /// and a lock answers out of that entry: the responder it presents is minted from the
        /// authority the entry holds. Left until the next connection, a database that nobody
        /// happened to connect to between an unlock and the next lock reaches its lock with nothing
        /// cached and nothing to mint from, and the operator gets a bare connection failure for a
        /// KeePass that is merely locked, which is exactly the case the responder exists to remove.
        /// `PAIRING.md` §308 is where the mint at unlock is named, and it is this one.
        ///
        /// It costs one key pair, one signature, and a write and a read back of the stored form
        /// with the key checked against the certificate, on the user interface thread, at a moment
        /// when KeePass is already opening a database: a few milliseconds, and the first in a
        /// process some tens of them.
        ///
        /// **It answers the lock it lifted, and nothing else.** A database being opened for the
        /// first time can have been read already, by a connection that got there before the event
        /// did, and dropping that reading lifts no lock: `LockWatch` closes the connections of a
        /// lifted lock, and closing them over a first open is what `LockWatch` records the first
        /// end to end run finding.
        /// </remarks>
        public IReadOnlyCollection<string> Unlock(string path)
        {
            string lifted;
            LetGo(path, out lifted);

            // Reading them all is what builds the target, and building it is what mints the
            // responder. Which database was unlocked does not matter: the rest are cached.
            Refresh();

            return lifted == null ? Array.Empty<string>() : new[] { lifted };
        }

        /// <summary>
        /// Reads every open database now, keeping the cache level with what they hold.
        /// </summary>
        /// <remarks>
        /// Called at an unlock, and at the moment before every close or lock, which is the last
        /// one at which a database can still be read. A lock can only answer out of the cache,
        /// so whatever changed since the last read without a connection to notice it, a path
        /// moved by Save As, an authority created or deleted on the KPG tab, has to be read here
        /// or the lock acts on what used to be true.
        /// </remarks>
        public void Refresh()
        {
            // Given back at once. `Current` takes a reference per caller, so a caller that wanted
            // only the reading still has to release: without this the count never returned to zero
            // and the authority's private key was never wiped, at this lock or any later one.
            foreach (var target in Current())
            {
                target.Dispose();
            }
        }

        /// <summary>
        /// The open databases that hold several authorities, or whose store is split between store
        /// keys, and whose operator has not been asked about them yet, each marked as asked by
        /// being answered here.
        /// </summary>
        /// <remarks>
        /// **Read afresh first**, so that what a merge or an unlock brought in is found now rather
        /// than on the next connection. And **once per state**: the mark lives on the cache entry,
        /// and an entry is rebuilt whenever what decides the authority changes, so a different set
        /// of authorities is asked about again, the same one is not, and a lock and an unlock, which
        /// rebuild it, ask again as the design says they should.
        ///
        /// Called on the user interface thread, from the events that say a database may have
        /// changed under the plugin, and never from a connection: a connection noticing the state
        /// answers `503` and raises nothing.
        ///
        /// **Every database is marked before any is asked about**, so that a round started while
        /// a chooser is open, which its modal loop allows, finds nothing to ask on top of it. A
        /// round that ends part way through gives the mark back with <see cref="AskAgain"/>, and
        /// so does a round that finds a new state under a question still standing about the
        /// state before it.
        /// </remarks>
        public IReadOnlyList<PwDatabase> Unasked()
        {
            Refresh();

            var unasked = new List<PwDatabase>();
            lock (_cacheLock)
            {
                // A split store first, whatever number of authorities answer its word: the
                // question about it is about the keys, `STORE.md` §649. Its entry, where several
                // authorities stand, is marked with it, since the store's question comes first.
                foreach (var pair in _splits)
                {
                    if (pair.Value.Asked)
                    {
                        continue;
                    }

                    pair.Value.Asked = true;
                    unasked.Add(pair.Key);
                    CachedTarget cached;
                    if (_cache.TryGetValue(pair.Key, out cached) && cached.IsUndecided)
                    {
                        cached.Asked = true;
                    }
                }

                foreach (var pair in _cache)
                {
                    if (!pair.Value.IsUndecided || pair.Value.Asked || _splits.ContainsKey(pair.Key))
                    {
                        continue;
                    }

                    pair.Value.Asked = true;
                    unasked.Add(pair.Key);
                }
            }

            return unasked;
        }

        /// <summary>
        /// Takes the mark back from databases <see cref="Unasked"/> handed out and nothing asked
        /// about, so that the next round asks about them.
        /// </summary>
        /// <remarks>
        /// For a round that ended part way through, on a defect asking about one database: every
        /// database after it was marked with it and never asked, and stayed so until a lock and an
        /// unlock rebuilt its entry. And for a state that arrived while a question stood about
        /// the state before it, in a synchronize KeePass ran under the chooser: the round that
        /// found it marked it and could ask nobody, so the authorities it brought were never put
        /// to the operator, whose answer about the earlier state then retired them. A database no
        /// longer undecided keeps its entry as it is, since there is nothing left to ask about it.
        /// </remarks>
        public void AskAgain(IEnumerable<PwDatabase> databases)
        {
            if (databases == null)
            {
                return;
            }

            lock (_cacheLock)
            {
                foreach (var database in databases)
                {
                    CachedTarget cached;
                    if (database != null && _cache.TryGetValue(database, out cached) && cached.IsUndecided)
                    {
                        cached.Asked = false;
                    }

                    SplitMark mark;
                    if (database != null && _splits.TryGetValue(database, out mark))
                    {
                        mark.Asked = false;
                    }
                }
            }
        }

        /// <summary>
        /// A database was closed for real. Nothing is kept, and nothing answers for it. Answers
        /// every authority something was held for, which is when a connection may still be
        /// reading it: what it was served with, what a lock would have answered with, or what a
        /// lock was answering with.
        /// </summary>
        /// <remarks>
        /// It answered only for a lock, so closing a database that was being served and never
        /// locked closed no connection, and one resolved before the close ran on to its deadline
        /// against a database KeePass had already emptied. `LockWatch` closes them for the reason
        /// it closes them at a lock: a socket thread must not be reading a database the user
        /// interface thread is closing. By authority, so that it closes this database's and leaves
        /// every other database's, and all of them, a database holding several authorities
        /// answering for each.
        /// </remarks>
        public IReadOnlyCollection<string> Forget(string path)
        {
            string lifted;
            return LetGo(path, out lifted);
        }

        /// <summary>
        /// Lets go of everything held for this path, and answers the authorities it was held for.
        /// </summary>
        /// <param name="lifted">
        /// The authority of a lock among it, which is all an unlock is asked.
        /// </param>
        private IReadOnlyCollection<string> LetGo(string path, out string lifted)
        {
            lifted = null;
            var held = new List<string>();
            if (string.IsNullOrEmpty(path))
            {
                return held;
            }

            lock (_cacheLock)
            {
                lifted = Release(path);
                held.Add(lifted);

                // The cache too. A close that was never a lock still has to drop the authority's
                // private key, and the only other reaper is `DropClosed`, which runs inside
                // `Current` and so never runs again for a database nobody will ask about.
                held.AddRange(DropCached(path));
                LetGoReadings((database, readings) => _paths.Equals(readings.Path, path));

                // And whatever was kept in case this turned out to be a lock. This is the event
                // that says it was not. It counts all the same, because it is kept only for a
                // database that was being served until a connection found it shut, and whatever
                // was reading it then may be reading it still.
                held.Add(Discard(path));

                return held.Where(id => id != null).Distinct(StringComparer.Ordinal).ToList();
            }
        }

        /// <summary>
        /// Lets go of whatever was answering for this path while it was locked, and answers its
        /// authority, or null when nothing was.
        /// </summary>
        private string Release(string path)
        {
            LockedTarget locked;
            if (!_locked.TryGetValue(path, out locked))
            {
                return null;
            }

            _locked.Remove(path);
            var released = locked.DatabaseId;
            locked.Dispose();
            return released;
        }

        /// <summary>
        /// Lets go of what was kept in case this path turned out to be a lock, and answers its
        /// authority, or null when nothing was.
        /// </summary>
        private string Discard(string path)
        {
            LockedTarget kept;
            if (string.IsNullOrEmpty(path) || !_closing.TryGetValue(path, out kept))
            {
                return null;
            }

            _closing.Remove(path);
            var discarded = kept.DatabaseId;
            kept.Dispose();
            return discarded;
        }

        /// <summary>
        /// Drops the served material for this path, if any is still held, and answers the
        /// authorities it answered for, empty when none was.
        /// </summary>
        private IReadOnlyList<string> DropCached(string path)
        {
            foreach (var pair in _cache)
            {
                if (!_paths.Equals(pair.Value.Path, path))
                {
                    continue;
                }

                var dropped = pair.Value.DatabaseIds.ToList();
                pair.Value.Dispose();
                _cache.Remove(pair.Key);
                return dropped;
            }

            return Array.Empty<string>();
        }

        /// <summary>Called with the lock held.</summary>
        private void Replace(string path, LockedTarget target)
        {
            LockedTarget existing;
            if (_locked.TryGetValue(path, out existing))
            {
                existing.Dispose();
            }

            _locked[path] = target;
        }

        private void DropClosed(List<PwDatabase> open)
        {
            var gone = new List<PwDatabase>();
            foreach (var known in _cache.Keys.Where(known => !open.Contains(known)))
            {
                gone.Add(known);
            }

            foreach (var database in gone)
            {
                var cached = _cache[database];

                // Kept before it is let go, because this may be a lock that has not been announced
                // yet: KeePass clears the database first and says why afterwards. What is
                // privileged goes either way.
                Keep(cached);

                cached.Dispose();
                _cache.Remove(database);
                _log.Info("stopped serving a database that is no longer open");
            }

            LetGoReadings((database, held) => !open.Contains(database));
            ForgetSplits(database => !open.Contains(database));
        }

        /// <summary>
        /// Lets go of whether the split store of each of these databases was asked about. Called
        /// with the lock held.
        /// </summary>
        private void ForgetSplits(Func<PwDatabase, bool> which)
        {
            foreach (var database in _splits.Keys.Where(which).ToList())
            {
                _splits.Remove(database);
            }
        }

        /// <summary>
        /// Keeps level with this reading whether the database's store is split between keys found
        /// and judged, `STORE.md` §649, and which keys: a question for the operator, whatever
        /// number of authorities answer the store's word, as several authorities are. The same keys
        /// found again keep whether the question was asked. Called with the lock held.
        /// </summary>
        private void Split(PwDatabase database, StoreReading reading)
        {
            if (reading.State != StoreState.Split || !reading.Judged)
            {
                _splits.Remove(database);
                return;
            }

            var keys = new HashSet<string>(reading.Found.Select(key => key.Name), StringComparer.Ordinal);
            SplitMark mark;
            if (_splits.TryGetValue(database, out mark) && mark.Keys.SetEquals(keys))
            {
                return;
            }

            _splits[database] = new SplitMark(keys);
        }

        /// <summary>
        /// <see cref="TargetFor"/>, with a failure to read one database's authorities logged and
        /// that database left unserved, rather than ending the read of every other one.
        /// </summary>
        /// <remarks>
        /// **What one database holds is that database's business.** A design in which a `.kdbx`
        /// somebody crafted vouches only for itself is one in which it cannot stop the others
        /// being served either, and a throw from here did: it left `Current` for every open
        /// database at once, so the resolver answered nothing to anybody, an unlock never got as
        /// far as closing its connections, and no responder was made for a healthy database. What
        /// is named is what reading custom data and certificates raises, `Expected.OfCustomData`
        /// and `OfCryptography`; anything else is a defect, and travels.
        /// </remarks>
        private CachedTarget TargetOrNone(PwDatabase database)
        {
            try
            {
                return TargetFor(database);
            }
            catch (Exception error) when (Expected.OfCustomData(error) || Expected.OfCryptography(error))
            {
                _log.Error("a database's authorities could not be read, so it is not served", error);
                return null;
            }
        }

        private CachedTarget TargetFor(PwDatabase database)
        {
            // Read once and held. `Current` checked this a moment ago, but locking a database sets
            // it to null on the user interface thread, and a null reference raised here matches no
            // filter on the way out: it would reach the connection catch-all and be counted against
            // the plugin for something the operator did on purpose.
            var root = database.RootGroup;
            if (root == null)
            {
                return null;
            }

            // The plugin's store, read in the hold `Current` runs in, through the readings this
            // database keeps for as long as it is open, `STORE.md` §620: which authorities stand
            // under the key that stands decides what is served, and the entry is held to that and
            // to the state, by the very objects of each standing authority's version.
            var holder = ReadingsOf(database);
            var readings = holder.Readings;
            var reading = readings.Now(database, root);
            var signature = new Signature(reading);
            Split(database, reading);

            // What a document that did not read was found to be is held to the signature it was
            // read under, and let go of here once anything else stands, as the entry is below.
            if (holder.Unreadable != null && !holder.Unreadable.Same(signature))
            {
                holder.Unreadable = null;
            }

            CachedTarget cached;
            CachedTarget before = null;
            // codeql[cs/missed-using-statement] handed on to the entry made, or let go below where no entry takes it, which no `using` can do
            Remembered remembered = null;
            string served = null;
            if (_cache.TryGetValue(database, out cached))
            {
                if (cached.Matches(signature))
                {
                    cached.Follow(PathOf(database));
                    return cached;
                }

                served = cached.Target != null
                    ? "the database with authority " + CertificateDigest.Shorten(cached.Target.DatabaseId)
                    : cached.IsUndecided ? "a database that held several authorities" : "a database answered from what it was served with";
                before = cached;
                remembered = cached.TakeRemembered();
                cached.Dispose();
                _cache.Remove(database);
            }

            // What the gate last served the database with goes on to the entry made now, or is let
            // go here: a store whole with no authority to answer with keeps nothing, and neither
            // does a store that holds the gate back while a key that stands retires the authority
            // served, since the clients of a retired authority are told nothing, `STORE.md` §656.
            try
            {
                var standing = reading.Answering;
                if (standing.Count > 1)
                {
                    var undecided = Undecided(database, signature, standing, readings, reading.State, before);
                    undecided.Remembered = remembered;
                    remembered = null;
                    return undecided;
                }

                // The document is parsed here, once for each change of what stands, whether it
                // reads or not, and never at a connection: a connection is held to the standing
                // authority's entry and version, by the entry made below where the document reads
                // and by what the readings remember of it where it does not, `MaterialOf`.
                var problems = new List<string>();
                var material = standing.Count == 0 ? null : MaterialOf(holder, signature, standing[0], problems);
                if (material == null)
                {
                    var word = StoreWords.Answered(reading.State);
                    if (word != null && remembered != null && !reading.Retires(remembered.DatabaseId, remembered.Entry))
                    {
                        if (before == null || !before.FromMemory)
                        {
                            _log.Warn("answering " + word + " for the database with authority " +
                                      CertificateDigest.Shorten(remembered.DatabaseId) + " from what it was served with: " +
                                      Unserved(reading, problems));
                        }

                        var held = Remembering(database, signature, remembered, readings);
                        remembered = null;
                        return held;
                    }

                    // No authority, or an authority that cannot be read, and nothing to serve
                    // either way. The tab is where an operator is told why, and a database that was
                    // never served is left at that. A database served until this reading is
                    // reported here too, once, because every client of it is about to be dropped
                    // and the log is where an operator looks for why.
                    if (served != null)
                    {
                        _log.Warn("stopped serving " + served + ": " + Unserved(reading, problems));
                    }

                    return null;
                }

                return Served(database, signature, readings, standing[0], material);
            }
            finally
            {
                if (remembered != null)
                {
                    remembered.Dispose();
                }
            }
        }

        /// <summary>
        /// The material of the single authority standing, read from its document, or null with what
        /// was wrong in <paramref name="problems"/>; null with nothing there, and nothing read,
        /// where the document did not read under this very signature already. Called with the lock
        /// held.
        /// </summary>
        /// <remarks>
        /// **A document that did not read was read again at every connection**, since no entry is
        /// made for it to be held to: two PKCS#12 loads with their key derivations, in a hold of
        /// KeePass's thread, for every ClientHello carrying any server name at all, about 6 ms for
        /// a document damaged by hand and about 124 ms for a file crafted to the reader's limits,
        /// with nothing logged.
        ///
        /// **So what it was found to be is remembered** by the database's readings, with the
        /// signature it was read under, and let go of with them, at a lock, an unlock, a close, a
        /// database no longer open and the plugin's unload, and once anything else stands,
        /// `TargetFor`. Not in the cache: a lock and a database no longer open take every entry
        /// there for a database that was served, and log it so, and a lock finds a database the
        /// gate never served by the path its readings keep.
        ///
        /// **It can only refuse.** The same signature is the same objects, so the same text, and
        /// the reading is of those bytes alone, by Bouncy Castle and by Windows parsing a
        /// certificate, with no clock: a document that did not read under it would not read again.
        /// A reading that throws remembers nothing, and is logged where it was.
        ///
        /// **What was wrong is not kept, since no line of the log could name it.** A reading that
        /// finds the signature remembered follows a reading under that very signature, which either
        /// cached an entry, answered before this is asked, or left none; and both lines that name
        /// the problems need an entry of another signature, whose reading let the signature go
        /// first. It keeps no copy of the text and nothing parsed out of it: only the version's
        /// objects, which the database holds for as long as they stand.
        /// </remarks>
        private AuthorityMaterial MaterialOf(
            HeldReadings holder, Signature signature, FoundRecord standing, List<string> problems)
        {
            // Of this very signature, since `TargetFor` lets any other go.
            if (holder.Unreadable != null)
            {
                return null;
            }

            var material = ReadAuthority(standing, problems);
            if (material == null)
            {
                holder.Unreadable = signature;
            }

            return material;
        }

        /// <summary>
        /// Serves a database under the single authority standing, remembering what it is served
        /// with for the reading that finds no authority to answer with. Called with the lock held.
        /// </summary>
        private CachedTarget Served(
            PwDatabase database, Signature signature, StoreReadings readings, FoundRecord standing, AuthorityMaterial material)
        {
            // The target takes the reading, and the cache takes the target, which lets go of it
            // with its last holder. Every other way out lets go of whichever holds it here, in a
            // `finally` rather than a `catch` for the reason `Current` gives.
            // codeql[cs/missed-using-statement] disposed only when it is not cached, which no `using` can do
            var authority = AuthorityReading.Whole(material, 0);
            // codeql[cs/missed-using-statement] let go by the cached entry, or disposed below when it is not cached
            MaterialTarget target = null;
            var kept = false;
            try
            {
                target = new MaterialTarget(database, authority, _writer, _hold, _log, readings, standing);

                var path = PathOf(database);

                // Open again, which is the other answer to what was kept when it went away. Without
                // this a database that came back with no unlock being announced would leave a gate
                // key held until KeePass exits.
                Discard(path);

                var entry = new CachedTarget(signature, path, Responder(authority), target, null);

                // Remembered last, once the responder is minted, so that no exception leaves a
                // copy of the gate key behind that nothing overwrites. Into a local and zeroed
                // afterwards: the property hands out a copy, and what is remembered takes a copy
                // of its own.
                var gateKey = target.GateKey;
                try
                {
                    entry.Remembered = new Remembered(target.DatabaseId, standing.Hex, gateKey, material.HostKey);
                }
                finally
                {
                    Array.Clear(gateKey, 0, gateKey.Length);
                }

                _cache[database] = entry;
                kept = true;

                _log.Info("serving a database with authority " + CertificateDigest.Shorten(target.DatabaseId));
                return entry;
            }
            finally
            {
                if (!kept)
                {
                    if (target != null)
                    {
                        target.Dispose();
                    }
                    else
                    {
                        authority.Dispose();
                    }
                }
            }
        }

        /// <summary>
        /// Answers a database whose store holds the gate back and gives no authority to answer
        /// with, from what the gate last served it with, `STORE.md` §656, answering what the store
        /// is read as now to a connection that took the target before the reading changed and asks
        /// again: the store's word, `lost` for a file with no store key, `undecided` where the
        /// store is whole and several authorities stand, the authority it was served with among
        /// them, and `busy` otherwise, as once that authority went. Called with the lock held; the
        /// entry takes what is remembered once it is made, and the caller lets go of it otherwise.
        /// </summary>
        /// <remarks>
        /// **No responder**, since minting a responder needs the authority's key, which nothing
        /// remembers: a lock lets the entry go and answers nothing, as for a database without a
        /// responder.
        /// </remarks>
        private CachedTarget Remembering(PwDatabase database, Signature signature, Remembered remembered, StoreReadings readings)
        {
            var gateKey = remembered.GateKey;
            // codeql[cs/missed-using-statement] let go by the cached entry, or disposed below when it is not cached
            HeldBackTarget target = null;
            var kept = false;
            try
            {
                target = new HeldBackTarget(remembered.DatabaseId, gateKey, remembered.Host, () => readings.WordFor(remembered.DatabaseId));

                var path = PathOf(database);
                Discard(path);

                var entry = new CachedTarget(signature, path, null, null, new List<HeldBackTarget> { target })
                {
                    Remembered = remembered,
                    FromMemory = true,
                };
                _cache[database] = entry;
                kept = true;
                return entry;
            }
            finally
            {
                Array.Clear(gateKey, 0, gateKey.Length);
                if (!kept && target != null)
                {
                    target.Dispose();
                }
            }
        }

        /// <summary>Why a database with nothing to serve has nothing, in the words the log gives.</summary>
        private static string Unserved(StoreReading reading, IReadOnlyList<string> problems)
        {
            if (problems.Count > 0)
            {
                return "its authority cannot be read now, " + string.Join("; ", problems);
            }

            if (reading.State == StoreState.None)
            {
                return "it holds no store key now";
            }

            return reading.InForce != null && reading.InForce.Taken(StoreKinds.Retired).Count > 0
                ? "every authority it held is retired now"
                : "it holds no authority now";
        }

        /// <summary>
        /// A database holding several authorities and no decision between them: nothing is served,
        /// no responder is minted, and each candidate that reads answers `503 undecided` under its
        /// own gate key and host certificate. Called with the lock held.
        /// </summary>
        /// <remarks>
        /// **Cached like any other state**, so the log line and the parsing happen once per change
        /// rather than once per connection, and so that the chooser can ask which databases are in
        /// this state without reading any of them again. Each candidate asks the database's
        /// readings for the store's word for its own authority first, `STORE.md` §656, and
        /// answers `busy` where that authority no longer stands among several.
        ///
        /// **The same authorities, in other objects, are the same question.** The entry is held to
        /// the very objects KeePass keeps the store's text in, and a synchronize hands KeePass that
        /// text in objects of its own, as a trigger's does every few seconds under the chooser,
        /// and an entry rebuilt over the same authorities in the same state keeps whether the
        /// operator was asked, so an operator who answered or canceled is not asked again for
        /// it. Which authorities stand is told by their `id`.
        /// </remarks>
        /// <param name="state">The store's state, which the log names where it is not whole.</param>
        /// <param name="before">
        /// The entry this database had until now, let go already, or null: where it was about the
        /// same authorities, the new entry keeps whether the operator was asked, and the log names
        /// nothing it has named.
        /// </param>
        private CachedTarget Undecided(
            PwDatabase database,
            Signature signature,
            IReadOnlyList<FoundRecord> standing,
            StoreReadings readings,
            StoreState state,
            CachedTarget before)
        {
            var ids = new HashSet<string>(standing.Select(record => record.Form.Member(StoreKinds.Id)), StringComparer.Ordinal);
            var same = before != null && before.IsUndecided && before.Standing.SetEquals(ids) && before.State == state;
            var targets = new List<HeldBackTarget>();

            // Each candidate holds a copy of its gate key until it is disposed, and nothing owns
            // them before the cache does, so a throw on the way there gives back every target built.
            var kept = false;
            try
            {
                var shorts = new List<string>();
                foreach (var record in standing)
                {
                    var id = record.Form.Member(StoreKinds.Id);
                    shorts.Add(AuthorityShown.Of(id));
                    using (var material = ReadAuthority(record, new List<string>()))
                    {
                        if (material == null)
                        {
                            continue;
                        }

                        // Into a local and zeroed afterwards, for the reason `Answering` gives.
                        var gateKey = material.SniKey;
                        try
                        {
                            targets.Add(new HeldBackTarget(id, gateKey, material.HostKey, () => readings.WordFor(id)));
                        }
                        finally
                        {
                            Array.Clear(gateKey, 0, gateKey.Length);
                        }
                    }
                }

                // Under a single key in a whole store, what ends it is keeping an authority; in a
                // store that holds the gate back, what ends the store's own state.
                var heldBack = StoreWords.Of(state);
                if (!same)
                {
                    _log.Warn(heldBack == null
                        ? "not serving a database that holds " + standing.Count + " authorities until the operator keeps an authority: "
                          + string.Join(", ", shorts)
                        : "not serving a database whose store is " + heldBack + ", with " + standing.Count + " authorities standing: "
                          + string.Join(", ", shorts));
                }

                var path = PathOf(database);
                Discard(path);

                var entry = new CachedTarget(signature, path, null, null, targets)
                {
                    IsUndecided = true,
                    Standing = ids,
                    State = state,
                    Asked = same && before.Asked,
                };
                _cache[database] = entry;
                kept = true;
                return entry;
            }
            finally
            {
                if (!kept)
                {
                    // codeql[cs/missed-using-statement] disposed only when it is not cached, which no `using` can do
                    foreach (var target in targets)
                    {
                        target.Dispose();
                    }
                }
            }
        }

        /// <summary>
        /// The readings of this database's store, held for as long as it is open, so that the
        /// checked forms outlast a change of what is served. Called with the lock held.
        /// </summary>
        private HeldReadings ReadingsOf(PwDatabase database)
        {
            HeldReadings held;
            if (!_readings.TryGetValue(database, out held))
            {
                held = new HeldReadings(new StoreReadings(database, _hold, _log));
                _readings[database] = held;
            }

            var path = PathOf(database);
            if (!string.IsNullOrEmpty(path))
            {
                held.Path = path;
            }

            return held;
        }

        /// <summary>
        /// Lets go of the readings of every database that matches, their keys overwritten, and of
        /// what each remembers of a document that did not read: at a lock, an unlock, a close, a
        /// database no longer open and the unload. Called with the lock held.
        /// </summary>
        /// <remarks>
        /// A connection still holding a target of such a database reads afresh from then on, and
        /// is answered as a database that shut.
        /// </remarks>
        private void LetGoReadings(Func<PwDatabase, HeldReadings, bool> which)
        {
            foreach (var pair in _readings.Where(pair => which(pair.Key, pair.Value)).ToList())
            {
                pair.Value.Readings.Forget();
                pair.Value.Readings.Dispose();
                _readings.Remove(pair.Key);
            }
        }

        /// <summary>
        /// A database's readings, with the path it was last read at, which is how a lock finds
        /// them, and what its standing authority's document was found to be where it did not read.
        /// </summary>
        private sealed class HeldReadings
        {
            public HeldReadings(StoreReadings readings)
            {
                Readings = readings;
            }

            public StoreReadings Readings { get; private set; }

            public string Path { get; set; }

            /// <summary>
            /// The signature under which the document of the single authority standing did not
            /// read, or null: <see cref="MaterialOf"/>.
            /// </summary>
            public Signature Unreadable { get; set; }
        }

        /// <summary>
        /// What a cached entry is held to, and a document that did not read, `STORE.md` §620: the
        /// store's state, and each standing authority by its entry and by the very objects of its
        /// version.
        /// </summary>
        /// <remarks>
        /// The same objects are the same text, so an entry whose authorities and state are the
        /// same is handed out as it is, and a document that did not read under them is not read
        /// again, with nothing parsed; any other is made, or read, again.
        /// </remarks>
        private sealed class Signature
        {
            private readonly StoreState _state;
            private readonly List<KeyValuePair<string, StoreVersion>> _standing;

            public Signature(StoreReading reading)
            {
                _state = reading.State;
                _standing = reading.Answering.Select(record => new KeyValuePair<string, StoreVersion>(record.Hex, record.Form.Version)).ToList();
            }

            public bool Same(Signature other)
            {
                if (other == null || other._state != _state || other._standing.Count != _standing.Count)
                {
                    return false;
                }

                for (var index = 0; index < _standing.Count; index++)
                {
                    if (!string.Equals(_standing[index].Key, other._standing[index].Key, StringComparison.Ordinal)
                        || !_standing[index].Value.Same(other._standing[index].Value))
                    {
                        return false;
                    }
                }

                return true;
            }
        }

        /// <summary>
        /// Mints a responder from an authority's key. Settable so that a test can make the mint at a
        /// lock fail, which no stored authority does on demand, and reach the responder held since
        /// the database was first served.
        /// </summary>
        internal Func<CertifiedKey, CertifiedKey> MintResponder { get; set; } =
            authority => new AuthorityIssuer().IssueResponder(authority);

        /// <summary>
        /// Reads the document of an authority that stands, answering its material, or null with
        /// what was wrong in the list given. Every document this class reads is read here, and it
        /// is settable so that a test can count them, which nothing a database stores can show.
        /// </summary>
        internal Func<FoundRecord, List<string>, AuthorityMaterial> ReadAuthority { get; set; } =
            StoreAuthorities.Material;

        /// <summary>
        /// A responder for this database, minted while the authority is still available.
        /// </summary>
        /// <remarks>
        /// Called at both ends of a session. Once the first time the database is served after being
        /// opened, which is the mint at unlock `PAIRING.md` §308 names and is the fallback if the
        /// second one fails; and once at the lock this responder is about to answer, which is what
        /// leaves its whole life ahead of that lock. A failure here is not a failure to serve, so it
        /// is reported and the database is served without one, which costs a readable refusal while
        /// locked and nothing else.
        /// </remarks>
        private CertifiedKey Responder(AuthorityReading reading)
        {
            try
            {
                return MintResponder(reading.Material.AuthorityKey);
            }
            catch (Exception error) when (Expected.OfIssuance(error))
            {
                // `OfIssuance`, the list every site that mints from a stored authority shares, and
                // `InvalidOperationException` among it: that is what issuance raises for an
                // authority whose own dates have passed, and `AuthorityRecord.Read` ignores expiry,
                // so one reaches here. Escaping left the target half built and made the resolver
                // answer nothing for every open database, not only the expired one. What a missing
                // responder costs is the caller's to log: a lock answers with the responder it holds
                // while that is current, and a first serve leaves the mint to the lock.
                _log.Error("a responder certificate could not be minted", error);
                return null;
            }
        }

        private static string PathOf(PwDatabase database)
        {
            var connection = database.IOConnectionInfo;
            return connection == null ? null : connection.Path;
        }

        private sealed class CachedTarget : IDisposable
        {
            private readonly Signature _signature;
            private string _path;
            private readonly CertifiedKey _responder;
            private readonly MaterialTarget _target;
            private readonly List<HeldBackTarget> _undecided;

            /// <summary>What a database answers with, as it was read now.</summary>
            public CachedTarget(
                Signature signature,
                string path,
                CertifiedKey responder,
                MaterialTarget target,
                List<HeldBackTarget> undecided)
            {
                _signature = signature;
                _path = path;
                _responder = responder;
                _target = target;
                _undecided = undecided ?? new List<HeldBackTarget>();
            }

            /// <summary>What is served, or null while the database holds several authorities.</summary>
            public MaterialTarget Target
            {
                get { return _target; }
            }

            /// <summary>Whether this database holds several authorities and none is chosen.</summary>
            public bool IsUndecided { get; set; }

            /// <summary>Whether this entry answers from what the gate last served the database with.</summary>
            public bool FromMemory { get; set; }

            /// <summary>
            /// What the gate last served this database with, or null: handed on to the entry made
            /// in this entry's place, and zeroed with this entry otherwise.
            /// </summary>
            public Remembered Remembered { get; set; }

            /// <summary>What is remembered, handed over, so that letting this entry go keeps it.</summary>
            public Remembered TakeRemembered()
            {
                var remembered = Remembered;
                Remembered = null;
                return remembered;
            }

            /// <summary>
            /// The authority of every target this database answers with, which is what its
            /// connections resolved to.
            /// </summary>
            public IEnumerable<string> DatabaseIds
            {
                get
                {
                    if (_target != null)
                    {
                        yield return _target.DatabaseId;
                    }

                    foreach (var candidate in _undecided)
                    {
                        yield return candidate.DatabaseId;
                    }
                }
            }

            /// <summary>
            /// Whether the operator has been asked about this state already. A new state is a new
            /// entry, so a different set of authorities is asked about again, and an entry rebuilt
            /// over the same authorities keeps the mark of the entry before it.
            /// </summary>
            public bool Asked { get; set; }

            /// <summary>The `id` of every authority standing, for a database holding several; empty otherwise.</summary>
            public ISet<string> Standing { get; set; } = new HashSet<string>(StringComparer.Ordinal);

            /// <summary>The store's state where the database holds several authorities.</summary>
            public StoreState State { get; set; }

            /// <summary>
            /// Every target this database answers with, each with a reference taken for the caller.
            /// Called with the lock held, so nothing can release one before it is taken.
            /// </summary>
            public IEnumerable<IGateTarget> Hand()
            {
                var handed = new List<IGateTarget>();
                if (_target != null)
                {
                    _target.Retain();
                    handed.Add(_target);
                }

                foreach (var candidate in _undecided)
                {
                    candidate.Retain();
                    handed.Add(candidate);
                }

                return handed;
            }

            /// <summary>
            /// Keeps the remembered path level with the file, when there is one to read.
            /// </summary>
            /// <remarks>
            /// `SaveAs` moves `IOConnectionInfo.Path` under the same `PwDatabase`, measured on
            /// KeePass 2.61.1, so a path taken once when this was first served goes stale and the
            /// lock that follows matches nothing. Refreshed only while there is a path: a lock is
            /// announced after the database is closed, and a closed one has no path at all.
            ///
            /// KeePass announces a Save As only as a save, which this plugin does not listen for,
            /// so what catches it is the read just before the close,
            /// <see cref="OpenDatabaseTargets.Refresh"/>. Following only on a connection left a
            /// Save As and a lock with none in between matching nothing.
            /// </remarks>
            public void Follow(string path)
            {
                if (!string.IsNullOrEmpty(path))
                {
                    _path = path;
                }
            }

            /// <summary>The file this was read from, which is how a lock finds it again.</summary>
            public string Path
            {
                get { return _path; }
            }

            /// <summary>What will answer once this database is locked. Null when none could be minted.</summary>
            public CertifiedKey Responder
            {
                get { return _responder; }
            }

            /// <summary>Whether the store still stands as this was made for.</summary>
            public bool Matches(Signature signature)
            {
                return _signature.Same(signature);
            }

            /// <summary>Lets go of everything this database was served with, as the cache drops it.</summary>
            /// <remarks>
            /// The store's readings are the database's and not this entry's: they outlast a change
            /// of what is served, and go at the lock or the close that lets go of the database.
            /// </remarks>
            public void Dispose()
            {
                if (_target != null)
                {
                    _target.Dispose();
                }

                foreach (var candidate in _undecided)
                {
                    candidate.Dispose();
                }

                var remembered = TakeRemembered();
                if (remembered != null)
                {
                    remembered.Dispose();
                }
            }
        }

        /// <summary>
        /// What the gate last served a database with, `STORE.md` §656: the authority's `id`, a
        /// copy of its gate key and its host certificate and key, kept from a served target being
        /// made until the database is locked or closed, or reads with no authority to answer with
        /// in a store that holds nothing back, and the gate key zeroed then.
        /// </summary>
        /// <remarks>
        /// **The host key is let go and not overwritten**, as the host key a served target signs
        /// with is, `CA.md` §208: a BouncyCastle key over an immutable integer offers nothing to
        /// overwrite.
        /// </remarks>
        private sealed class Remembered : IDisposable
        {
            private readonly byte[] _gateKey;

            public Remembered(string databaseId, string entry, byte[] gateKey, CertifiedKey host)
            {
                DatabaseId = databaseId;
                Entry = entry;
                _gateKey = (byte[])gateKey.Clone();
                Host = host;
            }

            /// <summary>The `id` of the authority the database was served with.</summary>
            public string DatabaseId { get; private set; }

            /// <summary>The identifier of the entry that authority was served from, as text.</summary>
            public string Entry { get; private set; }

            /// <summary>The host certificate and key the database was served with.</summary>
            public CertifiedKey Host { get; private set; }

            /// <summary>A copy of the gate key, for the caller to zero.</summary>
            public byte[] GateKey
            {
                get { return (byte[])_gateKey.Clone(); }
            }

            public void Dispose()
            {
                Array.Clear(_gateKey, 0, _gateKey.Length);
            }
        }

        /// <summary>One database's authority, held open for as long as it is being served.</summary>
        private sealed class MaterialTarget : IGateTarget
        {
            private readonly AuthorityReading _reading;
            private readonly string _databaseId;
            private PwDatabase _database;
            private readonly DatabaseWriter _writer;
            private readonly IReadHold _hold;
            private readonly IGateLog _log;
            private readonly KdbxVault _vault;
            private readonly NodeTags _tags;
            private readonly StoreReadings _store;
            private readonly string _servedEntry;
            private readonly StoreVersion _servedVersion;

            // The cache holds the first of these; `Current` takes one more per caller.
            private int _holders = 1;

            /// <summary>A target serving this authority's material for this database.</summary>
            /// <param name="readings">The readings of the database's store, which the cache keeps and lets go.</param>
            /// <param name="served">The authority's record this serves, by its entry and its version.</param>
            public MaterialTarget(
                PwDatabase database,
                AuthorityReading reading,
                DatabaseWriter writer,
                IReadHold hold,
                IGateLog log,
                StoreReadings readings,
                FoundRecord served)
            {
                _servedEntry = served.Hex;
                _servedVersion = served.Form.Version;
                _database = database;
                _reading = reading;
                _hold = hold;
                _log = log ?? NullGateLog.Instance;

                // Taken once. It is a digest over bytes that cannot change while this target lives,
                // and the connection path reads it twice, so recomputing it per read is a hash and
                // a certificate export for an answer that was already known.
                _databaseId = reading.Material.AuthorityDigest;
                _writer = writer;
                // The tags keep a copy of the key, so the array it was derived into is wiped here,
                // as the copy of the host key it came from is in `TagKey`.
                var key = TagKey(reading.Material);
                try
                {
                    _tags = new NodeTags(key);
                }
                finally
                {
                    Array.Clear(key, 0, key.Length);
                }

                // The plugin's store, read once for each hold, by the vault's lookups as by
                // whatever else asks it in that hold.
                _store = readings;
                _vault = new KdbxVault(database, writer, _tags, hold, log, _store);
            }

            /// <summary>The database's tag key, with the copy of the host key it came from wiped.</summary>
            /// <remarks>
            /// A target is made only from material the store read, which keeps the host certificate's
            /// stored PKCS#12, so the bytes are there to derive from.
            /// </remarks>
            private static byte[] TagKey(AuthorityMaterial material)
            {
                var pkcs12 = material.HostPkcs12;
                try
                {
                    return NodeTags.KeyFrom(pkcs12);
                }
                finally
                {
                    if (pkcs12 != null)
                    {
                        Array.Clear(pkcs12, 0, pkcs12.Length);
                    }
                }
            }

            /// <summary>
            /// What the API reads and changes. One per served database rather than one per
            /// request, because what it holds outlives any connection: the database, the writer,
            /// the hold on KeePass's thread, and the tag key this target overwrites when it is let
            /// go.
            /// </summary>
            public IVault Vault
            {
                // Null once released, for the reason `Dispose` gives about the rest of this: a
                // target nobody holds should answer nothing rather than answer out of a database
                // whose certificates have already been reset. `LockedTarget` answers null here too.
                get { return _database == null ? null : _vault; }
            }

            public string DatabaseId
            {
                get { return _databaseId; }
            }

            /// <summary>
            /// What the store holds now of the profiles a pairing asks for, `STORE.md` §616, read
            /// afresh with the store key, and where the store does not serve this target's
            /// authority, nothing but the word the write answers the same store with,
            /// `AskedProfiles.Unserved`. Throws `DatabaseShut` where the database has gone, as
            /// `Unavailable` does.
            /// </summary>
            /// <remarks>
            /// **Asked on KeePass's thread**, by the turn that puts the dialog up and by the dialog
            /// itself, where a hold is simply run; a hold asked from any other thread holds
            /// KeePass's thread still for it, so that the tree never moves under the reading.
            /// </remarks>
            public AskedProfiles Asked(IReadOnlyCollection<string> profiles)
            {
                return _hold.Hold(() => AskedNow(profiles));
            }

            private AskedProfiles AskedNow(IReadOnlyCollection<string> profiles)
            {
                // Read into a local first, for the reason `DatabaseName` below gives: this is asked
                // from a connection thread, and the field goes away underneath it when the last
                // holder lets go. Holding KeePass's thread keeps the tree still, not this object's
                // own fields. A `NullReferenceException` is in no filter here and would be answered
                // as a fault in this plugin rather than as a database that is shut.
                var database = _database;
                if (database == null || database.RootGroup == null)
                {
                    throw new DatabaseShut("the database closed before a pairing's dialog was read");
                }

                // **Afresh, as the writer's turn reads, and let go before anything leaves**: the
                // removals of each name are counted with the store key, as the write counts them,
                // and only names and identifiers are handed out; letting the reading go overwrites
                // the bytes of every key its forms found, `CA.md` §208. Judged by the two members
                // the write judges the same store by, so that the two answer it alike,
                // `PAIRING.md` §303.
                using (var reading = new KdbxStore(database, null, _log).Read())
                {
                    return StoreReadings.Asked(reading, _databaseId, profiles, DateTimeOffset.UtcNow);
                }
            }

            public byte[] GateKey
            {
                get { return _reading.Material.SniKey; }
            }

            /// <summary>What this was built from, which is what a fresh responder is minted from.</summary>
            public AuthorityReading Reading
            {
                get { return _reading; }
            }

            /// <summary>
            /// The host the store read and checked against the authority, read off the reading as
            /// the authority is, so that the certificate served is the one that was vouched for
            /// and there is no second copy of it that could be anything else.
            /// </summary>
            public CertifiedKey Host
            {
                get { return _reading.Material.HostKey; }
            }

            public X509Certificate2 Authority
            {
                get { return _reading.Material.Authority; }
            }

            public CertifiedKey AuthorityKey
            {
                get { return _reading.Material.AuthorityKey; }
            }


            /// <summary>Takes a reference, for a caller about to use this outside the cache lock.</summary>
            public void Retain()
            {
                Interlocked.Increment(ref _holders);
            }

            /// <summary>
            /// What KeePass calls it: the name it was given, or the file it came from, read now
            /// because it can be renamed while it is open. Empty when it has neither.
            /// </summary>
            /// <remarks>
            /// Read into a local first, because `Dispose` sets the field to null when the last
            /// holder lets go and this is asked from a connection thread.
            /// </remarks>
            public string DatabaseName
            {
                get
                {
                    var database = _database;
                    if (database == null)
                    {
                        return string.Empty;
                    }

                    // The name the operator gave it in the database settings, which is the one they
                    // recognize. Most databases have never been given one, so the file it was
                    // opened from is the fallback: the file name alone, never the path, because
                    // this is read out onto a dialog and a path says where somebody keeps their
                    // passwords.
                    var named = database.Name;
                    if (!string.IsNullOrEmpty(named))
                    {
                        return named;
                    }

                    var connection = database.IOConnectionInfo;
                    return connection == null || string.IsNullOrEmpty(connection.Path)
                        ? string.Empty
                        : UrlUtil.GetFileName(connection.Path);
                }
            }

            public string AdmissionBlocked
            {
                get
                {
                    // Asked on the connection thread, not the UI thread, and the part of it that
                    // asks whether KeePass is busy is safe there without a lock. It reads two
                    // scalars, `MainForm.m_uUIBlocked` and `MessageService`'s message count, each
                    // one aligned 32-bit field that cannot be read torn.
                    //
                    // **It is not advisory for pairing and renewal**, which act on it: a refusal
                    // before the dialog costs a hello, and one after it costs the operator's
                    // approval. So the block this plugin's own save raises,
                    // while another client's write is saving, is told apart there and waited for,
                    // and the ask that decides is still the one `DatabaseWriter` makes again inside
                    // the marshaled call, on the UI thread, where neither can change underneath it.
                    return _writer == null
                        ? "this database is served without a way to write to it"
                        : _writer.Blocked(_database);
                }
            }

            /// <summary>
            /// Takes a certificate away at its own client's request, through the writer, and logs
            /// what came of it.
            /// </summary>
            /// <remarks>
            /// The line names the certificate by the start of its admission key, as the Clients
            /// page and the audit do, and never by the name it chose, which is somebody's own word.
            /// </remarks>
            public VaultWrite GiveUp(string admissionKey, Action audit)
            {
                if (_writer == null)
                {
                    return VaultWrite.Failed("this database is served without a way to write to it");
                }

                var written = _writer.GiveUp(_database, admissionKey, _databaseId, audit);
                if (written.Ok)
                {
                    _log.Info("a client gave up its own certificate: " + CertificateDigest.Shorten(admissionKey));
                }
                else if (written.IsUnverified)
                {
                    // In force in the database KeePass holds, and refused from the next request:
                    // only whether the file kept it is unknown. Or the database closed inside the
                    // save, and the audit holds a line only where KeePass reported a save of it
                    // that landed.
                    _log.Warn("a client gave up its own certificate, and the file was not verified to hold it: " +
                              CertificateDigest.Shorten(admissionKey) + ": " + written.Reason);
                }
                else
                {
                    _log.Warn("a client asked to give up its own certificate and it was not done: " +
                              CertificateDigest.Shorten(admissionKey) + ": " + written.Reason);
                }

                return written;
            }

            public VaultWrite AnswerRenewal(string clientKey, RenewalRefusal refusal, IReadOnlyCollection<string> shown)
            {
                if (_writer == null)
                {
                    return VaultWrite.Failed("this database is served without a way to write to it");
                }

                return _writer.AnswerRenewal(_database, clientKey, refusal, shown);
            }

            public AdmissionWrite Admit(AdmissionRecord record, Func<IWriteGround, string> condition, Action audit)
            {
                if (_writer == null)
                {
                    return AdmissionWrite.Failed("this database is served without a way to write to it");
                }

                return _writer.WriteAdmission(_database, record, audit, condition);
            }

            /// <summary>Never: a locked database is served by <see cref="LockedTarget"/> instead.</summary>
            public bool IsLocked
            {
                get { return false; }
            }

            /// <summary>
            /// The word a connection to the database is answered with, read now in a hold of
            /// KeePass's thread, `STORE.md` §656, or null while it is served: the store's word, and
            /// `undecided` where a second authority came to stand after this target was built
            /// beside this target's, as a connection made now is answered, `StoreReadings.WordOf`.
            /// Where several stand and this target's authority is not among them there is no word,
            /// and its admission is found by nobody, as under an authority that went.
            /// </summary>
            /// <remarks>
            /// **Answered under the authority this target serves**, with its host certificate and
            /// gate key, so its clients reach the word. Throws `VaultUnsettled` where KeePass's
            /// thread could not be held for the reading, and `DatabaseShut` where the database has
            /// gone, which the caller answers `busy` and `locked`: a reading that could not be made
            /// is never a store that holds nothing back.
            /// </remarks>
            public string Unavailable
            {
                get { return _store.WordFor(_databaseId); }
            }

            /// <summary>
            /// Whether the store, as a hold of KeePass's thread reads it at the moment of asking, is
            /// frozen, `STORE.md` §656: asked once the route is reached, and thrown out of as
            /// <see cref="Unavailable"/> is.
            /// </summary>
            public bool IsFrozen
            {
                get { return _store.Frozen(); }
            }

            /// <summary>
            /// Gives a reference back, and releases the material when the last holder does.
            /// </summary>
            /// <remarks>
            /// Counted, because the cache and a connection hold the same target at the same time.
            /// Replacing a cached entry used to reset the certificates a connection in flight was
            /// validating against, and the client was refused with a 401 it had done nothing to
            /// earn. Disposal is still prompt; it is prompt at the moment the last holder lets go
            /// rather than at the moment the next connection asks.
            /// </remarks>
            public void Dispose()
            {
                // The database goes with the last reference, so a target nobody holds answers
                // nothing rather than answering out of a live `PwDatabase` while its own
                // certificates have already been reset. `Admission` reads the group on every call,
                // and without this it would go on reporting clients as admitted.
                if (Interlocked.Decrement(ref _holders) == 0)
                {
                    _database = null;
                    _reading.Dispose();
                    _tags.Clear();
                }
            }

            /// <summary>
            /// The admission of this certificate where it counts, read now from the store the
            /// database holds now, `STORE.md` §615, with the profiles the database names and the
            /// versions of the standing answers about its client's renewals in the same hold,
            /// `STORE.md` §618.
            /// </summary>
            /// <remarks>
            /// **Read from the reading of this hold**, the very reading every other question of the
            /// hold is answered from, `STORE.md` §620, and kept nowhere: a decision that is in the
            /// gate's copy when the hold begins holds in that hold, and an admission that lands
            /// takes effect with nothing to be told.
            ///
            /// **What it does not do is keep the database out of the cache.** The target holds the
            /// `PwDatabase` and the cache is keyed on it, so a target that outlives its usefulness
            /// until the next connection prunes it pins that object. It pins no entries, because
            /// KeePass empties a `PwDatabase` when it locks or closes it, and the last holder to let
            /// go of the target drops the reference besides.
            ///
            /// **Nothing while the database no longer serves this target's authority.** A
            /// connection holds its target for as long as it lasts, and a renewal's lasts as long
            /// as the operator takes, so the authority can be recreated or deleted underneath it.
            /// Answered as no admission, so a renewal asking again after its dialog issues nothing
            /// under an authority the database has let go of.
            ///
            /// **One read step, so the authority, its retirement, the admission and the profiles
            /// the database names are read from one tree.** Read with nothing held, a lookup on a
            /// connection thread racing KeePass's thread could miss an entry that was there: a
            /// missed authority refused an admitted client `401`, and a missed retirement served an
            /// authority the database had retired.
            /// </remarks>
            public Admitted Admission(string admissionKey)
            {
                return _hold.Hold(() => AdmissionNow(admissionKey));
            }

            private Admitted AdmissionNow(string admissionKey)
            {
                // Into a local first, for the reason `Asked` gives.
                var database = _database;
                if (database == null || database.RootGroup == null)
                {
                    // Locked, between this and the check `Current` made, nearly always: KeePass
                    // empties the database before it says why. Not answered as no record, which
                    // told an admitted client `401 unpaired`; the transport answers a locked
                    // database `503 locked`, and this says the same.
                    throw new DatabaseShut("the database closed under this connection");
                }

                var reading = _store.Now(database, database.RootGroup);
                var record = Served(reading) ? StoreAdmissions.Admitted(reading, admissionKey) : null;
                return record == null ? null : new Admitted(record, ProfileNames.Of(reading).Names, reading.InForce);
            }

            /// <summary>
            /// True while the store, as this hold read it, serves this target's authority: whole,
            /// frozen or not, with this authority standing alone, in the very entry and version it
            /// was built from.
            /// </summary>
            /// <remarks>
            /// No document is parsed here, at every connection: a record whose version is another
            /// object, retired, beside a deletion record, or beside another authority answers no,
            /// and the next `Current` builds what the store holds then.
            /// </remarks>
            private bool Served(StoreReading reading)
            {
                return reading.IsWhole
                       && reading.Answering.Count == 1
                       && string.Equals(reading.Answering[0].Hex, _servedEntry, StringComparison.Ordinal)
                       && reading.Answering[0].Form.Version.Same(_servedVersion);
            }
        }
    }
}
