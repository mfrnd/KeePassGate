using System;
using System.ComponentModel;
using System.IO;
using System.Security.AccessControl;
using KeePassGate.Ui;

namespace KeePassGate.Diagnostics
{
    /// <summary>
    /// Where the plugin keeps a file it writes for itself: the one the environment names, or one
    /// in a directory of its own under this account's application data. And how such a file is
    /// set aside once it has grown, whether it ends partway through a line after a write that
    /// failed, and how long an exit waits for what is queued for it.
    /// </summary>
    /// <remarks>
    /// **One answer for every such file**, so that whoever has found one has found them all, and
    /// so that no two can come to disagree about where the plugin keeps what it writes.
    /// </remarks>
    internal static class PluginFiles
    {
        /// <summary>The directory under this account's local application data.</summary>
        public const string DirectoryName = "KeePassGate";

        /// <summary>
        /// The file <paramref name="variable"/> names, made absolute, or
        /// <paramref name="fileName"/> in the plugin's own directory, or null when neither can be
        /// had.
        /// </summary>
        /// <remarks>
        /// **A name that is not a full path is made into one here, once.** Left as it was set, it
        /// was resolved on every write against whatever KeePass's working directory was at that
        /// moment, which is wherever it was started from and can change while it runs, so a file
        /// could be split across two with nothing lost and nothing said. And the one line written
        /// to tell the operator where the file is named a bare file name.
        /// </remarks>
        public static string Resolve(string variable, string fileName)
        {
            string refused;
            var resolved = Resolve(variable, fileName, out refused);
            return refused == null ? resolved : null;
        }

        /// <summary>
        /// The same, except that a variable naming something that is not a path gives
        /// <paramref name="fileName"/> in the plugin's own directory, with what the variable named
        /// in <paramref name="refused"/>, and null there otherwise.
        /// </summary>
        /// <remarks>
        /// **Two callers, two answers to a name that is not a path, and both report it.** The audit
        /// takes none, since a record written somewhere the operator did not name is a record
        /// nobody looks for, and states in the log that nothing is being recorded. The log takes
        /// its default, since a log is somewhere to look first, and its first line there names
        /// what the variable held: kept nowhere instead, it reached debug output alone, and every
        /// pointer the plugin gives to its log led to a file that was never written.
        /// </remarks>
        public static string Resolve(string variable, string fileName, out string refused)
        {
            refused = null;

            try
            {
                // Inside the guard with the rest of it. Reading an environment variable is a
                // permission a policy can withhold, and this runs from a constructor on the way
                // into KeePass, where an exception is not a missing file but a plugin that did not
                // load.
                var named = Environment.GetEnvironmentVariable(variable);
                if (!string.IsNullOrEmpty(named))
                {
                    try
                    {
                        return Path.GetFullPath(named);
                    }
                    catch (Exception error) when (Expected.OfStorage(error))
                    {
                        // A name `GetFullPath` cannot make sense of, which the caller reports.
                        refused = named;
                    }
                }

                var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                return string.IsNullOrEmpty(local)
                    ? null
                    : Paths.Join(local, DirectoryName, fileName);
            }
            catch (Exception error) when (Expected.OfStorage(error))
            {
                return null;
            }
        }

        /// <summary>
        /// Adds bytes to the end of the audit's or the log's file, in a single write, asking for
        /// the right to append and no other.
        /// </summary>
        /// <remarks>
        /// **Every KeePass of the account writes the same two files**, so each lets the others
        /// write, read and set the file aside meanwhile. A handle holding the append right alone
        /// writes at the end of the file as it is at that moment, whatever the others have added
        /// since it was opened. A handle with every write right writes at the offset the end had as
        /// the handle was opened, over lines written since.
        ///
        /// **And it works on a file an administrator has made append only.** Such a file gives the
        /// account KeePass runs as the right to append and nothing else, beside the two rights
        /// Windows asks for on every open, synchronize and read attributes. Measured on .NET
        /// Framework 4.8 and pinned by
        /// `A_file_that_allows_only_appending_refuses_AppendAllText_and_takes_the_append_right_alone`.
        ///
        /// **Through no buffer**, so that a write the file refuses leaves nothing behind. Through a
        /// buffer as large as the default, a text shorter than the buffer stayed in it when the
        /// flush after the write failed, and the stream wrote it as it was disposed: a text counted
        /// as missed was in the file.
        /// </remarks>
        public static void Append(string path, byte[] bytes)
        {
            using (var stream = Appending(path))
            {
                stream.Write(bytes, 0, bytes.Length);
            }
        }

        /// <summary>The stream <see cref="Append"/> writes through.</summary>
        internal static FileStream Appending(string path)
        {
            return new FileStream(
                path, FileMode.Append, FileSystemRights.AppendData, FileShare.ReadWrite | FileShare.Delete, 1,
                FileOptions.None);
        }

        /// <summary>
        /// Renames <paramref name="path"/> to the one previous file kept, <c>path.1</c>, in place of
        /// any file already there, once it has reached <paramref name="bound"/>, or throws when the
        /// files or their directory do not let this account.
        /// </summary>
        /// <remarks>
        /// **The length is asked of the file that is renamed**, by the handle it is renamed
        /// through. Asked by the path alone, two KeePass processes could both find the file full:
        /// the first set it aside and began the next, and the second renamed that next file, a few
        /// lines long, over the file just set aside. The look at the path before it spares a file
        /// below its bound the open for the right to delete, which an append-only file refuses. A
        /// file that is gone by then was set aside by another process.
        ///
        /// **What the access control lists allow is what happens, whatever privileges the account
        /// holds.** `File.Delete` and `File.Move`, which did this, open what they change for backup,
        /// so in a process with the backup and restore privileges enabled they pass any ACL, and
        /// Git Bash, run elevated, enables both in every process it starts. In a directory sealed for an
        /// append-only audit, which takes away removing and adding files there, the previous file
        /// was deleted and this file moved, and then the next could not be made, so nothing more
        /// was written to it. A handle opened for the right to delete and no other, without asking
        /// for backup, is given only what the ACLs give, and Windows holds the rename through it
        /// to the directory's ACL the same way. `FINDINGS.md` has the measurement.
        ///
        /// **One rename, never a removal and then a rename**, so the previous file goes only when
        /// this file takes its place. A directory that lets files be removed and not added lost the
        /// previous file to the removal, and then refused the rename.
        ///
        /// A reader holding either file holds the rename off, whatever it shares, and each caller
        /// answers that by letting the file grow past its bound until the next attempt.
        /// </remarks>
        public static void SetAside(string path, long bound)
        {
            var found = new FileInfo(path);
            if (found.Exists && found.Length >= bound)
            {
                Rename(path, bound);
            }
        }

        /// <summary>
        /// The rename of <see cref="SetAside"/>, of the file at <paramref name="path"/> as it is by
        /// now, which another process may have begun since the look at it.
        /// </summary>
        internal static void Rename(string path, long bound)
        {
            FileStream file;
            try
            {
                file = new FileStream(
                    path, FileMode.Open, FileSystemRights.Delete, FileShare.ReadWrite | FileShare.Delete, 1,
                    FileOptions.None);
            }
            catch (FileNotFoundException)
            {
                return;
            }

            using (file)
            {
                if (file.Length < bound)
                {
                    return;
                }

                var error = NativeMethods.SetFileInformationByHandle(file.SafeFileHandle, path + ".1");
                if (error == 0)
                {
                    return;
                }

                // Thrown as what `Expected.OfStorage` names, as `File.Move` threw it, so that the
                // callers' filters read this as they read any other file that would not move.
                var reason = path + " could not be set aside: " + new Win32Exception(error).Message;
                if (error == AccessDenied)
                {
                    throw new UnauthorizedAccessException(reason);
                }

                throw new IOException(reason, unchecked((int)0x80070000) | error);
            }
        }

        /// <summary>`ERROR_ACCESS_DENIED`, which a refusing ACL and a reader holding a file both answer.</summary>
        private const int AccessDenied = 5;

        /// <summary>
        /// Whether the file at <paramref name="path"/> ends partway through a line, answering
        /// <paramref name="unread"/> for a file that cannot be read to find out: asked by a writer
        /// before its first append since it opened, and before the next after an append that
        /// failed.
        /// </summary>
        /// <remarks>
        /// **A single write that fails part way can leave the start of its text in the file**,
        /// which a share can do and a disk that fills can too, and so can a process that ends in
        /// the middle of one, and the next append would then join its first line onto what was
        /// left, so that neither reads as a line. So each writer begins its first text, and its
        /// next after a failure, with a line break where this holds. A file that is not there, is
        /// empty or ends with a line break ends no line partway.
        ///
        /// **What a file that cannot be read is answered as is the caller's**, which is what an
        /// append-only file answers. After an append that failed it is answered as a file that
        /// does end partway, since a line break written where none was needed leaves an empty
        /// line, and a line break left out where it was needed leaves a line nobody can read. As a
        /// writer opens, nothing points to anything having been left, and an append-only file
        /// would gain an empty line every time KeePass starts, so it is answered as a file that
        /// does not. Shared for reading, writing and removal, so that it holds nothing off, and
        /// total, since each writer's thread is a root: what it calls is filtered by
        /// `Expected.OfStorage`.
        /// </remarks>
        /// <param name="path">The file the writer appends to.</param>
        /// <param name="unread">What a file that cannot be read is answered as.</param>
        public static bool EndsInsideLine(string path, bool unread)
        {
            try
            {
                using (var file = new FileStream(
                           path,
                           FileMode.Open,
                           FileAccess.Read,
                           FileShare.ReadWrite | FileShare.Delete))
                {
                    if (file.Length == 0)
                    {
                        return false;
                    }

                    file.Seek(-1, SeekOrigin.End);
                    return file.ReadByte() != '\n';
                }
            }
            catch (FileNotFoundException)
            {
                return false;
            }
            catch (DirectoryNotFoundException)
            {
                return false;
            }
            catch (Exception error) when (Expected.OfStorage(error))
            {
                return unread;
            }
        }

        /// <summary>
        /// How long KeePass's exit waits, at most, for what the audit and the log still have
        /// queued, both together: two seconds. A load the plugin refused unloads it as well, and
        /// waits the same.
        /// </summary>
        /// <remarks>
        /// **Long enough for the normal case to lose nothing.** What KeePass records and logs as it
        /// closes, the gate stopping among it, reaches a local disk or a share that answers in
        /// milliseconds, and the writers are background threads that the process would otherwise
        /// end wherever they had got to.
        ///
        /// **Short enough that a share that does not answer costs no more than a pause.** Waited
        /// out, storage that never answers would keep KeePass's process alive with its window gone,
        /// and hold up a logoff behind it, for whatever the network's timeout was. Two seconds is a
        /// pause somebody closing KeePass barely notices, and what is still queued past it is lost,
        /// as the documents state.
        /// </remarks>
        public static readonly TimeSpan ExitWait = TimeSpan.FromSeconds(2);

        /// <summary>
        /// Waits for each writer's queued lines in turn, all of them within
        /// <paramref name="within"/>, and answers whether every one was written.
        /// </summary>
        /// <param name="drains">Each writer's own wait, given what is left of the bound.</param>
        public static bool WaitForQueuedLines(TimeSpan within, params Func<TimeSpan, bool>[] drains)
        {
            var waited = System.Diagnostics.Stopwatch.StartNew();
            var written = true;

            foreach (var drain in drains ?? Array.Empty<Func<TimeSpan, bool>>())
            {
                if (drain == null)
                {
                    continue;
                }

                var left = within - waited.Elapsed;
                written &= left > TimeSpan.Zero && drain(left);
            }

            return written;
        }
    }
}
