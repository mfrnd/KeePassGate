# Findings

<!-- Methods of KeePass's own and a library of Windows', named the way each is named there. -->
<!-- cspell:ignore Linkify riched Xorred -->

This document holds the facts established by building things, kept after the proofs themselves left
the mainline for branches of their own. Everything here was measured or executed rather than
reasoned about, and each entry states how, so that a doubtful reader can redo it rather than trust
it.

[`ANALYSIS.md`](ANALYSIS.md) is the argument. This is the evidence. [`DESIGN.md`](DESIGN.md) is what
was built from it.

---

## 1. The platform

| Fact | Evidence |
| --- | --- |
| `.plgx` packaging forces **C# 5**. KeePass compiles it with the in-box CodeDOM provider, which rejects C# 6 string interpolation with "unexpected character '$'" | compiled both through `CSharpCodeProvider` |
| **DLL distribution lifts that**, allowing modern C# | the packaging format is the only thing imposing it |
| KeePass 2.61.1 is the newest release, and there is **no separate SDK**: `KeePassLib` lives inside `KeePass.exe` | keepass.info, and the portable archive's contents |
| KeePass is a **.NET Framework** application: `supportedRuntime v4.0` and `v2.0.50727`, CLR 4.0.30319 | read `KeePass.exe.config`, queried the runtime |
| Therefore **modern .NET is unreachable in process**. A process has one runtime; `net8.0` needs CoreCLR and `netstandard2.1` excludes .NET Framework | NetCoreServer has never shipped a Framework-consumable target: 5.0.0 is `net5.0` through 8.0.7 at `net8.0` |
| **`AesGcm` is absent from .NET Framework 4.8**, so no version upgrade unlocks an AEAD | tested on the 4.8.1 runtime |
| `CertificateRequest.Create(issuer, …)` and `SubjectAlternativeNameBuilder.AddUri` exist, so **the certificate authority needs no third-party library**. Still so on Windows, and the plugin issues through Bouncy Castle all the same, because Mono has no ECDSA and no `CertificateRequest` a .NET Framework build can reach, `spikes/mono-compatibility` | enumerated the API, then issued a real chain with it |
| **In KeePass on Mono the plugin does not load at all**, because `ControlUiThread`, the queue of turns on KeePass's thread, asks `user32` for that thread as the plugin starts. Once every certificate went through Bouncy Castle, the tests found no failure in the plugin's certificate code as far as a test reaches it: the failures they did find are put down to Mono's runtime, its WinForms and the plugin's `user32` calls above all, and to the tests' own Windows dependencies, their `SslStream` clients first, which offer no TLS 1.3 on Mono. So the plugin stays Windows only | `spikes/mono-compatibility`, run under Mono 6.8 again after the issuer moved, and recorded beside the first run |
| **A background collection charges a thread for allocation it never made, and a blocking collection does not.** `GC.GetAllocatedBytesForCurrentThread` stayed exact across every blocking collection, on the thread measuring and on another. A window of calls allocating nothing, right after two 8 MiB arrays, was charged in 23 and in 28 of 20000 windows in two runs, 56 to 8128 bytes, with the collection counts unmoved during each; with concurrent collection turned off, with a full blocking `GC.Collect` just before, or inside `GC.TryStartNoGCRegion`, in none of 20000. The plugin's own read of an 8 MiB attachment held in the open, twenty reads to a window, was charged in 207 of 10000 windows, 4096 bytes or more in 118 and at most 8144, and in none of 10000 after a blocking collection or inside a region. The one failure of `StoredBinariesTests` fits it: once in the gate on a hosted runner, a read was charged 7648 bytes against a bound of 4096, at a commit that changed no code the test runs, while the test's own steps, repeated 2500 times here in the test host and out of it, under coverage and not, were never charged a byte. So the two tests holding a read to that bound measure through `Allocated`, right after a full blocking collection. **That is exact only for work that allocates nothing**: with a second thread starting collections, no window allocating nothing after a blocking collection was charged in 24000, though a background collection started inside about 1100 of them, while work allocating 24 bytes was charged 8168 in 2 of 23000. **A region is no surer**: in the test host under coverage, a collection induced from elsewhere ended it in 2 of 16 runs of the two fixtures, and `GC.EndNoGCRegion` then throws | probes on .NET Framework 4.8 with workstation garbage collection and twelve processors, the read through the Debug plugin, 21 December 2026; the failed host tier of per-commit run 50485091141 |

## 2. Transport

| Fact | Evidence |
| --- | --- |
| **mTLS works in process, and TLS 1.3 negotiates** on .NET Framework 4.8 | `SslStream` over `TcpListener`, server saw `CN=agent-fictitious` |
| **TLS 1.3 is Windows 11 and Server 2022 only**, in SChannel. Every Windows 10 build is unsupported | Microsoft's Schannel protocol table |
| Requiring it therefore excluded only Windows versions that are themselves out of support, while SChannel terminated the TLS. Bouncy Castle offers TLS 1.3 whatever the Windows build, so that limit now binds only a client built on SChannel | Windows 10 ended support in October 2025; `DESIGN.md` §133 has why the server's TLS is not the platform's |
| **`HttpListener` cannot serve HTTPS** without an administrator certificate binding: `Start()` succeeds and the first request dies | ran it unelevated |
| Plain HTTP on loopback **does** work unelevated; only the wildcard prefix is refused | `http://localhost:port/` and `http://127.0.0.1:port/` both round-tripped |
| **`HttpListener` exposes no TLS control at all**, no `SslProtocols`, no certificate. Version selection is machine-wide Schannel policy | enumerated its members |

That last fact is why http.sys was rejected: a design that promises to offer only TLS 1.3 cannot
delegate that promise to the user's registry.

## 3. Vendoring, measured

Three HTTP implementations, each vendored, built on net48, driven with TLS 1.3 and mutual TLS, and
asked to parse the same request.

| | files | bytes | **changed lines** | stub files | glue we write | verdict |
| --- | --- | --- | --- | --- | --- | --- |
| `dotnet/runtime` managed `HttpListener` | 27 | 152 KB | **116** | 7 | pipeline written | most expensive |
| uHttpSharp | 62 | 128 KB | **0** | 0 | **0** | smallest to own |
| **websocket-sharp** | 76 | 922 KB | **10** | 0 | 40 | measured, **not taken** |

Notes that cost time to learn:

- The managed `HttpListener` is **runtime-internal code**. It wants `SR`, `NetEventSource`,
  `LazyAsyncResult` and four shared helpers, and its cookie handling cannot be ported at all because
  the BCL keeps `CookieParser` and three `Cookie` members internal.
- Its **TLS path is dead code** by upstream's own comment, so injecting our stream is the only
  option there rather than a preference.
- **uHttpSharp already targets `v4.5`**, needs no port, and its `IHttpListener` returns an `IClient`
  whose first member is a `Stream`, which is the seam this design wants.
- **websocket-sharp's `GetClientCertificate()` throws `NotSupportedException`**, which looked fatal
  and is not: `HttpConnection` publishes the authenticated stream, so the peer certificate is one
  cast away. Five lines of code fix it.
- **Size predicted nothing.** The largest candidate needed ten lines and the smallest needed 116,
  because what mattered was whether the code was written to stand alone.

## 4. Spec-first binding

**Both candidates support it**, and the difference is 40 lines.

A Connexion-style router was built twice, about 200 lines each time: the OpenAPI document is the
routing table, handlers bind to `operationId` rather than to paths, a declared operation with no
handler is a startup error, path templates capture parameters, and the body is validated against the
declared schema before a handler runs. Both passed the same five checks over TLS 1.3 with a client
certificate.

- uHttpSharp supplies the pipeline and per-request state, so the glue is nothing.
- websocket-sharp's `HttpServer` is a facade with `OnGet` and `OnPost` events, but
  `WebSocketSharp.Net.HttpListener` exposes `Prefixes`, `SslConfiguration` and `GetContext`, so the
  accept loop and pipeline are ours: 40 lines. **Superseded**: the accept loop, the TLS and the
  request parser are all ours now, and no HTTP dependency is taken.

The tooling exists on .NET Framework, which was not obvious: **`Microsoft.OpenApi` 1.6** and its
readers target netstandard2.0. That was measured on 1.6.22, which NuGet marks deprecated for a
denial of service in its YAML reading. The plugin takes 1.6.31, over `SharpYaml` 2.1.5, which
brings the same three assemblies, and it is that pair which bounds what an alias expands to.
Measured for review 4, with a nest of aliases under an `x-` extension: 1.6.30 over `SharpYaml`
2.1.1 read it with no error, at a cost growing ninefold with each level, and an alias naming
itself ended the process with a stack overflow, where 1.6.31 refuses the first past 5,000 nodes and
names the second a cycle. The plugin reads only the document it embeds, so neither was ever
within a caller's reach.

**Nothing in .NET does this off the shelf.** Swashbuckle and NSwag are code-first or build-time
generators; runtime spec-driven routing has no mainstream .NET equivalent, so it is custom work on
any foundation.

## 5. Things that turned out to be wrong

Recorded because a reader who only sees conclusions will re-make the same mistakes.

| Claimed | Actually |
| --- | --- |
| TLS 1.3 was a caveat to design around | It is a choice. Requiring it excluded only unsupported Windows while SChannel served it, and no longer turns on the Windows build now that Bouncy Castle does, and it is what makes certificate contents safe |
| Certificates should not name databases | With TLS 1.3 required the confidentiality objection falls. The remaining obstacle is that **KeePass has no database UUID**: of `PwDatabase`'s `PwUuid` members, `DataCipherUuid` names a cipher and `RecycleBinUuid`, `EntryTemplatesGroup`, `LastSelectedGroup` and `LastTopVisibleGroup` name groups, so the identifier would have to be the root group's |
| ...and then they should not, after all | The question dissolved rather than being answered. Once each database carries **its own authority**, a certificate is bound to one database by whoever signed it, so naming it again in the claim is a second place to get it wrong. Claims became `kpg://profile/<name>` and the `kpg://any` wildcard went with them, which is what closed the escalation it had introduced |
| websocket-sharp was the right dependency | It was, while it terminated TLS for us. Selecting a host certificate by SNI made that impossible, and a library parsing only a header block does not earn a submodule. `uHttpSharp` fits the new seam natively with zero changes and is ruled out on **license**, LGPL-2.1, not on fit. See `DESIGN.md` §107 |
| Vendored code should be subset hard, deleting what is unwanted | Deleting is a dangerous edit in the most dangerous place, and it makes upstream fixes hard to port. Minimum divergence, refuse from outside |
| The HTTP server would have to be hand-written | Every objection was about packaging, none applies to source |
| websocket-sharp was disqualified | Ten lines |
| **An `EphemeralKeySet` certificate can serve TLS** | It cannot, in either direction. The probe behind that claim imported the same PKCS#12 with a persisted container first and an ephemeral one second, and the second borrowed the key the first had left. Measuring the ephemeral case on its own gives `SEC_E_NO_CREDENTIALS` for a server and a dropped handshake for a client. The probe now runs that case first, alone |
| uHttpSharp supported spec-first binding "decisively" | Both do. It judged websocket-sharp by one facade |
| **The connection ceiling keeps KeePass's thread pool out of a stranger's hands** | Only on a machine with more processors than the ceiling has slots. The pool hands out as many threads at once as there are processors and adds about a thread a second past that, and KeePass's managed Argon2 blocks a save on lanes it queues there, so thirty-one writes held on the pool froze the first save for seventeen to twenty-two seconds, and thirty-one silent sockets held KeePass's own pool work back for about ten. Each connection has a thread of the gate's own now. See `DESIGN.md` §104 |
| **The channel binding needs `TransportContext.GetChannelBinding`** | It needs no transport interface at all. `tls-server-end-point` is defined as a hash of the server's certificate, so each side computes it from bytes it already holds: the server from the certificate it chose, the client from the one it was just sent. `BindingProbe` answered a question that mattered while `SslStream` terminated the TLS, and the question went away with `SslStream`. The offset warning it left behind is now unreachable |

## 6. The document as the routing table

Established while building the spec router. The first two are the reason the design's named
library is not the library that shipped.

| Fact | Evidence |
| --- | --- |
| **`Microsoft.OpenApi` costs three assemblies** on net48: itself, its readers, and `SharpYaml`, which the readers depend on whether or not any YAML is read. The document is YAML because of that: JSON would have shipped a YAML reader unused | referenced it in an empty net48 project and listed the output |
| `Microsoft.OpenApi` reads a document on .NET Framework 4.8 and exposes operations, `operationId`, `x-` extensions, parameters and request body schemas with `Required`, `Properties`, `AdditionalPropertiesAllowed` and the length facets | parsed a document with all of them and printed what came back |
| **The reader reports some problems and throws others.** Malformed JSON and an empty document arrive as an entry in `diagnostic.Errors`, and there `Paths` can be null, or the document itself, as for `openapi: [3]`; a document with no recognizable version throws instead | fed it `not a document`, `{`, `{}`, `[1,2]`, three NUL bytes, an empty document and `openapi: [3]`, on 1.6.31 |
| **`OpenApiUnsupportedSpecVersionException` derives straight from `Exception`**, not from the library's own `OpenApiException`, so there is no one base to catch and both have to be named | walked the base types |
| **The transitive closure has to travel, not the direct references.** A plugin copied with only what it references loads until one of its dependencies has one of its own, and then fails with nothing in the log to show why | the end to end tier: 34 of 35 failed with "the plugin never reported a listening gate" until `SharpYaml` was copied too |

## 7. Providing the KeePass everything is built against

Established while replacing a KeePass copied there by hand with a pinned download.

| Fact | Evidence |
| --- | --- |
| **The obvious SourceForge URL returns a web page, not the file.** `downloads.sourceforge.net/project/keepass/...` answers 200 with 137 KB of HTML to a browser-shaped request, and the plausible size is what makes it dangerous | downloaded it and looked at the first four bytes |
| The canonical `sourceforge.net/projects/keepass/files/.../download` form answers with the archive when the user agent is not a browser: 2,898,806 bytes for 2.61.1, starting `PK` | downloaded it and hashed it |
| **`KeePass.exe` is Authenticode signed**, valid, by `CN="Open Source Developer, Dominik Reichl"`. So an archive can be checked for being KeePass rather than only for being the bytes somebody pinned | `Get-AuthenticodeSignature` on the extracted file and on an independently installed copy |
| The portable archive extracts flat, with `KeePass.exe` at the top, which is the shape `KeePassDevDir` already wanted | extracted it |
| **Scoop's manifest would not have helped.** `extras/keepass` fetches the **installer** from the same SourceForge host, verifies a **SHA-1**, and carries only the current version, so pinning an old one means the versions bucket or manifest history | read the manifest |
| KeePass publishes a version feed at `keepass.info/update/version2x.txt`, on its own domain, signed, and it names the current release as `KeePass:<version>` | fetched it |

## 8. Loading a plugin, and testing one

Established while making the plugin load into KeePass. The first entry costs an evening, because it
fails without a message.

| Fact | Evidence |
| --- | --- |
| **KeePass screens plugin files on their `ProductName` and it must be exactly `KeePass Plugin`.** A DLL that carries anything else is skipped in silence: no error, no message box, no entry in the plugin list, and the assembly is never even opened | disassembled `PluginManager.LoadPlugins`, which calls `FileVersionInfo.GetVersionInfo` and compares against `AppDefs.PluginProductName` before anything else. Confirmed by watching the loaded modules of a running KeePass before and after setting `<Product>` |
| **The entry point is found by name as `<file>.<file>Ext`**, so the namespace has to match the file as well as the class does. `KeePassGate.dll` must expose `KeePassGate.KeePassGateExt` | called `PluginManager.CreatePluginInstance` with several spellings and read the `TypeLoadException`, which names the type it looked for |
| KeePass scans the application directory, then its `Plugins` subdirectory recursively | the same disassembly |
| **`DatabaseSettingsForm` can be constructed outside a running KeePass**, and it builds its five tabs, so a test can drive the real dialog without starting the program | `Activator.CreateInstance` on the type, then read `m_tabMain` |
| `GlobalWindowManager.AddWindow` and `RemoveWindow` are public and static, so a test can raise the real window notifications a plugin subscribes to | enumerated the type, then drove the plugin end to end with them |
| **KeePass hands its command line to an already running instance and exits**, because `Integration.LimitToSingleInstance` defaults to true. A test that starts KeePass while any other copy runs measures nothing | the started process exited at once and owned no window; disabling the setting in a local configuration fixed it |
| **A plugin built against a KeePass release loads in that release and in every later release, and in no earlier.** The DLL names the KeePass it was compiled against by version, and a KeePass redirects every earlier version to itself in its own `KeePass.exe.config`, `2.0.9.0-2.61.127.127` to `2.62.0.0` in 2.62, and nothing newer. Built against 2.61.1 the plugin loads in 2.62, bound to `KeePass, Version=2.62.0.0`; built against 2.62 it fails in 2.61.1 with a `FileNotFoundException` for `KeePass, Version=2.62.0.0` | an application domain based on each KeePass directory with that KeePass's own configuration, loading the plugin with `LoadFrom`, 2026-11-15 |
| **The plugin as built against 2.61.1 loads and serves in KeePass 2.62.** The end to end tier passed, 113 tests, with the plugin and the tests compiled against 2.61.1 in Release and each session's KeePass copied from 2.62, the fixtures writing both releases into the run | `build.ps1 -Task Live -Configuration Release -KeePassDir <2.61.1> -RunInKeePassDir <2.62>`, unelevated, 2026-11-15, before the pin moved to 2.62 |
| **Nothing the plugin reads of KeePass by name changed from 2.61.1 to 2.62.** Every member `KeePassContract` names and every private field the readers and the contract tests reach, 204 in all, is there with the same type or signature, and every method the contract tests read the IL of is the same code once its tokens are written as names. Of the method bodies in `KeePass.exe`, 89 changed, 41 were added and 7 removed | reflection over both `KeePass.exe`, each in a process of its own, and their IL written out and compared |
| **KeePass 2.62 writes the maintenance dialog's copy of the custom data back whichever way the dialog is closed.** `DatabaseOperationsForm.OnBtnClose` is gone and its body, the comparison of counts and the write among it, is `OnFormClosing`. Through 2.61.1 the title bar's close box and Alt+F4 closed the dialog without writing the copy back. Beside it in 2.62: the lists of custom data on the dialogs show a name and a size where they showed a name and a value, a merge compares two entries with their line endings normalized, and the lock timer is kept in `DateTime` fields and read from the configuration at each activity | the IL of both releases, and the release notes of 2.62 |
| A first start asks **"Enable automatic update check?"** in a modal dialog, before any plugin is loaded | the automated run stalled on it; answering it in the configuration with `CheckForUpdateConfigured` removes it |
| **The gate is listening before KeePass has opened the database named on its command line**, because the listener starts inside the plugin's `Initialize` and the file is opened once the plugins are initialized. A connection in between resolves no name and is dropped with no TLS answer, which the client reports as the remote party closing the stream. So a live fixture is ready when the log shows `serving a database with authority`, never when it shows `listening on` | read off the plugin log of a started KeePass, where `listening on` follows `initializing` by 12 ms and the serving line comes later still; a fixture that sent on the first line had its first request dropped on a cold machine, and every assertion after it failed on the entry that was never created |

### Driving KeePass through the desktop

The traps, all of which look like the plugin failing rather than the harness.

| Fact | Evidence |
| --- | --- |
| **Choosing a menu item through UI automation does not return until the dialog it opens is closed**, and while that call is pending every other automation call against the process times out, including the one waiting for the dialog | `InvokePattern.Invoke` on "Database Settings...", then a `FindAll` from another thread, which failed with a COM timeout |
| **Reading the accessibility tree while a menu is open dismisses the menu**, so a keystroke sent afterwards goes to the main window and does nothing | the menu item was found, the keystroke was delivered, and no dialog appeared |
| **`SendKeys` is inert from a test runner.** On .NET Framework it delivers through a journal hook, which needs a message loop the runner does not have | the same keystrokes worked from PowerShell and not from the test host; synthesizing input with `keybd_event` works in both |
| `SetForegroundWindow` is refused to a process that does not already hold the foreground, which a test runner does not. Attaching to the foreground thread's input queue for the duration lifts the refusal | measured by comparing `GetForegroundWindow` before and after |
| Access keys are readable from the accessibility tree, `Alt+f` for the File menu and `d` for Database Settings, so the keyboard route needs no hard-coded English | read `AutomationElement.Current.AccessKey` |
| An accessible name set on a label **replaces** the text a reader gets back, so identifying controls that way hides the very text a test wants to assert | the end to end test read `KpgVersionLabel` where `Version 0.1.0` was expected |
| **A `ListView` in details view is a `DataGrid` to UI automation, not a `List`**, with `Selection`, `Grid` and `Table` patterns, and its rows are `DataItem`s named by their first column. Looked for as a `List` it is not there, and a description of the window's lists reports that it has none | the authority chooser's list was not found in a live run; the same dialog, shown off screen and read by a .NET Framework client as the test host reads it, reported a `DataGrid` |
| **The first walk into a window's controls leaves a thread no AppDomain can unload.** `System.Windows.Automation` loads its client-side providers into the domain that asks, and their `WinEventTracker` starts a queue on a background thread waiting in `MsgWaitForMultipleObjects` with no timeout and no way to stop, so `AppDomain.Unload` gives up on it after fifteen seconds with `CannotUnloadAppDomainException`. NUnit unloads the test assembly's domain at the end of a run, which is the "Exception encountered unloading application domain" every end to end run ended with. Registering an empty set of client-side providers does not stop it. Ending that thread at the end of the run, with one work item through the queue's own way in, does: `ClientSideProviderQueue` | a probe ran one automation call in a child domain against the pinned KeePass and unloaded it, three times each: finding the window by its handle and reading its name unloaded in milliseconds, one `FindAll` over its descendants failed after 15.3 seconds every time, and the same with the queue ended unloaded in 6 to 9 milliseconds, and in 4 to 8 on a second run. Run one at a time, the seven end to end fixtures that read a dialog each ended this way, and the five that only find the main window did not. `spikes/automation-unload` holds the probe, the per fixture runner and the output |
| **A test thread that waits for automation in a loop of `Application.DoEvents` and `Thread.Sleep(1)` makes every question about its own windows wait for a tick of the system clock.** UI automation asks a WinForms window through messages to the thread that owns the window, and that thread answers a message only once its sleep is over, at the next tick, 15.6 ms; a reading that asks about each box and each cell of a table asks thousands of questions. The same thread waiting in `Thread.Join`, as a single threaded apartment does, answers each message the moment it arrives | the search of the pairing dialog's table that scrolls, read on a thread of its own, took 41.4 s while the test thread pumped and slept and 0.90 s while it waited in a join: `ApprovalTableAutomationTests.OnAThreadOfItsOwn` |
| **A scroll's copy and the paints of the windows it moved reach the screen one at a time, and a window painted into a single buffer shows of a copy only what a later paint covers.** A `ScrollableControl` scrolls by `ScrollWindowEx`, which copies what the scroll keeps at once, and each child window paints what the scroll uncovered afterwards, on its own: a picture of the screen in between shows the strip the scroll uncovered still holding the lines it held before. Painting at once after the scroll narrows that moment and does not close it. With `WS_EX_COMPOSITED` the window and every window in it paint into one buffer, which reaches the screen once the paint is over, and a copy never reaches the screen by itself: a paint of the uncovered strip alone left the strip the copy moved showing its old lines, so every scroll paints the whole window | the approval dialog's table in the pinned KeePass, copied off the screen as fast as it copies while it scrolled, each row of pixels compared with the rows at rest: 17 of 737 pictures wrong across six ways of scrolling as the table stood, every one a strip the scroll uncovered holding what it held before, and none of 491 and none of 722 in two runs with the view composited and painted whole at every scroll; in the test host, the screen copied inside each paint of a scroll showed the rows as before the scroll throughout a composited paint and part painted throughout a plain one, and the moved strip of a composited view painted only where uncovered still old 340 ms later |
| **A window painted into a single buffer is sent a paint of its own, with an empty clip, whenever its scroll bar is set or drawn again**: by every layout of its form while a control inside it holds the focus, since WinForms answers a layout by `ScrollControlIntoView` on the ancestors of the focused control, which sets their scroll bars whether they moved or not; and a while after a scroll, where a real pointer rests on the scroll bar's track and the thumb moved under it. A label sized by its words lays its form out at every change of them | the approval dialog's table with a box focused, in the test host: every tick of the countdown, whose words sized it, painted the view with an empty clip, and a tick with no box focused painted nothing; a scroll that left nothing to a later paint with the pointer away from the view's scroll bar, or on its arrow, had the view painted again after it with the pointer resting on the track, at a step of no fixed number, and failed the same way on GitHub's hosted runner |

So the shape that works: discover the keys through the accessibility tree with the menu opened and
closed through it, then drive the menu purely from synthesized keystrokes, then read the result back
through the tree once nothing is modal.

## 9. Storing an authority inside a database

Established while storing the authority in the database. The first two decide where the private
key lives; the rest cost time to find.

| Fact | Evidence |
| --- | --- |
| **A PKCS#12 imported on .NET Framework writes a key file into `%APPDATA%\Microsoft\Crypto\Keys`** for as long as the certificate is loaded, and removes it on dispose. `EphemeralKeySet` keeps it off the disk entirely | counted the files either side of the import, `EphemeralKeyProbe` |
| **An `EphemeralKeySet` certificate signs happily and SChannel will not do TLS with it in either direction.** A server gets `SEC_E_NO_CREDENTIALS`, a client never gets its certificate onto the wire. That is what put `Org.BouncyCastle.Tls` under the transport, which does serve with them, so no key this plugin loads reaches the disk | `EphemeralKeyProbe` case A, which is first and alone for the reason below |
| **That is a correction.** An earlier reading of the same probe concluded that ephemeral keys serve TLS. It had imported the same PKCS#12 with a persisted container moments before, and Windows found that key | reordering the cases changed the answer |
| A `CertificateRequest.Create` under an issuer returns a certificate **with no private key**: it has to be married to the generated key with `CopyWithPrivateKey`. That was the issuer until every certificate went through Bouncy Castle, which marries nothing | `HasPrivateKey` was false until it was |
| An ECDSA P-256 authority is about 384 bytes of DER and 1.3 KB of base64 PKCS#12 as Windows issued it, and about 393 bytes and 1.4 KB as Bouncy Castle issues it, with a serial twice as long, so a string of an entry holds it comfortably | measured on the issued certificates, and again on Bouncy Castle's: 392 to 394 bytes over three hundred, and 1372 to 1384 characters of base64 |
| **`PwGroup.CustomData` has a setter, and it is not public.** KeePass can replace a group's custom data wholesale from inside its own assembly; a plugin can only set and remove keys one at a time | `PropertyInfo.CanWrite` answers true, the compiler refuses, and `GetSetMethod(true).IsPublic` answers false |
| **Every authority this plugin issues carries the same subject**, so telling a stored pair apart by issuer name accepts a host certificate from a foreign authority. The anchor pin is the only check that works | a test written to prove the name comparison correct failed instead |
| **KeePass's own dialogs cannot be shown outside a running KeePass.** `GroupForm.Show` throws inside the message pump, and WinForms answers with its unhandled-exception dialog, which blocks a test run until something kills it | an automated run hung for five minutes on a window titled "Microsoft .NET Framework" |

That last fact bounds what the middle test tier can do. Constructing KeePass's dialogs works and is
worth doing; showing them does not. So the snapshot hazard is measured in two halves: the mechanism
by reflection over the real types, and the behavior by reproducing it with KeePass's own
`CloneDeep` and a real `PwGroup`.

## 10. The gate and the transport

Established while building the gate and the transport.

| Fact | Evidence |
| --- | --- |
| A ClientHello arrives in one TLS record from every client tried, and the record header is enough to know how much to read | the transport reads exactly one record and has never needed a second |
| **A connection that is not TLS costs five bytes.** The record header is enough to refuse it, so a stray browser or a port scanner never reaches the parser | fed the listener a plain HTTP request and watched it drop with no response |
| A TLS server accepts a stream that replays already-read bytes, so peeking at the hello costs nothing at the handshake | the whole transport suite runs through `PrependingStream` |
| **`SslPolicyErrors` is unusable as the verdict**, exactly as `CA.md` §214 states: a correct client sees `RemoteCertificateChainErrors` and `RemoteCertificateNameMismatch` on every connection, because the authority is in no store and the name rotates | every test client accepts and records what it was shown |
| A client certificate loaded from a PKCS#12 needs a persisted key too, or `AuthenticateAsClient` never presents it and the server sees nobody | `EphemeralKeyProbe` case A |
| **A managed TLS stack removes the whole problem.** `Org.BouncyCastle.Tls` serves TLS 1.3 with a key parsed out of the PKCS#12 by itself, sees a client certificate, and writes nothing anywhere | `ManagedTlsProbe`, counting key files either side of a handshake |
| **An OpenSSL client reaches it**, which matters more than the .NET one, since that is what agents will use | Python's `ssl` on OpenSSL 3.0.11 negotiated TLS 1.3 with `TLS_AES_256_GCM_SHA384` and was answered |
| A plugin's dependency belongs **beside the plugin**, not beside KeePass: `Assembly.LoadFrom` probes the loaded assembly's own directory | the live gate test runs a real KeePass whose plugins directory holds the plugin and Bouncy Castle, and it serves |
| **And in a directory of its own under `plugins`**, not in `plugins` itself: KeePass finds a plugin in any directory under it, while a flat install shares each dependency by file name with every other plugin installed flat, and with no binding redirect but KeePass's own, one `Newtonsoft.Json.dll` of another major version breaks whichever plugin was there first | a scratch probe replaying KeePass 2.61.1's plugin loading in a fresh process per layout and preparing all 1613 methods: flat beside a foreign Newtonsoft.Json 10.0.2, 21 failed for want of 13.0.0.0; in `plugins\KeePassGate` with the foreign copy in `plugins` or in a sibling plugin's directory, none |
| KeePass's `MainForm.DocumentManager.GetOpenDatabases()` is reachable from a background thread and is what the gate resolves names against | the live gate test answers a request from a separate process |

## 11. Pairing

Established while building pairing. The first two cost an hour each, and both fail by producing
something plausible rather than by failing.

| Fact | Evidence |
| --- | --- |
| **A control with an `AccessibleName` reports that name to UI automation instead of its text.** A label set up for one kind of test then reads as `KpgApprovalDetailLabel` to the other | the end to end test found the approval dialog, read every text on it, and got the control names back. Set `Name` for the in-process tests, and leave `AccessibleName` off anything whose text is read from the desktop |
| **`Button.PerformClick()` does nothing on a form that was never shown.** `CanSelect` walks the parents, and an unshown form is not visible, so the click is dropped in silence and the test asserts against a dialog nobody pressed | the dialog answered `TimedOut` after being "clicked". The button's action is public on the form now, exactly as the actions of the tab's buttons are, so a test can reach the decision without a window |
| **`MainForm.SaveDatabase(PwDatabase, object)` is public and saves the database it is given.** `UIFileSave` saves whichever document is active, which is not necessarily the one a connection resolved to | enumerated `MainForm`, then disassembled it: it takes the active database only when handed null, and falls through to Save As when the database has no path |
| **KeePass's save reports nothing, and `PwDatabase.Modified` going false is half the signal.** Every write reads it back, and since KeePass clears it from what it did in memory, every write also hashes the file against `PwDatabase.HashOfFileOnDisk` and answers `500 not verified` when the two disagree | measured against a real KDBX4 in the host tier, and asserted there, so a KeePass that stops clearing it fails a test rather than a pairing |
| **A `GroupForm` can be given its group without being shown**, with `InitEx(group, false, null, database)`, which is what sets the field the watcher reads | the group dialog watcher is tested against the real dialog and the real window notifications |
| **A modal dialog shown from inside a marshaled call still pumps messages**, so UI automation can press its buttons while the connection thread that raised it waits on the answer | the end to end test approves and refuses real pairing requests this way |
| `Control.BeginInvoke` plus a wait on the returned handle is a synchronous marshal, and its bound is on the wait for the work to start and nothing after it: work that has started is waited out, or a caller would let go of a lock while its own write was still running. An exception the work throws does not wait for `EndInvoke`, as the row below has it, so the work catches its own and the waiting thread throws it again | every write and the approval dialog are waited for with that bound, through a turn of their own on KeePass's thread since section 21; the case that cannot be arranged with a real user interface is covered by a stand-in that never runs the work |
| **`BeginInvoke` cannot be taken back, so a timeout on it means "not yet" unless something else is added.** The work stays in the queue and runs whenever the user interface next drains it, which for pairing is a record saved after the client was refused, or an approval dialog for a client that was turned away minutes ago | `UiThreadTests` posts work onto a real form that is not pumping, lets the caller give up, and only then pumps. Without the latch that refuses to start work already called off, the count goes up after the caller was told it never ran |
| **In a custom format string a bare `-` and `:` are the current culture's date and time separators**, not literals, so `"yyyy-MM-dd HH:mm:ss"` writes `2026.08.26 11.04.07` on a machine set to a culture that uses dots. It is correct only for as long as every caller remembers `InvariantCulture` | one of four copies of two timestamp formats had them unquoted. `Moments` is now the only place either format is written down, and both quote their separators |
| **An exception thrown by work posted with `BeginInvoke` reaches `Application.ThreadException` whether or not anything calls `EndInvoke`**, whose default handler is a modal dialog. In a test host that pumps messages, that is a hang rather than a failure | a test that asserted `EndInvoke` rethrows never finished; it was deleted, because it was pinning behavior that predates the fix it was written beside. A form on one thread and a throwing `BeginInvoke` from another then showed a registered handler raised on the form's thread before `EndInvoke` was ever called |
| **Windows wakes no wait on a socket for a console's Ctrl+C.** Python notes the interrupt and acts on it once the wait returns, so PyKeePassGate, waiting for the operator's answer in a single wait, took the interrupt only once that answer had arrived, and threw away an identity the gate had just admitted. It waits on the socket half a second at a time for that reason, and a read of TLS that ran out of time is taken up again where it stopped | a child process alone on a console of its own generated Ctrl+C a second into a wait on a stand-in gate that held its answer eight seconds: Python's handler ran as the answer arrived, seven seconds after the event, and with the wait taken half a second at a time, 25 to 46 milliseconds after it. `TestAWaitOnThePeer` in the client's tests interrupts the way Windows does, noting the interrupt and waking nothing, on every platform the client is tested on |
| **A `TextBox` has no caption, so its `AccessibleName` is all a screen reader has to say for it.** The rule above leaves `AccessibleName` off anything the desktop reads, and a box is the case it does not cover: the text set there has to be the phrase a screen reader should say. While the desktop tests found a box by that name, the string had two jobs and only one right value; they find it by its `AutomationId` now, which comes from `Name`, so the accessible name has the one job, `CONVENTIONS.md` | setting it to the lookup name instead announced `KpgInvitationBox` to a screen reader; setting it to the words broke `LivePairingTests` until the driver was pointed at the same constant. Keying the lookup on the name was then what made the two collide, and the driver asks for the identifier instead, as the in-process tests always matched on `Name` |

## 12. Grants in a real tree

Established while building the rules. The rules themselves need no password manager; these are the
three things about KeePass that the rules depended on and could not be reasoned out. **The first
two are facts about KeePass that the rules rest on no more**: a rule is a record of the plugin's
store that names its node, `STORE.md` §617, and nothing of a rule is written into a group's or an
entry's custom data. The third still carries every walk.

| Fact | Evidence |
| --- | --- |
| **A `PwEntry` carries custom data of its own**, so a grant can be written on a single entry rather than only on the group holding it. It is a KDBX4 feature and there would be nowhere to put one in a KDBX3 file | wrote a document on an entry in a real KDBX4, saved, closed, opened the file again and resolved against it |
| **An absent key reads back as null, not as an empty string**, on both a group and an entry, and both are the same `StringDictionaryEx` | asserted in the host tier while a rule was a key of a node's custom data |
| **`ParentGroup` is set by `AddEntry` and `AddGroup` with `takeOwnership` true**, on entries and groups alike, which is the whole of what inheritance walks | resolved a grant written on the root group from an entry three groups down |

Two things this section deliberately does not claim. Nothing here was measured about **where** a rule
is asked, because these were measured before the resolver was wired to the router, and section 14 is
where the two answers are combined. And the `GroupForm` snapshot hazard in section 9 applied to
grants exactly as it applies to everything else in custom data, which is why the editor has a
section of its own, 13, and why a grant is kept in custom data no more.

## 13. Editing a grant on somebody else's dialog

Established while building the grant editor. **The first two rows are facts about KeePass that
still hold, and the plugin does nothing with either any more**: the editor is a buffer that the
dialog's close applies to the plugin's store, `STORE.md` §629, and reaches for no field of the
dialog's copy.

| Fact | Evidence |
| --- | --- |
| **The group and entry dialogs both keep their own copy of a node's custom data**, in `m_sdCustomData`, and write it back over the node when they are accepted. Writing there was what made their OK keep a grant and their Cancel discard it, while a grant was a key of that dictionary. Now the dialog's result, read as the dialog closes, decides instead: OK keeps a rule and Cancel discards it | the host tier wrote through a real `GroupForm` and found the live group untouched, and the end to end tier pressed OK and found the rule in the `.kdbx` afterwards; `SnapshotHazardTests` still measures the copy, and `GrantEditorInRealDialogsTests` that OK writes the rule into the store with the node unchanged and Cancel writes nothing |
| **That copy does not exist while the tab is being built.** KeePass makes it as the dialog loads and announces the window during the same load, so a plugin that captured the field at attach time would capture null and write nowhere | asserted directly while the adapter used the field: after `InitEx` and before the dialog loads, the field is null. The adapter resolved it on every access and read from the node itself, and uses it no more |
| `PwEntryForm.InitEx` **refuses a null image list**, which a test constructing one has to supply | `ArgumentNullException` on `ilIcons`, from the first attempt |
| A `DataGridView` cell reaches UI automation as an `Edit` whose name is its column header plus its row, and **a read only one exposes no pattern that operates it**: the value pattern refuses, and there is no invoke, because opening a picker is a decision the panel makes about a click rather than a property of the cell | the end to end test asked, was told the value is read only, and now synthesizes a real pointer and real keystrokes instead |
| The main menu path to a group's own dialog is **Group, Edit Group**, and both report access keys | dumped the real menu tree through UI automation rather than guessing at it |
| **A `DataGridView` takes Enter on every row, and Escape on its empty line, as its own input**, so on a dialog with an accept and a cancel button Enter never pressed OK while the keyboard stood on the table, and Escape left the dialog open once the empty line was pressed. The table hands both keys to the dialog where no picker is open | `GrantPickerTests`, on a shown form, in `Escape_after_a_press_on_the_table_presses_the_dialog_s_Cancel` and `Enter_after_a_press_on_the_table_presses_the_dialog_s_OK`, each with a key posted through a real message loop |
| **KeePass hands an earlier version of an entry over with no parent group.** A revision read from the file is put into its entry's history and given no parent, so a tab read through the revision showed no rule from a group above, no limit and no rule of a name gone. The tab is read through the entry of the revision's identifier | `GrantEditorInRealDialogsTests.An_earlier_version_read_from_the_file_shows_every_row_the_entry_shows_as_the_rules_stand_now`, over a database saved and opened again, on KeePass 2.62 |
| **UI automation's proxy for a Windows button reads its help off the tooltip's window, cut after 127 characters**, with the tooltip's line breaks in it, whatever the control's accessible object answers. A check box is such a button; a cell of a `DataGridView` is not, and its help arrives whole | the dump of the grant editor's box in a real KeePass 2.62, beside `GrantPickerTests.The_box_s_accessible_object_answers_the_whole_of_its_tooltip_as_its_help`, which asks the accessible object |

## 14. Combining the two answers

Established while combining the admission record with the rules, and the first entry changed the
design rather than confirming it.

| Fact | Evidence |
| --- | --- |
| **The intersection is not a stage of its own.** Handing the resolver the profiles the admission record carries makes `record INTERSECT acl` structural: there is nowhere the two are compared, and so nowhere they can be compared wrongly | tried to write the comparison and found there was nothing to write. The tests that remain assert the two failure directions instead: a rule about a profile no record carries, and a record naming profiles no rule mentions |
| **The plugin's own JSON reader refuses a boolean**, so an audit line holding `"permitted":true` could not be read back by the thing that wrote it | asserted it, and changed the format: the decision is a word, `"decision":"permitted"`, which the design named that way anyway. The format later took a bare `null` for a member that does not apply and an array for the profiles a refusal names as removed, and the reader refuses the null, deliberately: nothing in the plugin parses a line back, `AuditEntry` has why |
| A refusal and a node that is not there have to answer the same thing, or a client that may reach nothing can map the database one identifier at a time | `list` exists so that a rule can withhold whether a node is there; the router therefore answers 404 to both, and the audit records which it was |

## 15. Reading and writing JSON

Measured on the `spikes/json-reading` branch, taken from `master` and never merged, where every
count can be reproduced by building. The mainline keeps only the decision and the two things about
Json.NET that anybody reading `JsonBody` has to know.

| Fact | Evidence |
| --- | --- |
| **One assembly against nine decides the reader.** `Newtonsoft.Json` arrives alone; `System.Text.Json` brings eight more on this framework, one of them `System.Runtime.CompilerServices.Unsafe`, which wants a binding redirect a plugin cannot supply because the only `app.config` in play is KeePass's | built a throwaway `net48` library against each and counted the output directory |
| **No schema library is taken**, at fourteen assemblies, twenty, or a license an MIT plugin cannot hold. Instead, a body is checked by a checker for the subset this wire carries, which refuses at startup any schema it does not implement, so a subset cannot become a gap | the same counts, and `LICENSE.md` read out of the package |
| **Json.NET accepts a trailing comma, a comment, a string or a name in single quotes, a name in no quotes, `\'` inside a string, whitespace beyond JSON's four between the tokens, such as U+00A0, U+2028 or U+3000, and a raw control character in a string.** None carries a member and none changes what the object holds, so all but the last are accepted rather than fought: refusing them is exactly what owning a grammar would have cost. The control character is refused, by `JsonBody` rather than by the grammar, whether it arrives raw or escaped, unless it is a tab, a line feed or a carriage return, because a `.kdbx` drops the rest, section 18 | ran the body fixture against it. The control character matters in the other direction too, because an entry's notes hold paragraphs, so a line break has to survive and what keeps a line break out of a log is escaping on the way out |
| **Json.NET reports a NUL after the object as the end of its input**, so the check that refuses anything after the closing brace, which asks the reader for one more token, passed a body ending in one, though text after the NUL was refused. So a body holding a NUL is refused before the parser sees it | read the object and one more token from the built plugin, with a NUL alone, a NUL and text, and a NUL and a second object after it |
| **Json.NET turns any date shaped string into a `DateTime` unless told not to**, so a value would come back reformatted rather than as it was sent | `DateParseHandling.None`, pinned by a test, because this is the sort of default discovered by a client reporting a timestamp it never sent |

## 16. Serving the API

Established while building the routes, and the first two changed the design rather than confirming
it.

| Fact | Evidence |
| --- | --- |
| **A path has to be split before it is decoded**, as RFC 3986 section 2.2 states, and the code did it the other way round. Decoding first turns `%2F` into a separator, so an attachment named `a/b` arrives as one segment too many and matches no route: not refused, not mis-served, impossible to address at all | tried to write the attachment routes and found the name unreachable. Splitting first also stops `+` meaning a space in a path, where that rule never belonged, and lets `notes..txt` be a name rather than a traversal |
| **`JsonBody`'s 16 KB string ceiling would have made attachment writes a fiction**, capping an upload near 12 KB | counted: base64 of a megabyte body against a reader that refused a string over 16 KB. It is now the same megabyte the transport allows a body, and each route's declared `maxLength` is what actually limits a string |
| **A `PwEntry` KeePass makes has the five standard strings and one `new PwEntry` has none**, so an entry created through the gate looked wrong in the user interface and made an update of `Password` a create | two host tests failed on a created entry having no `Password` at all |
| The response side was already wider than the request side before any of this: the status route answers `"ok":true`, and `JsonBody` refuses booleans | asserting an entry read back through the request reader failed, correctly, because a read carries a nested `fields` object |

**The size on the wire of the plugin's answers of a bounded shape, head included**, was measured on
2026-11-15: a probe in `HttpResponse.Write`, which is not kept, recorded every whole answer the
plugin wrote across its unit and host tests. The largest refusal was 270 bytes, a `503 busy` with
`heldUntil`. A pairing's or a renewal's answer was 2399 bytes, and grows with the profiles approved.
A write's answer was at most 892 bytes, and in the tests' databases the identity was 467 bytes and
the status 237. PyKeePassGate's smallest limit on a read's answer, 1 kilobyte of 1024 bytes, rests
on the first figure, which `HttpResponseTests` holds the largest refusal of each kind to, and its
reading a pairing and a renewal under a limit of their own on the second.

## 17. Reconstruction

The proofs left the mainline once they had answered their questions, and are kept on branches of
their own: the transport, vendoring and spec-first proofs on `spikes/http-lib-measurements`, and
the TLS and X.509 probes on `spikes/tls-and-certificates`. To rebuild any of them without either:

1. **Transport.** `TcpListener` on loopback, `SslStream`, `AuthenticateAsServer(cert, true,
   SslProtocols.Tls13, false)`. Issue a CA, a server certificate and a client certificate with
   `CertificateRequest`, round-tripping each through PKCS#12 so the private key has a usable handle,
   and give the CA a longer validity than what it signs.
2. **Vendoring.** Fetch at a pinned commit, rename the namespace only where it collides, and record
   every patch. Measure divergence by diffing against the pinned upstream and discounting the
   namespace lines.
3. **Spec-first.** `Microsoft.OpenApi` to read the document, a path-template matcher over the
   segments, a checker over the subset the wire carries for the body, and a dictionary from
   `operationId` to handler with a startup assertion that the two agree.
4. **Client.** Use a conforming HTTP client. A hand-written request string was accepted by two of the
   three parsers and rejected by the third, which cost an hour of misattribution.

`TlsProbe.cs` on `spikes/tls-and-certificates` is kept because it answers the TLS question in
isolation and is the cheapest way to re-check it on a new machine.

## 18. KeePass's handling of a change, measured

**A `.kdbx` silently drops 2,079 of the 65,536 code points in the basic multilingual plane.** KeePass
writes every unprotected string through `StrUtil.SafeXmlString`, which removes what XML 1.0 cannot
represent and reports nothing: the 29 control characters other than tab, carriage return and line
feed, the 2,048 surrogates when they arrive without a pair, and `U+FFFE` and `U+FFFF`. A surrogate
pair survives, including the pairs whose halves look like those last two, so `U+1FFFE` is stored as
it was sent. Measured by calling that method on KeePass 2.61.1 once per code point and comparing
what came back, which is also what `JsonBody.IsUsable` is now written against: the two agree on
every one of the 65,536 inside a string. Alone, four differ, since `IsUsable` also refuses a string
that is whitespace alone, which `SafeXmlString` keeps, so a lone tab, line feed, carriage return or
space is refused for the reader's reason rather than KeePass's. `JsonBodyAgainstKeePassTests`
holds the two to both halves of that against the pinned KeePass.

**A lone surrogate reaches a body reader only as `U+FFFD`.** Json.NET substitutes the replacement
character for an escaped half while it is reading, so `{"a":"one\uD800two"}` comes out of
`JObject.Load` carrying `U+FFFD` and nothing downstream can tell it from a caller that sent one. A
surrogate written raw in the text is passed through untouched, which is why the refusal is still
worth having: `JsonBody` also reads documents out of a `.kdbx` this plugin did not write. Measured
against the Json.NET this builds against, by printing the code points that came back.

**`PwEntry.CreateBackup(PwDatabase)` applies the operator's limits itself.** It clones the entry,
clears the clone's own history, adds it, and then calls `MaintainBackups`, which enforces
`HistoryMaxItems` and `HistoryMaxSize`. So a plugin that takes a backup does not also have to decide
how many to keep, and must not: the operator answered that in Database Settings, for KeePass's own
edits and for anything else that writes. Read off KeePass 2.61.1 rather than from documentation.

**`HistoryMaxItems` keeps every item at any value below 0, and none at 0.** Over twelve backups,
`CreateBackup` kept 10, 3 and 1 item at those limits, none at 0, and all twelve at -1, -2 and
`int.MinValue`. Database Settings writes -1 for a limit switched off on its Advanced tab, and its
number goes down to 0, so a database that keeps no history is a database the operator set to 0.
Measured on KeePass 2.62 by `OpenDatabaseTests`, through the dialog's own OK; it is what the Store
page warns of, `STORE.md` §636.

**Database Settings' OK trims every entry's history at once.** `OnBtnOK` sets `HistoryMaxItems`
and `HistoryMaxSize` from the Advanced tab and then calls `PwDatabase.MaintainBackups`, so a limit
lowered there cuts the history of every entry of the database at that press, with no entry
edited: a record of the plugin's store counting by an item of its history loses it then, `STORE.md`
§622. Read off KeePass 2.62's IL and held by `KeePassContractTests`, which presses that OK over an
entry of six items with the limit at 2.

**`NumericUpDown.Value` commits an edit left half typed.** While the box's text was changed by
typing and not yet taken, its `UserEdit` is set, and asking `Value` parses the text, sets the value,
raises `ValueChanged`, writes the box's own form of the number back over the text and clears the
flag; a text that does not parse is replaced by the last value. `Text` reads what is typed and
changes nothing. Measured on .NET Framework 4.8 by a probe that is not kept, and held for KeePass's
own dialog by `DatabaseSettingsDialogTests`, which types a limit and finds the edit still pending
after the Store page has read it. The page reads the Advanced tab's number boxes by `Text` for that
reason, `STORE.md` §636.

**`HistoryMaxSize` takes items out by their total size, and a large store entry loses its written
version to it first.** KeePass removes the oldest item while the history's items together exceed
the limit, 6,291,456 bytes by default, so a version lasts about as many edits as the limit holds
copies of the entry. A summary entry of the plugin's store of 4,002 items, 994,714 bytes by
`PwEntry.GetSize`, lost the version the plugin wrote at the 7th edit under the default, and of
9,002 items at the 3rd, where the item limit of 10 alone keeps it to the 11th. Measured on KeePass
2.62 by a probe that is not kept; the sizes and the other limits run are in `STORE.md` §622.

**`PwEntry.GetSize` counts the entry's history, each item as its own `GetSize` and 8 bytes
more.** `MaintainBackups` adds up `GetSize` over the items, and `CreateBackup` adds a deep clone
with its history cleared, so what a version of an entry weighs against `HistoryMaxSize` is
`GetSize` of the entry less that, item by item, which the Store page asks of every entry of the
store. The 8 bytes were found by a probe over entries of one to four items, against a deep clone
with no history, after the plain difference came out 8 bytes too heavy for each item; `GetSize`
reads `m_lHistory` and calls itself in KeePass 2.62's IL, and `StoreSourcePlacesTests` holds the
measure to the item a backup adds. `HistoryMaxSize` keeps any size below 0 and no item at 0, as
the item limit does, `OpenDatabaseTests`.

**Of the windows the plugin watches, only the entry dialog puts an entry back.** Its own code sets
an entry's strings, history and attachments, which it does at its OK from the copy it took as it
opened, so content the plugin protected again while it stood goes unprotected again; reproduced with
KeePass's own types. Database Maintenance, which the plugin reads beside them and does not watch,
removes history items from entries and clears the database's deletion records, each at the press of
a button, and puts no copy of an entry back over a write: pressed where a record counts by its
history, the removal is the loss `STORE.md` §622 describes, which no refusal of a write would
prevent. The TAN wizard makes entries of its own and
touches no other, and the group dialog, the settings dialog, the attachment editor and the progress
window call nothing that puts an entry back or removes from it. Read off KeePass 2.62's IL by
`StoreWritesUnderDialogsTests`, over each window's own code and every type nested in it, each call
named by the type that declares it: the history removal sits in an anonymous method, which the
compiler puts in a class of its own, so a scan of the window's own methods does not see it. That is
why a write into the plugin's store asks about each entry it touches and nothing more, `STORE.md`
§626.

**A Database Maintenance press is handled inside KeePass's own save, and the window marks nothing
until it has closed.** `MainForm.SaveDatabase` calls `UIBlockInteraction` as it blocks KeePass's
interaction, and that call pumps, where the call that unblocks it does not; the key is
derived on a thread of its own while the status bar logger's `ContinueWork` is called on KeePass's
thread every 25 ms, pumping at most every 50 ms through `UIUtil.DoEventsByTime`, and its
`SetProgress` pumps again after every entry written. So a press of a button of a modal window left
open, handled by that pump, runs part way through the save. None of `DatabaseOperationsForm`'s own
handlers, nor anything nested in it, pumps, saves or sets `PwDatabase.Modified`: the window keeps a
flag of its own, and `MainForm.OnToolsDbMaintenance` marks the database from `HasModifiedDatabase`
only once `ShowDialog` has returned. A press of its Close inside the save only sets the window's
answer, and the window closes once the save has returned, its copy of the custom data put back after
the file was written. Read off KeePass 2.62's IL by `MaintenancePressInsideASaveTests`, and seen
in a real KeePass with a key derivation of three seconds: a press about 0.85 s after the save's
temporary file appeared left a file missing the history items and the deletion records it
removed, handled before the tree was written.

**`DatabaseSettingsForm.OnBtnOK` can be driven outside a running KeePass.** It touches only its own
controls and the `PwDatabase`, and calls nothing that puts a window on the desktop, so the host tier
can press it on a form that was never shown and watch what it writes back. That is how the recycle
bin snapshot was measured rather than modeled.

## 19. The gate, and where it can run

**A warning is not a failure, and under `Stop` it becomes one.** A native command writing to stderr
raises a terminating error as soon as anything upstream merges the streams, which is what capturing
a build's output does. `npm ci` warns about any configuration key it does not recognize, and
installing the prose tools is the first thing a fresh clone does, so the gate ended on a warning and
named nothing while the command it ran had succeeded. Every step therefore runs under `Continue` and
is judged by its exit code alone. `BuildStepProbe.ps1` on `spikes/build-environment` reproduces it.

**A PowerShell 7 on the machine can leave Windows PowerShell unable to find its own cmdlets.**
`pwsh` leads `PSModulePath` with its own module directories, a Windows PowerShell started from it
inherits them, and `Microsoft.PowerShell.Utility` then resolves to a copy marked for a runtime this
is not. It refuses to load and takes `Get-FileHash` with it, so the name is not a command at all
rather than a command that errors, which is what makes it look like a broken script rather than a
borrowed path. Same probe.

**A hosted `windows-latest` runner has a real interactive desktop**, and this reverses what was
asserted before it was measured. The claim was that no hosted runner could drive a GUI and that the
end to end tier would need a self-hosted one. It is wrong: the runner reports `WinSta0` and
`Default`, a window from another process is visible, the foreground can be taken, synthesized
keystrokes and clicks arrive, and UI Automation describes another process. The whole end to end tier
passed there, **47 tests, none skipped**, the same count as locally on the day it was read, and the
pinned KeePass is fetched, hash checked and signature checked on the way. That count is a reading of
the runner rather than a standing claim about the tier: the suite grows, so its result there at any
later commit is in that commit's run and not here. The screen is 1024x768 with one monitor, which is
enough for the places the tier moves a real pointer. `spikes/hosted-runner-desktop` holds the probe
and the numbers.

**Containers were never the alternative.** Linux is the wrong operating system for UI Automation,
`keybd_event` and WinForms on .NET Framework; Windows containers have no interactive desktop; and
GitHub does not support container jobs on Windows runners at all.

**Required status checks were available and not configured** when this was measured, so the
workflow reported and blocked nothing, which was a property of the repository's settings rather
than of the gate. It is configured now: a ruleset on `master` requires `gate passed` before a
merge, and another requires it of a release tag, as `TESTING.md` has
under "The build and the checks on GitHub".

## 20. Possible sources for the version of a node

**KeePass keeps no version of a group or an entry, and its modification time is not one.** The
obvious tag for `If-Match` was the modification time, perhaps beside the time a node last moved,
and all of what follows was measured against KeePass 2.61.1 before choosing:

| Measurement | Result |
| --- | --- |
| `DateTime.UtcNow`, which `Touch` stamps, sampled in a loop | steps of 0.5 to 1.5 milliseconds on the development machine, so two changes inside one step share a time; Windows can step as coarsely as 15.6 |
| a thousand `Touch` calls with a change between each pair | every pair carried the same time |
| a KDBX 4 save read back | the time keeps whole seconds and loses the rest, so every time changes across a reload with nothing changed |
| a synchronize where the other copy's strings changed at the very same time | its strings are taken and the time stays where it was |
| a synchronize where the other copy's change carries an older time | nothing is taken, and the time stays |
| a move, by `Remove` and `AddEntry` as the main window makes one, and one arriving by merge | `LocationChanged` moves and the modification time does not |
| every method of `KeePass.exe` and `KeePassLib` that changes a string, an attachment, an expiry, a name, notes or a parent, read off the IL | every edit KeePass makes from its own windows ends in `Touch` or a set of the time, apart from importers, which make new nodes, and the entry dialog's working copy, which `SaveEntry` stamps; what a plugin does is nobody's promise |

So a tag made of times misses a change in four ways: two inside one step, a merge at an equal
time, a move unless `LocationChanged` is in it, and a plugin that never calls `Touch`. The tag is
a digest of the content instead, and `NodeTagsTests` drives each of those cases, the merge among
them, against real KeePass objects. The two times a route serves are in it too, to the second as
they are served, which the reload above keeps, so a time changed with nothing else is still a
change and a reload is still not one.

**A plain digest of an entry is a way to guess its password**, which is why the tag is an HMAC.
A client with `read` and without `protected` sees every string but the protected ones, so over a
plain hash it could try candidates offline until one reproduced the tag. The key is derived from
the host certificate's stored PKCS#12, which no client holds, so a tag is the same across a
restart; it was drawn at load first, which made every tag change whenever KeePass started.

**A keyed digest is still a way to guess, if it is handed to a client that cannot read what it
covers.** Measured in the review of the change that added it: a client whose rule held `update` and
`protected` and not `read` wrote an empty update to learn the tag, then wrote each candidate PIN
into the password and compared the tag that came back with the first, and had a three digit one in
614 writes and 7.8 seconds; a rule holding `read` beside another profile's `update` and
`protected` recovered an eleven character password of a known shape in four. A key stops a tag
being computed and not being compared, so a tag went only to a rule that may read everything it
covers, `API.md` §410.

**A tag over what its caller may read gives the guess nothing to compare, and gives every reader a
tag.** That rule closed the attack by handing most rules no tag: an entry KeePass makes holds a
protected `Password` from the start, so a rule without `protected` was never handed a tag for it.
The operator ruled on 2026-11-10 to reverse it. The tag is taken of the entry as its caller's
rules open it, with a value the caller may not read entering as a fixed mark beside its name, and
it is handed to every caller holding `read`. Both shapes of the measured attack were run again
through the real router and vault, in `TagOfTheCallersViewTests`: the rule holding `update` and
`protected` without `read` is handed no tag at all, and the rule holding `read` beside another
profile's `update` and `protected` is handed the tag a rule holding `read` alone has, which
stays where it was while the password under it is changed with nothing touched. A guess it
writes is written like any change, a save and a revision for a right guess and a wrong guess
alike, so its tag moves with `modified` the same for both and with nothing of the value. The changes
that move a narrow tag were measured case by case in `NodeTagsTests`, on the same entry changed with
nothing touched: a withheld value changed moves only the tag of a view reading protected values, an
attachment's bytes changed at the same size only the tag of a view reading attachments, and an
attachment added or renamed also the tag of a view that lists them. Nothing about how far a rule
reaches is in a tag, so an entry holding no attachment has the same tag whether or not its caller's
rule reaches attachments, and a rule widened over an entry where nothing new comes into sight moves
no tag: `TagOfTheCallersViewTests` widens `read` to `read` with `attachments` over such an entry and
writes under the tag from before. A caller writing a value blind is left with the entry's
`modified`, which is in every view: its tag moves when a change moves the served second, so it
misses what the table above has a time missing, and nothing else.

**An update that writes nothing was a way to guess as well, with no tag in it.** A client whose
rule held `update` and not `read` sent a value and was told whether the node already held it: a
match took no revision, moved no time and saved nothing, and anything else did all three, so the
`modified` a listing serves, or the time the answer took, gave the match away. One guess for each
value an operator set, since a wrong guess replaces what was there. Reproduced through the real
router and vault for an open field, a protected one, an entry, an attachment and a group, eleven
cases in `SkippedOnlyForAReaderTests`, each reaching no save where it now reaches one. An update
is skipped only for a caller that may read every value it names.

**A write refused for an entry's size was a way to measure a value, with no guess in it.** An
entry's strings were held to 524288 characters in both directions, and a write that would take
them past it was refused `413` with what they would come to, protected values included. A client
whose rule held `update` and not `read`, or `read` without `protected`, padded the entry with
strings of its own to just under the ceiling and sent a last write: the refusal named the whole
count, and the count less the client's own padding is the length of what it was withheld. With
the count left out, the padding at which the refusals begin tells the same, in a search of about
twenty writes. Reproduced through the real router and vault in `NoSizeToldToAWriterTests`: two
entries alike but for a password ten characters longer in the second, the same padding in both,
and the same write answered `200` for the first and `413` with `524293 characters` for the
second, for a field updated, an entry updated and a field added. The same count went to a single
field read: a protected string past the ceiling was `413` with its length to a client that may
not read it. The operator ruled on 2026-11-10 that no write is refused for an entry's size and
that a read is measured over what its caller is handed: the view a read was
measured by held no length for a value it withholds, both writes are now made and answered
alike, and the withheld field is the `null` every withheld value is. No read of an entry or of
a field is held to a size since 2026-11-14, `API.md` §412, and a view holds no length of any
string's value. A read of an attachment is held to no size since the same day.

**An answer built whole is alive several times over while it is written, and an answer written
as it is sent is alive a value at a time.** Built whole, an answer made of an entry's values is
every value read, the document they are written into, the text taken of that document and the
bytes the text encodes to, all alive when the first byte goes out. Written as it is sent,
`HttpResponse.Write` with content, each value is read where it is written and goes out in
chunks. Measured on the development machine in a Release build, over KeePass's own strings, each
form writing its whole answer, head and all, into a stream that keeps a digest of it and
nothing else:

| Strings | Answer | Built whole | Written as it is sent |
| --- | --- | --- | --- |
| 8 protected, of 65536 characters | 0.6 MB | 3.6 to 3.9 ms, 4.5 MB allocated, 4.0 MB alive at once | 2.6 to 3.1 ms, 1.5 MB allocated |
| 200 protected, of 65536 | 14.8 MB | 92 to 96 ms, 112 MB, 99 MB alive | 69 to 74 ms, 38 MB |
| 200 held in the open, of 65536 | 14.8 MB | 74 to 79 ms, 74 MB, 74 MB alive | 53 to 54 ms, nothing |
| 50 protected, of a million | 56.6 MB | 340 to 354 ms, 427 MB, 379 MB alive | 254 to 265 ms, 143 MB |
| 50 held in the open, of a million | 56.6 MB | 277 to 297 ms, 284 MB, 284 MB alive | 200 to 208 ms, nothing |

Alive at once as it is sent, collected and counted after each value, came to under a tenth of a
megabyte in every row: the chunk being gathered and the writers' own buffers. Beside that stood the
value being written, two bytes a character, and for a protected value the bytes it was decrypted to
while they were decoded, and nothing that grows with how many values an entry holds. That is the
form measured here, in which a value was read whole: a value held in the open was the string KeePass
already keeps, so writing it allocated nothing, and a protected value was decrypted and decoded to
be written, which is the 1.5, 38 and 143 MB, each of it short-lived. A value is read and written a
piece at a time since, and the same rows are measured in that form below. Written as it is sent an
answer also takes a quarter to a third less time, since nothing is copied into a document, out of it
again and into bytes.

**Counting the length first, to keep `Content-Length`, was measured and refused.** The same
answer written twice over, into a stream that only counts and then into the connection, keeps
as little alive and took a quarter to a half longer than the answer built whole, since every
protected value is decrypted and escaped twice. Measured in an earlier run of its own, against
the answer built whole in that run: 5.3 ms against 3.5 for the first row of the table, 127 to
132 against 89 to 96 for the second, 93 to 96 against 65 to 73 for the third, 473 to 508
against 340 to 430 for the fourth and 351 to 359 against 275 to 300 for the fifth. `DESIGN.md`
§143 has what was chosen.

**A listing handed over whole is alive five times over beside what it is written from, and
written as it is sent it adds nothing.** Measured the same way, over invented entries of the
six members a listing of entries writes for each. Ten thousand entries are an answer of 2.2 MB:
handed over whole, 9 to 11 ms with 11 MB alive at once beyond the entries it is written from,
and as it is sent, 5.6 to 6.3 ms with 0.03 MB. A hundred thousand are 21.8 MB: 124 to 127 ms
with 109 MB alive, against 58 to 59 ms with 0.03 MB. So the listings of groups and of entries
are written as they are sent too, and what a listing keeps alive is the descriptions taken
inside its hold.

**KeePass hands an attachment out whole or not at all, and keeps it where a piece of it can be
read.** Read off KeePass 2.61.1 and driven on the development machine. `ProtectedBinary` is sealed,
and `ReadData` and `ReadXorredData`, each a copy of everything, are its only ways out. An attachment
held in the open keeps its content as it is in the private buffer `m_pbData`, padded to sixteen
bytes, and never changes it. A protected attachment is kept there encrypted in place by Windows'
protection of process memory, `ProtectedMemory`, and `ReadData` decrypts the whole buffer where it
stands, under the lock `m_objSync`, copies it and encrypts it again, after which the buffer holds
the same bytes as before. A copy of a piece of that buffer, decrypted on its own with the same call,
is right in every block but its first, and right throughout when the sixteen bytes ahead of the
piece are decrypted with it: tried for pieces of 1, 4 and 4096 blocks at the start, the middle and
the end of a megabyte. Windows documents nothing of that, so the plugin checks it again as it loads,
on a buffer of its own, and logs a warning where it fails,
`StoredBinaries.NoProtectedInPlaceReason`, after which every protected attachment is read through
`ReadData`. `ReadData` encrypts through whatever cipher stands when it runs, so an attachment read
by KeePass while another plugin's cipher is set, `ProtectedBinary.ExtCrypt`, is kept through that
cipher from then on, and through Windows' again once KeePass has read it with the cipher gone.
KeePass's entry dialog and its importers make an attachment held in the open, a constant in their
IL; a file that is loaded keeps each attachment as it was marked; pykeepass marks an attachment
protected unless told otherwise, and KeePass holds it so.

**The cost of reading an attachment, built whole and read in place.** In a Release build, each form
writing its whole answer into a stream that keeps a digest of it and nothing else:

| Attachment | Built whole | In place, held in the open | In place, protected |
| --- | --- | --- | --- |
| 0.5 MiB | about 3 ms, 3.9 MB alive at once | 0.8 to 1.3 ms | 1.0 to 1.2 ms |
| 8 MiB | 31 to 51 ms, 61 MB alive | 11.4 to 11.5 ms | 14 to 19 ms |
| 64 MiB | 230 to 301 ms, 491 MB alive | 89 to 91 ms | 109 to 116 ms |

Read in place, what is alive at once came to a tenth of a megabyte at every size. An attachment
held in the open allocates nothing that grows with it; a protected attachment a copy of each
piece in turn, its own size in all, each overwritten and let go. A digest taken in place: 27 ms
for 64 MiB held in the open with nothing allocated, and 47 to 48 ms protected. A copy from
`ReadData` written as it is sent, the form a read takes where an attachment cannot be read in
place, kept the attachment alive once for each read and took 122 to 171 ms for 64 MiB.

**A string's value in KeePass's memory, and the cost of reading it in pieces.** Read off KeePass
2.61.1 and asked of the objects: a `ProtectedString` keeps its value in one of two private fields.
`m_strPlainText` holds the string for a value that is not protected, whether made from a string or
from bytes, for a protected value made from a string, and for any value once `ReadString` has read
it, which hands out that same string every time after. `m_pbUtf8` holds a protected value made from
bytes, as UTF-8 in a protected `ProtectedBinary` kept as an attachment is, until `ReadString` lets
it go, which it does after it has set the string; `ReadUtf8` and `Length` leave it. Bytes decoded a
piece at a time by a single decoder are the string the bytes decode to whole: 209392 runs over
hand-made and random bytes, most of them not UTF-8, cut every 1 to 64 bytes, of which none differed,
in the text or in whether a decoder that refuses bad bytes refuses them, by a probe run for this
change and kept nowhere; `StoredStringsTests` and `NodeTagsTests` hold the same at the steps the
reader cuts at. Text escaped a piece at a time by `JsonConvert.ToString` and joined between a single
pair of quotes is the text Json.NET's writer writes of the whole, for every character from U+0000 to
U+FFFF in pieces of 1 to 16384 characters, which `JsonWriterTests` holds. Json.NET's own writer
hands a string with nothing to escape to the writer under it whole, and copies each run between two
characters it escapes into a buffer as long as the run: four million characters with nothing to
escape allocated nothing, the same with a line break at their end 8.4 MB, and with a quote in their
middle 4.2 MB, measured on Json.NET 13.0.4, which the plugin ships. So a piece of any length is
escaped in steps of 20480 characters. In a Release build, each answer written into a stream that
keeps nothing, with no TLS under it, the second and third pass of each, for a single value of lines
of about eighty characters:

| Value | Protected, read whole, as before | Protected, in pieces | In the open, by Json.NET, as before | In the open, in steps |
| --- | --- | --- | --- | --- |
| 64 KiB | 0.4 to 0.5 ms | 0.5 to 0.6 ms | 0.3 to 0.4 ms | 0.3 to 0.4 ms |
| 1 MiB | 5.2 ms, 2.0 MB alive | 5.5 to 5.6 ms, 0.2 MB alive | 3.1 to 3.3 ms | 3.9 to 6.4 ms, 0.1 MB alive |
| 16 MiB | 82 to 83 ms, 32 MB alive | 79 to 88 ms, 0.2 MB alive | 48 ms | 55 ms, 0.1 MB alive |
| 64 MiB | 339 to 347 ms, 128 MB alive | 306 to 307 ms, 0.2 MB alive | 192 to 203 ms | 215 to 216 ms, 0.1 MB alive |

The times are taken with no collection forced, and what is alive at once in a run of its own
with a collection forced at every sixty-fourth write. Read whole, what is alive while the
answer is written is the decoded string, and the copy of the bytes was alive beside it while
it was decoded. Written a piece at a time, seven to eight times the value is allocated over
its length, in strings of about 40 KB and under, each let go as the next is made; Json.NET's own
writer allocated nothing for a value of short lines. A digest of a protected value from a copy
of its bytes took 26 to 28 ms for 16 MiB and 96 to 98 ms for 64 MiB, with the copy alive; taken
a piece at a time it takes 29 ms and 111 to 112 ms, and keeps nothing alive that grows with
the value.

The entries measured above, read in this form, each value a piece at a time:

| Strings | Written as it is sent, a piece at a time |
| --- | --- |
| 8 protected, of 65536 characters | 2.7 ms, 4.5 MB allocated |
| 200 protected, of 65536 | 66 to 68 ms, 111 MB |
| 200 held in the open, of 65536 | 57 ms, 91 MB |
| 50 protected, of a million | 237 to 240 ms, 401 MB |
| 50 held in the open, of a million | 224 to 225 ms, 342 MB |

Alive at once came to a tenth of a megabyte in every row.

**The cost of a tag on an entry far past the ceiling a read was held to**, measured while a read was
held to 524288 characters: fifty strings of a million characters each, on the development machine in
a Release build, through the real router and vault. A read of the whole entry was refused then and
took no tag. Every other request that hands a tag to a client with all fifty values in sight, a
listing of the fields or a read of the title, digests the fifty megabytes. **Taken inside the hold,
that was KeePass's thread standing still for every such request**: 45 to 47 milliseconds, with 48 MB
allocated for the UTF-8 form of each value in turn, and 93 to 104 milliseconds and 191 MB for the
first request after the values were loaded, since KeePass decrypts and decodes each value once when
it is read as text and then keeps the text. So a read takes its view of the entry inside the hold
and asks the view for everything else once the hold has ended, `DESIGN.md` §119. Measured the same
way after that, the hold for those fifty strings is 0.07 to 0.09 milliseconds, and what the request
took on its own connection's thread, while a tag read every value for every request, depended on how
KeePass holds the values. Protected and held as bytes, the way a file's are: about 59 milliseconds
and 48 MB, every time, a copy of each value decrypted, digested and overwritten, a megabyte at a
time, since a protected value is no longer read the way that makes KeePass keep it as text, below.
Held in the open: 41 to 43 milliseconds and 0.2 MB, the tag encoding a long value a piece at a time.
A whole read refused for its size measured the protected values the first time, 46 to 73
milliseconds and 48 MB, and was answered in a tenth of a millisecond after that, none of it inside
the hold. A client that reads the entry without `protected`, the fifty being protected, reads none
of them: a withheld value is never read. A write takes its tags inside its own turn on KeePass's
thread, the tag it is asked against and the tag it leaves: 58 to 65 milliseconds and 48 MB each over
the fifty protected strings, 40 to 43 milliseconds over fifty held in the open, beside a save of 2.2
seconds for the protected strings and 0.3 seconds for the strings held in the open, which the write
causes whoever sends it. Each of those figures for a tag is the cost of the first tag over a value
now, and no tag after it pays it: a digest of each value is kept, below.

**The hold grew with how many strings an entry holds, and a listing's with what it wrote, until both
were made after the hold.** With the values read after the hold, taking the view stayed inside, and
walked every string to find which the database protects and which a listing shows, several
comparisons of each name by the culture's collation: 4.0 milliseconds of hold for an entry of ten
thousand strings of one character, and 54 to 59 for a hundred thousand, in Release, whichever of the
entry's reads was asked. No write bounds how many strings an entry holds. A listing of ten thousand
entries held KeePass's thread for 38 to 54 milliseconds where titles and addresses are held in the
open, 42 to 44 where the database protects them and the caller is shown neither, and 91 to 94 where
the caller is shown them, a copy of each title and address decrypted inside the hold for every
listing. So the view's strings and attachments are made after the hold, of a copy of the entry's
lists and of the database's settings taken inside it, and a listing is written after the hold from
the descriptions taken inside it, `DESIGN.md` §119. Measured the same way after that: the hold for
an entry of ten thousand strings is 0.29 to 0.50 milliseconds and for a hundred thousand 2.7 to 4.1,
which is the copy of the list, and the request then takes about 12 and about 150 milliseconds on its
own connection's thread, making the strings and taking the tag over their names. A listing of ten
thousand entries holds KeePass's thread for 22 to 26 milliseconds where titles are held in the open,
and for 30 to 33 where the database protects them, shown to the caller or not, since whether they
are shown is a rule asked of each entry; the 2.3 MB is then written in 15 to 17 milliseconds where
titles are in the open and about 62 where each protected title shown is decrypted, on the
connection's thread.

**A tag read every value in sight for every request until it kept a digest of each.** With the
values read after the hold and a protected value left as KeePass held it, every tagged answer over
the fifty protected strings of a million characters cost about 59 milliseconds and 48 MB on the
connection's thread, and a write twice that inside its turn. A tag now takes a value by its SHA-256,
taken once for as long as KeePass keeps the object the value is held in and kept against that
object, as an attachment's digest is, `DESIGN.md` §136. Measured the same way, in Release: the first
tagged read of that entry takes 62 to 88 milliseconds and 48 MB, and every tagged read after it 0.23
to 0.30 milliseconds and 0.08 MB; fifty such strings held in the open take 36 milliseconds and 4 MB
the first time and 0.13 to 0.21 milliseconds after; an entry of six strings of twenty characters
takes a tenth of a millisecond either way. The digests kept for ten thousand entries of six strings,
a third of them protected, come to 12.0 MB, about two hundred bytes for each value, each living as
long as its value's object. A synchronize needs nothing told: a value a merge changes is held in
another object, which has no digest kept, `NodeTagsTests`. A client that sees a long value can
notice that the first tag over it takes longer than the tags after it, whenever something has made
KeePass put the value in another object: a change to it, a lock and unlock, a synchronize that takes
the entry. The buffers a long value held in the open is encoded through are made for each value,
which is the 4 MB of the first tag over the fifty.

**A view of an entry can be asked after the hold it was taken in, because KeePass replaces the
object a value is held in and never changes it.** Read off KeePass 2.61.1, decompiled, and
measured against it. `ProtectedStringDictionary.Set` and `ProtectedBinaryDictionary.Set` put
another object under the name, and no public member of `ProtectedString` or `ProtectedBinary`
changes an object in place: `Insert`, `Remove`, `Trim` and `WithProtection` each hand back
another string. Both are built for a second reader. `ProtectedBinary.ReadData` decrypts its
bytes, copies them and encrypts them again under a lock of its own, and `ProtectedString`
takes its bytes into a local before it reads them, keeps the string it decoded and only then
lets the bytes go, in that order. Measured: a view kept while its entry had values and
attachments replaced, removed and added, its times moved, the entry moved to another group and
the database locked gave the tag it gave when it was taken; and in forty rounds of a tag taken
on a second thread while the first read the same twelve values of 200,000 characters, no tag
differed and nothing threw. `KeePassContractTests` pins the public surface of both types and
the reading from two threads, and `DecidedAtTheReadTests` holds the real router and vault to an
answer and a tag of the entry as it stood inside the hold.

**`ProtectedString.ReadString` ends KeePass's protection of the value it reads, and the gate read
every value with it.** Read off KeePass 2.61.1, decompiled, and asked of the object's own field. A
protected string made from bytes, which is how a loaded file's are made, holds them encrypted.
`Length` and `ReadUtf8` each decrypt a copy, and `Equals` compares two such copies, all of them
leaving the object as it was. `ReadString` decodes the value, keeps the string in `m_strPlainText`
and lets the encrypted bytes go, for as long as the object lives, and a string made from text keeps
that text whatever its flag. A tag digests every value in its caller's sight, so a listing of an
entry's fields, or a read of its title, left every protected value of the entry in the open in
KeePass's memory, the values nobody asked for with them, and a protected value written through the
gate was in the open from the start. A protected value was read from then on with `ReadUtf8`,
digested from that copy, or decoded from it where it is served, and the copy overwritten, and is
read a piece at a time from the bytes KeePass keeps for it since 2026-11-14, above; and a protected
value is handed to KeePass as bytes, `StoredStrings`. While a tag read every value, this cost a copy
for every request, whereas every request after the first was cheaper with KeePass keeping the text:
the 59 milliseconds and 48 MB above, against 40 to 42 milliseconds and 0.2 MB with the values left
in the open after a first request of 90 milliseconds and 143 MB. With a digest of each value kept,
above, the cost was a copy for the first tag over a value, which reads the value a piece at a time
since, and a copy of each protected title and address a listing shows, for every listing. None of
this covers a value that is served: it is a string in the process until the runtime reuses its
memory, and so is the answer it is written into, and neither can be overwritten.

**KeePass's own save reads some values as text.** `KdbxFile.WriteObject` writes each of an
entry's five own strings protected or not by the database's setting for that name, whatever the
string's flag, and reads with `ReadString` what the setting leaves unprotected. Measured: after
a save, a title and an address flagged protected in a database that protects neither were text
in memory, by KeePass's own hand, and a password and a protected custom string were not.
`ProtectedInMemoryTests` holds every read and every write through the real router to leaving
each protected value as KeePass held it, in a database whose settings protect the strings it
flags, and `KeePassContractTests` pins the field and what each of those members does to it.

**The cost of the work inside the hold and after it, measured before the work was moved**, on the
same fifty strings in Release, with the view taken inside the hold in every case and every value
read with `ReadString`, so the first time is KeePass decoding a value and every later time finds the
text kept. Values read and digested inside: the hold is 93 to 104 milliseconds the first time and 45
to 47 after. Values read inside and digested after: 53 milliseconds of hold the first time and 0.04
after, with 45 to 48 after the hold. Both after: 0.04 milliseconds of hold every time, with 96 to
115 after it the first time and 44 to 50 later. Eight strings of 65,536 characters, an entry at its
ceiling, cost half a millisecond wherever it is done. A hundred attachments of 512 KiB, the most
that was served then, cost 60 to 90 milliseconds and 50 MB the first time their digests are taken,
wherever that is, and 0.15 after, since a digest is kept against the object. Encoding each value for
the digest in pieces of 16,384 characters through one buffer gave the digest of the value encoded
whole with 0.1 MB allocated against 47.7 MB, in 39 to 42 milliseconds against 49 to 56.

**KeePass counts a protected string's characters by decrypting it, the first time it is asked,
which "measured with nothing decrypted" had wrong.** `ProtectedString.Length` answers from a count
it keeps, `m_nCachedLength`, and fills that count the first time: from the string, where KeePass
holds the value as a string, which is how it holds a value constructed from a string, a protected
one included, and every value once `ReadString` has read it; and by `ProtectedBinary.ReadData`,
`GetCharCount` and zeroing the copy, where it holds the value as bytes, which is how a file's
protected values are held once loaded. Read off the getter's IL in 2.61.1 and measured: a
protected value of a million characters held as bytes took 4.7 milliseconds to measure the first
time and 0.02 the second, and the first request to measure the fifty strings above took 196
milliseconds and 49 MB where every later request took a millisecond, in a Debug build; the
figures above for the same request are a Release build's. An attachment is not so:
`ProtectedBinary.Length` returns a field. Nothing public answers a string's length without that
decryption; the UTF-8 byte count beside the encrypted bytes is private and is a bound on the
characters and not their count. So what held was narrower than what was written: no value was
handed anywhere until it was asked for, building a view asked no length, a view asked the length
only of a value in its caller's sight and only when the size was asked, so a withheld value was
neither read nor measured, and the first measurement of a value in sight after a file load
decrypted it once, inside KeePass's own type, with a number coming out. The view asked every
string's length as it was built until this was measured, a withheld string's among them. No view
measures a string's value since 2026-11-14, `API.md` §412: a value in sight is decrypted where
it is read, every time, and a withheld value never, and
`NodeTagsTests.A_protected_value_held_as_bytes_is_decrypted_each_time_it_is_read_and_never_where_it_is_withheld`
counts those decryptions.

**A value a read decodes is not always the bytes the store keeps.** A protected string another
program wrote with bytes that are not UTF-8 is served with each bad sequence replaced, and KeePass
keeps the decoded form once it has been read, so a tag over the stored bytes changed the first time
the value was read as a string. The tag hashes the value as a read decodes it.

**The cost of a digest, on the development machine under .NET Framework 4.8:** six microseconds for
a group, and the same for an entry's ten strings with two kilobytes of notes, protected ones
decrypted. Attachment bytes go through SHA-256 at about 2 GB/s, which is 5 milliseconds for
10 MB, against 8 milliseconds to decrypt a protected attachment of that size. That was taken
of a copy of the attachment, and so only up to the largest attachment the gate handed out,
512 KiB, above which the size stood for the bytes: the review measured a 201 MiB attachment
costing 260 milliseconds and 201 MiB of memory to every request that looked the entry up, the
router's among them, and 32 at once holding 1.6 GB. A digest is taken in place since
2026-11-14, with no copy, of an attachment of any size, above. **And
attachments are hashed once per object**, because `ProtectedBinary` offers nothing that changes its
bytes and KeePass keeps the object's own hash code inside it; `KeePassContractTests` pins that, and
two readers asking at once wait on one digest rather than taking two. The probes that measured all
of this are on `spikes/entity-tags`.

## 21. Taking a turn on KeePass's thread

**A call posted to KeePass's thread was believed to wait its turn, and it went ahead of everything.**
Review 4 measured which way of taking a turn on that thread leaves the operator's input and
KeePass's timers alone, and where in KeePass's own work a turn can start. The probes are on
`spikes/keepass-thread`.

| Fact | Evidence |
| --- | --- |
| **A posted turn goes ahead of the operator's input and of every timer.** Thirty-two threads each taking the window's thread for 17 ms at a time through `BeginInvoke` let one of sixty mouse moves through in three seconds. Asking `GetQueueStatus` for input first let input through and still held a 100 ms timer off for 600 ms whenever no input came, because `QS_TIMER` never showed: Windows makes a timer's message only once nothing else is queued | mouse moves sent with `SendInput` to a window on this machine's desktop, and a timer on the same window |
| **Started on `Application.Idle`, turns give way to everything.** Input waited 8 to 11 ms at the median, at most the rest of the turn it arrived during, and the 100 ms timer ticked no more than 125 ms apart, against 112 with nothing queued, at 95% of the thread spent in turns. Inside a WinForms `ShowDialog` the same | the same window, in each loop |
| **A timer under a stream of turns is held off for the whole stream, or for no longer than the machine stalls.** Eight threads taking 10 ms turns, with a 100 ms timer on the same thread. Started from a posted message, the timer ticked not once in any of 260 runs of two and of four seconds, alone and inside the unit tier, on a workstation and on hosted `windows-latest` runners. Started on Idle, the longest stretch with no tick was 398 ms at most over 600 runs inside the unit tier on hosted runners, and 421.7 ms once in the gate there, which failed the fixed limit of 400 ms the two timer tests held it to. On a workstation it was 127 ms at most alone and 147 ms beside 24 spinning threads, and up to 919 ms with a virtual machine of its own busy beside it, where the test thread's own sleep of two seconds overran by 700 ms. So `TimerUnderTurns` holds the stretch to half a stream of four seconds: a held timer misses that by a factor of two, and the worst stall clears it by as much | the timer tests' measure repeated in a scratch fixture, 5 December 2026: alone and inside the unit tier on this machine, and in hosted runs 47541134713, 47541297457, 47542467486 and 47542906923 on a scratch branch, each with the Idle start and with a scratch revert that started every turn from its posted message |
| **`Application.Idle` is never raised inside `Application.DoEvents`**: none of 37 turns started inside a `DoEvents` loop came from it. And KeePass pumps through `DoEvents` in every long operation: `SaveDatabase` through its status bar logger and `UIBlockInteraction`, the merges through their status loggers, `StatusProgressForm`, which XML Replace uses, and `ExportUtil.Export` | the same probe, and the callers of `DoEvents` in KeePass 2.61.1's IL |
| **A message box, a task dialog and a file dialog are each a visible window of class `#32770` on their thread, and a WinForms form is not.** `EnumThreadWindows` from another thread finds one in about 21 µs, under a `MessageBox` and an `OpenFileDialog` and not under a `ShowDialog` | a probe opening each over a form and asking from another thread |
| **A synchronize or an import shown in KeePass's status dialog pumps with its progress window open before it blocks interaction.** `OnDemandStatusDialog` constructs `StatusProgressForm` first, which registers itself with `GlobalWindowManager` as it loads and pumps through `DoEvents` as it starts logging, and raises `UIBlockInteraction` only after. KeePass uses that dialog when `ShowImportStatusDialog` is set and for whatever runs before its main window has loaded, which is a synchronize a trigger starts as the first database opens. A call posted at `FileOpened` was delivered there: the window asking which authority to keep stood over the progress window 140 ms after that window appeared, with nothing merged and no main window on the screen | KeePass 2.62's IL, and a throwaway KeePass with a trigger on "Opened database file" that synchronizes |
| **KeePass raises its periodic trigger under a dialog it does not know about.** `MainForm.OnTimerMainTick` raises `TimePeriodic` whenever the window is shown, interaction is not blocked and `GlobalWindowManager.WindowCount` is zero, and a dialog the plugin does not register leaves the count there. A synchronize ran under the window asking which authority to keep, and the database held a third authority while the window listed two | the same IL, and a throwaway KeePass with a "Time - Periodic" trigger that synchronizes |
| **A message box raised from a timer's tick inside KeePass's save holds the save until the box is closed.** The tick is delivered by the pump of the save's own status logger, and the box is a modal loop nested in it: left standing for fifteen seconds over a save of about six, neither file changed, and the database was written the moment the box was closed | a throwaway KeePass whose key derivation makes a save take six seconds, with the plugin's message raised during a synchronize's save |
| **KeePass's periodic trigger runs inside a modal dialog it has not registered, and what it runs enables the main window behind that dialog.** `MainForm.OnTimerMainTick` raises the periodic event only while `GlobalWindowManager.WindowCount` is zero, which an unregistered dialog leaves it, and the timer ticks inside the dialog's modal loop. A synchronize the trigger runs ends in `UIBlockInteraction(false)`, which assigns `Enabled = true`, and a modal loop disables its windows natively with the property left true, so the assignment enables the window again. The main window then took input behind the authority chooser, and the database settings opened from it while the chooser still stood | a trigger synchronizing every ten seconds under the chooser in KeePass 2.62, with the main window's state read from Windows: disabled while the chooser stood, enabled the moment the synchronize ended; `OnTimerMainTick`, `ImportUtil.Synchronize` and `UIBlockInteraction` read off KeePass 2.62's IL |

## 22. Reading while KeePass changes the tree

**Reads on a connection thread were believed safe because they raised nothing a retry could not take
again, and that was the wrong test.** Review 4 measured what a read meets while KeePass's own thread
changes a list, and then what each way of keeping the two apart costs. The probes are on
`spikes/keepass-thread`.

| Fact | Evidence |
| --- | --- |
| **A lookup racing a change on KeePass's thread misses a node that is there, and gives no sign.** With the group sought last in its list, `FindGroup` missed it 20,762 times in 2.07 million while groups were put in and taken out at the front; with it in the middle, none to two in two million. A sweep met a slot a removal had emptied and threw `NullReferenceException` inside KeePassLib, and `GetEntries` handed the empty slot back in its copy | a probe changing a real `PwGroup` on a form's own thread while another thread looked up and swept, counting what it got |
| **`List<T>` moves its version after its size, so a reader that checks the version finds almost nothing wrong.** Checking it either side of a walk caught 5 to 27 of about twelve thousand misses, and waiting 100 µs before trusting it still missed 32 while flagging 7,350 of 7,814 good walks | the same churn, with the version read through reflection |
| **Holding KeePass's thread still for the read closes it.** A `BeginInvoke` callback that waits on KeePass's thread until the reader, on its own thread, is done: no misses and nothing thrown in 71,503 and 46,297 walks, against 224 and 128 misses and 91,770 and 58,745 exceptions for a reader beside it that held nothing. Waiting for the hold took 0.07 ms at the median, under a millisecond at p99, and 115 ms at worst, the longest handler | the same churn |
| **A read holds the thread for its own length, and that is short.** Over a thousand groups and ten thousand entries: a full sweep 16.9 ms at the median in Release, a lookup 0.17 ms, the structure alone 0.055 ms | timed in Release and Debug |
| **A whole request decided and served inside one hold is still short**, measured while every read made its whole answer inside the hold; what is made of an entry's values is made after the hold now, section 20, so the entry and attachment figures here are no longer time on KeePass's thread. Over a thousand groups and ten thousand entries, with an authority and an admitted client, at the median in Release: every entry listed, 2.3 MB of JSON, 55 ms in one run and 43 in another, 69 at worst; every group listed 2.3 ms; a group 0.11 ms; an entry 0.81 ms; an entry of fifty fields of ten thousand characters 2.4 ms; an attachment of 512 KiB, the most that was served then, 2.6 ms and 15 at worst. The first read of an entry holding forty such attachments 47 ms, its tag digesting 20 MiB once, and 0.83 ms after that. Reading the caller's record and the profile list again is about 0.03 ms of each | the real router and vault over a database made for it, one timed hold a request and forty-one runs of each, in Release and Debug |
| **Reading the plugin's store at every hold costs the walk, and the walk grows with the history.** Over ten thousand entries in a hundred groups, beside a composed store of 282 entries, about as many as the growth run left after a thousand writes (an authority, 280 revocations and the summary entry restating them, with no deletion records), at the median in Release: the hold a connection is judged in, which reads the store and nothing else, 3.5 ms; a read of an entry 3.5 ms; every entry listed 39 ms. With ten history items on every entry, 21, 25 and 86 ms, the worst run 148 ms. The first reading, with no checked form kept, adds about 40 ms once, and after it the store's own entries cost a comparison of objects each. A second question inside a hold walks nothing, and a change's turn on KeePass's thread reads it once: 2.6 ms, 21 ms with the histories, where its two questions each read it and took 6.3 ms. Working out at every hold what is in force and the room the store has left those figures where they were, 2.4, 2.7 and 48 ms in a later run; a store at both of the plugin's own ceilings, a summary entry naming 7,900 summary entries with their deletion records and restating 9,000 revocations, held the thread 21 ms | `StoreReadingCostTests`, explicit, the real router and vault over a database made for it, one timed hold a request, twenty-one runs after a first, in Release |
| **The rules cost a listing by the depth of the tree and the profiles a client holds, once an entry for the climb and once a profile for each node that holds a rule.** Ten thousand entries in a hundred groups, one rule at the root, a client whose last profile alone is granted anything, at the median in Release: one profile and no level between, 63 ms; 8 profiles and 10 levels, 142 ms; 32 and 20, 291 ms, and 565 with protected titles, which ask two questions more; 32 and 60 with protected titles, 905 ms. With every node asked again for each profile, 8 and 10 took 490 ms and 32 and 20 took 3.2 seconds, and the protected titles took a listing past the five seconds a hold is let run | `StoreReadingCostTests.The_cost_of_a_listing_to_a_client_of_many_profiles_in_a_deep_tree`, explicit, twenty-one runs after a first, in one Release run. `DESIGN.md` §119 |
| **A write of the operator's into the store is short beside its reading.** Beside the same ten thousand entries, and a store that starts at the same 282 entries and gains an entry with each write, the store's own write of a Recreate, from its reading in the writer's turn through the plan, every entry it touches asked about and the entries changed, took 13.0 ms at the median and 24.2 at worst; with ten history items on every entry 31.6 and 39.8 ms. The first write of a run without history, 77 ms, is warm-up: every write reads the store afresh and keeps nothing. Left out are the writer's own questions, the redraw of KeePass's window, and making the authority the write carries, which the tab does at the press | `StoreReadingCostTests`, explicit, twenty-one Recreates after a first through the real store, in Release |
| **An OK on a group's KPG tab costs a version and a deletion record for each node below that follows it.** Beside the same ten thousand entries, an OK at the root group above 200, 2,000 and 9,000 versions that follow it, each written anew, held the thread for 27.8, 321 and 1,824 ms at the median and 32.7, 387 and 2,067 at worst; at 2,000 that is the reading in the writer's turn 81.5 ms, the composition 141, the plan 65.3 and the application 22.0. Opening that group's tab, which reads the versions below, took 11.6, 122 and 529 ms. `STORE.md` §643 has the parts of the composition | `StoreReadingCostTests.The_time_an_OK_above_versions_that_follow_holds_the_thread`, explicit, ten OKs after a first through the real writer, in Release, the median of three series |
| **Reading a connection's admission by meaning adds little to its hold, and a chain of renewals as long as the store can hold is followed in tens of milliseconds.** Beside the same ten thousand entries and that composed store, an authority the product created and the admissions, the hold a connection is judged in, the gate's own target for the database asked for the admission of its certificate, took 2.6 ms at the median and 3.6 at worst beside a single admission, and 2.8 and 3.9 ms beside ten admissions; with ten history items on every entry 20.6 and 26.4 ms, and 20.7 and 28.4 ms. The store's word alone measured 2.6 ms in the same run, and 20.6 ms with the histories in the same series, so the admission adds less than two runs differ by. Beside a summary entry restating 9,997 certificates taken away, the most that leaves the store room for a write, and no history: 16.9 ms for a pairing's admission, 48 at worst, and 27.2 ms, 57 at worst, for the renewal at the end of a chain in which each of those certificates was renewed from the certificate before it and names the next, so the chain costs about 10 ms over the statements alone. The store at both of the plugin's own ceilings, above, measured 24.6 ms in this run | `StoreReadingCostTests`, explicit, the gate's own target over a database made for it, one timed hold a request, twenty-one runs after a hold that kept the forms, in Release |
| **A pairing's write is short on KeePass's thread, and its save is what grows.** Beside ten thousand entries in a hundred groups and an authority the product created, pairings in turn, each a new client with a profile, each series on a database of its own: the writer's whole turn with a save that writes nothing, which is the reading with every entry, the plan, the entries asked about, the application, the record read back and the file hashed back, took 7.1 ms at the median and 22.6 at worst, the first write of the series 26; with ten history items on every entry 33.9 and 43.5 ms, the first write 42. With KeePass's own save of the database the turn took 125 ms at the median and 157 at worst; with ten history items on every entry 1.13 seconds at the median and 1.19 at worst. No sum of the plugin's timeouts bounds that save, `DESIGN.md` §119. **A write that walks the tree for each of its steps costs several times that.** When the four steps, asking which entries the write touches, deleting, setting back and protecting again, each made a map of every entry of the tree, with each identifier written as text, the store's own part took 54.8 ms, 77.1 with the histories, and the turn with the save 167 ms. The write finds each entry it touches by its identifier in the entries its reading's walk passed, `STORE.md` §627 | `StoreReadingCostTests`, explicit, twenty-one pairings after a first through the real writer, in Release, each figure the median of three series of that fixture run in turn with and without those walks |
| **The profile names cost a hold little, and a pairing's names cost its write little.** Beside the same ten thousand entries, that composed store and a single admission, the hold a connection is judged in, which reads the names with the admission, took 2.78 ms at the median and 3.95 at worst beside 32 names on the list, against 2.72 ms for the admission alone in the same run; with ten history items on every entry 21.7 ms against 20.6 in the same series. Beside a single name removed and added again 7,936 times, the most that fit the addition's content, each removal an item of the summary entry and the addition naming every removal: 8.85 ms, 14.7 at worst, and 27.3 ms with the history. A pairing that approves 32 names the list does not hold, each an addition of its write, took 18.6 ms at the median and 31.0 at worst for the store's own part with the file hashed back, against 7.1 ms for a pairing whose name the list held; with ten history items on every entry 49.2 against 33.9 ms | `StoreReadingCostTests`, explicit, the gate's own target and the real writer over databases made for them, twenty-one runs after a first, in Release |
| **Every renewal a write above ever made costs every later hold and every later OK above it, for good, and each cost follows a line.** KeePass keeps the deletion record a renewal leaves, and the list of the version written anew grows until a compaction trims it. Beside the same ten thousand entries and 2,000 versions below the root naming between them 0, 20,000, 100,000 and 400,000 renewals, a hold reading an entry took 31, 39, 55 and 134 ms, about 0.25 microseconds a renewal, where it took 32, 103, 278 and 941 ms while it wrote each deletion record as text and read every list three times; an OK above them took 253, 365, 661 and 1,535 ms, about 3.2 microseconds a renewal, the median of three series. So a hold passes a second after about 1,890 writes above 2,000 versions and an OK after about 115, with the lists untrimmed. **With the versions' lists trimmed by the ledger the OK's line is smaller and the hold's stays**: above 2,000 versions naming 400,000 renewals an OK not applied took 434 ms where untrimmed it took 1,328, and applied 559 against 1,378, so an OK still grows by about 0.45 microseconds a renewal, where untrimmed it grew by 3.2, since every OK reads and checks the ledger afresh; above 9,000 naming 360,000, 1,549 against 2,598 and 1,565 against 3,046; a hold reading an entry 117 ms against 130, and 238 against 250, every deletion record still answered, by the ledger in the place of the lists. `STORE.md` §643 has the runs, and §644 what would take either line away | `StoreReadingCostTests.The_cost_of_a_hold_and_an_OK_after_this_many_renewals` and `The_cost_of_a_hold_and_an_OK_with_the_lists_trimmed_and_untrimmed`, explicit, in Release, the second the two shapes interleaved run by run, twenty-one runs after a first, other processes taking about 5% of the processors |
| **A standing answer to a renewal costs every hold a few microseconds, and its write costs what a pairing's does, its save included.** Beside ten thousand entries without history, that composed store and a single admission whose client is among those answered, the hold a connection is judged in took 2.75 ms beside no answer, 3.40 ms beside 100 clients each holding a standing answer and 9.53 ms beside 1,000, about 7 microseconds an answer; each of those clients answered ten times, every version naming those before it with a deletion record each, 3.74 and 12.5 ms. The hold parses no text. The renewal dialog's refusal forever, written and saved in a turn of the writer, took 5.7 ms at the median for the store's own part with a save that writes nothing and the file hashed back, and 124 ms with KeePass's own save; with ten history items on every entry 33.9 ms and 1.17 seconds, against 7.1 and 125 ms, 33.9 ms and 1.13 seconds for a pairing's write in the same series. A version holds 275 to 305 bytes in the store's strings and its item 195 to 225, naming a single identifier, and each further answer about the client adds 33 characters to both and a deletion record. `STORE.md` §643 has the figures | `StoreReadingCostTests`, explicit, the gate's own target and the real writer over databases made for them, twenty-one runs after a first, in Release |
| **A pairing dialog's reading costs a tick of its countdown little.** Beside the same ten thousand entries in a hundred groups, an authority the store serves, 32 names on the list and a name removed, the reading a pairing's dialog takes on KeePass's thread as it comes up and at every tick while it stands, afresh, with the store key, through the gate's own target, asked about a name on the list, a new name and the removed name, held the thread 2.26 ms at the median; with ten history items on every entry 20.6 ms. A press waits that long unnoticed, so the dialog reads at every tick rather than on a change KeePass would have to announce | `StoreReadingCostTests.The_time_a_pairing_dialog_s_reading_holds_the_thread`, explicit, one timed hold a reading, twenty-one after a first, in Release |
| **Sealing a stopped store again over a thousand lost objects costs the dialog and the OK under a fifth of a second each.** Beside ten thousand entries in a hundred groups, a store that lost a version of the switch at each of a thousand entries, each deleted with its deletion record and with its summary entry: the press of Seal store again up to its dialog, which is the reading, the listing of what was lost, a row for each with the entry's title and the seal planned and applied in memory to count what it keeps, held the thread 184 ms at the median and 206 at worst; the seal's write, composed over the writer's reading and applied, 138 and 154 ms. The page's question whether the seal's write would lift the stop, `SealActs.Unsealable`, which plans the seal, applies it in memory and reads the store it leaves, at every reading the Certificate Authority page draws a stopped store from, took 77 ms at the median and the page's reading 64, about what the reading costs again and less than the dialog. With ten history items on every entry the dialog took 184 ms at the median and 306 at worst, the write 144, the page's reading 87 and its question 73 | `StoreReadingCostTests.The_time_the_seal_s_dialog_and_its_write_hold_the_thread_over_1000_lost_objects`, explicit, five runs after a first, each a database of its own, in Release, the median of three series |
| **A reading beside three stores started again and set aside costs a hold about a tenth of a second.** Beside ten thousand entries in a hundred groups, three stores each holding a thousand revocations before a start set it aside: a reading finds the four keys, reads the keep records, marks the keys and judges the store under the key that stands, every entry of a store set aside checked under its own key. It held the thread 93 ms at the median and 120 at worst, and with ten history items on every entry 112 ms at the median and 119 at worst | `StoreReadingCostTests.The_time_a_reading_beside_the_entries_of_three_earlier_stores_holds_the_thread`, explicit, five runs after a first, each a database of its own, in Release, the median of three series |
| **Two processes append to one file and set it aside without losing a line, each opening it for the append right alone and sharing it for writing and removal.** Twelve seconds each, both writing passes of up to twenty lines as fast as they could on .NET Framework 4.8: on a local disk 342,930 lines, and over `\\localhost\C$` 15,903, every line whole and in the file. With the file set aside at 200,000 bytes, hundreds of times on the disk, no append failed and no file below the bound was set aside; over SMB one rename was refused and the next attempt made it. Two machines writing one file on a share were not measured. | `PluginFiles.Append` and `PluginFiles.SetAside`, `DESIGN.md` §120. `PluginFilesTests` holds both on one file. |
| **The question of which store to keep costs KeePass's thread under a second at the ceiling on keys, once each reading takes the checked forms of the reading it is made from, and counting the clients of every store set aside for every row cost it half a minute.** Beside ten thousand entries in a hundred groups, thirty-two copies of one database, each with a first authority made apart, a client and a name, synchronized in, every key standing: the store's reading took 26 ms at the median, 50 with ten history items on every entry. The reading and `StoreChoice.From`, which reads each store as if its key were kept and plans its keep to tell whether it can be kept, took 36.1 s at the median and 36.7 at worst, 35.8 s with the histories, while the plan of each row counted the clients of the 31 stores the keep would set aside, each read afresh as if its key were kept; planned without that count, which only the audit line of a keep written names, 4.88 s and 4.97 at worst, 4.79 s with the histories, while each row read the store under its key as if that key were kept three times and the store its keep leaves twice; read once each, the plan and the compaction due beside it made over the row's own reading and the plan handing on what it read of the store the keep leaves, 2.20 s at the median and 2.23 at worst, 2.21 s with the histories. A row costs about 69 ms, nearly all of it two readings of the whole file: about 25 ms the reading as if its key were kept, which checks every record under every key afresh, and about 33 ms the reading of the store its keep leaves, the file read afresh with the keep applied; its authority takes about 6 ms and composing its keep about 2. A keep written counts the clients set aside once, after its plan is taken, and took 1.18 s, 1.16 with the histories, about 0.8 s of it reading each of the 31 stores set aside as if its key were kept. Timed part by part over two, three, eight and thirty-two keys, in later series where the question over 32 keys took 2.55 s and the keep 1.27 to 1.28 s, the readings of the whole file were most of it from eight keys up and each store's authority most of it below: over 32 keys the readings as if each key were kept took 0.90 to 0.92 s between them, those of what each keep leaves 1.23 to 1.24 s, the authorities 0.21 s and composing the keeps 0.08 to 0.09 s, and in the keep written, counting the clients set aside took 1.03 to 1.08 s, 31 readings and 31 authorities; the question with its reading left out took 98 to 104 ms over 8 keys, the readings 18 and 23 to 26 ms and the authorities 47, 25 to 30 ms over 3 keys and 16 to 17 over 2, the authorities 12 to 21 of those. **Each reading made from the store takes the checked forms of the reading it is made from**, the reading as if a key were kept those of the store's reading and the reading of what a keep leaves those of the reading as if its key were kept, as a gate's reading takes the forms of the reading before it, so a version the store holds is checked once in a question and not once a key: the question over 32 keys took 0.71 to 0.78 s at the median, 0.74 with the histories, the readings as if each key were kept 35 to 38 ms between them and those of what each keep leaves 0.33 to 0.34 s, nearly all of it each keep's own records checked under every key found, and the authorities 0.20 s; the keep written 0.33 to 0.43 s, 0.24 to 0.25 s of it counting the clients set aside, nearly all of that reading the 31 authorities. Over 8 keys the question with its reading left out took 72 ms, over 3 keys 21 to 22 and over 2 keys 14 to 18. In Debug the question over 32 keys took 2.69 s and then 0.86, and the keep 1.43 s and then 0.37 | `StoreReadingCostTests.The_time_the_question_of_which_store_to_keep_holds_the_thread_over_32_keys`, explicit, five runs after a first and a keep written after them, in Release, before and after the count was left out and before and after each row read its store once, the parts of a row timed apart in three runs; and part by part, `The_time_each_part_of_the_question_of_which_store_to_keep_and_of_the_keep_holds_the_thread`, five runs after a first, two series in Release and one in Debug before the readings took the forms and as many after; each reading's answers held to a reading made afresh by `StoreWriteShapeTests` over every step of the sequences of a store kept |
| **A ledger of replaced entries costs a hold what the deletion records it answers cost, about a microsecond each, and a compaction at the most names a summary entry holds costs its OK a few tens of milliseconds.** Beside ten thousand entries in a hundred groups, a ledger naming 30,000 summary entries, each deleted with a deletion record the ledger answers, beside a summary entry naming nothing: the hold a connection is judged in took 22.4 ms at the median and 47.0 at worst, the first hold, which reads the ledger's names from its strings, 24.0 ms; beside a ledger of 300,000 such names 271 ms at the median, 357 at worst and 229 the first, so the names kept with the checked form save a hold little, and what each hold pays for is the deletion records KeePass keeps, which the ledger answers by a lookup, about 0.9 microseconds each. The compaction's write over a summary entry naming 7,940 summary entries, the most that leaves the store room for its next write, each deleted with a deletion record, composed over the writer's reading, planned and applied, took 36.6 ms at the median and 59.5 at worst, the first write of the series 90.9 ms | `StoreReadingCostTests.The_cost_of_a_hold_beside_a_ledger_of_this_many_names` and `The_time_a_compaction_s_write_at_the_most_names_in_a_summary_entry_holds_the_thread`, explicit, twenty-one holds after a first and five writes after a first, each a database of its own, in Release, the median of three series on a quiet machine, the worst the worst of them |
| **A ledger carrying the statements of certificates taken away costs a hold about two microseconds a statement, and a compaction carrying 30,000 costs its write about three tenths of a second.** Beside ten thousand entries in a hundred groups, a ledger carrying 30,000 statements, each under an identifier of its own, beside a summary entry holding no item for them: the hold a connection is judged in took 60.3 ms at the median and 84.3 at worst, the first hold, which reads the ledger's strings of statements, 64 to 81 ms, where the same hold beside a ledger naming 30,000 summary entries took 21.4 to 22.0 ms in the same series. Each hold pays for uniting the statements with the store's records, items and deletion records, by identifier and by certificate, and not for their texts, which are read once and kept with the checked form. The compaction's write over a ledger carrying 29,000 statements and a summary entry holding an item for 1,000 more, whose ledger carries all 30,000, composed over the writer's reading, planned and applied, took 299 ms at the median and 336 at worst, the first write of a series 340 to 470 ms, where a compaction naming 7,940 summary entries took 35.5 ms in the same run. A growth of fifty clients renewing weekly and giving each old certificate up reaches 30,000 statements in about eleven years | `StoreReadingCostTests.The_cost_of_a_hold_beside_a_ledger_carrying_30000_statements` and `The_time_a_compaction_s_write_carrying_30000_statements_holds_the_thread`, explicit, twenty-one holds after a first and five writes after a first, each a database of its own, in Release, the median of three series, the worst the worst of them |
| **Whether a client's write into a frozen store is answered `frozen` is judged from what the reading counts, since planning a compaction to ask it held the thread for most of a second.** Beside ten thousand entries in a hundred groups, a store frozen for want of an item, 9,999 items and 7,901 summary entries named: the guard of a client's write, which asked it by composing, planning and applying the compaction over its hold's reading, held the thread for 722 ms at the median and 933 at worst, the plan alone about 550 ms of it, beside 19 to 37 ms for the same store's word; over a store frozen for want of names, 5,000 items and 7,951 summary entries named, 224 ms at the median and 260 at worst. Judged from the items left and the entries holding the store key, `CompactActs.LeftWithoutRoom`, the guard took 36.5 ms at the median and 72.9 at worst over the first store and 25.1 and 47.2 over the second, about what a reading costs: the word over the same stores took 21.9 and 25.6 ms at the median | `StoreReadingCostTests.The_cost_of_the_question_of_a_client_s_write_over_a_frozen_store`, explicit, twenty-one holds after a first, in Release, the median of three series, the worst the worst of them, the second store composed over in a single series |
| **A file can bring a store key for each of its entries, and the reading's work under each key grew with the keys times the versions.** Entries each an authority under a key of its own, which anybody can make since a key is found by passing under itself: the second reading of 300 such entries took 0.7 s and of 1,000 took 19 s, past the five seconds a hold may run, the first 15 s. With answers filed by the key's name, nothing judged past 32 keys found and each key's tags kept with it, 2 ms and 1 ms, the first 38 and 61 ms; and for 20,000 such entries 35 ms, against 14 ms for 20,000 entries of the same shape that give no key, where the tags made at every reading took it to 509 ms | `StoreReadingBoundTests`, in Release, before and after the ceiling of `StoreFormat.MaxKeys`, the last explicit |
| **KeePass changes some live entries in place outside its dialogs**, so a hold over the structure alone would not be exact: placeholders that generate a value, opening an attachment, editing several entries at once, XML Replace, the OTP generator settings and a merge's database properties | KeePass 2.61.1's IL, every caller of the in-place mutators of an entry's dictionaries |
| **A read needs a turn where Idle is never raised too.** Inside a `MessageBox`, whose loop raises no Idle, a 50 ms fallback timer kept reads going at fifteen a second, and the window's own timer stayed on time | the window section 21 measured, inside a message box |
| **That timer served a read from inside a merge, of a tree the merge had not finished.** A merge pumps through its status logger between one step and the next, and a read asked for at the first step of a merge bringing forty entries was served inside the pump and counted none of them. A read inside a pump had been held harmless, which is true of a save and not of a merge | `PwDatabase.MergeIn` over two real databases on a message loop, with a logger pumping `DoEvents` for 300 ms at its first call and another thread asking for the read there |
| **A thread inside a merge has `PwDatabase.MergeIn` on its stack, whichever way the merge was asked for.** The overload taking a status logger is 435 bytes of IL, which the just-in-time compiler does not compile into its caller, and `ImportUtil.Import`, `XmlUtil.PerformXmlReplace` and the ten-byte overload without a logger are everything in KeePass 2.61.1 that calls it. Asked from the logger under each of the five merge methods, the stack held it at every call, and never before or after. Nothing KeePass announces covers the same ground: `UIIsInteractionBlocked` is raised around a save as well, and a merge a plugin runs raises nothing | every call site of both overloads read off KeePass 2.61.1's IL, and the merge driven with a logger that reads its own thread's stack |
| **A look at the stack costs twenty to fifty microseconds.** 18 µs at fifty frames, 25 µs at ninety and 45 µs at a hundred and eighty, frames read without file or line and every method compared by type and name | twenty thousand looks at each depth on .NET Framework 4.8, the median of five runs |

## 23. WinForms' own error dialog, inside KeePass

**The plugin's remarks held that the dialog's Quit ends KeePass outside its own shutdown, and it does
not; what the dialog does cost lay elsewhere, and was worse.** Measured for review 4 in KeePass 2.61.1
on .NET Framework 4.8, while raising a defect again for this dialog to ask the operator about was
weighed and given up, `DESIGN.md` §141. The dialog's own behavior was measured with a throwaway
plugin throwing once from a timer on KeePass's thread, KeePass registering no
`Application.ThreadException` handler, over a throwaway database: twenty-two runs, a run for each
case.

| Fact | Evidence |
| --- | --- |
| **Quit closes KeePass as closing its window does, first.** `Application.ExitInternal` raises `FormClosing`, with `CloseReason.ApplicationExitCall`, on every open form, so KeePass's main window asks whether to save a changed database in the task dialog its ordinary close shows, then `FormClosed`, where KeePass unloads its plugins and their `Terminate` runs, and only then does the process end, with exit code 0 | the probe's own handlers on the main window, with the stacks from the timer through `OnThreadException` to the save question and to `Terminate`, and the database file read afterwards: changed after Save, untouched after Discard |
| **Cancel on that question ends KeePass anyway**, though the question promises that KeePass will not be closed: nothing is saved, `FormClosed` is never raised and no plugin's `Terminate` runs | the same, answering Cancel: the main window's `FormClosing` reported the close canceled and the process ended 5 ms later |
| **Escape presses Continue, and Enter shows the details.** Continue is both the accept and the cancel button, but the dialog opens with Details focused, and Enter presses the focused button | posted keys and real keystrokes on the dialog, the tab order read off it: Details, Continue, Quit |
| **A letter typed into the dialog presses the button it underlines**, without Alt: `q` is Quit, `c` Continue, `d` Details | `WM_CHAR` and key messages posted to the focused button, and real keystrokes |
| **A second exception while the dialog is up shows nothing more**, and an exception after Continue shows the dialog again | a second timer throwing five times under the dialog, and once after Continue |
| **Continue leaves KeePass running**, with the throwing handler's later work never done, timers ticking and the database open, and a later close of KeePass's own runs `Terminate` as usual | the same probe, closing KeePass afterwards |
| **Work posted to KeePass's thread runs inside the next pump, which can be KeePass's own work.** KeePass pumps inside a save, through `UIBlockInteraction` and its status bar logger while the file is written, inside a lock, as `PrepareLock` closes its windows, and between auto-typed keys. A dialog that comes up there stands inside that work, and with interaction blocked `LockAllDocuments` returns at once and the inactivity timer only postpones, so every lock is refused while reads, which start on `Application.Idle` inside the dialog's own loop, go on | a throw posted with `BeginInvoke` reached WinForms' handler inside a `DoEvents` in the middle of stand-in work; the callers of `DoEvents` and `LockAllDocuments` read off KeePass 2.61.1's IL |
| **Quit asks nothing, either, while KeePass's interaction is blocked or with closing set to minimize** KeePass, since its `FormClosing` cancels the close in both before asking: the process ends unsaved, and neither `Terminate` nor KeePass's own clearing of the clipboard runs | KeePass 2.61.1's `MainForm.OnFormClosing`, read rather than driven |

## 24. Setting a file aside under the backup and restore privileges

**`File.Delete` and `File.Move` let a privileged process past an ACL that the next file cannot get
past, so an audit sealed for append only lost every decision from its first roll on.** Measured
for review 4 on Windows 11 and .NET Framework 4.8, after a test of the sealed directory failed only
when the unit tier was started from Git Bash. A throwaway probe in Windows PowerShell 5.1 tried
each way of setting a file aside in a directory under each ACL, once from Git Bash run elevated,
with both privileges enabled, and once from an elevated PowerShell, holding both disabled, and
`JsonLinesAuditTests` keeps what the audit rests on.

| Fact | Evidence |
| --- | --- |
| **Git Bash run elevated enables the backup and restore privileges in every process it starts**, where an elevated PowerShell holds both disabled and an unelevated token holds neither | `whoami /priv` from each; the sealed-directory test failed twenty runs in twenty started from Git Bash and passed twenty in twenty from PowerShell and unelevated |
| **`File.Delete` and `File.Move` pass any ACL with the privileges enabled**: in a directory granting only listing, traversing, reading attributes and synchronizing, over files granting only appending, both did their work, and both were refused without the privileges. Each opens what it changes for backup, which is what lets the restore privilege grant the right to delete | the probe's sealed directory, in both runs |
| **Making a file passes no ACL that way**: a `FileStream` making the next file in that directory was refused with the privileges enabled, so a roll that went through left nothing to append to | the same |
| **A handle opened for the right to delete and no other, without asking for backup, is given only what the ACLs give**, enabled or not: refused on an append-only file in a directory that refuses removal, given where the directory lets files be removed | every case of the probe, answering alike in both runs |
| **A rename through that handle is held to the directory's ACL too**: `SetFileInformationByHandle` with `FileRenameInfo` was refused where the directory lets files be removed and not added, with the privileges enabled, where `File.Move` went through | the same |
| **A rename that replaces the previous file asks the previous file's ACL as well**: refused when the previous file allows only appending and its directory refuses removal, done when either lets it go | the probe's replacing cases |
| **A reader holding the previous file holds that rename off whatever it shares**, the right to delete included, where `File.Delete` lets the name go on this Windows | the probe, with a reader sharing reading alone and a reader sharing everything, and `File.Delete` and then `File.Move` under the second |

## 25. Manual changes to an entry in KeePass's window

**A person's change in KeePass's window was believed to reach an entry only through the menus and
the entry dialog's save, and KeePass reaches an entry in more ways than either.** Measured in
KeePass 2.62 with a probe plugin, for a guard over KeePass's window that was built and then not
taken, `STORE.md` §635: the reports are `measured-hide-and-lock` and `measured-window-guard` on
`spikes/storage-survival`, and the guard with its tests is on `spikes/window-guard`. A row read off
KeePass 2.62 rather than run states so.

| Fact | Evidence |
| --- | --- |
| **The History tab's Restore writes an entry without the dialog's save.** With exactly a single history item selected on a dialog changed in nothing, the button restores that version over the entry itself, keeps the current version as a history item and closes the dialog with OK, and `EntrySaving`, which only `SaveEntry` raises, is never raised. A history item deleted first makes the button do nothing | a store entry's dialog with and without a probe canceling every save, the file read back; `PwEntryForm.OnBtnHistoryRestore` read off the IL, and every method of `PwEntryForm` scanned for a call that changes the entry |
| **A menu item only hidden still fires from its shortcut, and a disabled item does not.** WinForms' `ToolStripMenuItem.ProcessCmdKey` fires an enabled item whether it is shown or not, so Ctrl+D and Ctrl+I on a hidden Duplicate and Add Entry opened their dialogs | the probe hiding and disabling the items in turn, the windows read through UI automation |
| **KeePass's tree and list act on Delete, the Alt moves, Insert and the paste shortcuts themselves**, calling the commands without their menu items, so a disabled item does not stop its key there | `MainForm.HandleEntryKeyEvent` and `HandleGroupKeyEvent` read; a message filter swallowing the keys measured |
| **KeePass drags entries as text**, the formats String, UnicodeText and Text, so a drop judged by the drag's data never sees an entry; the list has no drop handler of its own, and a row dropped on a row does nothing | the probe's `DragOver` handler on the tree; `OnPwListItemDrag` read |
| **The context menus' items are no fields of the main window.** KeePass makes them as copies of the main menu's items, named as the main menu's with `m_menu` turned into `m_ctx`, and they are found by those names once a database is open rather than as a plugin loads | `MainForm`'s fields read by reflection, and `KeePass.UI.MenuItemLinks.CreateCopy`'s strings read off the IL; `KeePassContractTests` on `spikes/window-guard` pins both |
| **UI automation leaves Add Entry, Select All and Rearrange out of KeePass's Entry menu**, and the entry dialog's tabs out of it altogether, so a driver clicks where the plugin's own read of the drop-down places an item | every read of the drop-down in the probe's runs |
| **A reading of the plugin's store made afresh grows with the database.** A reading with no checked form kept took 1.6 ms at the median over 1,000 entries with ten history items each, 27 ms over 10,000 and 257 ms over 100,000, and beside a store at the plugin's ceilings 123, 121 and 349 ms. KeePass raises `UIStateUpdated` at a change of the list's selection at most once in 100 ms, and leaves a change inside that to its main timer's next tick, so whatever reads the store afresh at that event holds KeePass's thread that long at each | `StoreReadingCostTests.What_the_guard_s_judgment_of_a_selection_costs` on `spikes/window-guard`, explicit, in Debug, twenty-one runs after a first, five at 100,000 entries; `MainForm.OnPwListSelectedIndexChanged` read off KeePass 2.62's IL |

## 26. The audit's writer on a busy host

**A writer below normal priority was believed unable to fall far behind, since Windows raises a
thread left ready for about four seconds, and on a host whose cores other programs kept busy it
wrote about a line every ten seconds.** Measured on a Windows 11 virtual machine of twelve cores and
.NET Framework 4.8, with the plugin's Release build as it was before each pass of the writer took
every line waiting, again with the build that writes in passes, and again with the build that runs
the writer at normal priority with Windows' raise turned off, by a throwaway probe that made the
audit as the plugin makes it and recorded lines through `JsonLinesAudit.Record` from thirty-two
threads at normal priority, the gate's `MaxConnections`, on an open schedule for ninety seconds. Two
threads of another program kept two of the cores busy at normal priority, and the probe was held to
the same two. Lines were about 417 bytes, the probe ran in session 0 with no process in the
foreground, so the raise Windows gives a foreground thread whose wait ends could not occur, and
Windows Defender's real-time protection was on. The probe timed each call and sampled the queue, the
writer's priority and the file's size every 50 to 62 ms, and in the last batch the runtime's count
of collections as well. The stops were measured apart from the plugin too, by a second throwaway
program held to the same two cores with the same two threads busy, for a minute a run: a thread
above normal woke every millisecond and timed the gaps between its wakes, a thread at normal
priority made small strings as connections shaping their lines do, and a third woke every 50 ms at
the priority under test, and in a variant was handed lines at fifty a second and timed each hand-off
and how long each line waited, run once more in the desktop session by a process holding the
foreground window. `DESIGN.md` §120 is what this corrected.

| Fact | Evidence |
| --- | --- |
| **Below normal, the writer fell into writing about a line every 9.4 to 13 seconds**, after keeping up for one to ten seconds, and stayed there for up to three and a half minutes, until a catch-up of a thousand lines in under a second whose cause is not known. There was no pattern to which runs fell into it, or when | three runs at fifty lines a second, and a burst of a thousand followed by ten a second, run three times warm and once with a writer that had never written |
| **The thousand-line queue filled 21 to 30 seconds into fifty lines a second, and 9.5 seconds into two hundred**, and from then on all thirty-two connection threads were held, an arrival getting in only as a line went out | the queue sampled through the runs at fifty a second and one at two hundred |
| **The longest held call waited 96 to 151 seconds at fifty a second, and 183 seconds at two hundred**, with 37 to 71 calls a run held over a second, and 22 still held and the queue still full two minutes after the load ended | each call into `Record` timed on its own thread |
| **At normal priority under the same load nothing backed up**: the queue peaked at 2 and 11 lines, and the longest call took 34 ms, so the hold is the priority and not the disk | the runs at fifty and two hundred a second repeated with the writer raised to normal priority as it started, Windows' raise left on |
| **The cost is a cost per file call, not per byte**: the recurring 9.44 second stretch matches two calls below normal for every line, the roll and the append, each waiting about 4.7 seconds for the balance set manager | inferred from the cadence of the file's growth, and not traced |
| **A connection waiting for room leaves the processor to the other programs, not to the writer**, which below them still does not run | every connection thread held while the writer wrote a line every ten seconds |
| **A single client at its paced ten lines a second would meet the bound as well**, about 95 seconds into a run that fell behind | the burst followed by ten a second, whose queue grew from 60 to 937 lines by its 90th second, extrapolated |
| **A writer that had never written was slow before any burst**: three lines handed to it with the cores already busy took 31.6, 35.8 and 62.7 seconds to reach the file, where a burst of a thousand handed to such a writer put 955 lines in the file within 1.5 seconds | the warm-up of three runs started after the load, and a run with no warm-up |
| **The cost the lowering was there to avoid shows at normal priority with Windows' raise**: at fifty a second the median call into `Record` took 1.495 ms, against 0.004 to 0.017 ms in every other run, the woken writer running ahead of the caller and appending before the call came back; at two hundred a second, with the writer mostly busy, the median was 0.005 ms | the same timing, in the runs at normal priority |
| **Two busy threads are enough**, where the measurement of the log's writer in `DESIGN.md` §120 used four | per-core counters reading the two cores at 100% and the other ten at 2 to 14% |
| **Passes made the longest hold five to seven times shorter and did not end the holds**: from fifty lines a second up, calls were still held for 16 to 29 seconds, since a pass below normal still waited 9.4 to 20 seconds for the scheduler, as long as a single line had | runs at fifty, a hundred and two hundred a second with the build that writes in passes, priorities as before |
| **A full pass in flight holds every caller for the whole pass**, since its lines count against the bound until its append returns, and at two hundred a second passes alternated about 4 lines and about 996, each costing a full stall | the queue sampled through the same runs |
| **Below some rate between twenty and fifty lines a second, passes absorb the load**: at twenty the queue reached 427 to 617 lines and no call was held, and in every run each line handed was in the file 4 to 26 seconds after the last call, where without passes a thousand were still queued two minutes on | three runs at twenty a second, and the drain after each run timed |
| **A thread below normal priority that Windows took the processor from inside managed code holds up every garbage collection, and with it every managed thread of its process**, on cores other programs keep busy at normal priority: a thread below normal waking every 50 ms to make a 300 KB array stopped a thread above normal, timing its own wakes, once a run, for 2.3 and 2.4 seconds, and a thread below normal that only touched memory it already held, once in a run, for 7.3 seconds, each stop spanning a single collection | the second program, two runs allocating below normal and one touching held memory, its gaps over 200 ms with the collections the runtime counted across each |
| **Lowering itself is such a moment, every time**: the same thread raising itself to normal to make each array and lowering itself after stopped the process five and six times a run, for 2.1 to 9.4 seconds, each stop spanning a single collection | the second program raising its thread around each allocation, two runs |
| **At normal priority with Windows' raise turned off, a woken thread stopped nothing and still let the thread that woke it run on**: handed lines at fifty a second, the hand-off took a median of 0.021 ms and a 99th percentile of 0.026 to 0.029 ms, against 0.005 and 0.024 ms below normal and 0.024 and 0.072 ms at normal priority with the raise, and the thread reached a line in a median of 2.0 ms, 4.0 to 4.8 ms at the 99th percentile and 34 ms at most, where below normal the 99th percentile was 4.7 seconds; the longest wait of the timing thread was 17 ms with the raise on or off, and 0.2 and 3.1 seconds below normal, each spanning a single collection | the variant handing lines over, two runs each below normal, at normal priority, and at normal priority with the raise off, which the thread read back as off |
| **In the foreground as well, turning the raise off keeps a woken thread from running ahead of the thread that woke it**: with the program's window in the foreground at every sample, a thread woken for lines handed over fifty a second reached each line within 0.1 ms at the 99th percentile with the raise, and a median of 22.7 and 22.8 ms after it with the raise off, 33.4 and 34.0 ms at the 99th percentile and 46 ms at most, the hand-off taking a median of 0.005 ms against 0.025 ms with the raise | the variant run in the desktop session by a process holding the foreground window, two runs with the raise and two without, alternated, the foreground window read every 100 ms |
| **Under the probe, the writer below normal stopped the probe's own threads too, with no collection counted**: at twenty lines a second, the build that writes in passes left the sampler, above normal, without a sample for 4.3 seconds as a pass of about 400 lines went into the file, the main thread reporting the window's end 3.7 seconds late and nine arrivals finding no connection thread free before it, and the build before passes, catching up after five lines a second, left the sampler 2.0 seconds; what stopped them is not traced | the sampler's gaps over 200 ms, with the collections the runtime counted across each, in two of the three runs with the writer below normal |
| **At normal priority with Windows' raise turned off, under the same load, nothing backed up and nothing stopped**: over eight runs at twenty, fifty and two hundred lines a second, a burst followed by ten a second and a burst of a thousand alone, the queue peaked at 1 to 11 lines, no call into `Record` took longer than 1.3 ms, every line was in the file as the load ended, no stretch with lines queued and the file not growing lasted longer than 0.06 s, and the sampler's longest wait was 111 ms, against 96 ms with no other program busy | the build that runs the writer at normal priority with the raise off, two runs at each rate, one of each burst, and a run at fifty a second with nothing else busy |
| **Without the raise, the wake costs the caller a few hundredths of a millisecond, and with it more than a millisecond**: where the writer waited for each line, at twenty and fifty a second, the median call into `Record` took 0.021 to 0.024 ms, against 1.267, 1.465 and 1.510 ms for the same build with the raise left on, 0.006 to 0.009 ms below normal in the same batch, and 0.014 ms with no other program busy; where it was mostly busy, at two hundred a second and in the burst alone, 0.004 and 0.003 ms and under 0.05 ms at the 99th percentile, against a median of 0.006 ms and 4.1 ms at the 99th percentile at two hundred a second with the raise | the same timing, in the same runs, and the same build with the raise left on, twice at fifty a second alternated with two more runs without it, which matched, and once each at twenty and two hundred |

## 27. Text as KeePass's entry view shows it

**A text was believed to be shown in KeePass as it is stored, so that judging what is stored judged
all that KeePass evaluates, and a link in the pane under its entry list is evaluated as it is
shown.** Measured in KeePass 2.62 on Windows 11 and .NET Framework 4.8, for the check of what a
client may write, `DESIGN.md` §146, whose review found the first two rows and the third in part.
KeePass's own code filled the pane, `MainForm.BuildEntryDetails` and `RichTextBuilder`, over entries
made for it, and a click was a mouse message to the box, whose `LinkClicked` event names the text
KeePass is handed. `PlaceholdersAgainstKeePassTests` keeps what the check rests on.

| Fact | Evidence |
| --- | --- |
| **A link runs from one field into the next.** KeePass links everything from the beginning of a reference to the next closing brace, whichever fields stand between, and it links the URL's value where that text first turns up after the label, over as many characters as the value has, so characters that weigh nothing in a comparison stretch the link over what follows | `UIUtil.RtfLinkifyReferences` and `RtfLinkifyTexts` read in KeePass 2.62's source, and a click on a link of each kind |
| **The pane leaves out the tags for bold, italic and underlined text in an entry's notes, and `U+FFFD` everywhere, and no other character** | each letter as a tag; each character of the first plane by itself and in the twenty surroundings below; each character beyond that plane inside a placeholder; and 355,545 random texts with characters of mixed scripts inside a placeholder or a name between percent signs |
| **It shows `U+F020` to `U+F0FF` as the characters `U+0020` to `U+00FF`, and changes what follows such a character too**: of 63,421 characters put after a symbol character, 7,344 came out as the low byte of their number and 133 as a line break or as nothing | each character of the first plane by itself, and each after three symbol characters |
| **After some texts it shows a character of the East Asian scripts as two**: the two bytes a code page of that script has for it, read in another code page. The first is shown as a character beyond ASCII, the second as an ASCII character from `@` on, and as an opening brace for 194 of the 300 characters whose second byte is `0x7B` in the code page of Japanese or of simplified or traditional Chinese, and for no other character. The ASCII characters around it stayed as they were | 63,102 characters in twenty surroundings, 1,262,040 cases, of which 71,300 were shown with another ASCII character second and 747 with a brace, and 50,949 random texts of mixed scripts, 25 of them shown with a brace they do not hold, in which nothing else turned up |
| **So a text without an opening brace is shown as a whole reference to another entry**, and a click hands that reference to KeePass | read out of the pane of a KeePass 2.62 running on its own, and a click on such a link in a test process |
| **KeePass asks for the newer of Windows' two rich text boxes**, `MsftEdit.dll`, by a switch it sets as it starts, and so does a test process built for .NET Framework 4.8. A program that does neither is given `riched20.dll`, which shows a symbol character as KeePass does and none of the 300 as a brace, so a probe made without that switch measures another box | the libraries KeePass processes had loaded, `Program.InitAppContext` read, and a probe built without a target framework, which found none of the 300 |
| **The boxes of the entry dialog show a text as it is**, but for the two separators, shown as line breaks, and thirty-seven characters shown as a space | each character of the first plane through a box filled as the dialog fills it |
| **A click in KeePass's own attachment editor hands over an address with the braces in it, and in an `.rtf` file the target of a link rather than the text shown for it. It hands over no entry**, so a reference to another entry is followed in such an address, and a placeholder about the entry itself, its fields, its group, a one-time password or a new password, stays as it is | clicks on links in both kinds of box, filled as KeePass fills them; `CustomRichTextBoxEx.OnLinkClicked` and `DataViewerForm` read in KeePass 2.62's source; and addresses compiled by KeePass's own `WinUtil.CompileUrl` over a database made for it, without an entry and, for comparison, with it |

## 28. Measured facts that cost time if rediscovered

Every one of these was established by running code, and most contradict what the documentation
suggests. The code is on branches of its own, each gathering what it settled in its own
`RESULTS.md`: `spikes/tls-and-certificates` measured TLS and X.509, `spikes/build-environment`
whether the gate can fail while nothing is wrong, `spikes/revocation-merge` how KeePass merges a
database's custom data and what KeePassXC and the Android programs do to it, `spikes/entity-tags`
what a node's version could be made of, and `spikes/automation-unload` why a domain that drove
KeePass through UI automation cannot unload. Run them from **Windows PowerShell**, not PowerShell
7, which is .NET Core and answers a different question.

### Certificates and TLS

- **`X509Chain` does not pin an anchor.** `ExtraStore` plus `AllowUnknownCertificateAuthority`
  accepts a certificate from a completely foreign authority. `X509ChainTrustMode.CustomRootTrust`
  would fix it and is .NET 5 and later. A pin built on it has to byte-compare the chain's last
  element and require exactly two elements, which is what this plugin's pin did, `ChainProbe`.
  **`AnchorPin` builds no chain now**: the anchor has to be an authority signed by itself, the leaf
  has to name it in its very bytes and carry its signature, and both have to be of the one shape
  this plugin writes, anything else answered no rather than thrown, `CA.md` §214.
- **`X509Chain` goes out on the network for a certificate somebody else chose.** When the issuer is
  not in `ExtraStore`, CryptoAPI follows the `caIssuers` URLs written into the leaf before `Build`
  returns, so a peer names the address and the process fetches it. Measured at 15.0 seconds for one
  unanswered address, on a connection thread, with the request really arriving.
  `X509ChainPolicy.DisableCertificateDownloads` would forbid it and is .NET 5 and later, so on this
  framework `UrlRetrievalTimeout` is the whole of the vocabulary: zero means the platform's fifteen
  seconds, and a millisecond takes away the wait and the answer rather than the first packet.
  Measured by `AnchorPinTests` while the pin built a chain, rather than on a spike branch; the pin
  fetches nothing now, since it builds no chain:
  `AnchorPinTests.A_leaf_that_names_a_download_is_answered_without_anything_reaching_the_address`.
- **`ClientCertificateRequired = false` is what breaks optional client certificates.** Under TLS 1.3
  the server then sends no `CertificateRequest` at all, so a client holding a good certificate never
  offers one. Under TLS 1.2 it does, so testing on 1.2 and shipping on 1.3 is a silent
  authentication bypass. And `= true` requires nothing, since a certificate-less client completes the
  handshake anyway. `OptionalClientCertProbe`.
- **`SslPolicyErrors.None` is the wrong test.** A correct deployment always reports
  `RemoteCertificateChainErrors` (the authority is in no machine store) and
  `RemoteCertificateNameMismatch` (the SNI rotates). The callback ignores it entirely.
- **`X509Certificate2.Thumbprint` is SHA-1**, 40 hex characters. Admission keys on SHA-256 over
  `RawData`. `ChainProbe` prints it.
- **`new X509Certificate2(byte[])` accepts a PKCS#12, not just a certificate.** The constructor
  sniffs the blob, so 2350 bytes of password-less PFX load happily, report `HasPrivateKey` true, and
  answer `RawData` with the 676 bytes of the certificate inside. Anything keyed on the digest of
  what it stored therefore has to take the digest of `RawData` after parsing and refuse a
  disagreement, or a record admits a certificate whose stored bytes nobody ever checked and quietly
  carries a private key besides. `AdmissionRecord` does exactly that; measured by feeding a PFX to
  the byte constructor on .NET Framework 4.8 and printing all three numbers.
- **`X509Certificate2.NotAfter` cannot hold a certificate that never expires.** RFC 5280 writes
  "no well-defined expiration" as `99991231235959Z`, and Bouncy Castle encodes it exactly so, as
  `CertificateRequest` did. Read back, `NotAfter` converts to local time, and ahead of UTC that
  moment falls in the year 10000, which no `DateTime` holds: the value that comes back is
  `DateTime.MaxValue`, which converted back to UTC is up to fourteen hours early, and nothing
  throws. Measured in this machine's own zone as well as in simulated ones. The client's half is
  the same fact: `cryptography` reads the value exactly, and moving that `datetime` into a zone
  ahead of UTC raises `OverflowError`. A hundred years, the fallback the operator named, is read
  exactly by every reader on the path in every zone tried. `LongLivedCertificateTests` on this
  side, and `test_an_authority_and_a_host_good_for_a_hundred_years_are_accepted` on the client's.
- **Never parse a SAN with `X509Extension.Format` or `GetNameInfo`.** `AddDnsName` accepts text that
  renders as a URI claim, the labels are localized, and `GetNameInfo` returns one entry. Read the
  ASN.1 tags: `0x86` URI, `0x82` dNSName, `0x81` rfc822Name. `SanProbe`. **The plugin reads
  none**: it writes the profile claims and the responder marker, and the marker is for the peer to
  read, `CA.md` §208. Its tests read what the authority wrote through Bouncy Castle's
  `GeneralNames`, which is what wrote it.
- **There is no RFC 5705 exporter** on .NET Framework, but
  `TransportContext.GetChannelBinding(ChannelBindingKind.Endpoint)` works on both sides under TLS 1.3
  and both agree. Take the application-data portion by its documented offsets, not the whole blob.
  `ChannelBindingKind.Unique` returns something under TLS 1.3 where tls-unique is undefined; ignore
  it. `BindingProbe`.
- **The SNI needs two labels.** 64 hex characters exceed the 63-octet DNS label limit.
- **Bouncy Castle turns whatever a server callback throws into a fatal alert.** Its record layer
  catches every exception on the way through and raises a `TlsFatalAlert` made from it, so a defect
  in the plugin's own handshake code reaches the connection thread looking exactly like a peer
  whose handshake failed, and was logged at `Info` as one. `GateTlsServer` keeps the first
  exception its callbacks throw, in `Failure`, and the listener counts a handshake that failed with
  one as an incident.
  `GateListenerTests.A_handshake_this_side_fails_is_counted_rather_than_put_down_to_the_peer`.
- **A `TcpClient` closed before its stream is taken answers `Client` with null.** `Dispose` clears
  it on .NET Framework 4.8, so the timeout setters then throw `NullReferenceException` and
  `GetStream` reads `Client` again: a lock closing an accepted connection before its thread's first
  line was counted as a defect. `GateListener.Opened` reads the socket once, and null is a
  connection that ended.
  `GateListenerTests.A_connection_closed_before_its_thread_starts_is_one_that_ended`.
- **Under TLS 1.3 a refused handshake's alert can lose the race to the reset behind it.** The gate
  refuses and closes with the client's request unread, so the client's first read after the
  handshake meets either the alert or the reset: a client half a second late to read lost the alert
  five times in five. A test that asks why a handshake was refused reads the gate's log, never what
  the client read, which is how `GateListenerTests` asks it of a handshake refused to
  `BouncyCastleGateClient`.

### KeePass's data, its files and its merges

- **Reading the plugin's store at every hold costs a walk of every entry with its history.**
  Through the real router and vault over ten thousand entries: 3.5 ms for a hold without history
  and 21 with ten history items on each, a listing of every entry 39 and 86. A version is kept
  checked between holds by the very string objects it holds, which is right only because KeePass
  replaces a string's object when its text changes and changes none in place, which
  `KeePassContractTests` pins. **And a file can bring a key for each of its entries**, since a key
  is found by passing under itself: asked of every version under every key, a thousand such
  entries took nineteen seconds a reading, so past `StoreFormat.MaxKeys` nothing is judged and the
  store is split. `StoreReadingCostTests`, explicit, `StoreReadingBoundTests`, and `FINDINGS.md`
  section 22.
- **A KeePass merge of `PwDatabase.CustomData` visits the source's keys and no others, and never
  reads a value.** `PwDatabase.MergeInDbProperties` is the whole of it, run at the end of every
  `MergeIn`, which is File then Synchronize and File then Import alike. So no method removes a key
  the target holds, a removal travels nowhere, and a key that is only ever added and never changed
  survives every KeePass merge, whatever the clocks read. `CustomDataMergeRuleTests` pins what each
  method does with a key both sides hold, against the pinned KeePass, and `spikes/revocation-merge`
  holds the probe that measured every method in both directions and with the times lost on either
  side.
- **KeePassXC keeps the plugin's keys when it saves and replaces them when it merges.** Measured on
  `spikes/revocation-merge` from 2.4.1 to 2.8.0: a save keeps every key and value and usually drops
  the per-key times, and from 2.4.2 a merge hands the database it merges into the other copy's
  custom data whole, whenever that copy was read in a later second. Reading the source got the save
  wrong once: KeePassXC decides the version a file is written as from the rest of the tree, and the
  times on the database's own custom data do not count toward it. CA.md §204 states what all of
  that does to a paired database.
- **A save in KeePassDroid 2.7 deletes the custom data of every group and entry, and a save in
  KeePassDX 3.2.0 or 3.3.0 that of every group**, moving no modification time, so nothing on the
  node shows that it went. Measured with the rules that were kept there while a rule was a key
  of a node's custom data, on `spikes/revocation-merge` in an emulator of Android 11, beside
  Keepass2Android 1.15-r6 and 1.08d-r5 and KeePassDX 4.5.8, whose saves keep it. No save and no
  merge in any of them removed a key from the database's custom data. CA.md §204 states what
  their saves and merges do to a paired database, and a rule is a record of the store now.
- **KeePass keeps a protected attachment through whatever cipher stands when it last read
  it.** `ProtectedBinary.ReadData` decrypts the buffer in place under the object's lock and
  encrypts it again, through Windows' protection of process memory, or through the cipher a
  plugin set as `ProtectedBinary.ExtCrypt` if any stands then, and a save reads every
  attachment. So how an attachment is kept is read at every use and never remembered:
  `StoredBinariesTests.An_attachment_is_read_in_place_or_through_KeePass_by_how_KeePass_keeps_it_at_that_moment`.
  And at every piece of a read, since no lock is held while a piece is written to a peer:
  `An_attachment_KeePass_comes_to_keep_another_way_between_two_pieces_is_read_on_through_KeePass`.
- **Windows decrypts a piece of protected memory on its own, but for its first block.**
  `ProtectedMemory.Unprotect` on a copy of a piece of a buffer protected whole gives the right
  bytes in every block after the first, since the protection chains sixteen byte blocks, and
  the right bytes throughout once the block ahead is decrypted with the piece. Microsoft
  documents only the whole buffer.
  `KeePassContractTests` pins it, in
  `Windows_still_decrypts_a_piece_of_protected_memory_alone_once_the_block_ahead_is_decrypted_with_it`.
- **A locked document's close carries no path, and the document is what still knows it.** The lock
  ran `PwDatabase.Close` already, which resets the connection, so both `FileClosingPre` and
  `FileClosed` announce that document with an empty path. `PwDocument.LockedIoc` is where KeePass
  moved the file it was locked from, reachable through `MainForm.DocumentManager.FindDocument`.
  Anything that fills the gap from a single remembered string instead names whichever database last
  closed with a name. `MainWindowDatabasesTests` drives the four handlers in KeePass's own order.
- **`ProtectedString.ReadString` ends KeePass's protection of the value it reads.** A protected
  string a file was loaded with holds encrypted bytes; `ReadString` decodes them, keeps the
  string in `m_strPlainText` and lets the bytes go, so the value is in memory in the open for as
  long as the entry is loaded, and a `ProtectedString` made from text keeps that text whatever
  its flag. `Length`, `ReadUtf8` and `Equals` work on copies and leave the object as it was. So
  nothing in the plugin calls `ReadString` on a protected string or makes such a string from text:
  `StoredStrings` reads a protected value a piece at a time from the bytes KeePass keeps for it,
  `m_pbUtf8`, and with `ReadUtf8` only on a KeePass that keeps a value otherwise, and hands
  KeePass a protected value as bytes, and the digest a tag takes a protected value by is taken
  the same way, `NodeTags.DigestOf`. A title or a URL is read only by a listing that shows it:
  `VaultEntry.Title` and `Url` read when first asked, so describing an entry to find its node
  reads neither. KeePass's own save reads with `ReadString` each of an entry's five own strings
  that the database's setting for the name leaves unprotected, whatever the string's flag.
  `ProtectedInMemoryTests` asks the object's own field after each read and each write route it
  sends, and `KeePassContractTests` pins what each member does to it.
- **KeePass tells two database paths apart by lowering them in the current culture**,
  `Trim().ToLower()`, so under a Turkish culture `I` and `i` are different letters and two paths
  differing only there are two databases. A path matched against one of KeePass's has to be
  compared the same way, which is `KeePassPaths`, taking the culture of KeePass's own thread once;
  `OrdinalIgnoreCase` would join what KeePass keeps apart.
  `LockInRealDatabaseTests.Two_spellings_KeePass_keeps_apart_are_kept_apart_here_too`, under tr-TR.
- **KeePass's dictionaries look a key up in the culture of the thread asking, and only KeePass's
  thread runs in KeePass's.** Custom data, an entry's strings and its attachments are
  `SortedDictionary` trees under the default comparer. `MainForm` sets its own thread's culture
  from the language file, while a pool thread keeps the regional format's, because KeePass.exe
  declares no target framework and .NET Framework then lets no culture flow to a new thread or a
  pool item. So a tree KeePass's thread sorted is searched in another order, and a key that is
  there is missed wherever the two cultures order something on the way to it differently: Danish
  sorts `aa` after `z`. An untranslated KeePass sets no culture, which is why the end to end tier
  never meets it. `GateListener` serves every connection in the culture of the thread that made
  it. `KeePassContractTests.A_dictionary_still_finds_a_key_only_in_the_culture_it_was_sorted_in`
  pins the miss, and
  `GateListenerTests.A_connection_is_served_in_the_culture_of_the_thread_that_made_the_listener`
  the listener.
- **`MainForm.SaveDatabase(db, null)` saves a named database**; `UIFileSave` saves whichever document
  is active. Pairing names its database, so it uses the first. Neither reports anything, so a write
  is believed only after reading the record back and finding `PwDatabase.Modified` false. **And
  `Modified` is not enough on its own**, see "KeePass's save reports nothing to its caller" below:
  the file is hashed back as well.
- **KeePass hands an earlier version of an entry over with no parent group.** A revision read
  from the file is put into the history of its entry and given no parent, measured on KeePass
  2.62, so the entry dialog opened on it holds an entry from which nothing above can be reached:
  a walk up from it ends at once, and a tab read through it shows no rule from a group above.
  The entry of the revision's identifier, found in the database, is the node that stands in the
  tree. `NodeDialog` reads the tab of an earlier version through that entry, and
  `GrantEditorInRealDialogsTests.An_earlier_version_read_from_the_file_shows_every_row_the_entry_shows_as_the_rules_stand_now`
  holds it.
- **KeePass compares placeholders without case in .NET Framework's terms, which are not Python's.**
  `OrdinalIgnoreCase` and `char.ToUpperInvariant` leave the Turkish i with no dot, U+0131, and the
  long s, U+017F, as letters of their own, so `{TITLE}` spelled with the first is no placeholder to
  KeePass and a reference searching by it is no reference, while Python's `str.upper` turns both
  into ASCII and would have followed them. A `ü` and a `Ü` are one letter to both. So
  `pykeepassgate.refs` compares ASCII without case and refuses a placeholder that matches a name only
  beyond it, rather than guess at .NET Framework's tables. `ReferenceVectors.json` holds the cases,
  made by KeePass itself.
- **KeePass's modification time is not a version.** `Touch` stamps `DateTime.UtcNow`, which steps
  every 0.5 to 1.5 milliseconds here, so a thousand changes back to back shared their times in
  every pair; a KDBX 4 file keeps whole seconds, so every time moves across a reload; a synchronize
  takes the other copy's strings at an equal time and leaves the time alone; and a move stamps only
  `LocationChanged`. `FINDINGS.md` has the table, `NodeTagsTests` drives the merge and the
  reload, and `spikes/entity-tags` holds the probes.
- **The name of a custom icon takes a file from KDBX 4.0 to 4.1**, and so does its modification
  time. An icon with neither leaves the file at 4.0. `EntryIconInRealDatabaseTests` compares each
  condition of `KdbxFile.GetMinKdbxVersion` with the version in the file KeePass 2.62 saves.
- **KeePass's icon picker stores no picture as it came.** It decodes the file and encodes it as a PNG
  again: a PNG of 37,077 bytes became 37,080, and even a picture that had been through it once came
  out with other bytes the second time. So a digest of an icon the operator added matches no file.
- **Edit Entries keeps a custom icon named `(Multiple values)` in the open database** where the
  icons of the selected entries differ, and takes it out as it closes. A save in between writes it,
  and the file is KDBX 4.1. After a Cancel the database is not modified, so the icon is still there
  when the file is opened again, unless another save followed. `VaultWritesUnderDialogsTests`
  refuses the save.
- **KeePass takes any bytes as the picture of a custom icon** and draws 16 by 16 transparent pixels
  where they are no picture, with no exception. `KeePassContractTests`.

### KeePass's thread and its dialogs

- **KeePass's managed Argon2 waits on the CLR thread pool from KeePass's own thread.** Without its
  native library, or with native key transformations turned off, `Argon2Kdf.FillMemoryBlocks`
  queues every lane with `ThreadPool.QueueUserWorkItem` and blocks the caller on them without
  pumping, and the caller is KeePass's thread, in every save and every unlock. The pool hands out
  as many threads at once as there are processors and adds about a thread a second past that, so
  connections served from it left a save waiting on threads they held: thirty-one writes froze the
  first save for seventeen to twenty-two seconds, and on four processors answered some of them
  `503 busy`. `GateListener.Started` serves each connection on a thread of its own for that reason.
  `GateListenerTests.Connections_that_send_nothing_leave_the_thread_pool_free`.
- **KeePass's own two busy signals give no sign of an ordinary dialog.**
  `MainForm.UIIsInteractionBlocked` is raised only through `UIBlockInteraction`, whose callers in
  2.61.1 are save, save as, opening a database, search, the Find menu's reports, duplicate entry
  removal, the status dialog and logger, the shell command action and file search.
  `MessageService.CurrentMessageCount` moves only for message boxes, task dialogs, triggers,
  `PerformExport` and the secure desktop. An open `DatabaseSettingsForm`, or any plain dialog,
  raises neither: read off the IL, and a host probe holding the settings dialog open read a count of
  zero. So the writer's refusal of a write inside an operation KeePass is running covers no ordinary
  dialog, and the dialogs that write back are covered by `GroupDialogs`, one at a time.
  `KeePassContractTests` pins both calls, and a save raising the first and an export the second, in
  `The_main_window_still_reports_whether_it_has_blocked_itself` and
  `An_export_still_shows_in_the_count_of_windows_KeePass_is_waiting_on`. **Nor do they give any sign
  of XML Replace**, under Tools then Database Tools, which merges into the live database with
  KeePass's progress window as its status logger, pumping on every step, and raises neither: a group
  created under the root there makes the merge throw out of `ApplyDeletions`, after the write's own
  save. So there is a third signal, the plugin's own: `GroupDialogs.Working` answers whether
  KeePass's `StatusProgressForm` is open, for any database, and the writer asks it after the two.
  `VaultWritesUnderDialogsTests` drives the real window and the real merge, registering the window
  by hand since it is never shown, and `KeePassContractTests` reads off the IL that the window
  registers itself as it loads and that XML Replace merges under it.
- **A synchronize shown in KeePass's status dialog pumps before it blocks interaction.**
  `OnDemandStatusDialog` constructs the progress window, which registers itself and pumps as it
  starts logging, and raises `UIBlockInteraction` only after; KeePass uses it with
  `ShowImportStatusDialog` set and for anything that runs before its main window has loaded, such
  as a synchronize a trigger starts as the first database opens. A call posted at `FileOpened` is
  delivered there, with the window up and no block, so the authority chooser's question waits on
  the writer's whole answer about KeePass, `GroupDialogs.Working` included.
  `AuthorityChooserInRealDatabaseTests` pins the waiting, and `FINDINGS.md` section 21 holds the
  measurement.
- **KeePass runs a periodic trigger under a dialog it does not know about.**
  `MainForm.OnTimerMainTick` raises `TimePeriodic` whenever `GlobalWindowManager.WindowCount` is
  zero, where a dialog the plugin does not register leaves it: a synchronize ran under the
  standing authority chooser and brought a third authority, which is why an answer carries the
  authorities its dialog listed and is refused for any other set.
  `AuthorityChooserInRealDatabaseTests` drives an authority arriving under the question, and
  `FINDINGS.md` section 21 holds the measurement.
- **A modal dialog's `FormClosed` is raised by the dialog's own loop, never by a pump running under
  it.** A press on OK that arrives while `Application.DoEvents` pumps under a modal dialog is
  handled inside that pump, as the button's click, and `FormClosing` and `FormClosed` are raised
  only once the pump has returned to the dialog's loop. A close that arrives as `WM_CLOSE`, from the
  close box, Alt+F4 or `Form.Close`, raises `FormClosing` inside the pump and `FormClosed` after it.
  A save of the plugin's own pumps under the settings dialog while a pairing lands, so what the KPG
  tab does at that dialog's OK always runs after such a save, and the writer's guard against a write
  inside a save never meets it. Read off the code alone, such an OK looked refused there, with the
  dialog closing as accepted.
  `ModalDialogCloseTests.A_modal_dialog_s_close_is_raised_only_once_a_pump_under_it_has_returned`
  holds the fact over a plain modal form, and
  `TabOkBesideOwnSaveTests.The_tab_s_OK_pressed_inside_a_pairing_s_save_is_made_once_that_save_has_returned`
  the sequence over the real writer and a real database, with the tab on a plain modal form,
  since KeePass's settings dialog cannot be shown outside a running KeePass.
- **A read on a connection thread misses what KeePass's thread is moving, and cannot tell.** A
  lookup of the last group in its list missed it 20,762 times in two million while the list was
  changed on KeePass's thread, a sweep met a slot a removal had emptied and threw inside
  KeePassLib, and asking `List<T>` for its version caught almost none of it, because the version
  moves after the size. Holding KeePass's thread still for the read, in a turn of its own, missed
  nothing. `KdbxVaultTests.A_read_meets_a_tree_standing_still_while_KeePass_changes_it`, and
  `AclInRealDatabaseTests.A_walk_held_still_finds_a_seal_while_KeePass_moves_the_tree_around_it`
  for the rules.
- **A posted message goes ahead of the operator's input and of every timer.** Windows hands out a
  posted message before input and makes a timer's message only once nothing else is queued, and
  WinForms runs every queued `BeginInvoke` callback in one go. Thirty-two threads each posting a
  turn delivered one of sixty mouse moves in three seconds, and turns that let input through by
  asking first still held a timer off for six hundred milliseconds, which is what KeePass's
  inactivity lock runs on. Started on `Application.Idle`, which comes after all of them, the same
  turns left every timer on time. `UiThreadTests.KeePass_s_timers_keep_their_time_under_a_stream_of_work`.
- **`Application.Idle` is never raised inside `Application.DoEvents`**, and KeePass's save, its
  merges, XML Replace and its export all pump through `DoEvents`, read off its IL. So a turn that
  starts only on Idle never starts inside one of KeePass's own operations, where a posted write was
  delivered and had to be refused. A loop that is not WinForms', a message box's, never raises Idle
  either, which is why a read also starts on a fallback timer and a write does not.
  `UiThreadTests.Work_waits_for_KeePass_s_thread_to_be_idle_and_never_starts_inside_DoEvents`.
- **A native dialog on a thread is a visible window of class `#32770`**, a message box, a task
  dialog or a file dialog alike, and a WinForms form never is. Any thread can find one with
  `EnumThreadWindows` in about twenty microseconds without asking the thread anything, which is
  how a write under one is refused at once rather than after its timeout.
  `UiThreadTests.A_message_box_on_KeePass_s_thread_is_reported_before_anything_is_queued`.

### WinForms

- **A `ToolStripDropDown` must not be disposed inside its own `Closed` handler.** That event is
  raised while WinForms is still delivering the click or keystroke that closed it, and disposing
  there disposes the control whose event is running: the next message reaches
  `ToolStripDropDown.SetVisibleCore` through `ToolStripManager.ModalMenuFilter` and throws
  `ObjectDisposedException` **into the message loop**, where no handler on the page can see it and
  KeePass answers by closing the dialog. Rebuilding the grid underneath and restoring the dialog's
  `AcceptButton` were deferred with it for the same reason. `GrantPanel.Finish` defers all three
  with `BeginInvoke`, and `GrantPickerTests` reproduces the dispose's crash on a real shown form:
  revert that deferral and the test host dies rather than the assertion failing. The other two have
  no reproduction: moved back into the handler, neither fails a test, a picker closed by a posted
  press elsewhere or a posted Enter included. **And a dropdown can outlive the window it is about.**
  A dialog closed in code under an open picker, by a close another program posts it, goes first,
  and WinForms closes the picker at the next change of activation, after the panel and its window
  have gone. The work, with no window to post to, ran at once then and disposed the dropdown inside
  `Closed`, and KeePass showed its fatal error and ended. The dropdown still has a window of its
  own there, so `Finish` posts to that. Disposing it as the panel goes is no alternative: a
  dropdown disposed while open stays on `ModalMenuFilter`'s list, which closes it at that change
  of activation all the same and throws in the same place. `GrantPickerTests` closes a window
  under each picker and then shows the next.
- **A menu holding nothing but its items owns Enter and Escape while it is open**, which a dropdown
  hosting a list does not. Enter clicks the highlighted item, or does nothing when none is, Escape
  closes it, and the dialog's accept button and its own `ProcessDialogKey` see neither. Its
  `ItemClicked` is raised before its `Closing` and `Closed`, and the item's own `Click` after them,
  and a press outside it closes it and is then delivered to whatever it landed on. **And it must
  not be closed by code before its window goes**: the next window's menu then closed the moment it
  opened, as an `AppFocusChange`. `SplitButton` leans on all of it, and `SplitButtonTests` drives
  the first three through a real message loop. The fourth is a rule rather than a test: nothing in
  `SplitButton` closes its menu by code, and the fixture closes every menu it opened with Escape.
- **A single line `TextBox` never raises `KeyDown` for Enter on a form with an `AcceptButton`.**
  `IsInputKey` is false for it, so `PreProcessMessage` hands the key to `Form.ProcessDialogKey`,
  which clicks the accept button and swallows the message: the box's own handler never runs, and
  `Handled` and `SuppressKeyPress` inside it are never consulted. A control claims the key as its
  own through `PreviewKeyDown` and `IsInputKey`, which is the only thing that works here;
  `SuppressKeyPress` takes the beep away and nothing else. Measured on KeePass's own
  `DatabaseSettingsForm`, which does set an accept button and overrides none of the preprocessing.
  `ProfileListTests.Enter_on_a_dialog_with_an_accept_button_adds_the_name_rather_than_pressing_it`
  posts the key through a real message loop, which is the only way to see this: a test that calls
  the handler directly passes either way.
- **A `DataGridView` takes Enter on every row and Escape on its empty line as its own input.**
  On .NET Framework 4.8 Enter moves the current cell down a row, and Escape on the line for a
  new row ends an edit that no read only cell ever began, so on a dialog with an accept and a
  cancel button Enter never presses OK while the keyboard stands on the table, and Escape
  leaves the dialog open once the empty line was pressed. `DialogGrid`, which the table of the
  grant editor and the lists of the KPG tab are, hands both keys to the dialog: Escape through
  the grid's own handling of a dialog key, and Enter by pressing the accept button. While a
  mouse button is held Escape stays the grid's, which ends the drag of a column's edge with it.
  `GrantPickerTests` holds it on a shown form, in `Escape_after_a_press_on_the_table_presses_the_dialog_s_Cancel` and
  `Enter_after_a_press_on_the_table_presses_the_dialog_s_OK`, and `ListGridTests` for the lists.
- **KeePass's dialogs scale, and by more than the text does.** They are `AutoScaleMode.Font` against
  `AutoScaleDimensions` of 6 by 13, so a larger system font makes a larger dialog: the settings
  dialog's own first page goes from 449 by 314 at font height 13 to 599 by 410 at 16, 674 by 482 at
  19 and 974 by 628 at 26. A page that fits at one scaling therefore fits at all of them, and a test
  that grows the text while holding the room is measuring something that cannot happen. Two cases do
  happen: a window of ours that does not scale while its contents do, which is what a fixed
  `ClientSize` with no `AutoScaleMode` buys, and a page put on a dialog after the dialog has scaled,
  which nothing scales unless told to: `TabPageInjector` scales each one by its dialog's own factor
  as it attaches it. `GateTabFitsTests.Everything_still_fits_when_the_display_is_scaled`.
- **`Button.PerformClick()` does nothing on a form that was never shown**, silently. A button's
  action is public on the form, as it is on the tab, so tests reach the decision rather than the
  control.
- **A control made visible before its parent has a window gets a window of its own at once**, and
  when the parent's arrives WinForms moves the control in `Controls` to where its window lands,
  straight after the last sibling that already had one. Docking and flow order read `Controls`, so
  they change with nothing in the code having asked: the two lines under the clients list swapped
  places that way. `ClientList.OnLayout` puts its children back before docking reads them.
- **GDI+ answers a font family it does not have with Microsoft Sans Serif**, and reports nothing. A
  font asked for by name is checked by name afterwards, which is how `AuthorityPanel.CodeFont`
  settles on Consolas where it is installed and a monospaced family where it is not.
- **`ToolTip` reads a tip right to left whenever the top-level form does**, whatever the control
  under the pointer is set to, so a tip on a panel pinned left to right is still drawn right to left
  under a right-to-left translation. `Tooltips.Wrapped` marks both ends of every line left to
  right, and `TooltipsTests` pins the flag and the drawing.

### UI automation and captured windows

- **A control with an `AccessibleName` reports that to UI automation as its name**, in place of
  its text. That is why the desktop tests point at a control by its `AutomationId`, which comes
  from `Name` and is ours: with the lookup keyed on the identifier, `AccessibleName` is free to
  be the phrase a screen reader should say, and is set only where a control has no text of its
  own to carry it. Keying the lookup on the name instead is what made the two collide.
- **UI automation's proxy for a Windows button reads its help off the tooltip's window, cut
  after 127 characters.** A check box is a Windows button, so whatever its accessible object
  answers as its help, a client of UI automation is handed the text of the tooltip window, with
  the tooltip's line breaks and direction marks in it, and no more than 127 characters of it.
  Nothing set on the control changes that reading. The whole text is on the accessible object,
  which is where a test has to ask for it:
  `GrantPickerTests.The_box_s_accessible_object_answers_the_whole_of_its_tooltip_as_its_help`.
  A cell of a `DataGridView` is no button, and its help arrives whole.
- **A caret cannot be hidden from another process, and both calls report nothing about it.**
  `HideCaret` hides a caret only if a window in the **calling process** owns it, and `DestroyCaret`
  destroys one only under the same condition; `AttachThreadInput` shares an input queue rather than
  ownership, so it does not bridge that. Both return as though they had worked. Moving the focus to
  a control that draws no caret does work, and UI automation can do that across the boundary. Do not
  ask the window which control that is: a `NumericUpDown` publishes no editable child, so its row
  answers as a focused `Pane`, while a grid cell does publish as a focused `Edit` and would be moved
  off a picture that was already steady. The caller names the control.
- **UI automation's managed client leaves a thread no AppDomain can unload.** The first walk into
  a window's controls loads the client-side providers into the domain that asks, and their
  `WinEventTracker` starts a queue on a background thread waiting in native code with no timeout
  and no way to be told to stop, so `AppDomain.Unload` gives up on it after fifteen seconds. NUnit
  unloads the test assembly's domain at the end of a run, which is why every end to end run ended
  with "Exception encountered unloading application domain". `ClientSideProviderQueue` ends the
  thread once the last fixture in the `Live` namespace has finished, through the queue's own way
  in, and `ClientSideProviderQueueTests` pins the framework's private names it reaches for, in the
  host tier. The run passes either way, exit code and counts alike, so `build.ps1` reads the
  engine's warning out of `live.trx` and refuses the run that carries it, whatever thread was left.
  An empty set of client-side providers does not prevent it, and was measured not to;
  `RunConfiguration.DisableAppDomain` does, and costs `GrantTabFitsTests` its themed child domain
  for the whole assembly or the end to end runs the test host's binding redirects for them alone.
  `spikes/automation-unload` holds the probe and the numbers.
- **`WM_SETTEXT` reaches a `TextBox` and not a `Label`.** A label paints from its managed `Text` and
  never reads the window's, so writing to one from outside changes nothing and reports success.
  Three of `Steadied`'s four substitutions were labels and had never once taken effect; what kept
  those pictures reproducible was the authority being written down rather than the writing. Settle
  a value at its source, and where that is impossible cover it with `Redacted` rather than trying
  to type over it.

### The toolchain

- **CodeQL takes some comments for suppressions that do not look like one, and ignores some that
  do.** A Python comment that is `noqa` with no codes after a colon suppresses every rule on its
  line, and an `lgtm` at the start of a comment or after a `;` every rule on its line and the next.
  A rule named in another case, a list of two in one bracket, a marker after a statement on its
  line, and one in a `/* */` over several lines suppress nothing, while spaces inside the brackets
  are trimmed and the keyword is read in any case. Measured against CodeQL itself, whose answers
  `tests/vectors.json` of `mfrnd/suppression-review` records. The measurements of GitHub's review
  threads and alerts are in that repository's `docs/github-behaviour.md`.
- **`dotnet test` with a filter that matches nothing exits 0**, having run nothing, and its trx
  counts nothing. A gate that believes the exit code is green over an empty run, so `build.ps1`
  reads each tier's trx and refuses one in which nothing executed, `Assert-Executed`.
- **Dependabot's NuGet discovery evaluates every project with `DesignTimeBuild=true` and runs
  `ResolveAssemblyReferences`**, with no KeePass anywhere near it (`dependabot-core`'s
  `DependencyDiscovery.props` and `.targets`, read at `650f2836`). So a check that stops a build
  without the pinned KeePass has to stand down there, or every project's discovery fails and
  Dependabot falls back to reading versions out of the XML: `RequireKeePassDevDir` asks
  `DesignTimeBuild` in the plugin's project and in the host tests'. Measured with MSBuild run the
  same way and with real builds, with and without KeePass: only the evaluation passes without it.
- **`File.Delete` and `File.Move` open for backup, so an enabled backup or restore privilege
  passes every ACL with them**, and Git Bash run elevated enables both in every process it starts.
  Making a file asks for no such thing, so in a directory sealed against removing and adding the
  audit set its file aside and then could not make the next file. `PluginFiles.SetAside`, which
  the audit and the plugin's log both roll through, renames through a handle opened for the right
  to delete and no other, which Windows holds to the ACLs either way. A test of an ACL that fails
  only when started from Git Bash is meeting this. `FINDINGS.md` has the measurement, and
  `BackupPrivileges` is for a test that needs the privileges.
- **Windows PowerShell 5.1 passes an argument ending in a backslash so that the backslash escapes
  the closing quote.** `-p:KeePassDevDir=C:\Program Files\KeePass\` reaches `dotnet` as one
  argument that swallows the `--nologo` after it. `Resolve-KeePass` trims a trailing separator for
  that reason, keeping it only on a drive root.
- **`ContinuousIntegrationBuild` maps nothing outside a git checkout.** The SDK builds the `/_/`
  path map from the source roots its git support reads out of `.git`, so in a source download or a
  `git archive` the switch is set and every full path is compiled into the plugin and its symbols.
  `build.ps1 -Task Package` asks git for the top of the repository first and refuses anything else,
  and refuses a tree with uncommitted changes, since the plugin reports HEAD's commit as the one it
  was built from.
- **C# 13 is available, and the packaging is why.** A `.plgx` would be recompiled by KeePass's
  in-box CodeDOM provider, which caps the language at C# 5. This ships a plain DLL and escapes that
  entirely; the probes are conservative only because `Add-Type` compiles them. A feature that needs
  the runtime's help, such as a default interface method, still does not compile for `net48`.
- **NUnit 4.6 needs C# 13, and neither its package nor the compiler names it.** It adds an
  `Action` overload beside every `TestDelegate` one, on `Assert.Throws`, `DoesNotThrow`, `Catch`
  and `That`, and marks the new ones `OverloadResolutionPriority(1)`. A language before 13 ignores
  the attribute, so a lambda matches both and every call is `CS0121`.

### The trap that shaped the design

**Two dialogs take a copy of custom data and write it back, and the second is easier to miss.**

**`GroupForm` takes a copy of a group's `CustomData` when it opens and writes that copy back on OK.**
A value written to the live group therefore **survives Cancel and is destroyed by OK**, silently and
completely.

Two consequences here. The admission record is checked on every connection precisely so that losing
one to an entry deleted by hand makes the certificate inert rather than invisible and irrevocable.
And **testing any `CustomData` work means pressing OK, not just looking**: make the change, press
OK, reopen the dialog, and only then believe it. Do the same after saving and reloading the file,
because those are two different failures.

**Nothing of the plugin's is on a group or an entry any more**, so the group and entry dialogs'
copies hold nothing of it: a rule is a record of the store, STORE.md §617, and the grant editor
writes into no copy. The hazard stays a fact about KeePass, kept measured by
`SnapshotHazardTests`, and it is the reason for that.

**`DatabaseOperationsForm`, under Tools then Database Maintenance, does the same to
`PwDatabase.CustomData`**, where this plugin's own keys lived until every one of them became an
entry of its store, the standing answers to a renewal last. Worse in two ways than the group
dialog. Its write-back is conditional on the key count differing rather than on anything the
operator did, so a key landing while it is open is destroyed with the Plugin Data tab never
opened. And the copy is written back as the dialog closes, whichever way it is closed: its single
button, which is both the accept and the cancel button, Enter, Escape, the close box and Alt+F4
alike, so there is no way to decline it. Nothing of the plugin's is in that dictionary, so the
hazard that made the plugin refuse to write while the dialog stood open is gone with the custom
data. **Nothing is refused under it, and `GroupDialogs` does not watch it**, which reverses a
refusal of a pairing, a renewal, a certificate given up and a standing answer to a renewal kept
for a reason of their own: its buttons delete history items and deletion records, and a press of
a button can be handled inside a save of the plugin's own, since that save pumps messages.
Measured through the window's own handlers at every point the save pumps
(`MaintenancePressInsideASaveTests`) and with the pointer in a real KeePass: every write landed and
the store stayed whole, and the press that damages, history deleted while a record counts by its
history, damages before any write, refused or not. STORE.md §626.

**A dialog that is adding something is about a group it does not hold**, which a watch keyed on the
node a dialog holds cannot see. Add Entry and the TAN wizard put what they made into their group
only on OK, so that group is empty while they are open and an API removal would pass. So
`GroupDialogs` also notes the group Add Entry will fill, and the vault answers `503 busy` to its
removal; under the wizard every write is refused, `DESIGN.md` §124. Edit Group holds nothing about
what is inside, so creating under it stays allowed.

**Three commands of KeePass's keep something in the open database only for as long as their window
is open**, and take it back without marking the database as modified: Edit Entries its icon, Add
Group the group it adds to the tree before the dialog opens, and Generate Password the entry it adds
before the window that collects entropy, which it takes out again where no password could be made.
Read off KeePass 2.62's code, over every place that changes the tree, the custom icons or the root
group of an open database. An export swaps the root group, and the master key where another is asked
for, and raises the message count for all of it; an import, the icon picker and a change of the
master key mark the database; and printing works on a clone. So a save under one of the three writes
what is then taken back, `DESIGN.md` §124. `KeePassContractTests` and
`VaultWritesUnderDialogsTests`.

Equally load bearing: **KeePass's save reports nothing to its caller.** `MainForm.SaveDatabase` is
`void`, shows its own warnings, and leaves the caller no way to ask whether anything reached the
disk. The only signal it gives is `PwDatabase.Modified`, which a successful save clears, so that is
what a write is believed on. Every write waits for its save on KeePass's thread and reads back what
it wrote, pairing's among them rather than pairing's alone as this document once stated, and it
waits for a turn from the one queue on that thread, with a bounded wait, never `Invoke`, which has
none. `DESIGN.md` §119 explains why that wait is safe.

**`Modified` alone turned out to be too generous, and a write is now believed on two things.**
KeePass clears the flag from what it did in memory, so a save that wrote the file and then failed
its own verification, or never reached the disk at all, still reads as done. So the file is hashed
back against `PwDatabase.HashOfFileOnDisk` after every save, and a disagreement answers
`500 not verified`, which is deliberately not `500 not saved`: the second has been taken back out,
so a retry duplicates nothing, while the first has not, because nothing knows whether the file holds
the change. The same asymmetry decides the null case: `Asking` lets an unreadable file through
because the next save is about to put it back, and the check after the save refuses it, since a
commit that got as far as deleting the old file is exactly the unreadable case.

## 29. The branches that keep the measurements

The code behind a measurement lives on a branch of its own, which is never merged.

**The code that compared the HTTP libraries is not on any mainline branch.**
`spikes/http-lib-measurements`, taken from `master` and never merged, keeps the three vendored HTTP
proofs and gathers what they settled in its own `RESULTS.md`. A spike lives on its own branch so
that no mainline history has to carry it being added and deleted again.

**The method for taking the screenshots was worked out on another.** `spikes/window-capture` holds
the survey of what Windows offers for getting one window into a file, and what was measured on these
dialogs: two methods were tried and found wrong before the one in use. The mainline has only the
method and the reason; the alternatives are on that branch.

**The measurements the transport rests on are on two more.** `spikes/tls-and-certificates` holds
what was measured about TLS and X.509 on .NET Framework, and `spikes/build-environment` whether the
gate can fail while nothing is wrong. Both are kept runnable rather than retired, because each is a
claim about somebody else's code that a later release could make false. The facts they settled are
under "Measured facts that cost time if rediscovered".

**Whether CI needs a machine of its own was settled on another.** `spikes/hosted-runner-desktop`
drives a desktop GUI on `windows-latest` and answers yes: the end to end tier runs on a hosted
runner, with no self-hosted machine and no container. It is a claim about somebody else's runner
image, so it is kept runnable too.

**A read's hold on KeePass's thread was measured on another.** `spikes/keepass-thread` holds the
probes behind `DESIGN.md` §119's reads: what a read meets while KeePass changes the tree, what
holding the thread costs, and which way of taking a turn leaves the operator's input and KeePass's
timers alone. Each is a claim about KeePass or WinForms that a later release could make false, so
they are kept runnable as well.
