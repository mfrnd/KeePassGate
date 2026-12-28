using System;
using System.ComponentModel;
using System.IO;
using System.Net.Sockets;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security;
using System.Security.Cryptography;
using Microsoft.OpenApi.Exceptions;
using Microsoft.OpenApi.Readers.Exceptions;
using System.Threading;

namespace KeePassGate.Diagnostics
{
    /// <summary>
    /// Names, in one place, the exceptions each kind of call may fail with, so that a handler
    /// catches the failures it was written for and lets every other one travel.
    /// </summary>
    /// <remarks>
    /// Used as an exception filter: `catch (Exception error) when (Expected.OfCryptography(error))`.
    /// A filter is not a catch-all. It is evaluated before any handler runs, and an exception it
    /// does not match carries on unwound, which is the whole point: a `NullReferenceException` from
    /// a defect here, an `OutOfMemoryException`, or a `TypeLoadException` from a KeePass upgrade
    /// must reach somebody rather than become a log line reporting that something else failed.
    ///
    /// The lists live here rather than at each site because they are worth reviewing together, and
    /// because a list repeated at every call site is a list that drifts.
    /// </remarks>
    internal static class Expected
    {
        /// <summary>
        /// Reading, writing or building certificates and keys.
        /// </summary>
        /// <remarks>
        /// `CryptographicException` is a certificate's DER that Windows will not read, which is the
        /// one thing Windows is still handed: everything with a key is Bouncy Castle's.
        /// `FormatException` is base64 that is not base64, and `ArgumentException` a value of the
        /// wrong shape, a key identifier the issuer cannot read among them.
        /// See https://learn.microsoft.com/dotnet/api/system.security.cryptography.x509certificates
        ///
        /// **None of Bouncy Castle's own types, because each place stored bytes reach Bouncy
        /// Castle answers for its own** and hands none of them on. There are three.
        /// `CertifiedKey.From` reads every stored authority and host: it refuses what is not the
        /// shape this plugin writes before deriving anything, and answers null for each type Bouncy
        /// Castle was measured to throw, which it names itself. `AnchorPin.Chains` reads a stored
        /// certificate, or a peer's, beside an authority, and answers false for each type it names.
        /// `AuthorityIssuer` reads the authority `From` handed it, whose name and dates were parsed
        /// with it, and its subject key identifier, which nothing parsed before and which it reads
        /// totally, answering an identifier it cannot read with an `ArgumentException`, named here.
        /// A Bouncy Castle type that seems to belong in this list is a fourth place, which wants a
        /// filter of its own beside what it reads rather than a name added here.
        /// </remarks>
        public static bool OfCryptography(Exception error)
        {
            return error is CryptographicException
                   || error is FormatException
                   || error is ArgumentException
                   || error is GateFailure;
        }

        /// <summary>
        /// Minting a certificate from a stored authority.
        /// </summary>
        /// <remarks>
        /// Everything <see cref="OfCryptography"/> names, since the authority arrives as stored
        /// bytes and a key it may not be able to sign with, plus `InvalidOperationException`, which
        /// is what `AuthorityIssuer` refuses an authority whose own dates have passed with, and one
        /// whose dates have not begun yet by this machine's clock, a replica behind the one that
        /// created it.
        ///
        /// **That refusal is the state of a database that old, not a defect here.**
        /// `AuthorityRecord.Read` ignores expiry deliberately, so an authority past its hundred years
        /// is served and reaches every site that issues. A site that does not name this lets the
        /// exception travel to a catch-all, which reports it as something this plugin got wrong and
        /// counts it on the operator's window, while the operator is the only one who can act on
        /// it: `CA.md` §219 has no reissue, and recreating the authority is what replaces one.
        /// </remarks>
        public static bool OfIssuance(Exception error)
        {
            return OfCryptography(error)
                   || error is InvalidOperationException;
        }

        /// <summary>
        /// Reading or changing the database KeePass holds, the plugin's store in it included.
        /// </summary>
        /// <remarks>
        /// `InvalidOperationException` is what an enumeration throws when what it walks changes
        /// underneath. A read holds KeePass's thread still now, so KeePass is no longer what
        /// changes one; the type stays named because a read that fails is a read to answer as
        /// failed rather than a defect to count, whatever made it fail.
        /// </remarks>
        public static bool OfCustomData(Exception error)
        {
            return error is InvalidOperationException
                   || error is ArgumentException
                   || error is GateFailure;
        }

        /// <summary>
        /// Writing to a file this plugin owns: the audit and the log.
        /// </summary>
        /// <remarks>
        /// Every way a path can turn out to be unusable: gone, locked by somebody else, forbidden
        /// by policy, full, or not a path at all. The same list the log uses, named once here now
        /// that a second writer needs it.
        ///
        /// A failure named here may never fail a request. A gate that stopped answering because it
        /// could not write a line would be a denial of service anybody with a full disk could
        /// arrange.
        /// </remarks>
        public static bool OfStorage(Exception error)
        {
            return error is IOException
                   || error is UnauthorizedAccessException
                   || error is SecurityException
                   || error is ArgumentException
                   || error is NotSupportedException;
        }

        /// <summary>
        /// KeePass saving a database, and everything that runs with the save.
        /// </summary>
        /// <remarks>
        /// **Not `PwDatabase.Save`**, which `MainForm.SaveDatabase` catches itself and answers with
        /// a warning of its own. Its caller sees the failures of the code outside that catch: the
        /// `FileSavingPre`, `FileSaving` and `FileSaved` handlers of every other plugin loaded, and
        /// the window KeePass blocks and redraws on either side. So the list covers files, windows
        /// and the database at once, because a handler refused access to a path, or one whose
        /// window has gone, throws here exactly as a full disk does.
        ///
        /// **Nothing is decided by which of them it was.** Whether the file was written is the
        /// database's answer, `PwDatabase.Modified` read afterwards, since a handler can fail
        /// before the save as easily as after it. This is only what the writer may catch in order
        /// to ask that.
        /// </remarks>
        public static bool OfSaving(Exception error)
        {
            return OfStorage(error) || OfUserInterface(error) || OfCustomData(error);
        }

        /// <summary>
        /// Reaching into KeePass by reflection, which is how everything the plugin does not compile
        /// against is reached.
        /// </summary>
        /// <remarks>
        /// A KeePass upgrade that renames or removes a member lands here, which is why every one of
        /// these sites degrades to "the plugin can see less than it wants" rather than failing to
        /// load. The host tests pin the same names so the degradation is never a surprise.
        /// </remarks>
        public static bool OfReflection(Exception error)
        {
            // `CustomAttributeFormatException` and `FileLoadException` are named because
            // `GateVersion` reads its attributes from a static initializer, where anything not
            // caught becomes a `TypeInitializationException` the runtime then caches for the
            // life of the process: the version would stop the plugin loading instead of
            // reading "unknown".
            return error is CustomAttributeFormatException
                   || error is FileLoadException
                   || error is TargetInvocationException
                   || error is MemberAccessException
                   || error is MissingMemberException
                   || error is AmbiguousMatchException
                   || error is TypeLoadException
                   || error is InvalidCastException
                   || error is SecurityException;
        }

        /// <summary>
        /// Touching a window or a control.
        /// </summary>
        /// <remarks>
        /// A form can be disposed between being announced and being decorated, a handle can fail to
        /// be created, and a marshaled call can arrive after its target has gone.
        /// </remarks>
        public static bool OfUserInterface(Exception error)
        {
            return error is InvalidOperationException
                   || error is ObjectDisposedException
                   || error is ArgumentException
                   // `ExternalException` rather than `Win32Exception`, which derives from it:
                   // GDI+ reports a picture it cannot decode as the base type, so naming only
                   // the derived one let every drawing failure past this filter.
                   //
                   // **`OutOfMemoryException` is not handled, and that is a known limitation.**
                   // GDI+ raises it for a picture it cannot decode as well as for real exhaustion,
                   // and this filter is shared by every user interface call site, so naming it here
                   // would swallow the real one too. The attach path tolerates it structurally
                   // instead, by recording the tab before anything draws. Closing the gap would
                   // take a filter narrow enough to cover the drawing calls alone.
                   || error is ExternalException
                   || error is GateFailure;
        }

        /// <summary>
        /// Reading the OpenAPI document that is this API's routing table.
        /// </summary>
        /// <remarks>
        /// Measured rather than assumed, and two of the three cost time. The reader **reports some
        /// problems and throws others**: malformed JSON and an empty document come back as an entry
        /// in `diagnostic.Errors`, and then `Paths` can be null, or the document itself, while a
        /// document with no recognizable version throws instead. And the exception it throws,
        /// `OpenApiUnsupportedSpecVersionException`, **derives straight from `Exception`** rather
        /// than from the library's own `OpenApiException`, so there is no one base to catch and
        /// both have to be named.
        ///
        /// This is only ever reached at startup, over a document that ships inside the assembly, so
        /// what it buys is a sentence naming the document rather than a stack trace out of a
        /// dependency.
        /// </remarks>
        public static bool OfDocument(Exception error)
        {
            // `InvalidOperationException` among them as a margin rather than for anything the
            // shipped reader was measured to raise: an empty document is reported rather than
            // thrown, and an exception of that type out of the reader would be a document this
            // refuses rather than a defect here.
            return error is OpenApiException
                   || error is OpenApiUnsupportedSpecVersionException
                   || error is FormatException
                   || error is ArgumentException
                   || error is InvalidOperationException;
        }

        /// <summary>
        /// Putting something on the clipboard.
        /// </summary>
        /// <remarks>
        /// `ExternalException` is the one that happens: the clipboard is a single system-wide lock
        /// and another program can be holding it, which is why `SetDataObject` takes a retry count
        /// and still gives up eventually. `ThreadStateException` would mean this ran off a
        /// single-threaded apartment, which is a defect here rather than bad luck, but it is a
        /// defect that must not reach the message loop, where WinForms answers it with its own
        /// error dialog over KeePass. Note that `Win32Exception` derives from `ExternalException`
        /// and is therefore already covered.
        ///
        /// **`ArgumentException` is deliberately not here.** The only way `SetDataObject` raises one
        /// is being handed nothing to put on the clipboard, which is this plugin's own defect rather
        /// than the desktop being busy. Catching it would report a bug of ours to the operator as
        /// "another program is holding the clipboard" and tell them to do something that cannot
        /// work.
        /// See https://learn.microsoft.com/dotnet/api/system.windows.forms.clipboard.setdataobject
        /// </remarks>
        public static bool OfClipboard(Exception error)
        {
            return error is ExternalException
                   || error is ThreadStateException;
        }

        /// <summary>
        /// A socket, a stream, or the TLS over it.
        /// </summary>
        /// <remarks>
        /// Bouncy Castle's `TlsFatalAlert` derives from `IOException`, so a failed handshake and a
        /// client that hung up arrive as the same kind of thing, which is what they are to a server
        /// that is about to close the connection either way.
        ///
        /// **`InvalidOperationException` is deliberately not here.** On a connection it is only
        /// ever this plugin calling something out of order. Bouncy Castle raises whatever goes
        /// wrong inside a record as an alert, and keeps this one for a caller that uses it out of
        /// order, such as reading before its handshake has finished; `TcpClient.GetStream` raises
        /// it for a socket that is not connected, and an accepted one is. Named here, it turned a
        /// defect on the connection thread, a collection that moved while a name was resolved,
        /// into a line reporting that a connection ended early, and nothing was counted.
        ///
        /// **Nor are `FileNotFoundException` and `FileLoadException`, although both are
        /// `IOException`s.** Nothing a connection does opens a file, so on a connection either one
        /// is the runtime failing to load an assembly this plugin needs, missing or not the version
        /// it was built against. That is a broken installation and a defect to count: taken for a
        /// client that hung up, it would fail every connection with a line nobody reads as a
        /// failure.
        ///
        /// **The work a connection does between its socket's reads must throw nothing named here.**
        /// Resolving the name a client asked for reads no stream, only what the open databases
        /// hold, so `GateListener` counts an `IOException` out of it as a defect rather than let it
        /// reach this and be taken for a peer that left. Bouncy Castle reports bytes that will not
        /// parse as an `IOException`, so each place where stored bytes reach it answers for its
        /// own, as `OfCryptography` sets out. The issuer's reading of a stored authority's key
        /// identifier once did not, and every connection to every open database ended as a client
        /// leaving, with nothing counted.
        /// </remarks>
        public static bool OfConnection(Exception error)
        {
            return (error is IOException && !(error is FileNotFoundException || error is FileLoadException))
                   || error is SocketException
                   || error is ObjectDisposedException
                   || error is GateFailure;
        }
    }
}
