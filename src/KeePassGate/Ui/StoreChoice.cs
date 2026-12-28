using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using KeePassGate.Acl;
using KeePassGate.Authority;
using KeePassGate.Diagnostics;
using KeePassGate.Store;

namespace KeePassGate.Ui
{
    /// <summary>
    /// Everything a person needs to choose which of several stores a database keeps, `STORE.md`
    /// §649, taken out of the database once so the dialog showing it reads nothing itself.
    /// </summary>
    /// <remarks>
    /// **Each store is read as if its key were kept**, `StoreReading.AsIf`: its authority, the
    /// clients it admits, its profile names, how many nodes its rules name and how many entries
    /// count under it, and whether the keep's planned write would leave it whole,
    /// `KeepActs.Unkeepable`, the row naming why where it would not. **A single reading for each
    /// key**, which the plan of its keep is made over as well, and a single reading of what that
    /// keep would leave, made here, on KeePass's thread, where the question is asked, and never at
    /// a connection. Each of those readings takes the checked forms of the reading it is made
    /// from, `StoreReading.AsIf` and `StoreReading.AsApplied`: a version that reading checked
    /// under every key found is not checked again for each row, and what each checks afresh is
    /// the keep's own records and a version of an entry's history that reading did not check
    /// under every key.
    ///
    /// **A store from outside is told from the database's own** by what it holds, as the
    /// measurement found it (`measured-kept-store` 9): an authority or none, no client, no name
    /// and a few entries, against the database's authority, its clients, its names and its rules.
    /// </remarks>
    public sealed class StoreChoice
    {
        private StoreChoice(IReadOnlyList<StoreOption> options, bool split, bool lastSeenKnown)
        {
            Options = options;
            Listed = options.Select(option => option.Name).ToList();
            Split = split;
            LastSeenKnown = lastSeenKnown;
        }

        /// <summary>An option for each store listed, in the order the keys were found.</summary>
        public IReadOnlyList<StoreOption> Options { get; private set; }

        /// <summary>
        /// The name of the key of every store listed, which is what an answer to this choice is about
        /// and what the write of that answer is held to.
        /// </summary>
        public IReadOnlyList<string> Listed { get; private set; }

        /// <summary>Whether the store was split when the choice was made, rather than whole with keys set aside.</summary>
        public bool Split { get; private set; }

        /// <summary>
        /// Whether the audit could be read at all. False makes every "last request" unknown, which
        /// the dialog shows as that rather than as "never".
        /// </summary>
        public bool LastSeenKnown { get; private set; }

        /// <summary>
        /// The choice a reading with more than a key found offers: over a split store, each key
        /// that stands; over a store judged under a single key, every key found, the key that
        /// stands listed and not kept again. Null where no key is judged, or a single key is found.
        /// </summary>
        /// <param name="line">The line of the store the keep's write goes into, `IGateStore.Line`.</param>
        /// <param name="lastSeen">
        /// When each admission key was last written down in the audit, or null when it could not
        /// be read. Asked once, for every client of every store at once.
        /// </param>
        public static StoreChoice From(
            StoreReading reading,
            int line,
            Func<ICollection<string>, IDictionary<string, DateTimeOffset>> lastSeen,
            IGateLog log)
        {
            if (reading == null || !reading.Judged || reading.Found.Count < 2)
            {
                return null;
            }

            var logger = log ?? NullGateLog.Instance;
            var split = reading.State == StoreState.Split;
            var keys = reading.Found.Select(found => found.Name)
                .Where(name => !split || reading.Standing.Contains(name))
                .ToList();
            var now = DateTimeOffset.UtcNow;
            var read = keys.Select(name => Read(reading, name, line, split, now, logger)).ToList();

            IDictionary<string, DateTimeOffset> seen = null;
            if (lastSeen != null)
            {
                try
                {
                    seen = lastSeen(read.SelectMany(option => option.Admitted).Select(record => record.AdmissionKey).Distinct(StringComparer.Ordinal).ToList());
                }
                catch (Exception error) when (Expected.OfStorage(error))
                {
                    logger.Warn("the audit could not be read for when clients last connected: " + error.Message);
                }
            }

            var options = read.Select(option => option.With(seen)).ToList();
            return new StoreChoice(options, split, seen != null);
        }

        /// <summary>The store under a key, as the keep of that key would leave it to be read.</summary>
        private static StoreOption Read(StoreReading reading, string name, int line, bool split, DateTimeOffset now, IGateLog log)
        {
            var standsAlone = !split && reading.Standing.Count == 1 && reading.Standing[0] == name;
            using (var alone = reading.AsIf(name))
            {
                var problem = standsAlone ? StoreOption.StandsAlone : KeepActs.Unkeepable(reading, name, line, alone);
                var option = new StoreOption(name, !split && !reading.Standing.Contains(name), problem)
                {
                    Entries = alone.InForce == null ? 0 : alone.InForce.Records.Count,
                };

                if (alone.InForce != null)
                {
                    option.Profiles = ProfileNames.Of(alone).Names;
                    var rules = StoredRules.Of(alone);
                    option.Rules = rules.Profiles.SelectMany(rules.Named).Distinct(StringComparer.Ordinal).Count();
                }

                using (var authority = AuthorityService.Read(alone))
                {
                    if (authority.IsPresent)
                    {
                        option.Fingerprint = authority.Material.AuthorityDigest;
                        option.Authority = AuthorityShown.Of(option.Fingerprint);
                        option.Created = AuthorityIssuer.MadeAt(authority.Material.Authority);

                        // Under this authority rather than under the authority served: a store a
                        // keep set aside reads as stopped, which serves none, until it is kept.
                        option.Admitted = Admitted(StoreAdmissions.Listing(alone, option.Fingerprint), authority.Material.Authority, now, log);
                    }
                    else if (authority.Presence == AuthorityPresence.Undecided)
                    {
                        option.Authority = "undecided (" + authority.Candidates.Count.ToString(CultureInfo.InvariantCulture) + ")";
                        option.Admitted = authority.Candidates.Where(candidate => candidate.IsWhole)
                            .SelectMany(candidate => Admitted(StoreAdmissions.Listing(alone, candidate.Fingerprint), candidate.Material.Authority, now, log))
                            .ToList();
                    }
                    else
                    {
                        option.Authority = authority.Presence == AuthorityPresence.Damaged ? "unreadable" : "none";
                    }
                }

                return option;
            }
        }

        /// <summary>
        /// The admissions a listing holds whose client the authority would let in, judged as the
        /// clients page judges its rows, newest first.
        /// </summary>
        private static List<AdmissionRecord> Admitted(AdmissionListing listing, System.Security.Cryptography.X509Certificates.X509Certificate2 issuer, DateTimeOffset now, IGateLog log)
        {
            var admitted = new List<AdmissionRecord>();
            foreach (var record in listing.Records.Where(record => listing.StandingOf(record) == AdmissionStanding.Admitted))
            {
                try
                {
                    using (var certificate = record.Certificate())
                    {
                        if (ClientReaches.GetsIn(certificate, issuer, now))
                        {
                            admitted.Add(record);
                        }
                    }
                }
                catch (Exception error) when (Expected.OfCryptography(error))
                {
                    log.Warn("an admission record could not be checked against a store's authority: " + error.Message);
                }
            }

            return admitted.OrderByDescending(record => record.Admitted).ToList();
        }
    }

    /// <summary>A store the operator could keep, or a store the plugin may not write.</summary>
    public sealed class StoreOption
    {
        /// <summary>The word in the state column for the store that stands alone.</summary>
        public const string Kept = "kept";

        /// <summary>
        /// The refusal for the store that stands alone: it is listed, and not kept again.
        /// </summary>
        internal static readonly KeepRefusal StandsAlone = new KeepRefusal(Kept, "the store under this key stands already");

        internal StoreOption(string name, bool setAside, KeepRefusal problem)
        {
            Name = name;
            SetAside = setAside;
            Problem = problem == null ? null : problem.Reason;
            Kind = problem == null ? null : problem.Kind;
            Authority = "none";
            Profiles = Array.Empty<string>();
            Admitted = new List<AdmissionRecord>();
            Clients = Array.Empty<ChoiceClient>();
        }

        /// <summary>The name of the store key, 64 lowercase hexadecimal characters.</summary>
        public string Name { get; private set; }

        /// <summary>The first eight characters of the key's name, for the list's first column.</summary>
        public string ShortName
        {
            get { return Name.Substring(0, 8); }
        }

        /// <summary>Whether a keep set the key aside, rather than its standing.</summary>
        public bool SetAside { get; private set; }

        /// <summary>
        /// The authority the store serves as its short fingerprint, `none`, `undecided` and how
        /// many, or `unreadable`.
        /// </summary>
        public string Authority { get; internal set; }

        /// <summary>The whole fingerprint of the authority served, or null where none is.</summary>
        public string Fingerprint { get; internal set; }

        /// <summary>When the authority served was made, or null.</summary>
        public DateTime? Created { get; internal set; }

        /// <summary>The names on the store's list.</summary>
        public IReadOnlyList<string> Profiles { get; internal set; }

        /// <summary>The number of nodes the store's rules name for any profile.</summary>
        public int Rules { get; internal set; }

        /// <summary>The number of records that count under the store's key.</summary>
        public int Entries { get; internal set; }

        /// <summary>The clients the store admits, with when each was last seen, newest first.</summary>
        public IReadOnlyList<ChoiceClient> Clients { get; private set; }

        /// <summary>
        /// The reason the store cannot be kept, a phrase with no period at its end, or null where
        /// it can.
        /// </summary>
        public string Problem { get; private set; }

        /// <summary>
        /// The word of why the store cannot be kept, `KeepRefusal`: `full`, `outdated`, `stopped`,
        /// `not alone` or `refused`, or <see cref="Kept"/> for the store that stands alone; null
        /// where the store can be kept.
        /// </summary>
        public string Kind { get; private set; }

        /// <summary>Whether the store can be kept.</summary>
        public bool CanKeep
        {
            get { return Problem == null; }
        }

        /// <summary>
        /// The text of the row's state column: <see cref="Kind"/> for a store that cannot be kept,
        /// `set aside` for a store that can be kept and whose key a keep set aside, and nothing for
        /// any other store.
        /// </summary>
        public string State
        {
            get
            {
                if (Kind != null)
                {
                    return Kind;
                }

                return SetAside ? "set aside" : string.Empty;
            }
        }

        /// <summary>The number of clients the store admits, each once by its client key.</summary>
        public int ClientCount
        {
            get { return Clients.Select(client => client.ClientKey).Distinct(StringComparer.Ordinal).Count(); }
        }

        internal List<AdmissionRecord> Admitted { get; set; }

        /// <summary>The option with its clients described, each with when the audit last saw it.</summary>
        internal StoreOption With(IDictionary<string, DateTimeOffset> seen)
        {
            Clients = Admitted.Select(record =>
            {
                DateTimeOffset when;
                return new ChoiceClient(
                    ClientList.Describe(record),
                    record.ClientKey,
                    record.Profiles,
                    record.Admitted,
                    seen != null && seen.TryGetValue(record.AdmissionKey, out when) ? when : (DateTimeOffset?)null);
            }).ToList();
            return this;
        }
    }
}
