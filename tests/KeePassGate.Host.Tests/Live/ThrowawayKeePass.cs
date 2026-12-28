using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography.X509Certificates;
using KeePassLib;
using KeePassLib.Cryptography.KeyDerivation;
using KeePassLib.Keys;
using KeePassLib.Security;
using KeePassLib.Serialization;
using KeePassLib.Utility;
using KeePassGate.Acl;
using KeePassGate.Authority;
using KeePassGate.Bridge;
using KeePassGate.Diagnostics;
using KeePassGate.Gate;
using KeePassGate.Store;
using KeePassGate.Testing;

namespace KeePassGate.Host.Tests.Live
{
    /// <summary>
    /// A complete, disposable KeePass: its own copy of the program, its own configuration, its own
    /// database, and the plugin under test in a directory of its own under `plugins`.
    /// </summary>
    /// <remarks>
    /// Nothing here touches the developer's KeePass or the developer's database. The copy exists
    /// so that the test cannot inherit a language, a policy or a setting from a real installation,
    /// and so that a failed run leaves nothing behind but one directory under
    /// `CommonApplicationData`. Not `%TEMP%`, which carries the account name: the pictures the
    /// documentation is built from show the open database's path, so where the session lives is
    /// what makes them publishable. The account's regional format and time zone are no setting of
    /// KeePass's, and reach what it shows whatever the copy holds, unless <see cref="FormatAs"/>
    /// names the formats of another culture for this KeePass's own process.
    /// </remarks>
    internal sealed class ThrowawayKeePass : IDisposable
    {
        /// <summary>Invented, and only ever passed on the command line of a throwaway database.</summary>
        public const string DatabasePassword = "not-a-real-password-9c1f";

        private static readonly string[] RequiredFiles =
        {
            "KeePass.exe",
            "KeePass.exe.config"
        };

        /// <summary>Present in a normal installation, and KeePass starts without any of them.</summary>
        private static readonly string[] OptionalFiles =
        {
            "KeePass.XmlSerializers.dll",
            "KeePassLibN.x32.dll",
            "KeePassLibN.x64.dll",
            "KeePassLibN.a64.dll"
        };

        private readonly string _root;
        private int _port;
        private TcpListener _reservation;
        // codeql[cs/missed-using-statement] a field, cleared as it is disposed so that nothing reads it disposed
        private Process _process;

        private ThrowawayKeePass(string root, TcpListener reservation)
        {
            _root = root;
            _reservation = reservation;
            _port = ((IPEndPoint)reservation.LocalEndpoint).Port;
        }

        /// <summary>
        /// The port this KeePass is told to listen on: the documented one when nothing holds it,
        /// and anything free when something does, so that what is published does not change for a
        /// reason nobody chose and a test still never collides with a real instance.
        /// </summary>
        public int Port
        {
            get { return _port; }
        }

        /// <summary>
        /// From the next start on, the port the plugin listens on when nobody chose another, or
        /// anything free when something holds it.
        /// </summary>
        /// <remarks>
        /// For the moving picture on the README, where the command typed is the one a reader
        /// types, and a reader whose KeePass nobody reconfigured leaves `--port` out. The stills
        /// and the examples in `docs/` keep <see cref="Documented"/>.
        /// </remarks>
        public void UseTheDefaultPort()
        {
            DropReservation();
            _reservation = Reserve(KeePassGate.Transport.GateOptions.DefaultPort);
            _port = ((IPEndPoint)_reservation.LocalEndpoint).Port;
        }

        public string ExePath
        {
            get { return Paths.Join(_root, "KeePass.exe"); }
        }

        public string DatabasePath
        {
            get { return Paths.Join(_root, "throwaway.kdbx"); }
        }

        /// <summary>
        /// The file the plugin under test writes its audit to, inside the installation that
        /// `Dispose` deletes.
        /// </summary>
        /// <remarks>
        /// Named, rather than left to `JsonLinesAudit.DefaultPath`. That default is this user's own
        /// application data, so a fixture that names no file has every end to end run appending its
        /// invented databases to the audit of whoever ran the tests, accumulating across runs with
        /// nothing to clean it up. `KEEPASSGATE_AUDIT_FILE` exists for exactly this and was read by
        /// nothing.
        /// </remarks>
        public string AuditPath
        {
            get { return Paths.Join(_root, "audit.jsonl"); }
        }

        public string PluginLogPath
        {
            get { return Paths.Join(_root, "keepassgate.log"); }
        }

        /// <summary>
        /// The option KeePass is started with to name its local configuration, the file it writes
        /// when it cannot write the configuration beside the program.
        /// </summary>
        /// <remarks>
        /// `AppDefs.CommandLineOptions.ConfigPathLocal`, which `ThrowawayConfigurationTests` holds
        /// this to. Left unnamed, that file is `%APPDATA%\KeePass\KeePass.config.xml`, the
        /// developer's own, so a session whose own configuration failed to save would write its
        /// settings there: no single instance, no Escape, a lock after a few seconds, and a list of
        /// recent files naming this one.
        /// </remarks>
        internal const string LocalConfigurationOption = "-cfg-local:";

        /// <summary>The local configuration this installation names, inside it.</summary>
        public string FallbackConfigurationPath
        {
            get { return Paths.Join(_root, "KeePass.local.config.xml"); }
        }

        /// <summary>
        /// The file that records each KeePass of this installation that had to be ended rather than
        /// closing, with what it was showing then.
        /// </summary>
        public string EndedPath
        {
            get { return Paths.Join(_root, "ended.txt"); }
        }

        public Process Process
        {
            get { return _process; }
        }

        /// <summary>
        /// The directory this KeePass is given for its temporary files, or null when it is given
        /// the account's own.
        /// </summary>
        public string TemporaryDirectory { get; private set; }

        /// <summary>
        /// From the next start on, gives this KeePass a temporary directory inside the
        /// installation rather than the account's own.
        /// </summary>
        /// <remarks>
        /// For a fixture that watches what KeePass writes there, which a directory every program
        /// of the account shares cannot tell apart from what anything else writes. Named through
        /// `TEMP` and `TMP`, which are what `Path.GetTempPath` reads, and inside the installation,
        /// so that it goes with the session and sits on the volume the database does.
        /// </remarks>
        public void KeepTemporaryFilesInside()
        {
            var directory = Paths.Join(_root, "temp");
            Directory.CreateDirectory(directory);
            TemporaryDirectory = directory;
        }

        /// <summary>
        /// The name of the program that starts KeePass in the formats of another culture, and so
        /// the name of its process.
        /// </summary>
        internal const string LauncherName = "KeePass.Formats";

        /// <summary>
        /// The culture this KeePass formats numbers and dates in, or null for the account's own.
        /// </summary>
        public string Formats { get; private set; }

        /// <summary>
        /// From the next start on, runs this KeePass with the formats of <paramref name="culture"/>
        /// rather than the account's, in its own process and nowhere else.
        /// </summary>
        /// <remarks>
        /// For the pictures, which the documentation reads in English: an account formatting in
        /// German shows a count of thousands with a period, which an English reader takes for a
        /// decimal point. **No setting of the system or the account is changed for it.** KeePass is
        /// started by a launcher beside it, which makes an application domain for KeePass, sets the
        /// culture there and runs KeePass's own entry point in it, so that the entry assembly of
        /// that domain, and every path KeePass works out from it, is KeePass's. The launcher carries
        /// KeePass's own manifest and configuration, and the process is the launcher's, under
        /// <see cref="LauncherName"/>.
        /// </remarks>
        public void FormatAs(string culture)
        {
            Formats = culture;
        }

        /// <summary>
        /// The launcher <see cref="FormatAs"/> starts KeePass through, compiled beside KeePass on
        /// first use.
        /// </summary>
        private string Launcher()
        {
            var path = Paths.Join(_root, LauncherName + ".exe");
            if (File.Exists(path))
            {
                return path;
            }

            var manifest = Paths.Join(_root, LauncherName + ".exe.manifest");
            File.WriteAllText(manifest, ManifestOf(ExePath), new UTF8Encoding(false));
            File.Copy(ExePath + ".config", path + ".config");

            var options = new System.CodeDom.Compiler.CompilerParameters(new[] { "System.dll" })
            {
                OutputAssembly = path,
                GenerateExecutable = true,
                GenerateInMemory = false,
                // cspell:ignore winexe
                CompilerOptions = "/target:winexe /win32manifest:\"" + manifest + "\"",
            };

            using (var compiler = new Microsoft.CSharp.CSharpCodeProvider())
            {
                var compiled = compiler.CompileAssemblyFromSource(options, LauncherSource.Replace("{culture}", Formats));
                if (compiled.Errors.HasErrors)
                {
                    throw new InvalidOperationException("The launcher did not compile: " + string.Join(
                        Environment.NewLine, compiled.Errors.Cast<System.CodeDom.Compiler.CompilerError>().Select(error => error.ToString())));
                }
            }

            return path;
        }

        /// <summary>
        /// The manifest KeePass's program carries, which tells Windows how to treat its windows:
        /// aware of the display's scaling, and drawn with the common controls of version 6.
        /// </summary>
        /// <remarks>
        /// Read out of the program rather than written here, so that a launcher of a later KeePass
        /// carries what that KeePass asks for. The manifest is text in the program's resources.
        /// </remarks>
        private static string ManifestOf(string exe)
        {
            const string End = "</assembly>";
            var text = Encoding.UTF8.GetString(File.ReadAllBytes(exe));
            var start = text.IndexOf("<assembly ", StringComparison.Ordinal);
            var end = start < 0 ? -1 : text.IndexOf(End, start, StringComparison.Ordinal);
            if (end < 0)
            {
                throw new InvalidOperationException(exe + " carries no manifest.");
            }

            return "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>\r\n" + text.Substring(start, end + End.Length - start);
        }

        /// <summary>
        /// The launcher, with `{culture}` in place of the culture's name. The culture is set in its
        /// own domain as well as in KeePass's, and on the thread that enters KeePass as well as for
        /// every thread started after it.
        /// </summary>
        private const string LauncherSource =
            "using System;\r\n" +
            "using System.Globalization;\r\n" +
            "using System.IO;\r\n" +
            "using System.Threading;\r\n" +
            "public static class Launcher\r\n" +
            "{\r\n" +
            "    [STAThread]\r\n" +
            "    public static int Main(string[] args)\r\n" +
            "    {\r\n" +
            "        var directory = Path.GetDirectoryName(typeof(Launcher).Assembly.Location);\r\n" +
            "        var exe = Path.Combine(directory, \"KeePass.exe\");\r\n" +
            "        Use();\r\n" +
            "        var setup = new AppDomainSetup { ApplicationBase = directory, ConfigurationFile = exe + \".config\", ApplicationName = \"KeePass\" };\r\n" +
            "        var domain = AppDomain.CreateDomain(\"KeePass\", null, setup);\r\n" +
            "        domain.DoCallBack(Use);\r\n" +
            "        return domain.ExecuteAssembly(exe, args);\r\n" +
            "    }\r\n" +
            "    public static void Use()\r\n" +
            "    {\r\n" +
            "        var culture = new CultureInfo(\"{culture}\");\r\n" +
            "        CultureInfo.DefaultThreadCurrentCulture = culture;\r\n" +
            "        CultureInfo.DefaultThreadCurrentUICulture = culture;\r\n" +
            "        Thread.CurrentThread.CurrentCulture = culture;\r\n" +
            "        Thread.CurrentThread.CurrentUICulture = culture;\r\n" +
            "    }\r\n" +
            "}\r\n";

        /// <summary>
        /// Builds the installation. The KeePass to copy is the one this test assembly was built
        /// against, so the live test and the in process tests can never drift onto two builds.
        /// </summary>
        /// <remarks>
        /// **Unless another KeePass was named to run in**, `KeePassDev.RunInVariable`, which is
        /// how the plugin as built is run in a KeePass released after it. The plugin installed is
        /// the build beside the tests either way, and everything this class writes and reads
        /// back, the database among it, goes through the KeePassLib the tests were built against,
        /// in this process: the KeePass copied is only ever started.
        /// </remarks>
        public static ThrowawayKeePass Create(string workingDirectory)
        {
            return Create(workingDirectory, false);
        }

        /// <summary>
        /// Builds the installation, optionally with an authority already in the database, which is
        /// what a test needs when it is the gate it wants to reach rather than the tab.
        /// </summary>
        public static ThrowawayKeePass Create(string workingDirectory, bool withAuthority)
        {
            return Create(workingDirectory, withAuthority, 0);
        }

        /// <summary>
        /// The same, locking after <paramref name="lockAfterSeconds"/> of KeePass inactivity, or
        /// never for zero, which is what every other session runs with.
        /// </summary>
        public static ThrowawayKeePass Create(string workingDirectory, bool withAuthority, int lockAfterSeconds)
        {
            // No identifier here: the working directory this sits in is already one per session.
            var root = Paths.Join(workingDirectory, "keepass");
            Directory.CreateDirectory(root);

            var source = KeePassDev.SourceDirectory;
            foreach (var name in RequiredFiles)
            {
                var from = Paths.Join(source, name);
                if (!File.Exists(from))
                {
                    throw new FileNotFoundException("The test copy of KeePass is incomplete.", from);
                }

                File.Copy(from, Paths.Join(root, name));
            }

            foreach (var name in OptionalFiles)
            {
                var from = Paths.Join(source, name);
                if (File.Exists(from))
                {
                    File.Copy(from, Paths.Join(root, name));
                }
            }

            WriteConfiguration(root, lockAfterSeconds);

            // Given back if anything below throws. Nothing else holds the instance until it is
            // returned, so a failure here left the reserved port bound until a collection found
            // the socket, and the next fixture in the same run quietly took another port.
            // codeql[cs/missed-using-statement] disposed only when it is not kept, which no `using` can do
            var installation = new ThrowawayKeePass(root, Reserve());
            var built = false;
            try
            {
                installation.InstallPlugin();
                installation.CreateDatabase(withAuthority);
                built = true;
                return installation;
            }
            finally
            {
                if (!built)
                {
                    installation.Dispose();
                }
            }
        }

        public Process Start()
        {
            var info = new ProcessStartInfo
            {
                FileName = Formats == null ? ExePath : Launcher(),
                // The password reaches the process list here. That is only ever acceptable because
                // everything in this database is invented, and it lives in a session directory
                // deleted when its fixture passes. The local
                // configuration named is where KeePass writes its settings when it cannot write
                // the one beside the program, which is otherwise the developer's own.
                Arguments = "\"" + DatabasePath + "\" -pw:" + DatabasePassword +
                            " " + LocalConfigurationOption + "\"" + FallbackConfigurationPath + "\"",
                WorkingDirectory = _root,
                UseShellExecute = false
            };
            info.EnvironmentVariables[TraceGateLog.LogFileVariable] = PluginLogPath;
            info.EnvironmentVariables[KeePassGate.Audit.JsonLinesAudit.AuditFileVariable] = AuditPath;
            info.EnvironmentVariables[KeePassGate.Transport.GateOptions.PortVariable] =
                _port.ToString(System.Globalization.CultureInfo.InvariantCulture);

            if (TemporaryDirectory != null)
            {
                info.EnvironmentVariables["TEMP"] = TemporaryDirectory;
                info.EnvironmentVariables["TMP"] = TemporaryDirectory;
            }

            // The one before it is dealt with first. This fixture is started twice, once to
            // create the authority and once to read it back after a restart, and simply
            // overwriting the field orphaned the first KeePass whenever it had failed to
            // exit. That orphan holds the database and the copied KeePass open, so both
            // deletes in `Dispose` fail, and its window then swallows the keystrokes the
            // next fixture sends: one real failure turned into a run of unrelated ones.
            Release();

            // The port goes back a moment before the process that wants it is launched, rather
            // than when it was chosen. Nothing else on the machine gets a window to take it.
            DropReservation();

            _process = Process.Start(info);
            return _process;
        }

        /// <summary>Gives the reserved port up. Safe to call when there is nothing to give up.</summary>
        private void DropReservation()
        {
            var reserved = _reservation;
            _reservation = null;

            if (reserved == null)
            {
                return;
            }

            try
            {
                reserved.Stop();
            }
            catch (SocketException)
            {
                // Being given up either way: the listener is never used again, and a port that
                // stayed taken is reported by the gate when it tries to listen on it.
            }
        }

        public string ReadPluginLog()
        {
            if (!File.Exists(PluginLogPath))
            {
                return string.Empty;
            }

            using (var stream = new FileStream(PluginLogPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            using (var reader = new StreamReader(stream))
            {
                return reader.ReadToEnd();
            }
        }

        /// <summary>
        /// Kills whatever this fixture last started, and lets go of it.
        /// </summary>
        /// <remarks>
        /// Its own method because `Start` needs it as much as `Dispose` does: the field
        /// holds one process, and starting a second without ending the first leaves a
        /// KeePass nothing will ever close.
        /// </remarks>
        private void Release()
        {
            try
            {
                if (_process != null && !_process.HasExited)
                {
                    WriteDownWhatItShows();
                    _process.Kill();
                    _process.WaitForExit(10000);
                }
            }
            catch (Exception error) when (
                error is InvalidOperationException || error is Win32Exception)
            {
                // Already gone, or going. Either way there is nothing left to kill.
            }
            finally
            {
                if (_process != null)
                {
                    _process.Dispose();
                    _process = null;
                }
            }
        }

        /// <summary>
        /// Writes down which windows a KeePass about to be ended is showing, and whether it still
        /// answers, beside the plugin's log.
        /// </summary>
        /// <remarks>
        /// **The last moment any of it can be seen.** A KeePass that did not exit when it was asked
        /// to was showing something, a question, a message box or a locked workspace, and the kill
        /// takes all of that with it. A run once saw three fixtures in a row time out that way and
        /// nothing it kept showed why. A fixture that failed keeps this file with its log, and
        /// `build.ps1` prints both; a KeePass a fixture ends on purpose between two sessions is
        /// written down too, which costs nothing when nothing failed.
        /// </remarks>
        private void WriteDownWhatItShows()
        {
            try
            {
                var answering = _process.Responding ? "answering" : "not answering";
                File.AppendAllText(
                    EndedPath,
                    DateTime.UtcNow.ToString("u", System.Globalization.CultureInfo.InvariantCulture) +
                    " ended while still running and " + answering + ", showing " +
                    NativeWindows.Titles(_process) + Environment.NewLine);
            }
            catch (Exception error) when (
                error is IOException || error is UnauthorizedAccessException ||
                error is InvalidOperationException || error is Win32Exception)
            {
                // Evidence, and nothing waits on it. A KeePass that exits meanwhile answers no
                // longer, and a file that cannot be written has nothing to add to the failure.
            }
        }

        /// <summary>
        /// Writes a fixed authority and one fixed admitted client into the file.
        /// </summary>
        /// <remarks>
        /// **Written rather than minted, because a minted one is different every time.** The plugin
        /// signs with ECDSA, which picks a random k, so the same certificate made twice has
        /// different bytes and a different fingerprint. Any picture
        /// taken of this database shows that fingerprint and the dates beside it, so a
        /// database that mints its own is a database that changes the pictures on every
        /// regeneration.
        ///
        /// **Only before KeePass starts**, for the reason `Admit` gives below: a running KeePass
        /// serves the database it holds in memory and would overwrite this on its next save.
        /// </remarks>
        public void SeedAuthority()
        {
            var database = new PwDatabase();
            try
            {
                database.Open(IOConnectionInfo.FromPath(DatabasePath), NewKey(), null);

                // As the plugin writes its store, with the written down parts as they are, under
                // a fixed store key and fixed nonces, `WriteSeeded`.
                var id = IdOf(SeededAuthority.Authority);
                WriteSeeded(database, id, (key, reading) => new[]
                {
                    StoreRecord.Compose(key, StoreKinds.Authority, WrittenDownMembers(id, key, SeededAuthority.Authority, SeededAuthority.Host, SeededAuthority.SniKey)),
                });

                database.Save(null);
            }
            finally
            {
                database.Close();
            }
        }

        /// <summary>
        /// Writes the one admission the pictures of the tab show, as its own step.
        /// </summary>
        /// <remarks>
        /// Separate from the authority, and written between two sessions rather than beside it,
        /// because the two are true at different moments. A database whose authority has just been
        /// made has admitted nobody, and the tab counts admissions: seeding both at once put a one
        /// under a picture captioned as the tab the instant the authority exists.
        ///
        /// Written rather than paired for, for the same reason the authority is: a real pairing
        /// stamps the moment it happened, and a picture of a date that moves is a picture that
        /// changes on every regeneration.
        ///
        /// **Only before KeePass starts**, like everything else here.
        /// </remarks>
        public void SeedAdmittedClient()
        {
            SeedAdmittedClient(DatabasePath, SeededAuthority.Client());
        }

        /// <summary>
        /// The same for any written down admission, into one copy of the database.
        /// </summary>
        public void SeedAdmittedClient(string path, AdmissionRecord admission)
        {
            var database = new PwDatabase();
            try
            {
                database.Open(IOConnectionInfo.FromPath(path), NewKey(), null);
                WriteAdmission(database, admission);
                database.Save(null);
            }
            finally
            {
                database.Close();
            }
        }

        /// <summary>
        /// An admission written as a pairing writes it, by the product's own act, under fixed
        /// nonces, `WriteSeeded`: its issuer has to be the authority the copy serves.
        /// </summary>
        private static void WriteAdmission(PwDatabase database, AdmissionRecord admission)
        {
            var served = StoreSeeds.Served(new KdbxStore(database, GateVersion.Current, null));
            if (!string.Equals(served, admission.Issuer, StringComparison.Ordinal))
            {
                throw new InvalidOperationException("An admission is seeded only under the authority the copy serves.");
            }

            WriteSeeded(database, served, (key, reading) =>
            {
                var act = AdmissionActs.Admit(reading, admission);
                try
                {
                    return act.Records;
                }
                finally
                {
                    act.Forget();
                }
            });
        }

        /// <summary>
        /// The `id` of the authority a copy serves, written into an admission it seeds.
        /// </summary>
        private static string Served(PwDatabase database)
        {
            return StoreSeeds.Served(new KdbxStore(database, GateVersion.Current, null));
        }

        /// <summary>
        /// Replaces the authority in one copy of the database with a written down one, as Recreate
        /// would with one it had minted, and answers with its digest.
        /// </summary>
        /// <remarks>
        /// Written rather than minted, for the reason <see cref="SeedAuthority"/> gives. It writes
        /// what Recreate writes: every authority that stood retired, the new authority beside them
        /// under the same store key in a single write, whose plan deletes every admission of an
        /// authority it retires, so that the copy holds exactly what the plugin would have left.
        ///
        /// **Only before KeePass starts.**
        /// </remarks>
        public string SeedRecreatedAuthority(string path, string authority, string host, string sniKey)
        {
            var database = new PwDatabase();
            try
            {
                database.Open(IOConnectionInfo.FromPath(path), NewKey(), null);

                var fingerprint = IdOf(authority);
                WriteSeeded(database, fingerprint, (key, reading) => reading.Answering
                    .Select(record => StoreRecord.Compose(
                        key,
                        StoreKinds.Retired,
                        new Dictionary<string, string>(StringComparer.Ordinal) { { StoreKinds.AuthorityMember, record.Form.Member(StoreKinds.Id) } }))
                    .Concat(new[] { StoreRecord.Compose(key, StoreKinds.Authority, WrittenDownMembers(fingerprint, key, authority, host, sniKey)) })
                    .ToList());

                database.Save(null);
                return fingerprint;
            }
            finally
            {
                database.Close();
            }
        }

        /// <summary>
        /// The store key a seeded database is written under, the same at every regeneration.
        /// </summary>
        private static readonly byte[] SeededStoreKey = Digest("KeePassGate seeded store key");

        /// <summary>The tail of the identifier of a seeded database's group of the plugin's own.</summary>
        private static readonly byte[] SeededGroupTail = Encoding.ASCII.GetBytes("pictures");

        /// <summary>
        /// Writes these records into a database's store as a write of the plugin's own writes them,
        /// with the version record and the summary entry its plan adds, every record composed
        /// again with a nonce fixed by what it holds and by the authority seeded, under a fixed
        /// store key where the database holds none, into a group of a fixed identifier.
        /// </summary>
        /// <remarks>
        /// **So that a picture is the same at every regeneration**: a store the plugin writes draws
        /// its key, its group's identifier and every nonce at random, and each entry's identifier
        /// and title follow from them. The plan is the plugin's own, `StoreWrite`, and only the
        /// nonces and the group are fixed here, in the seed's own code; what the store reads as
        /// afterwards is held to what the plugin would serve.
        /// </remarks>
        private static void WriteSeeded(
            PwDatabase database, string seeded, Func<byte[], StoreReading, IReadOnlyList<StoreRecord>> records)
        {
            var store = new KdbxStore(database, GateVersion.Current, null);

            // A store started makes the recycle bin where the database keeps a bin and has none,
            // `STORE.md` §619, under an identifier drawn at random: made here first, as Create
            // makes it, under a fixed identifier, so that the plan records this bin.
            using (var before = store.Read())
            {
                if (before.InForce == null && database.RecycleBinEnabled && KeePassGate.Bridge.KdbxVault.Bin(database, database.RootGroup) == null)
                {
                    Action unmake;
                    KeePassGate.Bridge.RecycleBins.Make(database, new PwUuid(Digest("KeePassGate seeded recycle bin").Take(16).ToArray()), out unmake);
                }
            }

            using (var reading = store.Read())
            {
                var key = reading.InForce == null ? (byte[])SeededStoreKey.Clone() : (byte[])reading.InForce.Key.Bytes.Clone();
                var against = reading.InForce == null ? null : reading.InForce.Key.Name;
                var write = StoreWrite.Plan(reading, new[] { new StoreAct("a seed", key, against, records(key, reading), null) }, GateVersion.Current);
                if (write.Refused != null || write.Empty || write.SetBack.Count > 0 || write.Deletions.Count > 0)
                {
                    throw new InvalidOperationException("The seed is not a write it can make: " + (write.Refused ?? "nothing to write"));
                }

                var root = database.RootGroup;
                var group = write.Starts ? SeededGroup(root) : KeePassGate.Bridge.StoreEntries.Into(database, write.Under);
                foreach (var uuid in write.Delete.Select(hex => new PwUuid(StoreComposer.BytesOf(hex))))
                {
                    var entry = root.FindEntry(uuid, true);
                    if (entry != null)
                    {
                        entry.ParentGroup.Entries.Remove(entry);
                    }

                    database.DeletedObjects.Add(new PwDeletedObject(uuid, SeededAuthority.During.UtcDateTime));
                }

                // A summary entry names a version by its identifier, which a new nonce changes, so
                // every other record is composed again first and the summary entry after them,
                // naming each by its new identifier.
                var renamed = new Dictionary<string, string>(StringComparer.Ordinal);
                var seededRecords = new List<StoreRecord>();
                foreach (var record in write.Add.Where(record => record.Kind != StoreKinds.Head))
                {
                    var again = Seeded(key, seeded, record, renamed);
                    renamed[record.Hex] = again.Hex;
                    seededRecords.Add(again);
                }

                seededRecords.AddRange(write.Add.Where(record => record.Kind == StoreKinds.Head).Select(record => Seeded(key, seeded, record, renamed)));
                foreach (var record in seededRecords)
                {
                    group.AddEntry(KeePassGate.Bridge.StoreEntries.Of(record), true);
                }
            }

            using (var written = store.Read())
            {
                if (written.State != StoreState.Whole || StoreAuthorities.Served(written) != seeded)
                {
                    throw new InvalidOperationException("The seeded store does not serve the authority seeded: " + written.State + ", " + written.Reason);
                }
            }
        }

        /// <summary>
        /// A record composed again under a nonce fixed by what it holds and by the authority seeded,
        /// each item naming a record composed again by that record's new identifier.
        /// </summary>
        private static StoreRecord Seeded(byte[] key, string seeded, StoreRecord record, IReadOnlyDictionary<string, string> renamed)
        {
            var members = record.Members
                .Where(pair => pair.Key != StoreKinds.Nonce)
                .ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal);
            var itemTexts = record.Strings
                .Where(pair => pair.Key.StartsWith(StoreFormat.ItemPrefix, StringComparison.Ordinal))
                .OrderBy(pair => pair.Key, StringComparer.Ordinal)
                .Select(pair => renamed.Aggregate(pair.Value, (text, name) => text.Replace(name.Key, name.Value)))
                .ToList();
            var items = itemTexts
                .Select(text => (IReadOnlyDictionary<string, string>)Newtonsoft.Json.Linq.JObject.Parse(text).Properties()
                    .ToDictionary(property => property.Name, property => (string)property.Value, StringComparer.Ordinal))
                .ToList();

            var held = seeded + " " + record.Kind + " " + string.Join(" ", members.OrderBy(pair => pair.Key, StringComparer.Ordinal)
                .Select(pair => pair.Key + "=" + pair.Value)) + " " + string.Join(" ", itemTexts);
            members[StoreKinds.Nonce] = KeePassGate.Hex.Of(Digest(held).Take(StoreFormat.NonceLength).ToArray());

            return StoreRecord.Compose(key, record.Kind, members, items.Count == 0 ? null : items);
        }

        /// <summary>A group of the plugin's own, as the plugin makes it, under a fixed identifier.</summary>
        private static PwGroup SeededGroup(PwGroup root)
        {
            var identifier = Encoding.ASCII.GetBytes("KPG/STOR").Concat(SeededGroupTail).ToArray();
            if (!StoreFormat.IsGroupIdentifier(identifier))
            {
                throw new InvalidOperationException("The seeded group's identifier does not begin with the prefix of the plugin's group identifiers.");
            }

            var group = new PwGroup(true, true, StoreFormat.GroupName, PwIcon.TerminalEncrypted)
            {
                Uuid = new PwUuid(identifier),
                Notes = StoreFormat.GroupNotes,
                EnableSearching = false,
                EnableAutoType = false,
            };
            root.AddGroup(group, true);
            return group;
        }

        /// <summary>The members of an authority's record holding written down parts as they are written.</summary>
        private static Dictionary<string, string> WrittenDownMembers(string id, byte[] key, string authority, string host, string sniKey)
        {
            return new Dictionary<string, string>(StringComparer.Ordinal)
            {
                { StoreKinds.Id, id },
                { StoreKinds.StoreKey, KeePassGate.Hex.Of(key) },
                { AuthorityRecord.AuthorityMember, authority },
                { AuthorityRecord.HostMember, host },
                { AuthorityRecord.SniKeyMember, sniKey },
            };
        }

        /// <summary>The `id` of an authority written down as base64 of a PKCS#12.</summary>
        private static string IdOf(string authority)
        {
            return CertificateDigest.Of(CertificateBlob.Load(authority).CertificateDer);
        }

        private static byte[] Digest(string text)
        {
            using (var sha = System.Security.Cryptography.SHA256.Create())
            {
                return sha.ComputeHash(Encoding.UTF8.GetBytes(text));
            }
        }

        /// <summary>
        /// Writes one decision into this installation's audit, at a moment that does not move, as
        /// a request from this admission would have left it.
        /// </summary>
        /// <remarks>
        /// The authority chooser shows, beside each client, when the audit last wrote it down, and
        /// a real request writes the moment it happened: a picture of that is a picture that changes
        /// on every regeneration. So the line is written instead, through `JsonLinesAudit` and
        /// `AuditEntry`, which is how the gate writes one: a listing of the root group, permitted by
        /// the rule on it, naming the admission's certificate and its client as a request's line
        /// names them.
        ///
        /// **Only before KeePass starts**, so that the plugin finds it there when it first reads the
        /// file.
        /// </remarks>
        public void SeedLastRequest(AdmissionRecord admission, string databaseId, DateTimeOffset at)
        {
            string root;
            var database = new PwDatabase();
            try
            {
                database.Open(IOConnectionInfo.FromPath(DatabasePath), NewKey(), null);
                root = database.RootGroup.Uuid.ToHexString();
            }
            finally
            {
                database.Close();
            }

            var audit = new KeePassGate.Audit.JsonLinesAudit(AuditPath, NullGateLog.Instance);
            audit.Record(
                new KeePassGate.Audit.AuditEntry(
                    at, databaseId, admission.AdmissionKey, admission.ClientKey, "listEntries", root, root, true,
                    "a rule here grants it"));

            // In the file before KeePass starts, which is when the audit's writer has written it,
            // and the writer ended, since nothing more is handed to this audit.
            audit.Close();
            if (!audit.Drain(TimeSpan.FromMinutes(1)))
            {
                throw new InvalidOperationException("the audit did not write the line seeded at " + AuditPath);
            }
        }

        /// <summary>
        /// Ends this KeePass without ending the session it belongs to, so another can be
        /// started against the same file.
        /// </summary>
        /// <remarks>
        /// Delegates rather than repeats. The first version of this was a copy of `Release`
        /// with `Win32Exception` dropped from the filter, which is exactly what `Kill` throws
        /// when the target is already terminating.
        /// </remarks>
        public void Stop()
        {
            Release();
        }

        /// <summary>
        /// Ends this KeePass and gives the port back, and leaves every file where it is.
        /// </summary>
        /// <remarks>
        /// A session whose fixture failed ends with this instead of <see cref="Dispose"/>: the
        /// plugin's log, the database and the audit stay in the session directory for `build.ps1`
        /// to report.
        /// </remarks>
        public void Keep()
        {
            DropReservation();
            Release();
        }

        public void Dispose()
        {
            Keep();

            try
            {
                Directory.Delete(_root, true);
            }
            catch (IOException)
            {
                // A file still open in a KeePass that has not finished exiting. The next session
                // of this fixture ends any such KeePass and deletes what is left before it begins.
            }
            catch (UnauthorizedAccessException)
            {
                // The copied KeePass still running, whose program Windows will not delete. Left
                // for that same next session.
            }
        }

        /// <summary>
        /// A local configuration beside the program is what makes KeePass ignore the developer's
        /// own settings, including any language they have selected. It answers five things.
        /// </summary>
        /// <remarks>
        /// The update question is asked on a first start and blocks behind a modal dialog before
        /// any plugin is loaded. Single instance handling matters more: with it left on, a KeePass
        /// that is already running takes over the command line and this process exits at once, so
        /// the test would drive somebody else's KeePass or nothing at all. The sections follow the
        /// order KeePass declares them in, which its own serializer does not require: measured on
        /// 2.61.1, a section and a setting out of that order are read alike. But the serializer
        /// reports nothing about a setting it did not take, which is what
        /// `ThrowawayConfigurationTests` is for.
        ///
        /// **And Escape does nothing to the main window.** KeePass 2.61.1 locks the whole
        /// workspace on an Escape that reaches its main window with no menu open, which is its
        /// default. A test sends Escape to close a dialog or a menu, and one that arrives after
        /// the thing it was for has gone, or when a menu did not open, would lock the database
        /// every later step works on, and a failure about one menu would then read as a run of
        /// failures about something else.
        ///
        /// **And it names itself the configuration to read.** KeePass reads the file beside the
        /// program, rather than the developer's own, only while that file does not prefer the
        /// user's, which is a default rather than anything this wrote down. Written down, it holds
        /// whatever a later KeePass defaults to.
        /// </remarks>
        private static void WriteConfiguration(string root, int lockAfterSeconds)
        {
            File.WriteAllText(
                Paths.Join(root, "KeePass.config.xml"), ConfigurationLockingAfter(lockAfterSeconds), new UTF8Encoding(false));
        }

        /// <summary>
        /// Turns on KeePass's lock when Windows is locked or the user is switched, before KeePass
        /// is started.
        /// </summary>
        /// <remarks>
        /// Off in KeePass's own defaults, and so in every other session, where a lock nobody asked
        /// for would read as a failure about something else. Only over <see cref="Configuration"/>,
        /// which has no security section of its own.
        /// </remarks>
        public void LockWhenWindowsLocks()
        {
            LockBy("<LockOnSessionSwitch>true</LockOnSessionSwitch>");
        }

        /// <summary>
        /// Turns on KeePass's lock after this many seconds with no keyboard or mouse input to
        /// Windows, before KeePass is started.
        /// </summary>
        public void LockAfterGlobalInactivity(int seconds)
        {
            LockBy("<LockAfterGlobalTime>" + seconds.ToString(System.Globalization.CultureInfo.InvariantCulture) +
                   "</LockAfterGlobalTime>");
        }

        private void LockBy(string setting)
        {
            var path = Paths.Join(_root, "KeePass.config.xml");
            var configuration = File.ReadAllText(path);
            const string Before = "  <Integration>\r\n";
            if (configuration.Contains("<Security>") || !configuration.Contains(Before))
            {
                throw new InvalidOperationException("only the configuration Configuration holds can be added to");
            }

            File.WriteAllText(
                path,
                configuration.Replace(
                    Before,
                    "  <Security>\r\n" +
                    "    <WorkspaceLocking>\r\n" +
                    "      " + setting + "\r\n" +
                    "    </WorkspaceLocking>\r\n" +
                    "  </Security>\r\n" +
                    Before),
                new UTF8Encoding(false));
        }

        /// <summary>
        /// Gives KeePass an operator's trigger that closes the active database on Saved database
        /// file, or on Saving database file, before KeePass is started.
        /// </summary>
        /// <remarks>
        /// For the fixture about a database closed inside a save of the plugin's, which nothing
        /// in KeePass refuses. Only over <see cref="Configuration"/>, which has no triggers of its
        /// own.
        /// </remarks>
        public void CloseTheDatabaseOnSave(bool afterTheFile)
        {
            var path = Paths.Join(_root, "KeePass.config.xml");
            if (!string.Equals(File.ReadAllText(path), Configuration, StringComparison.Ordinal))
            {
                throw new InvalidOperationException("only the configuration Configuration holds can be added to");
            }

            File.WriteAllText(path, ConfigurationClosingOnSave(afterTheFile), new UTF8Encoding(false));
        }

        /// <summary>
        /// <see cref="Configuration"/>, with the trigger <see cref="CloseTheDatabaseOnSave"/>
        /// gives KeePass.
        /// </summary>
        /// <remarks>
        /// The identifiers are KeePass's own, kept in classes no plugin can reach: the two events
        /// from `EcasEventIDs`, and Close active database from `EcasDefaultActionProvider`, which
        /// `ThrowawayConfigurationTests` holds these to. The event's two parameters are the
        /// comparison and the file name it compares with, and an empty name matches every database.
        /// </remarks>
        internal static string ConfigurationClosingOnSave(bool afterTheFile)
        {
            const string Saved = "s6j9/ngTSmqcXdW6hDqbjg==";
            const string Saving = "lcGm/XJ8QMei+VsPoJljHA==";
            const string Close = "W79FnVS/Sb2X+yzuX5kKZw==";
            const string Before = "  </Application>\r\n";

            return Configuration.Replace(
                Before,
                "    <TriggerSystem>\r\n" +
                "      <Triggers>\r\n" +
                "        <Trigger>\r\n" +
                "          <Guid>8XJtbs3OK0iy10qHjPTWGw==</Guid>\r\n" +
                "          <Name>Close the database as it is saved</Name>\r\n" +
                "          <Events>\r\n" +
                "            <Event>\r\n" +
                "              <TypeGuid>" + (afterTheFile ? Saved : Saving) + "</TypeGuid>\r\n" +
                "              <Parameters><Parameter>0</Parameter><Parameter /></Parameters>\r\n" +
                "            </Event>\r\n" +
                "          </Events>\r\n" +
                "          <Conditions />\r\n" +
                "          <Actions>\r\n" +
                "            <Action>\r\n" +
                "              <TypeGuid>" + Close + "</TypeGuid>\r\n" +
                "              <Parameters />\r\n" +
                "            </Action>\r\n" +
                "          </Actions>\r\n" +
                "        </Trigger>\r\n" +
                "      </Triggers>\r\n" +
                "    </TriggerSystem>\r\n" +
                Before);
        }

        /// <summary>
        /// Adds a trigger to KeePass's configuration that synchronizes the open database with
        /// <paramref name="replica"/> every <paramref name="seconds"/> seconds, before KeePass is
        /// started.
        /// </summary>
        /// <remarks>
        /// KeePass's own "Time - Periodic" event and "Synchronize active database with a file/URL"
        /// action, which is how an operator keeps a database in step with a copy elsewhere, and the
        /// way KeePass runs a synchronize and a save inside a dialog it does not count. Only over
        /// <see cref="Configuration"/>, which has no trigger section of its own. The event's
        /// identifier is KeePass's `EcasEventIDs.TimePeriodic`, and the action's is the identifier
        /// KeePass writes into its configuration for that action.
        /// </remarks>
        public void SynchronizeEvery(int seconds, string replica)
        {
            const string PeriodicEvent = "bES7XfGLTA2IzmXm6a0pig==";
            const string SynchronizeAction = "Iq135Bd4Tu2ZtFcdArOtTQ==";
            const string After = "    </Start>\r\n";

            var path = Paths.Join(_root, "KeePass.config.xml");
            var configuration = File.ReadAllText(path);
            if (configuration.Contains("<TriggerSystem>") || !configuration.Contains(After))
            {
                throw new InvalidOperationException("only the configuration Configuration holds can be added to");
            }

            var trigger =
                "    <TriggerSystem>\r\n" +
                "      <Triggers>\r\n" +
                "        <Trigger>\r\n" +
                "          <Guid>" + Convert.ToBase64String(Guid.NewGuid().ToByteArray()) + "</Guid>\r\n" +
                "          <Name>Synchronize with the replica</Name>\r\n" +
                "          <Events>\r\n" +
                "            <Event>\r\n" +
                "              <TypeGuid>" + PeriodicEvent + "</TypeGuid>\r\n" +
                "              <Parameters>\r\n" +
                "                <Parameter>" + seconds.ToString(System.Globalization.CultureInfo.InvariantCulture) +
                "</Parameter>\r\n" +
                "                <Parameter>false</Parameter>\r\n" +
                "              </Parameters>\r\n" +
                "            </Event>\r\n" +
                "          </Events>\r\n" +
                "          <Conditions />\r\n" +
                "          <Actions>\r\n" +
                "            <Action>\r\n" +
                "              <TypeGuid>" + SynchronizeAction + "</TypeGuid>\r\n" +
                "              <Parameters>\r\n" +
                "                <Parameter>" + System.Security.SecurityElement.Escape(replica) + "</Parameter>\r\n" +
                "                <Parameter />\r\n" +
                "                <Parameter />\r\n" +
                "                <Parameter>false</Parameter>\r\n" +
                "                <Parameter>false</Parameter>\r\n" +
                "              </Parameters>\r\n" +
                "            </Action>\r\n" +
                "          </Actions>\r\n" +
                "        </Trigger>\r\n" +
                "      </Triggers>\r\n" +
                "    </TriggerSystem>\r\n";

            File.WriteAllText(path, configuration.Replace(After, After + trigger), new UTF8Encoding(false));
        }

        /// <summary>
        /// <see cref="Configuration"/>, with KeePass's own inactivity lock set to fire after this
        /// many seconds, or exactly it for zero.
        /// </summary>
        /// <remarks>
        /// For the one fixture that runs KeePass's own lock timer. Every other session runs with
        /// none, since a lock falling due in the middle of a fixture that did not ask for one would
        /// read as a failure about something else.
        /// </remarks>
        internal static string ConfigurationLockingAfter(int lockAfterSeconds)
        {
            if (lockAfterSeconds <= 0)
            {
                return Configuration;
            }

            return Configuration.Replace(
                "  <Integration>\r\n",
                "  <Security>\r\n" +
                "    <WorkspaceLocking>\r\n" +
                "      <LockAfterTime>" + lockAfterSeconds.ToString(System.Globalization.CultureInfo.InvariantCulture) +
                "</LockAfterTime>\r\n" +
                "    </WorkspaceLocking>\r\n" +
                "  </Security>\r\n" +
                "  <Integration>\r\n");
        }

        /// <summary>
        /// The configuration <see cref="WriteConfiguration"/> writes, where a test can read it the
        /// way KeePass does.
        /// </summary>
        internal const string Configuration =
                "<?xml version=\"1.0\" encoding=\"utf-8\"?>\r\n" +
                "<Configuration>\r\n" +
                "  <Meta>\r\n" +
                "    <PreferUserConfiguration>false</PreferUserConfiguration>\r\n" +
                "  </Meta>\r\n" +
                "  <Application>\r\n" +
                "    <Start>\r\n" +
                "      <CheckForUpdate>false</CheckForUpdate>\r\n" +
                "      <CheckForUpdateConfigured>true</CheckForUpdateConfigured>\r\n" +
                "    </Start>\r\n" +
                "  </Application>\r\n" +
                "  <MainWindow>\r\n" +
                "    <EscAction>None</EscAction>\r\n" +
                "  </MainWindow>\r\n" +
                "  <Integration>\r\n" +
                "    <LimitToSingleInstance>false</LimitToSingleInstance>\r\n" +
                "  </Integration>\r\n" +
                "</Configuration>\r\n";

        private void InstallPlugin()
        {
            var pluginAssembly = typeof(KeePassGateExt).Assembly;
            var pluginPath = new Uri(pluginAssembly.CodeBase).LocalPath;
            // In a directory of its own under `plugins`, which is where `build.ps1 -Task Deploy`
            // and the operator's documentation put it, so that the live tier loads the layout an
            // installation has rather than one nobody ships.
            var plugins = Paths.Join(_root, "plugins", "KeePassGate");
            Directory.CreateDirectory(plugins);
            File.Copy(pluginPath, Paths.Join(plugins, Path.GetFileName(pluginPath)));

            // The assemblies it needs go in as well, which is how the live test proves that a
            // plugin with dependencies actually loads: KeePass uses Assembly.LoadFrom, which probes
            // the plugin's own directory.
            //
            // **The assemblies it needs, followed through, rather than everything beside it.** The
            // directory this runs from is a test host's: it also holds NUnit, the test adapter and
            // `System.Runtime.CompilerServices.Unsafe`, which is the one assembly the plugin may
            // never ship because it wants a binding redirect only KeePass's own configuration could
            // give it. Copying the directory put all of that beside the plugin, so the live tier
            // proved something deployment never produces.
            //
            // **Followed through, and not one level deep.** A dependency that brings one of its own
            // is not named by the plugin at all: `Microsoft.OpenApi.Readers` brings `SharpYaml`, and
            // the plugin names neither. A plugin missing a transitive dependency fails to load with
            // nothing in the log to show why.
            var beside = Path.GetDirectoryName(pluginPath);
            foreach (var dependency in NeededBy(pluginAssembly, beside))
            {
                File.Copy(dependency, Paths.Join(plugins, Path.GetFileName(dependency)), true);
            }

            // And their notices, which each of their licenses asks to go with every copy, and which
            // `build.ps1 -Task Deploy` puts beside them as well.
            var notices = Paths.Join(Repository.Root, "THIRD-PARTY-NOTICES.md");
            File.Copy(notices, Paths.Join(plugins, Path.GetFileName(notices)));

            var symbols = Path.ChangeExtension(pluginPath, ".pdb");
            if (File.Exists(symbols))
            {
                File.Copy(symbols, Paths.Join(plugins, Path.GetFileName(symbols)));
            }
        }

        /// <summary>
        /// Every assembly the plugin references that is found beside it, and whatever those
        /// reference in turn.
        /// </summary>
        /// <remarks>
        /// Followed transitively rather than taken one level deep, because a dependency that brings
        /// one of its own is not named by the plugin at all and a plugin missing such a dependency
        /// fails to load with nothing in the log to show why. Anything not found beside the plugin
        /// is the framework or KeePass, both of which the host already has.
        /// </remarks>
        private static IEnumerable<string> NeededBy(Assembly plugin, string beside)
        {
            var found = new List<string>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var pending = new Queue<Assembly>();
            pending.Enqueue(plugin);

            while (pending.Count > 0)
            {
                foreach (var referenced in pending.Dequeue().GetReferencedAssemblies())
                {
                    if (!seen.Add(referenced.Name))
                    {
                        continue;
                    }

                    var path = Paths.Join(beside, referenced.Name + ".dll");
                    if (!File.Exists(path))
                    {
                        continue;
                    }

                    found.Add(path);

                    try
                    {
                        pending.Enqueue(Assembly.ReflectionOnlyLoadFrom(path));
                    }
                    catch (BadImageFormatException)
                    {
                        // Not managed, so it names nothing further. Copied anyway.
                    }
                    catch (FileLoadException)
                    {
                        // Already loaded for reflection under another path. Its references are
                        // reachable from the copy that is, so nothing is lost by stopping here.
                    }
                }
            }

            return found;
        }

        private void CreateDatabase(bool withAuthority)
        {
            var database = new PwDatabase();
            database.New(IOConnectionInfo.FromPath(DatabasePath), NewKey());
            database.Name = "KeePassGate throwaway";
            database.RootGroup.Name = "Throwaway";

            if (withAuthority)
            {
                var created = DatabaseAuthority.Of(database, NullGateLog.Instance).Create();
                if (!created.Succeeded)
                {
                    throw new InvalidOperationException("The throwaway database got no authority: " + created.Message);
                }
            }

            database.Save(null);
            database.Close();
        }

        /// <summary>
        /// A second copy of the database file, beside the first, as a second machine holding the
        /// same database has one. Answers with its path.
        /// </summary>
        /// <remarks>
        /// **Copied rather than created**, because a copy is what makes the two one database to
        /// KeePass: the same root group, which is what a synchronize matches groups by, and the
        /// same master key, which is what a synchronize opens the other file with before it asks
        /// for one. Each copy can then change on its own, as two machines do between merges.
        ///
        /// **Only before KeePass starts**, like everything else here.
        /// </remarks>
        public string CopyDatabase(string fileName)
        {
            var path = Paths.Join(_root, fileName);
            File.Copy(DatabasePath, path);
            return path;
        }

        /// <summary>
        /// Puts a copy <see cref="CopyDatabase"/> made back in place of the database, and removes
        /// the copy.
        /// </summary>
        /// <remarks>
        /// For a stretch of the fixture that changes the database for its own sake and has to
        /// leave it as it found it for what follows. **Only once KeePass has exited**, because a
        /// running KeePass would save what it holds over this.
        /// </remarks>
        public void RestoreDatabase(string copy)
        {
            File.Copy(copy, DatabasePath, true);
            File.Delete(copy);
        }

        /// <summary>
        /// Replaces the authority in one copy of the database, as its Recreate button does once the
        /// settings dialog is accepted, and answers with the new authority's digest.
        /// </summary>
        /// <remarks>
        /// Through `AuthorityService`, so the copy holds exactly what the plugin leaves: the
        /// authority it held retired, every admission record gone, and the new authority beside it
        /// under the same store key. Minted rather than written down, so it differs on every run, which
        /// costs nothing to a test that reads back the digest it is given.
        ///
        /// **Only before KeePass starts.**
        /// </remarks>
        public string RecreateAuthority(string path)
        {
            var database = new PwDatabase();
            try
            {
                database.Open(IOConnectionInfo.FromPath(path), NewKey(), null);

                var authority = DatabaseAuthority.Of(database, NullGateLog.Instance);
                var recreated = authority.Recreate();
                if (!recreated.Succeeded)
                {
                    throw new InvalidOperationException(
                        "The copy's authority was not recreated: " + recreated.Message);
                }

                database.Save(null);

                using (var reading = authority.Read())
                {
                    return reading.Material.AuthorityDigest;
                }
            }
            finally
            {
                database.Close();
            }
        }

        /// <summary>
        /// Makes a first authority in one copy of a database that holds none, as its Create button
        /// does once the settings dialog is accepted, and answers with its digest: under a store
        /// key of the copy's own, so that copies that each made an authority stand apart once
        /// merged, `STORE.md` §649.
        /// </summary>
        /// <remarks>
        /// Through `AuthorityService`, minted rather than written down, as
        /// <see cref="RecreateAuthority"/> is. **Only before KeePass starts.**
        /// </remarks>
        public string CreateAuthority(string path)
        {
            var database = new PwDatabase();
            try
            {
                database.Open(IOConnectionInfo.FromPath(path), NewKey(), null);

                var authority = DatabaseAuthority.Of(database, NullGateLog.Instance);
                var created = authority.Create();
                if (!created.Succeeded)
                {
                    throw new InvalidOperationException("The copy's authority was not created: " + created.Message);
                }

                database.Save(null);

                using (var reading = authority.Read())
                {
                    return reading.Material.AuthorityDigest;
                }
            }
            finally
            {
                database.Close();
            }
        }

        /// <summary>
        /// Reads the plugin's store in one copy of the database, opened the way anybody holding the
        /// file could, and closed again.
        /// </summary>
        public T ReadStore<T>(string path, Func<StoreReading, T> read)
        {
            var database = new PwDatabase();
            try
            {
                database.Open(IOConnectionInfo.FromPath(path), NewKey(), null);
                using (var reading = new KdbxStore(database, GateVersion.Current, null).Read())
                {
                    return read(reading);
                }
            }
            finally
            {
                database.Close();
            }
        }

        /// <summary>
        /// Merges one copy of the database into the database, as a synchronize does, and removes
        /// the copy.
        /// </summary>
        /// <remarks>
        /// For a database KeePass is to open holding what a merge leaves: copies that each
        /// recreated their authority leave it holding both, and KeePass then puts the question of
        /// which to keep as it opens the file. **Only before KeePass starts.**
        /// </remarks>
        public void MergeIntoDatabase(string copy)
        {
            var into = new PwDatabase();
            var from = new PwDatabase();
            try
            {
                into.Open(IOConnectionInfo.FromPath(DatabasePath), NewKey(), null);
                from.Open(IOConnectionInfo.FromPath(copy), NewKey(), null);
                into.MergeIn(from, PwMergeMethod.Synchronize, null);
                into.Save(null);
            }
            finally
            {
                from.Close();
                into.Close();
            }

            File.Delete(copy);
        }

        /// <summary>
        /// Opens the database the way anybody holding the file could, which is how a test issues
        /// itself a client certificate and works out a name the gate will answer to.
        /// </summary>
        public AuthorityReading ReadAuthority()
        {
            return ReadAuthority(DatabasePath);
        }

        /// <summary>The same, for one copy of the database among several.</summary>
        public AuthorityReading ReadAuthority(string path)
        {
            var database = new PwDatabase();
            try
            {
                database.Open(IOConnectionInfo.FromPath(path), NewKey(), null);
                return DatabaseAuthority.Of(database, NullGateLog.Instance).Read();
            }
            finally
            {
                database.Close();
            }
        }

        /// <summary>
        /// The rules the plugin's store holds, read out of the file after KeePass has gone, with the
        /// root group's identifier as the store names a node. The rules rather than the reading,
        /// because a reading outlives the database it came from only by accident.
        /// </summary>
        public (StoredRules Rules, string Root) ReadRules()
        {
            var database = new PwDatabase();
            try
            {
                database.Open(IOConnectionInfo.FromPath(DatabasePath), NewKey(), null);
                using (var reading = new KdbxStore(database, GateVersion.Current, null).Read())
                {
                    return (StoredRules.Of(reading), Hex.Of(database.RootGroup.Uuid.UuidBytes));
                }
            }
            finally
            {
                database.Close();
            }
        }

        /// <summary>A name this database's gate will answer to, fresh each time.</summary>
        public string NewGateName()
        {
            using (var reading = ReadAuthority())
            {
                return SniName.For(reading.Material.SniKey);
            }
        }

        /// <summary>
        /// A client certificate issued by the database's own authority, loaded so that TLS can
        /// present it. Pairing issues one the same way, from inside the plugin.
        /// </summary>
        public X509Certificate2 IssueClientCertificate(string subject)
        {
            return IssueClientCertificate(DatabasePath, subject);
        }

        /// <summary>The same, from the authority one copy of the database holds.</summary>
        public X509Certificate2 IssueClientCertificate(string path, string subject)
        {
            using (var reading = ReadAuthority(path))
            {
                // With a key container, because the client in these tests is an SslStream and
                // SChannel will not present an ephemeral key. No key the plugin itself holds is
                // ever handed to Windows.
                return new AuthorityIssuer().IssueClient(reading.Material.AuthorityKey, subject, null).WithKeyFile();
            }
        }

        /// <summary>
        /// Writes an admission record into the file, which is what pairing does from inside the
        /// plugin, through `DatabaseWriter.WriteAdmission`.
        /// </summary>
        /// <remarks>
        /// **Only before KeePass starts.** A running KeePass holds the database in memory and
        /// serves from that, so a record written to the file underneath it is not seen, and would
        /// be overwritten by its next save. That is not a limitation to work around: it is why
        /// pairing writes through the plugin rather than through the file.
        /// </remarks>
        public void Admit(X509Certificate2 certificate, params string[] profiles)
        {
            Admit(DatabasePath, certificate, profiles);
        }

        /// <summary>
        /// Admits a client whose row reads the same on every run, answering with its client key,
        /// which its answers are kept under: issued by the database's own authority at that moment,
        /// for the year a client that asks for nothing is given, and admitted at the same moment.
        /// </summary>
        /// <remarks>
        /// For the pictures, which show the name, the profiles and both dates and nothing else of a
        /// client: the certificate's own bytes differ every run, since the authority signs with a
        /// random k, and nothing in a picture shows them. **Only before KeePass starts**, for the
        /// reason <see cref="Admit(X509Certificate2, string[])"/> gives.
        /// </remarks>
        public string AdmitAsOf(string subject, DateTimeOffset at, params string[] profiles)
        {
            X509Certificate2 issued;
            using (var reading = ReadAuthority())
            {
                issued = new AuthorityIssuer(() => at).IssueClient(reading.Material.AuthorityKey, subject, null).Read();
            }

            using (issued)
            {
                var database = new PwDatabase();
                try
                {
                    database.Open(IOConnectionInfo.FromPath(DatabasePath), NewKey(), null);
                    WriteAdmission(database, AdmissionRecord.For(issued, at, profiles, Served(database)));
                    database.Save(null);
                }
                finally
                {
                    database.Close();
                }

                return CertificateDigest.ClientKeyOf(issued);
            }
        }

        /// <summary>
        /// Writes a standing answer to a client's renewals into the file's store, as the renewal
        /// dialog's Refuse menu has the plugin write one, `STORE.md` §618.
        /// </summary>
        /// <remarks>**Only before KeePass starts**, like everything else here.</remarks>
        public void RefuseRenewal(string clientKey, RenewalRefusal refusal)
        {
            var database = new PwDatabase();
            try
            {
                database.Open(IOConnectionInfo.FromPath(DatabasePath), NewKey(), null);
                new StoredAdmissions(database).Refuse(clientKey, refusal);
                database.Save(null);
            }
            finally
            {
                database.Close();
            }
        }

        /// <summary>The same, into one copy of the database among several.</summary>
        public void Admit(string path, X509Certificate2 certificate, params string[] profiles)
        {
            var database = new PwDatabase();
            try
            {
                database.Open(IOConnectionInfo.FromPath(path), NewKey(), null);

                // Named as well, as pairing names what it approves: the admission's act adds each
                // name the list does not hold, and a client holds only the names the list holds.
                WriteAdmission(database, AdmissionRecord.For(certificate, DateTimeOffset.UtcNow, profiles, Served(database)));

                database.Save(null);
            }
            finally
            {
                database.Close();
            }
        }

        /// <summary>
        /// Writes rules on the root group into the plugin's store, the way an OK on the KPG tab
        /// does, before KeePass is started.
        /// </summary>
        /// <remarks>
        /// Before, and it has to be: a running KeePass serves the database it holds in memory, so a
        /// rule written to the file underneath it would be invisible and then overwritten by its
        /// next save. That is the same reason a record is admitted before the process starts.
        /// </remarks>
        public void Grant(params (string Profile, string Mask)[] rules)
        {
            var database = new PwDatabase();
            try
            {
                database.Open(IOConnectionInfo.FromPath(DatabasePath), NewKey(), null);
                StoreSeeds.Rule(DatabaseAuthority.Store(database), Hex.Of(database.RootGroup.Uuid.UuidBytes), rules);
                database.Save(null);
            }
            finally
            {
                database.Close();
            }
        }

        /// <summary>
        /// Changes the database as a later part of the plugin, a merge or a person leaves its
        /// store, before KeePass opens it, for the reason <see cref="Grant"/> gives.
        /// </summary>
        public void ChangeTheStore(Action<PwDatabase> change)
        {
            ChangeTheStore(DatabasePath, change);
        }

        /// <summary>The same, for one copy of the database among several.</summary>
        public void ChangeTheStore(string path, Action<PwDatabase> change)
        {
            var database = new PwDatabase();
            try
            {
                database.Open(IOConnectionInfo.FromPath(path), NewKey(), null);
                change(database);
                database.Save(null);
            }
            finally
            {
                database.Close();
            }
        }

        /// <summary>
        /// Puts a small invented tree in the database: two groups and four entries.
        /// </summary>
        /// <remarks>
        /// For the documentation, which screenshots these dialogs. An empty database makes a
        /// picture that shows the plugin working on nothing, and the group and entry dialogs cannot
        /// be reached at all without something to open them on.
        ///
        /// **Every name here is invented and has to stay that way.** These pictures are published,
        /// so a title, a user name or a group taken from anywhere real would be published with
        /// them. Nothing carries a password, because a screenshot of a password field is a habit
        /// worth not starting.
        /// </remarks>
        public void FillWithInventedContent()
        {
            var database = new PwDatabase();
            try
            {
                database.Open(IOConnectionInfo.FromPath(DatabasePath), NewKey(), null);

                // Named for the pictures rather than for the tests, which is why this is a separate
                // method: a screenshot of a group called "Throwaway" teaches the reader nothing
                // about where their own rules would go.
                database.RootGroup.Name = "Invented Vault";

                var automation = new PwGroup(true, true, "Automation", PwIcon.Folder) { Uuid = Identified(AutomationUuid) };
                var services = new PwGroup(true, true, InventedServices, PwIcon.Folder) { Uuid = Identified(ServicesUuid) };
                database.RootGroup.AddGroup(automation, true);
                database.RootGroup.AddGroup(services, true);

                // One in the root as well, because the entry list shows the selected group and the
                // root is what a freshly opened KeePass selects. Without it the list is empty and
                // there is no entry dialog to reach.
                database.RootGroup.AddEntry(
                    Entry(MailboxUuid, "Shared Mailbox", "mail-invented", "https://mail.invalid"), true);

                automation.AddEntry(Entry(BuildAgentUuid, "Build agent", "agent-invented", "https://build.invalid"), true);
                services.AddEntry(Entry(FictitiousApiUuid, "Fictitious API", "api-fictitious", "https://api.invalid"), true);
                services.AddEntry(Entry(NonexistentMailUuid, "Nonexistent Mail", "mail-nonexistent", "https://mail.invalid"), true);

                database.Save(null);
            }
            finally
            {
                database.Close();
            }
        }

        /// <summary>
        /// Writes the profiles this database names, which is what the grant editor picks from.
        /// </summary>
        /// <remarks>
        /// Written into the file before KeePass opens it, because a rule can only be made for a
        /// profile the database already names and the editor offers no way to invent one. Pairing
        /// is the other way they arrive, and it is a whole test of its own. A name is an entry of
        /// the plugin's store, which only an authority starts, `STORE.md` §627: an authority is
        /// seeded first where the file holds no store key, and where it holds a key the names go
        /// under that key, so that a test seeding a written down authority names after it.
        ///
        /// **The additions are written as the seeds are**, the product's own act under nonces
        /// fixed by what each holds, `WriteSeeded`: the plugin's group is in pictures, and an
        /// entry made under a random nonce has a different identifier and title at every retake.
        /// </remarks>
        public void NameProfiles(params string[] names)
        {
            if (names == null || names.Length == 0)
            {
                throw new ArgumentException("no profile name was given", nameof(names));
            }

            // Answered rather than discarded. A name this plugin would refuse is a name the
            // operator could not have typed, so a test seeding such a name tests a state the
            // product cannot reach.
            var refused = names.Select(ProfileNames.Refusal).FirstOrDefault(refusal => refusal != null);
            if (refused != null)
            {
                throw new ArgumentException(refused, nameof(names));
            }

            var database = new PwDatabase();
            try
            {
                database.Open(IOConnectionInfo.FromPath(DatabasePath), NewKey(), null);

                var store = new KdbxStore(database, GateVersion.Current, null);
                using (var reading = store.Read())
                {
                    if (reading.InForce == null)
                    {
                        StoreSeeds.Authority(store);
                    }
                }

                WriteSeeded(database, Served(database), (key, reading) => names
                    .Distinct(StringComparer.Ordinal)
                    .SelectMany(name =>
                    {
                        var act = ProfileActs.Add(reading, name);
                        try
                        {
                            return act.Records;
                        }
                        finally
                        {
                            act.Forget();
                        }
                    })
                    .ToList());

                database.Save(null);
            }
            finally
            {
                database.Close();
            }
        }

        /// <summary>The name of the second invented group, which the moving picture keeps reader out of.</summary>
        public const string InventedServices = "Invented Services";

        /// <summary>The group the build agent is filed in.</summary>
        /// <remarks>
        /// **Every identifier in the invented tree is written down rather than minted**, for the
        /// reason the authority is: the moving picture types commands that name an entry and
        /// prints what the gate answers, a group's identifier among it, and an identifier minted
        /// by `PwUuid` is new every run. Patterned so that nobody takes one for a real identifier:
        /// `AA` for a group and `EE` for an entry, then a count.
        /// </remarks>
        public const string AutomationUuid = "AA000000000000000000000000000001";

        /// <summary>The group <see cref="InventedServices"/>.</summary>
        public const string ServicesUuid = "AA000000000000000000000000000002";

        /// <summary>The entry in the root group, which the moving picture moves into Automation.</summary>
        public const string MailboxUuid = "EE000000000000000000000000000001";

        /// <summary>The entry in the Automation group.</summary>
        public const string BuildAgentUuid = "EE000000000000000000000000000002";

        /// <summary>The first entry in <see cref="InventedServices"/>.</summary>
        public const string FictitiousApiUuid = "EE000000000000000000000000000003";

        /// <summary>The second entry in <see cref="InventedServices"/>.</summary>
        public const string NonexistentMailUuid = "EE000000000000000000000000000004";

        private static PwUuid Identified(string hex)
        {
            return new PwUuid(MemUtil.HexStringToByteArray(hex));
        }

        /// <summary>
        /// When every invented entry was made and last changed, written down for the reason the
        /// identifiers are, so that no two runs make a different database: KeePass's main window
        /// shows both for the selected entry, under the cover the moving picture puts over that
        /// view, since KeePass writes them in the zone and the format of the account running it.
        /// </summary>
        private static readonly DateTime Invented = new DateTime(2026, 8, 22, 8, 30, 0, DateTimeKind.Utc);

        private static PwEntry Entry(string uuid, string title, string user, string url)
        {
            var entry = new PwEntry(true, true)
            {
                Uuid = Identified(uuid),
                CreationTime = Invented,
                LastModificationTime = Invented,
                LastAccessTime = Invented
            };
            entry.Strings.Set(PwDefs.TitleField, new ProtectedString(false, title));
            entry.Strings.Set(PwDefs.UserNameField, new ProtectedString(false, user));
            entry.Strings.Set(PwDefs.UrlField, new ProtectedString(false, url));
            return entry;
        }

        /// <summary>
        /// Moves the entry in the root into the Automation group, before KeePass is started.
        /// </summary>
        /// <remarks>
        /// For the moving picture, which is about two folders, one a client may read and one it
        /// may not. An entry outside both is a third answer the picture would have to explain, and
        /// the root has it only so that a freshly opened KeePass lists something, which the picture
        /// shows by searching instead.
        /// </remarks>
        public void MoveRootEntryToAutomation()
        {
            var database = new PwDatabase();
            try
            {
                database.Open(IOConnectionInfo.FromPath(DatabasePath), NewKey(), null);

                var entry = database.RootGroup.FindEntry(Identified(MailboxUuid), false);
                var automation = database.RootGroup.FindGroup(Identified(AutomationUuid), false);
                if (entry == null || automation == null)
                {
                    throw new InvalidOperationException("the database is not the invented one");
                }

                database.RootGroup.Entries.Remove(entry);
                automation.AddEntry(entry, true);
                database.Save(null);
            }
            finally
            {
                database.Close();
            }
        }

        /// <summary>The invented password the moving picture reads back off the Build agent entry.</summary>
        public const string BuildAgentPassword = "not-a-real-password-build-agent";

        /// <summary>The invented password the moving picture's client sets on that entry in its place.</summary>
        public const string RotatedPassword = "not-a-real-password-rotated";

        /// <summary>
        /// Gives the Build agent entry an invented password, before KeePass is started.
        /// </summary>
        /// <remarks>
        /// For the moving picture, which shows a client reading a password its rule opens to it.
        /// Only there: the stills list these entries too, and a password column with something in
        /// it would change pictures that are about something else.
        /// </remarks>
        public void GiveTheBuildAgentAPassword()
        {
            var database = new PwDatabase();
            try
            {
                database.Open(IOConnectionInfo.FromPath(DatabasePath), NewKey(), null);

                var entry = database.RootGroup.FindEntry(Identified(BuildAgentUuid), true);
                if (entry == null)
                {
                    throw new InvalidOperationException("the database is not the invented one");
                }

                entry.Strings.Set(PwDefs.PasswordField, new ProtectedString(true, BuildAgentPassword));
                database.Save(null);
            }
            finally
            {
                database.Close();
            }
        }

        /// <summary>The benchmarks of the key derivation, of which the fastest counts.</summary>
        private const int KeyMeasurements = 3;

        /// <summary>
        /// Makes deriving the database's key take about <paramref name="time"/> on this machine,
        /// before KeePass is started.
        /// </summary>
        /// <remarks>
        /// For a save that is still running a known while after it has begun, since a save derives
        /// the key once the file it writes is open and before it writes the tree. Calibrated with
        /// KeePassLib's own benchmark rather than given as a number of rounds, which one machine
        /// gets through in no time and another takes far longer over. AES-KDF, whose rounds were
        /// measured to go at the same speed with KeePass's native library beside KeePassLib and
        /// without it, so that what this process calibrates is what KeePass spends. Measured
        /// <see cref="KeyMeasurements"/> times and the most rounds kept, since a benchmark that
        /// shares the processor with other programs counts too few, and the save is then over
        /// sooner than asked. **Every open and save of the file after this takes that long as
        /// well**, this process's own among them, so a fixture reads what it needs from the file
        /// first.
        /// </remarks>
        public void DeriveTheKeyFor(TimeSpan time)
        {
            var database = new PwDatabase();
            try
            {
                database.Open(IOConnectionInfo.FromPath(DatabasePath), NewKey(), null);
                database.KdfParameters = Enumerable.Range(0, KeyMeasurements)
                    .Select(_ => new AesKdf().GetBestParameters((uint)time.TotalMilliseconds))
                    .OrderByDescending(measured => measured.GetUInt64(AesKdf.ParamRounds, 0))
                    .First();
                database.Save(null);
            }
            finally
            {
                database.Close();
            }
        }

        /// <summary>
        /// Attaches a file to the Shared Mailbox entry, before KeePass is started.
        /// </summary>
        /// <remarks>
        /// For KeePass's own attachment editor, which the Entry menu opens on the entry the list
        /// has selected, and the mailbox is the entry a freshly opened KeePass lists.
        /// </remarks>
        public void AttachToTheMailbox(string name, byte[] content)
        {
            var database = new PwDatabase();
            try
            {
                database.Open(IOConnectionInfo.FromPath(DatabasePath), NewKey(), null);

                var entry = database.RootGroup.FindEntry(Identified(MailboxUuid), true);
                if (entry == null)
                {
                    throw new InvalidOperationException("the database holds no Shared Mailbox entry");
                }

                entry.Binaries.Set(name, new ProtectedBinary(false, content));
                database.Save(null);
            }
            finally
            {
                database.Close();
            }
        }

        /// <summary>Every entry in the file, read after KeePass has exited.</summary>
        public IReadOnlyList<PwEntry> ReadEntries()
        {
            var database = new PwDatabase();
            try
            {
                database.Open(IOConnectionInfo.FromPath(DatabasePath), NewKey(), null);

                var found = new List<PwEntry>();
                foreach (var entry in database.RootGroup.GetEntries(true))
                {
                    found.Add(entry.CloneDeep());
                }

                return found;
            }
            finally
            {
                database.Close();
            }
        }

        /// <summary>
        /// The admissions in the file, read after KeePass has exited as a page lists them. This is
        /// the only way to find out whether pairing really made one durable, because everything
        /// KeePass reports about a save it reports to itself.
        /// </summary>
        public IReadOnlyList<AdmissionRecord> ReadAdmissions()
        {
            var database = new PwDatabase();
            try
            {
                database.Open(IOConnectionInfo.FromPath(DatabasePath), NewKey(), null);
                return new StoredAdmissions(database).All().Records;
            }
            finally
            {
                database.Close();
            }
        }

        /// <summary>
        /// Whether the file holds an entry of the plugin's store of this kind whose content holds
        /// this member with this value, in force or not, read after KeePass has exited: the record
        /// a write left, for a test that has to tell what was written from what the store makes
        /// of it.
        /// </summary>
        public bool FileHolds(string kind, string member, string value)
        {
            var database = new PwDatabase();
            try
            {
                database.Open(IOConnectionInfo.FromPath(DatabasePath), NewKey(), null);
                return new StoredAdmissions(database).Holds(kind, member, value);
            }
            finally
            {
                database.Close();
            }
        }

        /// <summary>
        /// The standing versions of a client's answer to its renewals that the file's store holds,
        /// each as its identifier, its text and what it names in `after`, read after KeePass has
        /// exited, `STORE.md` §618.
        /// </summary>
        public IReadOnlyList<Tuple<string, string, string>> ReadAnswerVersions(string clientKey)
        {
            var database = new PwDatabase();
            try
            {
                database.Open(IOConnectionInfo.FromPath(DatabasePath), NewKey(), null);
                using (var reading = new KdbxStore(database, GateVersion.Current, null).Read())
                {
                    return reading.InForce == null
                        ? new List<Tuple<string, string, string>>()
                        : reading.InForce.VersionsOf(RenewalText.ObjectOf(clientKey))
                            .Select(version =>
                            {
                                string doc = null;
                                if (version.Members != null)
                                {
                                    version.Members.TryGetValue(StoreKinds.Doc, out doc);
                                }

                                return Tuple.Create(version.Id, doc, version.After ?? string.Empty);
                            })
                            .ToList();
                }
            }
            finally
            {
                database.Close();
            }
        }

        /// <summary>The keys of the file's own custom data that begin with the plugin's prefix, read after KeePass has exited.</summary>
        public IReadOnlyList<string> ReadPluginKeysInCustomData()
        {
            var database = new PwDatabase();
            try
            {
                database.Open(IOConnectionInfo.FromPath(DatabasePath), NewKey(), null);
                return database.CustomData.Select(pair => pair.Key).Where(key => key.StartsWith("KPG", StringComparison.Ordinal)).ToList();
            }
            finally
            {
                database.Close();
            }
        }

        /// <summary>
        /// The profile names on the list of the file's store, read after KeePass has exited.
        /// </summary>
        public IReadOnlyList<string> ReadProfileNames()
        {
            var database = new PwDatabase();
            try
            {
                database.Open(IOConnectionInfo.FromPath(DatabasePath), NewKey(), null);
                using (var reading = new KdbxStore(database, GateVersion.Current, null).Read())
                {
                    return ProfileNames.Of(reading).Names;
                }
            }
            finally
            {
                database.Close();
            }
        }

        /// <summary>
        /// The strictest standing answer to a client's renewals that the file's store holds, read
        /// after KeePass has exited, or null when it holds none.
        /// </summary>
        public RenewalRefusal ReadStandingRefusal(string clientKey)
        {
            var database = new PwDatabase();
            try
            {
                database.Open(IOConnectionInfo.FromPath(DatabasePath), NewKey(), null);
                return new StoredAdmissions(database).Answer(clientKey);
            }
            finally
            {
                database.Close();
            }
        }

        public string DatabaseId()
        {
            using (var reading = ReadAuthority())
            {
                return reading.Material.AuthorityDigest;
            }
        }

        private static CompositeKey NewKey()
        {
            var key = new CompositeKey();
            key.AddUserKey(new KcpPassword(DatabasePassword));
            return key;
        }

        /// <summary>The port examples and pictures use, or any free one.</summary>
        public const int Documented = 45678;

        /// <summary>A port nothing is using, held until the moment KeePass is told to take it.</summary>
        /// <remarks>
        /// **One port when it is free, rather than a fresh one every time.** Anything published or
        /// compared between runs then does not change for a reason nobody chose. Anything else free
        /// will do when something on the machine already holds it.
        ///
        /// **Held rather than let go.** Choosing it in `Create` and binding it in `Start` leaves
        /// seconds of copying and key generation in between, and the number is a fixed one, so a
        /// previous run's KeePass that has not finished exiting is the likeliest thing to take it.
        /// The reservation is dropped in `Start`, immediately before the process that wants it is
        /// launched.
        /// </remarks>
        private static TcpListener Reserve(int preferred = Documented)
        {
            foreach (var listener in new[] { preferred, 0 }
                         .Select(port => new TcpListener(IPAddress.Loopback, port)))
            {
                try
                {
                    listener.Start();
                    return listener;
                }
                catch (SocketException)
                {
                    // The documented one is taken. Anything free will do.
                }
            }

            throw new InvalidOperationException("No loopback port could be reserved for the gate.");
        }

    }
}
