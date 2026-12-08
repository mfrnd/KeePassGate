using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Threading;
using KeePassGate.Acl;
using KeePassGate.Authority;
using KeePassGate.Bridge;
using KeePassGate.Diagnostics;
using KeePassGate.Pipeline;
using KeePassGate.Store;
using KeePassGate.Testing;
using KeePassGate.Ui;
using KeePassLib;
using KeePassLib.Cryptography.KeyDerivation;
using KeePassLib.Keys;
using KeePassLib.Security;
using KeePassLib.Serialization;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace KeePassGate.Host.Tests
{
    /// <summary>
    /// The files Keepass2Android is given on an emulator, and the reading of what it gives back:
    /// `STORE.md` §644 item 5, the store's summary entries on a device, against the store as the
    /// product at master writes it.
    /// </summary>
    /// <remarks>
    /// A measurement and no gate: explicit, run by name, with the directory in
    /// <see cref="DirectoryVariable"/>. `Write_the_bases` writes `bases\big-A.kdbx`, a store made by
    /// the product's own acts over a real database (every kind of record the product writes but a
    /// keep record, a compaction's ledger, and a summary entry naming hundreds of summary entries
    /// in `after` and restating hundreds of decisions), and `bases\big-B.kdbx`, the same store a
    /// second later with a further revocation written by the product; each saved under the
    /// password the emulator's cases type, with the certificates beside it. `Read_the_runs` reads
    /// `pulled\manifest.txt` (`program tag opened [arriving]`) and writes `read.txt`: the meaning
    /// of the store in each file, as the product reads it, against the base opened and, for a
    /// merge, against KeePass's own Synchronize of the same two bases; every entry of the store
    /// string by string, with protection, history and the deletion records; and the store after
    /// the next write of the plugin's own.
    /// </remarks>
    [TestFixture]
    [Apartment(ApartmentState.STA)]
    [Explicit("a measurement's files, made and read by hand")]
    public sealed class K2aStoreFilesTests
    {
        /// <summary>The directory the bases go into and the pulled files come from.</summary>
        public const string DirectoryVariable = "KPG_K2A_FILES";

        /// <summary>The invented password the emulator's cases type.</summary>
        private const string Password = "dummy-password-for-a-throwaway-file";

        private const int Renewals = 260;
        private const int RevocationsBeforeCompaction = 120;
        private const int Revocations = 650;
        private const int TakenAway = 150;

        [Test]
        public void Write_the_bases()
        {
            var bases = Paths.Join(Root(), "bases");
            Directory.CreateDirectory(bases);
            var made = new StringBuilder();
            var certificates = new Dictionary<string, X509Certificate2>(StringComparer.Ordinal);
            using (var database = TemporaryDatabase.New())
            {
                var db = database.Database;
                var general = Group(db.RootGroup, "General");
                var banking = Group(db.RootGroup, "Banking");
                var p1 = Ordinary(db.RootGroup, "P1", "p1-old");
                Ordinary(general, "G1", "g1-secret");
                var b1 = Ordinary(banking, "B1", "b1-secret");

                var store = Store(db);
                StoreSeeds.Authority(store);
                StoreSeeds.Name(store, "ops");
                StoreSeeds.Name(store, "read");
                StoreSeeds.Name(store, "audit");

                var paired = Issued(store, "agent-fictitious");
                certificates["paired"] = paired;
                var origin = StoreSeeds.Admit(store, paired, DateTimeOffset.UtcNow, "ops");
                var second = Issued(store, "agent-second");
                certificates["second"] = second;
                var secondRecord = StoreSeeds.Admit(store, second, DateTimeOffset.UtcNow, "read");
                var third = Issued(store, "agent-third");
                certificates["third"] = third;
                StoreSeeds.Admit(store, third, DateTimeOffset.UtcNow, "ops", "read");
                var gone = Issued(store, "agent-revoked");
                certificates["revoked"] = gone;
                var goneRecord = StoreSeeds.Admit(store, gone, DateTimeOffset.UtcNow, "ops");
                StoreSeeds.Revoke(store, goneRecord.ClientKey);

                // Rules per profile at a group, at an entry, and a seal.
                StoreSeeds.Rule(store, Node(general), ("ops", "CRUSDL.."), ("read", ".R...L.."));
                StoreSeeds.Rule(store, Node(p1), ("read", ".R...L.P"));
                StoreSeeds.Seal(store, Node(banking), ("ops", ".R...L.."));
                StoreSeeds.Rule(store, Node(b1), ("ops", ".R...LAP"));
                StoreSeeds.Refuse(store, secondRecord.ClientKey, RenewalRefusal.Forever());
                StoreSeeds.Unname(store, "audit");

                // A certificate renewed many times; the first two renewals are kept to be answered.
                var served = StoreSeeds.Served(store);
                for (var at = 0; at < Renewals; at++)
                {
                    var renewal = Issued(store, "agent-fictitious");
                    StoreSeeds.Admit(store, AdmissionRecord.For(renewal, DateTimeOffset.UtcNow, origin.Profiles, served, origin.ClientKey, origin.AdmissionKey));
                    if (at < 2)
                    {
                        certificates["renewal-" + (at + 1).ToString(CultureInfo.InvariantCulture)] = renewal;
                    }
                    else
                    {
                        renewal.Reset();
                    }
                }

                // The first certificate given up: its record and its item name every renewal.
                StoreSeeds.TakeAway(store, CertificateDigest.Of(paired));
                for (var at = 0; at < RevocationsBeforeCompaction; at++)
                {
                    StoreSeeds.Revoke(store, RandomDigest());
                }

                for (var at = 0; at < TakenAway / 2; at++)
                {
                    StoreSeeds.TakeAway(store, RandomDigest());
                }

                // Compact store at the tab's OK: a ledger naming every summary entry replaced and
                // carrying the statements of the certificates taken away.
                CompactAtOk(db);

                for (var at = 0; at < TakenAway / 2; at++)
                {
                    StoreSeeds.TakeAway(store, RandomDigest());
                }

                // A record edited by hand, as KeePass's entry dialog edits it, set back by the
                // plugin's next write: its history holds the version written and the edit.
                var edited = Entries(db, StoreKinds.Profile).First();
                Edit(db, edited, StoreComposer.Data, edited.Strings.ReadSafe(StoreComposer.Data).Replace("\"nonce\":\"", "\"nonce\":\"0"));

                for (var at = 0; at < Revocations; at++)
                {
                    StoreSeeds.Revoke(store, RandomDigest());
                }

                // An ordinary entry edited three times, each with a history item.
                Edit(db, p1, PwDefs.PasswordField, "p1-second");
                Edit(db, p1, PwDefs.PasswordField, "p1-third");
                Edit(db, p1, PwDefs.UserNameField, "user-p1-changed");

                Export(db, Paths.Join(bases, "big-A.kdbx"));

                // The second copy, as the gate writes a second later: a revocation of a client that
                // the first copy admits.
                Thread.Sleep(1100);
                using (var reading = store.Read())
                {
                    StoreSeeds.Revoke(store, StoreAdmissions.Admitted(reading, CertificateDigest.Of(third)).ClientKey);
                }

                Export(db, Paths.Join(bases, "big-B.kdbx"));
                WriteCertificates(Paths.Join(bases, "big.certs"), certificates);
            }

            foreach (var name in new[] { "big-A", "big-B" })
            {
                var path = Paths.Join(bases, name + ".kdbx");
                var opened = Open(path);
                try
                {
                    made.AppendLine("== " + name + ": " + new FileInfo(path).Length + " bytes, KDBX " + Version(path));
                    made.AppendLine(Meaning(opened, certificates));
                    made.AppendLine(Shape(opened));
                }
                finally
                {
                    opened.Close();
                }
            }

            File.WriteAllText(Paths.Join(bases, "made.txt"), made.ToString());
            TestContext.Out.WriteLine(made.ToString());
        }

        [Test]
        public void Read_the_runs()
        {
            var root = Root();
            var report = new StringBuilder();
            var certificates = ReadCertificates(Paths.Join(root, "bases", "big.certs"));
            foreach (var line in File.ReadAllLines(Paths.Join(root, "pulled", "manifest.txt")).Where(text => text.Trim().Length > 0 && !text.StartsWith("#", StringComparison.Ordinal)))
            {
                var parts = line.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                var program = parts[0];
                var tag = parts[1];
                var opened = parts[2];
                var arriving = parts.Length > 3 ? parts[3] : null;
                report.AppendLine("== " + program + " " + tag + ": opened " + opened + (arriving == null ? string.Empty : ", arriving " + arriving));
                var file = Paths.Join(root, "pulled", program, tag + ".kdbx");
                if (!File.Exists(file))
                {
                    report.AppendLine("  no file");
                    continue;
                }

                try
                {
                    Read(report, root, program, tag, file, opened, arriving, certificates);
                }
                catch (Exception error)
                {
                    report.AppendLine("  THREW " + error.GetType().Name + ": " + error.Message);
                }
            }

            File.WriteAllText(Paths.Join(root, "read.txt"), report.ToString());
            TestContext.Out.WriteLine(report.ToString());
        }

        private static void Read(StringBuilder report, string root, string program, string tag, string file, string opened, string arriving, IDictionary<string, X509Certificate2> certificates)
        {
            var bases = Paths.Join(root, "bases");
            report.AppendLine("  file " + new FileInfo(file).Length + " bytes, KDBX " + Version(file) + ", KDF " + Kdf(file));
            var result = Open(file);
            try
            {
                var meaning = Meaning(result, certificates);
                report.AppendLine("  read:");
                report.AppendLine(Indent(meaning, "    "));

                var given = Open(Paths.Join(bases, opened + ".kdbx"));
                try
                {
                    report.AppendLine("  meaning against the base opened: " + Diff(Meaning(given, certificates), meaning));
                }
                finally
                {
                    given.Close();
                }

                if (arriving != null)
                {
                    var target = Open(Paths.Join(bases, opened + ".kdbx"));
                    var source = Open(Paths.Join(bases, arriving + ".kdbx"));
                    try
                    {
                        target.MergeIn(source, PwMergeMethod.Synchronize, null);
                        var reference = Meaning(target, certificates);
                        report.AppendLine("  meaning against KeePass's Synchronize of the same two: " + Diff(reference, meaning));
                        report.AppendLine("  the store against KeePass's Synchronize of the same two:");
                        StoreAgainst(report, result, new List<PwDatabase> { target }, "    ", true);
                    }
                    finally
                    {
                        target.Close();
                        source.Close();
                    }
                }

                var givenBases = new List<PwDatabase> { Open(Paths.Join(bases, opened + ".kdbx")) };
                if (arriving != null)
                {
                    givenBases.Add(Open(Paths.Join(bases, arriving + ".kdbx")));
                }

                try
                {
                    report.AppendLine("  the store against the bases given:");
                    StoreAgainst(report, result, givenBases, "    ", false);
                }
                finally
                {
                    foreach (var database in givenBases)
                    {
                        database.Close();
                    }
                }

                report.AppendLine("  ordinary entries: " + Ordinaries(result));

                if (StateOf(result) == StoreState.Whole)
                {
                    PairAnother(result);
                    var written = Paths.Join(root, "written", program + "-" + tag + ".kdbx");
                    Directory.CreateDirectory(Path.GetDirectoryName(written));
                    result.SaveAs(IOConnectionInfo.FromPath(written), false, null);
                    var reopened = Open(written);
                    try
                    {
                        report.AppendLine("  after the next write of the plugin's own, saved and opened again: " + Line(reopened));
                    }
                    finally
                    {
                        reopened.Close();
                    }
                }
            }
            finally
            {
                if (result.IsOpen)
                {
                    result.Close();
                }
            }
        }

        /// <summary>
        /// What the store means as the product reads it: its state and counts, the authorities, the
        /// format, the names, what takes access away, the admissions and what each certificate is
        /// answered, every node's rules, every client's renewal answer, and the summary entries
        /// and ledgers in force.
        /// </summary>
        private static string Meaning(PwDatabase database, IDictionary<string, X509Certificate2> certificates)
        {
            var lines = new List<string>();
            using (var reading = Store(database).Read())
            {
                lines.Add("state " + reading.State + (reading.Reason == null ? string.Empty : " (" + reading.Reason + ")"));
                lines.Add("damage " + reading.Damage + ", passed over " + reading.Passed + ", by history " + reading.ByHistory);
                lines.Add("authorities answering " + string.Join(" ", reading.Answering.Select(record => record.Form.Member(StoreKinds.Id)).OrderBy(id => id, StringComparer.Ordinal)));
                var inForce = reading.InForce;
                if (inForce != null)
                {
                    lines.Add("served " + StoreAuthorities.Served(reading));
                    lines.Add("format " + inForce.Format + ", plugin " + inForce.Plugin);
                    lines.Add("names " + string.Join(" ", ProfileNames.Of(reading).Names));
                    foreach (var kind in new[] { StoreKinds.Revoked, StoreKinds.Retired, StoreKinds.Withdrawn, StoreKinds.Removed })
                    {
                        var taken = inForce.Taken(kind).OrderBy(subject => subject, StringComparer.Ordinal).ToList();
                        lines.Add("taken " + kind + ": " + taken.Count + ", " + Digest(string.Join(" ", taken)));
                    }

                    var listing = StoreAdmissions.Listing(reading);
                    lines.Add("admissions " + listing.Records.Count + ", unreadable " + listing.Unreadable.Count + ", complete " + listing.Complete + ", "
                        + Digest(string.Join(" ", listing.Records.Select(record => record.AdmissionKey + "/" + record.ClientKey + "/" + string.Join(",", record.Profiles) + "/" + listing.StandingOf(record)).OrderBy(text => text, StringComparer.Ordinal))));
                    foreach (var client in listing.Records.Select(record => record.ClientKey).Distinct(StringComparer.Ordinal).OrderBy(key => key, StringComparer.Ordinal))
                    {
                        var answer = StoredRenewals.AnswerOf(inForce, client);
                        lines.Add("renewal answer " + client.Substring(0, 12) + ": " + (answer == null ? "none" : answer.IsForever ? "forever" : answer.IsThisSession ? "this session" : "until " + answer.NotBefore));
                    }

                    var rules = StoredRules.Of(reading);
                    foreach (var node in Nodes(database))
                    {
                        var rule = rules.At(node.Key);
                        if (rule.Profiles.Count == 0 && rule.Switch.Versions.Count == 0)
                        {
                            continue;
                        }

                        lines.Add("rule at " + node.Value + ": " + string.Join(", ", rule.Profiles.Select(profile =>
                        {
                            var row = rule.Row(profile);
                            return profile + "=" + VerbMask.Of(row.Grants) + (row.Refuses ? " refuses" : string.Empty) + " limit " + VerbMask.Of(rule.Limit(profile));
                        })) + (rule.Switch.Versions.Count > 0 ? "; sealed" + (rule.Switch.Refuses ? ", refusing" : string.Empty) : string.Empty));
                    }

                    lines.Add("summary entries in force " + inForce.HeadsInForce.Count + ", items " + string.Join("/", inForce.HeadsInForce.Select(head => head.Form.Items.Count))
                        + ", after " + string.Join("/", inForce.HeadsInForce.Select(head => Count(head.Form.Member(StoreKinds.After))))
                        + "; lost heads " + inForce.LostHeads.Count + ", told " + inForce.Told.Count);
                    lines.Add("ledgers present " + inForce.Ledger.Present.Count + ", in force " + StoreLedgers.InForce(inForce).Count + ", naming " + StoreLedgers.Named(inForce)
                        + ", carrying " + string.Join("/", StoreLedgers.InForce(inForce).Select(ledger => ledger.Form.Carried.Count)) + ", lost " + inForce.LostLedgers.Count);
                }
            }

            using (var targets = new OpenDatabaseTargets(delegate { return new[] { database }; }, null, NullGateLog.Instance))
            {
                var current = targets.Current();
                foreach (var certificate in certificates.OrderBy(pair => pair.Key, StringComparer.Ordinal))
                {
                    var identity = current.Select(target => ClientCredentials.For(certificate.Value, target, NullGateLog.Instance)).FirstOrDefault(found => found.IsPaired);
                    lines.Add("answer " + certificate.Key + ": " + (identity == null
                        ? "refused"
                        : "admitted " + string.Join(",", identity.Profiles) + (identity.Removed != null && identity.Removed.Count > 0 ? " less " + string.Join(",", identity.Removed) : string.Empty)));
                }
            }

            return string.Join("\n", lines);
        }

        private static string Line(PwDatabase database)
        {
            using (var reading = Store(database).Read())
            {
                return reading.State + (reading.Reason == null ? string.Empty : " (" + reading.Reason + ")")
                    + ", damage " + reading.Damage + ", passed over " + reading.Passed + ", by history " + reading.ByHistory;
            }
        }

        private static StoreState StateOf(PwDatabase database)
        {
            using (var reading = Store(database).Read())
            {
                return reading.State;
            }
        }

        /// <summary>The meaning's lines that differ, or "the same".</summary>
        private static string Diff(string expected, string actual)
        {
            var was = expected.Split('\n');
            var now = actual.Split('\n');
            var gone = was.Except(now).ToList();
            var come = now.Except(was).ToList();
            if (gone.Count == 0 && come.Count == 0)
            {
                return "the same";
            }

            return "DIFFERS: " + string.Join(" | ", gone.Select(text => "- " + text).Concat(come.Select(text => "+ " + text)));
        }

        /// <summary>The shape of the store in a file: its entries by kind, the longest strings, the history and the deletion records.</summary>
        private static string Shape(PwDatabase database)
        {
            var entries = StoreEntries(database);
            var lines = new List<string>
            {
                "store entries " + entries.Count + ": " + string.Join(", ", entries.GroupBy(entry => entry.Strings.ReadSafe(StoreComposer.Kind)).OrderBy(kind => kind.Key, StringComparer.Ordinal).Select(kind => kind.Key + " " + kind.Count())),
                "store strings " + entries.Sum(entry => entry.Strings.UCount) + ", protected " + entries.Sum(entry => entry.Strings.Count(pair => pair.Value.IsProtected)),
                "store history items " + entries.Sum(entry => entry.History.UCount) + " on " + entries.Count(entry => entry.History.UCount > 0) + " entries",
                "deletion records " + database.DeletedObjects.UCount,
                "longest strings: " + string.Join(", ", entries.SelectMany(entry => entry.Strings.Select(pair => new { Entry = entry, pair.Key, pair.Value.Length }))
                    .OrderByDescending(found => found.Length).Take(4).Select(found => Name(found.Entry) + " " + found.Key + " " + found.Length)),
            };
            return string.Join("\n", lines);
        }

        /// <summary>
        /// Every entry of the store in the file a program left, string by string and with its
        /// history, against the same entry in the databases given, and the deletion records.
        /// </summary>
        private static void StoreAgainst(StringBuilder report, PwDatabase result, IList<PwDatabase> given, string indent, bool exact)
        {
            var have = StoreEntries(result);
            var had = given.Select(StoreEntries).ToList();
            var same = 0;
            foreach (var entry in have)
            {
                var versions = had.Select(entries => entries.SingleOrDefault(found => found.Uuid.Equals(entry.Uuid))).Where(found => found != null).ToList();
                if (versions.Count == 0)
                {
                    report.AppendLine(indent + "NEW " + Name(entry) + ": " + Strings(entry) + "; history " + entry.History.UCount);
                    continue;
                }

                if (versions.Any(version => Strings(version) == Strings(entry) && HistoryOf(version) == HistoryOf(entry) && version.ParentGroup.Uuid.Equals(entry.ParentGroup.Uuid)))
                {
                    same++;
                    continue;
                }

                var nearest = versions[0];
                report.AppendLine(indent + "CHANGED " + Name(entry) + ": " + StringDifferences(nearest, entry)
                    + "; history " + string.Join("/", versions.Select(version => version.History.UCount.ToString(CultureInfo.InvariantCulture)))
                    + " given, " + entry.History.UCount + " now; parent " + (nearest.ParentGroup.Uuid.Equals(entry.ParentGroup.Uuid) ? "as given" : "MOVED"));
                foreach (var item in entry.History)
                {
                    report.AppendLine(indent + "  history item: " + Strings(item));
                }
            }

            foreach (var entries in had)
            {
                foreach (var entry in entries.Where(found => !have.Any(kept => kept.Uuid.Equals(found.Uuid))))
                {
                    var deleted = result.DeletedObjects.Any(record => record.Uuid.Equals(entry.Uuid));
                    if (!exact && deleted)
                    {
                        continue;
                    }

                    report.AppendLine(indent + "GONE " + Name(entry) + (deleted ? ", with its deletion record" : ", with no deletion record"));
                }
            }

            var deletedNow = new HashSet<string>(result.DeletedObjects.Select(deleted => deleted.Uuid.ToHexString()), StringComparer.Ordinal);
            var deletedGiven = new HashSet<string>(given.SelectMany(database => database.DeletedObjects).Select(deleted => deleted.Uuid.ToHexString()), StringComparer.Ordinal);
            report.AppendLine(indent + "entries of the store: " + have.Count + " now, " + same + " as given; deletion records: "
                + deletedNow.Count + " now, " + deletedGiven.Count + " in what was given, "
                + deletedGiven.Count(uuid => !deletedNow.Contains(uuid)) + " of those gone, "
                + deletedNow.Count(uuid => !deletedGiven.Contains(uuid)) + " new");
            foreach (var uuid in deletedGiven.Where(found => !deletedNow.Contains(found)).OrderBy(found => found, StringComparer.Ordinal))
            {
                report.AppendLine(indent + "DELETION RECORD GONE: " + uuid);
            }

            foreach (var uuid in deletedNow.Where(found => !deletedGiven.Contains(found)).OrderBy(found => found, StringComparer.Ordinal))
            {
                var named = given.SelectMany(database => database.RootGroup.GetEntries(true)).FirstOrDefault(entry => entry.Uuid.ToHexString() == uuid);
                report.AppendLine(indent + "deletion record new: " + uuid + (named == null ? string.Empty : ", naming " + Name(named)));
            }

            var largest = have.SelectMany(entry => entry.Strings.Select(pair => new { Entry = entry, pair.Key, pair.Value }))
                .OrderByDescending(found => found.Value.Length).Take(4).ToList();
            report.AppendLine(indent + "longest strings: " + string.Join(", ", largest.Select(found => Name(found.Entry) + " " + found.Key + " " + found.Value.Length
                + (found.Value.IsProtected ? "p" : string.Empty) + ":" + Digest(found.Value.ReadString()))));
            report.AppendLine(indent + "protected strings " + have.Sum(entry => entry.Strings.Count(pair => pair.Value.IsProtected))
                + " now, " + had.Select(entries => entries.Sum(entry => entry.Strings.Count(pair => pair.Value.IsProtected)).ToString(CultureInfo.InvariantCulture)).Aggregate((a, b) => a + "/" + b) + " given"
                + "; history items " + have.Sum(entry => entry.History.UCount) + " now, "
                + had.Select(entries => entries.Sum(entry => entry.History.UCount).ToString(CultureInfo.InvariantCulture)).Aggregate((a, b) => a + "/" + b) + " given");
        }

        private static string Ordinaries(PwDatabase database)
        {
            return string.Join(", ", database.RootGroup.GetEntries(true).Where(entry => entry.Strings.Get(StoreComposer.Kind) == null)
                .Select(entry => entry.Strings.ReadSafe(PwDefs.TitleField) + "[" + entry.Strings.ReadSafe(PwDefs.UserNameField) + "/" + entry.Strings.ReadSafe(PwDefs.PasswordField) + ", history " + entry.History.UCount + "]")
                .OrderBy(text => text, StringComparer.Ordinal));
        }

        private static string HistoryOf(PwEntry entry)
        {
            return string.Join("|", entry.History.Select(Strings));
        }

        private static string Name(PwEntry entry)
        {
            return entry.Uuid.ToHexString().Substring(0, 12) + " " + (entry.Strings.ReadSafe(StoreComposer.Kind) ?? "?");
        }

        /// <summary>Every string of an entry: its name, length, protection and a short digest.</summary>
        private static string Strings(PwEntry entry)
        {
            return string.Join(" ", entry.Strings.OrderBy(pair => pair.Key, StringComparer.Ordinal)
                .Select(pair => pair.Key + "=" + pair.Value.Length + (pair.Value.IsProtected ? "p" : string.Empty) + ":" + Digest(pair.Value.ReadString())));
        }

        private static string StringDifferences(PwEntry before, PwEntry after)
        {
            var names = before.Strings.Select(pair => pair.Key).Union(after.Strings.Select(pair => pair.Key)).OrderBy(name => name, StringComparer.Ordinal);
            var changed = new List<string>();
            foreach (var name in names)
            {
                var was = before.Strings.Get(name);
                var now = after.Strings.Get(name);
                if (was == null)
                {
                    changed.Add("+" + name);
                }
                else if (now == null)
                {
                    changed.Add("-" + name);
                }
                else if (was.ReadString() != now.ReadString())
                {
                    changed.Add(name + " text " + was.Length + " to " + now.Length);
                }
                else if (was.IsProtected != now.IsProtected)
                {
                    changed.Add(name + " protection " + was.IsProtected + " to " + now.IsProtected);
                }
            }

            return changed.Count == 0 ? "strings as given" : string.Join(", ", changed);
        }

        private static string Digest(string text)
        {
            using (var sha = SHA256.Create())
            {
                return Hex.Of(sha.ComputeHash(Encoding.UTF8.GetBytes(text))).Substring(0, 12);
            }
        }

        private static int Count(string after)
        {
            return string.IsNullOrEmpty(after) ? 0 : after.Split(' ').Length;
        }

        private static string Indent(string text, string indent)
        {
            return string.Join("\n", text.Split('\n').Select(line => indent + line));
        }

        /// <summary>Every entry of the database that carries a kind of the store's, wherever it is.</summary>
        private static List<PwEntry> StoreEntries(PwDatabase database)
        {
            return database.RootGroup.GetEntries(true).Where(entry => entry.Strings.Get(StoreComposer.Kind) != null).ToList();
        }

        private static IEnumerable<PwEntry> Entries(PwDatabase database, string kind)
        {
            return StoreEntries(database).Where(entry => entry.Strings.ReadSafe(StoreComposer.Kind) == kind);
        }

        /// <summary>Every node of the operator's tree, by its identifier, with a name to print.</summary>
        private static IEnumerable<KeyValuePair<string, string>> Nodes(PwDatabase database)
        {
            yield return new KeyValuePair<string, string>(Hex.Of(database.RootGroup.Uuid.UuidBytes), "root");
            foreach (var group in database.RootGroup.GetGroups(true).Where(found => !StoreFormat.IsGroupIdentifier(found.Uuid.UuidBytes)))
            {
                yield return new KeyValuePair<string, string>(Hex.Of(group.Uuid.UuidBytes), "group " + group.Name);
            }

            foreach (var entry in database.RootGroup.GetEntries(true).Where(found => found.Strings.Get(StoreComposer.Kind) == null))
            {
                yield return new KeyValuePair<string, string>(Hex.Of(entry.Uuid.UuidBytes), "entry " + entry.Strings.ReadSafe(PwDefs.TitleField));
            }
        }

        private static string Node(PwGroup group)
        {
            return Hex.Of(group.Uuid.UuidBytes);
        }

        private static string Node(PwEntry entry)
        {
            return Hex.Of(entry.Uuid.UuidBytes);
        }

        private static PwGroup Group(PwGroup parent, string name)
        {
            var group = new PwGroup(true, true, name, PwIcon.Folder);
            parent.AddGroup(group, true);
            return group;
        }

        private static PwEntry Ordinary(PwGroup group, string title, string password)
        {
            var entry = new PwEntry(true, true);
            entry.Strings.Set(PwDefs.TitleField, new ProtectedString(false, title));
            entry.Strings.Set(PwDefs.UserNameField, new ProtectedString(false, "user-" + title.ToLowerInvariant()));
            entry.Strings.Set(PwDefs.PasswordField, new ProtectedString(true, password));
            group.AddEntry(entry, true);
            return entry;
        }

        /// <summary>An edit as KeePass's entry dialog makes it: the version before into the history, then the string, then the times.</summary>
        private static void Edit(PwDatabase database, PwEntry entry, string field, string text)
        {
            var protect = entry.Strings.Get(field) != null && entry.Strings.Get(field).IsProtected;
            entry.CreateBackup(database);
            entry.Strings.Set(field, new ProtectedString(protect, text));
            entry.Touch(true, false);
            entry.MaintainBackups(database);
        }

        /// <summary>Compact store pressed on the tab's buffer over the live database, and the dialog's OK.</summary>
        private static void CompactAtOk(PwDatabase database)
        {
            var writer = new DatabaseWriter(CurrentThread.Instance, saved => saved.Save(null), null, null, NullGateLog.Instance);
            var pending = new PendingDatabase(new OpenDatabase(database, delegate { }, writer, NullGateLog.Instance), NullGateLog.Instance);
            var pressed = new AuthorityService(pending.Store, NullGateLog.Instance).Compact();
            Assert.That(pressed.Succeeded, Is.True, pressed.Message);
            Assert.That(pending.Apply(), Is.True, "OK wrote the compaction");
        }

        /// <summary>A pairing of another client, as the copy's next write of the plugin's own.</summary>
        private static void PairAnother(PwDatabase database)
        {
            using (var certificate = Issued(Store(database), "agent-invented"))
            {
                StoreSeeds.Admit(Store(database), certificate, DateTimeOffset.UtcNow, "ops");
            }
        }

        private static string Version(string file)
        {
            var bytes = File.ReadAllBytes(file);
            var version = BitConverter.ToUInt32(bytes, 8);
            return (version >> 16) + "." + (version & 0xFFFF);
        }

        private static string Kdf(string file)
        {
            var database = Open(file);
            try
            {
                var uuid = database.KdfParameters.KdfUuid;
                return uuid.Equals(new AesKdf().Uuid) ? "AES-KDF" : uuid.Equals(new Argon2Kdf().Uuid) ? "Argon2d" : uuid.ToHexString();
            }
            finally
            {
                database.Close();
            }
        }

        private static string RandomDigest()
        {
            var bytes = new byte[32];
            using (var random = RandomNumberGenerator.Create())
            {
                random.GetBytes(bytes);
            }

            return Hex.Of(bytes);
        }

        /// <summary>The database saved under the cases' password and a quick Argon2d at this path; nothing of the store changes.</summary>
        private static void Export(PwDatabase database, string path)
        {
            database.MasterKey = Key();
            var kdf = new Argon2Kdf().GetDefaultParameters();
            kdf.SetUInt64(Argon2Kdf.ParamIterations, 2);
            kdf.SetUInt64(Argon2Kdf.ParamMemory, 1024UL * 1024UL);
            kdf.SetUInt32(Argon2Kdf.ParamParallelism, 1);
            database.KdfParameters = kdf;
            database.SaveAs(IOConnectionInfo.FromPath(path), false, null);
        }

        private static PwDatabase Open(string path)
        {
            var database = new PwDatabase();
            database.Open(IOConnectionInfo.FromPath(path), Key(), null);
            return database;
        }

        private static CompositeKey Key()
        {
            var key = new CompositeKey();
            key.AddUserKey(new KcpPassword(Password));
            return key;
        }

        private static void WriteCertificates(string path, IDictionary<string, X509Certificate2> certificates)
        {
            File.WriteAllLines(path, certificates.Select(pair => pair.Key + "\t" + Convert.ToBase64String(pair.Value.RawData)));
        }

        private static IDictionary<string, X509Certificate2> ReadCertificates(string path)
        {
            return File.ReadAllLines(path).Where(line => line.Length > 0).Select(line => line.Split('\t')).ToDictionary(
                parts => parts[0], parts => new X509Certificate2(Convert.FromBase64String(parts[1])), StringComparer.Ordinal);
        }

        private static string Root()
        {
            var root = Environment.GetEnvironmentVariable(DirectoryVariable);
            if (string.IsNullOrEmpty(root))
            {
                Assert.Fail(DirectoryVariable + " names no directory.");
            }

            return root;
        }

        private static KdbxStore Store(PwDatabase database)
        {
            return new KdbxStore(database, GateVersion.Current, NullGateLog.Instance);
        }

        private static X509Certificate2 Issued(KdbxStore store, string name)
        {
            return new AuthorityIssuer().IssueClient(StoreSeeds.KeyOf(store, StoreSeeds.Served(store)), name, new[] { "ops" }).Read();
        }
    }
}
