# KeePassGate: design

<!-- A policy flag of KeePass's own, named the way KeePass names it. -->
<!-- cspell:ignore Unhide -->

<!-- A method of KeePass's own, named the way KeePass names it. -->
<!-- cspell:ignore Xorred -->

This document sets out what to build, and why each part is shaped the way it is. Everything here
rests on [`FINDINGS.md`](FINDINGS.md), which records what was measured rather than assumed;
[`ANALYSIS.md`](ANALYSIS.md) carries the arguments and the rejected alternatives.

The last section, [Challenging this design](#challenging-this-design), attacks it. Read it before
believing the rest.

## 1. Scope §101

A KeePass 2.x plugin that serves a **small, specification-defined HTTP API over mutual TLS**, so
that automation and AI agents can be given a narrow, revocable, audited slice of a database.

It is not a general secret daemon, and it does not read a `.kdbx` of its own: it works only against
databases the user has already unlocked in KeePass.

**Non-goals, stated so they do not creep in**: no WebSocket surface, no cookies or sessions, no
browser clients, no server-side rendering, no multi-user access control, no network exposure beyond
what a tunnel provides.

## 2. Shape §102

```text
   client (agent)
        |  mutual TLS 1.3, rotating SNI names the database
        v
  +---------------------------------------------------------------+
  |  Gate                 ClientHello peeked, SNI resolved to a    |
  |                       database, BEFORE any TLS work            |
  +---------------------------------------------------------------+
  |  Transport            our accept loop, Bouncy Castle TLS 1.3   |
  |                       request parsing, bounded                 |
  +---------------------------------------------------------------+
        |  IGateContext  <-- the seam: everything above is replaceable
        v
  +---------------------------------------------------------------+
  |  Pipeline             identity -> spec router -> terminal 404  |
  |  SpecRouter           OpenAPI document is the routing table    |
  +---------------------------------------------------------------+
        |
        v
  +---------------------------------------------------------------+
  |  Authorization        record  INTERSECT  ACL, both in the kdbx |
  |  Audit                every decision, naming nodes by UUID,    |
  |                       and every admission                      |
  +---------------------------------------------------------------+
        |
        v
  +---------------------------------------------------------------+
  |  KeePass              PwDatabase: read with KeePass's thread   |
  |                       held still, written on that thread       |
  +---------------------------------------------------------------+
```

## 3. `IGateContext`, the seam §103

The measurements produced two working transports and a router that was identical on both. That is
the argument for naming the boundary rather than discovering it later.

```csharp
/// One request, as everything above the transport sees it.
public interface IGateContext
{
    string Method { get; }              // upper case, as sent
    string Path { get; }                // absolute path, query already split off
    IReadOnlyDictionary<string, string> Query { get; }
    string GetHeader(string name);      // case insensitive, null when absent
    string Body { get; }                // read once, bounded, never null

    ClientIdentity Client { get; }      // who, and the ceiling they carry
    IDictionary<string, object> Items { get; }   // per request, for pipeline stages

    void Respond(int status, string json);
    void Respond(int status, string json, WebHeaderCollection headers);   // a 405's Allow
    void Respond(int status, Action<TextWriter> content, WebHeaderCollection headers);   // §143
    bool Answered { get; }
}
```

Three properties earn it its place:

- **The router, the authorization layer and the audit log never see the transport.** They compile
  against this interface, so replacing it is a new adapter and nothing else. Two adapters already
  existed in prototype, which is how the interface was designed rather than guessed, and the seam
  earned itself when the transport was then replaced for real.
- **`Body` is a string, read once, bounded.** The transport is responsible for enforcing the limit
  and for refusing chunked encoding, so no layer above has to think about framing.
- **`Client` is not optional, but it can be unauthenticated.** Pairing has to serve a stranger, so
  the transport produces a context whose `Client` is present and carries `IsPaired == false`. Only
  `/pair/*` accepts such a context. For every other route it is refused in a single place before
  dispatch rather than per handler, so a new route is denied by default rather than by remembering.

`ClientIdentity` is small too, and every member answers one question:

```csharp
public sealed class ClientIdentity
{
    public bool IsPaired { get; }         // false for anybody the database does not admit
    public bool IsLocked { get; }         // the database is locked, so nothing was established
    public string Subject { get; }        // the certificate's subject, answered by /gate/whoami
    public string AdmissionKey { get; }   // SHA-256 over the certificate DER, lowercase hex
    public string ClientKey { get; }      // the client its record names, which a renewal keeps
    public string DatabaseId { get; }     // which open database the SNI resolved to
    public IReadOnlyList<string> Profiles { get; }   // from the ADMISSION RECORD, not the SAN,
                                                     // less every name the database dropped
    public IReadOnlyList<string> Removed { get; }    // the names it dropped, for the audit
    public string Refusal { get; }        // why a certificate this authority issued admits nobody
    public DateTimeOffset? Expires { get; }          // when that certificate stops being admitted
    public string UnavailableError { get; }          // the word a 503 answers with, or null
}
```

## 4. Transport §104

**We own the accept loop and the TLS.** That reverses an earlier decision, and the premise is what
changed rather than the reasoning.

An earlier draft drove `WebSocketSharp.Net.HttpListener`, letting it accept, terminate TLS and parse
HTTP, and reached the client certificate by reflection. That worked and was verified. It stopped
working when the authority moved into the database, because **each open database has its own host
certificate** and the server must choose one before it sees the client certificate. The only
selector available that early is SNI, in the ClientHello.

`ServerSslConfiguration` carries a single `ServerCertificate`. It is read per connection, inside the
`HttpConnection` constructor, so it looks briefly like a seam:

```csharp
internal HttpConnection (Socket socket, EndPointListener listener) {
  ...
  sslStream.AuthenticateAsServer (sslConf.ServerCertificate, ...);
```

It is not a seam. `EndPointListener.onAccept` restarts `BeginAccept` before constructing the
connection, so accepts overlap and mutating a shared property between them is a race.

Owning the accept loop means owning its ceiling on concurrent connections, and the threads they
are served on. **Each connection has a thread of the gate's own, which reverses borrowing
KeePass's thread pool**, and with it the claim that the ceiling kept that pool out of a stranger's
hands. The pool hands out only as many threads at once as there are processors, so thirty-two
connections could hold more than it had, and KeePass waits on that pool from its own thread: its
managed Argon2, which it falls back to without its native library, queues its lanes there and
blocks a save or an unlock on them. Measured, thirty-one writes held on the pool froze the first
save for seventeen to twenty-two seconds, and thirty-one silent sockets held KeePass's own pool
work back for about ten. The ceiling bounds the gate's threads now, without defending the gate's
availability: §110 sets out what that leaves open, and why it is conceded.

### The plugin's own transport §105

| Step | Ours | Measured in |
| --- | --- | --- |
| Accept | `TcpListener` | |
| Peek the ClientHello, extract `server_name` | about 320 lines, bounds checked, total | `SniProbe`, and `ClientHelloTests` for the one that ships |
| Resolve the name to an open database | fixed time, no match drops pre-TLS | `HmacSniProbe` |
| Terminate TLS 1.3 through a prepending stream | `Org.BouncyCastle.Tls`, replaying the buffered hello | `ManagedTlsProbe` |
| Parse the request line and headers | see below | |
| Read the body | `Content-Length`, capped at 1 MiB | |
| Write the response | status line, headers, body, close | |

Owning the stream has a consequence worth naming: **the client-certificate reflection bridge
disappears**. The hack the old transport needed existed only because something else owned the
stream, and it died the moment we took it, one step before the TLS itself stopped being the
platform's.

### Bouncy Castle in place of the platform's TLS §133

**Reversed, on a measurement.** The transport used `SslStream` until it turned out that SChannel
will not serve with a key that has not been written to the user's profile: an `EphemeralKeySet`
certificate is refused with `SEC_E_NO_CREDENTIALS`, as a server and as a client. Serving therefore
meant a host key on the disk for as long as a database was open, which contradicts the one statement
this design makes about where an authority lives.

So `Org.BouncyCastle.Tls` terminates TLS instead. It parses the stored PKCS#12 itself, so the key is
an object on the heap and nothing else. Measured in `ManagedTlsProbe`: TLS 1.3 both ways, a client
certificate seen, an OpenSSL client interoperating, and no key file at any point.

| | |
| --- | --- |
| License | MIT, so a compiled release carries no copyleft obligation |
| Liveness | 2.7.0 released 2026-07-30, with releases every few months |
| Reach | targets `net461` directly; the C# port of the most widely deployed cryptography library in the Java world |
| Cost | 4.9 MB beside the plugin, and about 100 lines of `DefaultTlsServer` |

Three things come with it beyond the key. **The offer is decided here**, so TLS 1.3 stops depending
on the operating system's version rather than on our policy. **Whether a client certificate is asked
for is decided here**, so serving a stranger on the pairing path no longer depends on
`ClientCertificateRequired`, whose plain reading is the opposite of what it does. And the platform's
two measured traps stop applying at all.

The price is that SChannel is more exercised than any managed stack, and a bug in this one is ours.
Against that, the two TLS defects this project has actually hit were both SChannel's.

### HTTP parsing without a dependency §107

Three candidates were vendored and measured on the `spikes/http-lib-measurements` branch, taken from
`master` and never merged, before the transport changed. Owning TLS changes what we need from them:
not a server, only a parser that accepts an already authenticated stream. That reshuffles the
ranking, so it is worth being explicit rather than inheriting the old answer.

| | License | Reach | Fits the new seam | Cost now |
| --- | --- | --- | --- | --- |
| **uHttpSharp** | **LGPL-2.1** | 112 stars, untouched since 2021 | **natively.** `IClient` exposes a `Stream`; the port needed **0 changed lines** | a copyleft obligation, on an unmaintained tree |
| websocket-sharp | MIT | 6000 stars, widely used | only via `HttpRequest.ReadRequest`, an `internal static` | reflection into the shipped assembly, and it is the wrong parser |
| managed `HttpListener` | MIT | Microsoft | yes, but it needed **116** changed lines and 7 stub files | the most work of the three |

**The websocket-sharp row above read "submodule, from-source build, reflection" and that was
wrong.** Reflection into the released assembly reaches `HttpRequest.ReadRequest` on its own; the
submodule is needed only for the `HttpConnection` path, which builds its own `SslStream` and cannot
be reached any other way. Correcting it makes the option look cheaper, and the real reasons it is
refused are stronger than the price ever was:

- **It is the WebSocket handshake parser, not a server parser.** Its parse is about twenty lines:
  split the request line, take a substring for the version, set headers. No method token check, no
  target length check, and a request line whose third field is shorter than five characters throws
  out of that substring instead of yielding a 400.
- **The body read has no ceiling.** It reads as much as `Content-Length` announces. The refusal
  table below promises the opposite, and `/pair/*` is reachable without a client certificate, so the
  peer that could drive that allocation is any process which completes TLS on the loopback port.
- **It accepts folded headers**, which this reader refuses deliberately.
- **It loses the distinction between failures.** Everything becomes one exception type, so
  malformed, timed out and disconnected arrive as the same thing.
- **It does not deliver `Expect: 100-continue`**, which lives only on the server path.

### Libraries considered and rejected §134

The seam is "parse a request off a stream that is already authenticated", not "serve HTTP". That is
what rules most of them out before license is reached, and it is recorded so that the next person
asking does not repeat the search.

| | License | net48 | Fits the seam |
| --- | --- | --- | --- |
| EmbedIO | MIT | yes | **no.** Its listener is the Mono and websocket-sharp lineage, so it owns socket, accept loop and TLS |
| Watson.Lite | **unverified**; its predecessor `HttpServerLite` is MIT | stated on the package | **no.** Sits on `CavemanTcp` and does its own TLS from a supplied certificate |
| HttpMachine | MIT | original yes, the live fork is netstandard2.0 and later | **yes.** A state machine fed byte buffers, owning no socket |
| managed `HttpListener` | MIT | yes | yes, at 116 changed lines and 7 stub files |

HttpMachine is the only genuine match and still a bad trade: it would replace roughly 90 of the
lines in `HttpRequestReader`, the request line and the header block, and none of the target
splitting, the percent decoding, the token rules or the caps, in exchange for a generated state
machine unmaintained since about 2013. Harder to audit than what it replaces, on the component that
is the whole attack surface behind TLS.

### Keep-alive §135

Keep-alive was considered for the remote-access case and refused. It would amortize a TLS 1.3
handshake, roughly two round trips including TCP, which matters for a chatty client, and this API is
deliberately not chatty.

Against it: middleboxes reap idle connections after thirty to a hundred and twenty seconds, so reuse
introduces "connection reset on reuse" as a new failure, and a `POST` that may already have been
received is not safe to retry, which connection-per-request never has to think about. A tunnel
usually wraps the stream again, so two idle policies would have to agree. Connections are served by
threads doing blocking reads inside the KeePass process, so N idle clients would hold N of them,
and N of the connection slots with them. And `Connection: close` is what keeps message boundaries
from mattering to a hand-written parser.

**If handshake latency is ever measured to matter, the answer is TLS session resumption**, not
keep-alive, with two caveats: the ticket cache is flushed on both lock transitions for the same
reason every connection is closed there, and 0-RTT early data stays off because it is replayable.
Revocation is unaffected either way, since the admission record is read from the live database per
request rather than per connection. The thing that would genuinely force a held connection is
**push**, and both ways of doing that are already the documented trigger to reopen this question.

**uHttpSharp is the candidate built for this**, and an earlier draft of this section reached the
opposite conclusion by comparing only against websocket-sharp, whose costs are not uHttpSharp's. Its
seam is the intended one rather than a hole reflected into, and it compiles on net48 untouched.

It is ruled out not by fit but by **license and liveness**. It is LGPL-2.1, and this project chose
MIT deliberately so that a compiled release package carries no copyleft obligation. Taking it would
mean shipping it as a separate assembly, preserving the ability to relink, and never merging the
plugin into a single file. That is a real constraint on distribution, accepted in exchange for a
header parser, from a tree with no commits since 2021.

websocket-sharp keeps the license and the reach but has lost the reason it was chosen. It was
ranked first because it terminated TLS for us, configured through `SslConfiguration`. We terminate
TLS ourselves now, so that convenience is worth nothing, and what remains is reflection into an
`internal static` for a parser.

**Decision: the parser is ours.** That decision is unchanged by taking a TLS dependency:
uHttpSharp was ruled out by its license and its liveness, and Bouncy Castle fails neither test. A
few hundred lines, bounded the way websocket-sharp bounds its own: read to the CRLF CRLF that ends a
head, under a hard cap, reject `Transfer-Encoding`, cap the body by `Content-Length`,
never offer keep-alive or upgrade. That is a smaller and better understood liability than either
alternative, and it sits behind the gate and behind TLS, unlike the ClientHello parser we already
have to write.

**The trigger to reopen this decision.** Wanting WebSocket, HTTP/2 or chunked request bodies makes
writing it here a bad trade immediately. If that happens, uHttpSharp is the candidate to reopen and
the license question is the one to answer first, because the fit was never in doubt. Writing a
chunked answer is not that, §143.

### Answers written as they are sent §143

**The gate writes an answer in chunks where the answer grows with what the database holds, and reads
no chunked request**, the operator's ruling of 2026-11-14. Every listing and the reads of an entry,
of a field and of an attachment hand the transport what writes their answer in place of the answer,
`IGateContext.Respond`, and the transport writes it under `Transfer-Encoding: chunked`,
`ChunkedContent`: each value is read where it is written, and nothing of the answer is kept. An
answer handed over whole is alive several times over while it is sent, its values, the document, the
document's text and the bytes of that text, which is what held a read of an entry to a ceiling,
`API.md` §412. Written as it is sent, what is alive is a piece of the value being written, §145, and
for a listing the descriptions it is written from, and for an attachment a piece of it, §144. An
answer of a bounded size, a single group and everything about the gate and the caller, is handed
over whole under a `Content-Length`. `FINDINGS.md` has both measured.

**This is the chunked body the paragraph above names, in the direction it does not weigh.** That
trigger weighs this plugin's own parser accumulating cases, and a chunked request is such a case: a
second way for a peer to mark where a body ends, read by hand-written code on the only surface a
peer writes to. A chunked answer is a size line ahead of bytes this plugin already writes. It parses
nothing and gives a peer no new input, so the parser is what it was, and a request carrying
`Transfer-Encoding` is refused as before, §110.

Considered in its place:

- **Two passes, the first counting the length.** `Content-Length` stays and nothing changes on
  the wire. Measured at a quarter to a half more time than an answer built whole, since every
  protected value is decrypted and escaped twice.
- **No length, ended by closing the connection**, which RFC 9112 section 6.3 allows and the
  gate's closing of every connection would mark. An answer cut short is then told from a whole
  answer only by the TLS close notice, which a client has to be made to insist on: Python's
  `ssl` reads a connection dropped without it as an ordinary end unless told otherwise. The
  last chunk tells the same in the framing itself.
- **A library.** Nothing here needs what a library adds, and the reasons against the candidates
  are above.

**Still a single request for each connection.** Chunks mark the end of an answer without
closing, which is what keep-alive would need, and keep-alive stays refused, §135.

**A failure part way cannot be answered.** The status has gone out, so what the content throws
ends the connection with the last chunk never sent: `ChunkedContent` sends it only once the
content is whole. So a client takes an answer for whole only when its last chunk arrived, and
PyKeePassGate reads a cut answer as a connection that failed. Everything that can refuse, the
lookup, the rules, the tag and the condition, comes before the first byte, and the audit line
for a withheld value is handed to the audit before the answer is given, so what is left to fail
is the reading of a value and the connection itself. The two are told apart by whether the stream
underneath failed, `ChunkedContent.Failed`. An exception from the connection means a lost answer, as
for any answer. An exception from the content is thrown again as `AnswerContentFailed`, which no
filter written for a connection takes, so it reaches the connection's thread and is counted,
§141: a value that cannot be decrypted throws a `CryptographicException`, which that thread
otherwise takes for host material released at a close. Everything the writer of a failed answer
still holds is dropped, `ChunkedContent.Abandon`, so nothing of the answer follows the failure
and a peer that is gone as well does not put its own failure in its place.

**Writing the answer is the peer's to slow down, and now holds the reading of the values.**
The connection's deadline is armed again as an answer is written, `GateListener.Deadline.Writing`,
since how fast an answer is read is the peer's doing. For these answers that window holds this
plugin's reading of the values as well. It reads no database, §119, and takes no lock but KeePass's
own on a protected value, for the copy of a piece, §144, so what the deadline cuts short there is
the answer to a read and never a change.

**The client's reader is its own, and strict**, the ruling of the same day, over
`http.client.HTTPResponse`, which was measured to accept a chunk size with a sign, a `0x`, an
underscore or spaces around it, a chunk extension, any bytes in place of the line end after a
chunk, a folded header, and a body cut short of its `Content-Length` when read in pieces.
PyKeePassGate's reader takes hex digits and line ends and refuses the rest, and a peer of a
pairing is not yet verified, which is who that strictness is for.

### An attachment is read where KeePass keeps it §144

**The gate reads an attachment a piece at a time out of KeePass's own buffer, at any size, and
neither a read nor a digest asks KeePass for the whole of it wherever it can be read there**, the
operator's rulings of 2026-11-14. KeePass hands an attachment out whole or not at all:
`ProtectedBinary` is sealed and offers `ReadData` and `ReadXorredData`, each a copy of everything.
An answer made of such a copy holds the attachment for every connection reading it, for as long as
each peer takes, and the answer built whole around it kept about eight times the attachment alive at
once, which is what held a read to the 512 KiB a write takes. `StoredBinaries` reads the private
buffer, 48 KiB at a time, and `readAttachment` writes each piece as base64 as it is sent, §143.
`FINDINGS.md` has it measured, each answer written into a stream that keeps none of it, with no TLS
under it and no tag taken: 64 MiB in about a tenth of a second with a tenth of a megabyte alive,
against a quarter of a second and 491 MB.

**This reverses "what the gate hands out it can also be given back".** A read and a write of an
attachment were held to the same number, so that nothing was read out that could not be put
back. A write is still held to it, since it arrives as base64 in a request's body. A read is held to
nothing: a client has to be able to read what others have written, a file attached in KeePass above
all, and an attachment that cannot be written through the gate is written in KeePass.

**An attachment held in the open is read in place.** Its buffer is its content and never
changes, so a piece is the buffer at an offset and nothing is copied. A file attached in
KeePass's own dialog is held that way, and so is an importer's, read off KeePass 2.61.1, and a
file that is loaded keeps each attachment as it was marked.

**A protected attachment is decrypted a piece at a time.** KeePass keeps it encrypted in place with
Windows' protection of process memory, and reads it by decrypting the whole buffer where it stands,
under the object's lock. That protection chains its blocks: a copy of a piece of the buffer decrypts
on its own to the right bytes in every block but its first, and in all of it when the block ahead is
decrypted with it and thrown away. So a piece is copied with the block ahead, decrypted, handed out
and overwritten, and the attachment never stands decrypted for a read the gate makes in place. The
copy is taken under KeePass's own lock, for the length of the copy and no longer: a reader of
KeePass's may have the buffer standing decrypted at that moment, and the lock held across a write to
a peer would stop KeePass's own save behind a slow client. The gate's own attachments are protected,
and so are other software's: pykeepass marks an attachment protected unless told otherwise.

**That holds for a read and for a digest made in place, and for nothing else.** KeePass's own reads
still decrypt the buffer where it stands, a save among them. And `updateAttachment`, for a caller
that may read the attachment, compares the stored attachment with the replacement through
KeePass's own `ProtectedBinary.Equals` when their lengths match, which reads both whole: a
copy bounded by the 512 KiB a write takes, since the lengths have to match first. The gate
overwrites every copy it makes itself of a protected attachment's bytes: the decrypted piece, the
whole copy where KeePass's own read has to be used, below, the block a hasher keeps of what it was
fed, and the base64 made of a piece. Bytes written into an answer stay in the buffers of the writer
and of the TLS under it until that memory is reused, which §136 concedes for a value that is served.

**It rests on what neither KeePass nor Windows promises, and KeePass's own read stands behind
it.** Private fields of `ProtectedBinary`, and a chaining of blocks that Microsoft does not
document for `CryptProtectMemory`. `KeePassContractTests` pins both against the pinned KeePass
and the machine the tests run on, and the running plugin checks them again as it loads,
`StoredBinaries.NoProtectedInPlaceReason`: that the fields are there, that a piece decrypts right
with the block ahead, that the start of a buffer decrypts right from its first byte with no
block ahead and shorter than the buffer, and that the same bytes are protected to the same
bytes. On a KeePass or a Windows that fails the check, logged as a warning as the plugin loads
with what failed, every protected attachment is read through `ReadData`: a single copy of the
whole attachment, handed out in the same pieces and overwritten once the read or the digest is
over. An attachment held in the open rests on nothing of Windows and on the buffer alone, so
it is still read in place there, and goes through `ReadData` only on a KeePass that keeps no
buffer where the reader looks, `StoredBinaries.NothingInPlaceReason`. The bytes of a protected
value are read through the same reader, §145, so what holds for a protected attachment here
holds for them.

**KeePass can change at any moment how it keeps a protected attachment, and an attachment kept
another way is read through KeePass as well.** `ReadData` encrypts the buffer again through whatever
cipher stands when it runs, and another plugin can put a cipher of its own in place of
Windows', through `ProtectedBinary.ExtCrypt`. KeePass's save reads every attachment. So once
KeePass has saved while such a cipher stood, every protected attachment is kept through it, the
gate's own among them, and each is read through `ReadData` until KeePass has read it again with
the cipher gone, which the gate's read through KeePass is as well. For every piece, the gate asks
under KeePass's lock how the buffer is kept, and a read that finds it changed between two pieces
goes on through `ReadData` from where it stands: the content of an attachment never changes, so the
pieces still to come are the same bytes either way. Attachments held in the open are read in place
as ever.

**The read through KeePass is held to no size, and it reverses "there is no second way of
reading".** That ruling, given earlier on 2026-11-14, refused a fallback as logic nothing exercises,
and answered `500 unreadable` for a protected attachment kept through another plugin's cipher: for a
read of it, for every answer and every change that took a tag over it, and for a write of an
attachment while such a cipher stood. The operator reversed it the same day, so that a field and an
attachment are read alike and differ in nothing but being protected or not: a field's value was read
through KeePass's own read whatever kept it and at whatever size, so an attachment KeePass itself
can read and a client was refused differed from a field in nothing but its reader, and a field is
read as an attachment is since, §145. The reversal costs a copy of the whole attachment for
each read that goes that way, alive for as long as its peer takes to read it and held to no ceiling,
as a field's value is held to none; and a second way of reading that runs only beside such a plugin,
or on a KeePass or a Windows the first way no longer fits. `StoredBinariesTests` and
`TagFailureTests` run it through KeePass's own hook: for an attachment kept through another cipher
from the start, since KeePass last read it, and from between two pieces of a read. Measured as a
copy written as it is sent, 64 MiB took 122 to 171 ms, `FINDINGS.md`. Nothing of `500 unreadable`
was released.

Considered and refused:

- **Taking over the cipher through `ExtCrypt`**, so that the gate could decrypt any piece
  itself: every protected string and attachment in KeePass would be kept under this plugin's
  cipher.
- **A budget of attachment bytes copied at once**, with `503 busy` beyond it, and a fixed
  higher ceiling: each bounds a copy that reading in place does not make, and that a read
  through KeePass makes only where the attachment cannot be read in place.
- **A raw answer in place of JSON with base64**: a quarter smaller on the wire and simple for
  a client to write to a file as it arrives, and the only answer of this server that is not
  JSON. The operator kept the JSON.
- **Streaming a fetch to a file as it arrives**, so that a large attachment would need no
  limit: the operator set it aside on 2026-11-15 for a limit that each read names, below.

**A tag covers every attachment in its caller's sight, at any size.** The digest is taken as
the attachment is read, in place wherever that can be done, once for as long as KeePass keeps
the attachment, §136: 27 ms for 64 MiB held in the
open with nothing allocated, 47 ms protected. It covered an attachment's bytes up to the
ceiling only, since a digest took a copy: review 4 measured 201 MiB of memory for every request
that looked such an entry up.

**The cost.** A read of a large attachment takes a connection's thread for as long as its peer
reads, within the budget a connection is given to have its answer read, so an attachment that cannot
be sent in that time cannot be read through the gate. A client bounds what it holds: PyKeePassGate
keeps a whole answer in memory under `max_response_kilobytes`, given for the read or for the
client, and an attachment arrives as base64, four thirds of its size. A client can read a larger
attachment through the gate than it can write. The gate takes KeePass's own lock on a protected
attachment, for a copy of 48 KiB at a time where it reads in place, and KeePass takes it for its own
read of the whole where the gate reads through that. And a change that is the first to take a tag
over a large attachment digests it inside its turn on KeePass's thread, beside its save: 27 ms for
64 MiB held in the open and about 47 ms protected, once for as long as KeePass keeps the attachment.
A read's first tag is taken with KeePass's thread free.

**The client's limit on an answer is given for each read, and an exchange with a bounded answer
is outside it**, the operator's ruling of 2026-11-15. `max_response_kilobytes` is in kilobytes
of 1024 bytes, 4096 unless given and 1 at the least. **This reverses a single setting of the
client**, in bytes, that every answer was read under, a pairing's among them. An exchange with
a bounded answer is under a limit of its own, because a pairing's and a renewal's answer is
written and saved by the gate before it is sent.

### A field's value is read where KeePass keeps it §145

**A field and an attachment are read alike, and differ in nothing but being protected or
not**, the operator's ruling of 2026-11-14. A field's value was read whole: the string KeePass
keeps for a value held in the open, and for a protected value a copy of its bytes from
`ReadUtf8`, decoded into a string and overwritten, §136. So a read of a long protected value
kept the whole value alive as text for as long as its answer took to send, and its bytes
beside that while it was decoded, where a protected attachment of the same size kept a piece.

**KeePass keeps a value as a string or as bytes**, read off KeePass 2.61.1: the private
fields `m_strPlainText` and `m_pbUtf8` of a `ProtectedString`. A value that is not protected
is kept as a string. So is a protected value made from a string, and a protected value KeePass
itself has read as a string since, which it does when the operator uses the entry. A protected
value made from bytes, which is a value a file was loaded with and a value written through
the gate, is kept as UTF-8 in a `ProtectedBinary` of the string's own, protected as an
attachment is.

**A value kept as a string is handed out as that string**, in a single piece and with nothing
copied, as an attachment held in the open is its buffer. The code that writes it into an answer
takes it a step at a time, below.

**A value kept as bytes is decrypted, decoded and escaped a piece at a time.** `StoredStrings`
reads the bytes through `StoredBinaries`, as an attachment's are read, decodes them 16 KiB at
a time with a decoder that carries a sequence cut by a step into the step after it, and hands
each step out as text. `JsonWriter.TextInPieces` has Json.NET escape each piece and writes the
pieces between a single pair of quotes, as it writes the base64 of an attachment. The answer
is byte for byte the answer made of the value whole, for every character and for stored bytes
that are not UTF-8, which a file another program wrote can hold: `FINDINGS.md` has both
measured. Read so, KeePass is never asked for the value, as a string or as bytes, so its
buffer stays encrypted, and a read of the field holds no more of the value than a piece at a
time, a value shorter than a piece being that piece. A title or an address a listing shows is
joined into a single string, §136.

**A piece of any length is escaped a step at a time**, the string KeePass keeps for a long
value among them. Json.NET's own writer hands a string with nothing to escape on whole, and
copies each run between two characters it escapes into a buffer as long as the run, which it
keeps for the document: megabytes alive at once, for a long value held in the open that ends
in a line break. So `TextInPieces` cuts a piece into steps of 20480 characters and has Json.NET
escape each, and what is alive of any value while it is written is a step and what the step
was escaped to.

**A tag's digest of a value is taken the same way, and is the digest it was.** Of the string,
for a value kept as a string. For a value kept as bytes, of those bytes as they are read, while
a decoder that refuses what is not UTF-8 runs over them; bytes that are not UTF-8 are read a
second time and digested as a read decodes them. No tag moves, and no string is made of a
protected value for its digest.

**KeePass's own read takes over where that cannot be done**, as for an attachment, §144. On a
KeePass that keeps a value otherwise, checked as the plugin loads and logged there as a warning,
`StoredStrings.NotInPlaceReason`, a protected value is read with `ReadUtf8`, a copy of the whole.
The bytes of a value kept through another cipher than Windows', and of every protected value on a
KeePass or a Windows where no protected attachment is read in place, which the plugin logs as it
loads as well, are read through `ReadData` by the reader underneath, a copy of the whole, and
decoded a step at a time all the same. `StoredStringsTests` and `StoredBinariesTests` ask for each
of those reads by name, since no machine the tests run on needs them. And KeePass can read a value
as a string on its own thread while a connection is part way through its bytes: KeePass sets the
string before it lets the bytes go, so the reader asks for the bytes first and finds the value in
the bytes or in the string, and bytes it found stay the value, since a `ProtectedBinary` is never
changed.

**The cost, and what is unchanged.** Measured in a Release build into a stream that keeps nothing, a
protected value of 64 MiB is read in 306 to 307 ms with 0.2 MB alive, against 339 to 347 ms with 128
MB alive; of 16 MiB in 79 to 88 ms against 82 to 83 ms; and of 64 KiB in half a millisecond either
way. A value of 64 MiB held in the open is written in 215 to 216 ms, against 192 to 203 ms by
Json.NET's own writer. A value written a step at a time allocates seven to eight times its length
over the whole of it, in strings of about 40 KB and under that are each let go as the next is made,
where a value held in the open allocated nothing unless it held a long run with nothing to escape
ahead of a character to escape. The longest value a write takes is unchanged, 65536 characters, and
so is the wire: a client reads the JSON it read. A piece of a value that is served is a string in
the process until the runtime reuses its memory, as the whole value was, §136. `StoredStringsTests`,
`JsonWriterTests` and `ProtectedInMemoryTests` hold the reader, the writer and the two together.

### Refused at our boundary §110

| Refused | Stage |
| --- | --- |
| An unresolvable SNI | the gate, before any TLS work |
| Any HTTP version but 1.1, HTTP/1.0 included | the request line, 505 |
| An empty line ahead of the request line, which RFC 9112 section 2.2 asks a server to pass over: a connection carries one request, so none is left over from an earlier one | the request line, 400 |
| Any request with `Transfer-Encoding` | header parse, before the body is read |
| Bodies over 1 MiB | by `Content-Length`, before reading |
| An `Expect` that is not `100-continue` | before the body, 417 |
| A header block over 8 KB | during the parse |
| Anything the grammar does not allow: a control character in a header value, a header folded onto the next line, a bare character that RFC 3986 requires to be escaped, a query name sent twice | during the parse, 400 |
| A header sent twice, `Content-Length` among them, since keeping one of the two is a guess | during the parse, 400 |
| A request with no `Host`, which RFC 9112 section 3.2 requires of HTTP/1.1, although routing reads the TLS name instead | once the headers are read, 400 |
| A path with a segment that is `.` or `..`, escaped or not | during the parse, 400 |
| WebSocket upgrade | never implemented |
| Keep-alive | responses always close |
| Anything the OpenAPI document does not declare | terminal stage: 404 to an admitted client and 401 to anybody else, and 405 for a method a declared path does not take |
| Any route but `/pair/*` without a client certificate and a matching admission record | pipeline, first stage |

**A client can read every refusal written back to it.** A socket closed while the peer's bytes
are still unread is answered by the stack with a reset, which discards the answer already sent,
so the body a refused head announced is taken off the wire and dropped before the connection
closes, and a head over 8 KB is read on to its end first. The announced length is taken from the
whole head, whatever the refusal was decided on, because the request line comes before the length
and so may a header that is refused.

**And so can every answer, whatever the client sent after its request, so long as it sent it
before the gate stopped listening for it.** A second request pipelined behind the first, a line
break written as a record of its own, or the `close_notify` of a client that shut its sending half
was left unread, and the close was the same reset. So an answered connection is closed as RFC 9112
section 9.6 describes: the gate's sending half first, then what still arrives is read and dropped
until the client closes, stays quiet for `GateOptions.Linger`, or has sent as much as one more
request could hold, under the deadline the connection already has.

**The quiet is counted from the gate's last write, not from the client having read the answer.**
That write returns once the answer is in the gate's own send buffer, so a client reading a large
answer slowly can still be behind when the two seconds end and the socket closes. Silent, it still
reads the rest, since the stack delivers what was sent before the close. Anything it sends after
the close, a late `close_notify` or a pipelined request, is answered with a reset that discards
whatever it had not read yet. Waiting for the client's own close instead, under the deadline,
would cover that case and keep every client that never closes in its slot until the deadline
rather than for two seconds, and no shipped client sends anything after its request.

The listener binds `https://127.0.0.1:<port>/` only. Nothing binds off loopback, by construction;
reaching it from elsewhere is a tunnel's job. Binding off loopback would put a password
manager's API on a network interface, and no amount of authentication makes that worth doing inside
this process when a tunnel does the same job outside it.

**Availability is not defended at this boundary, and that is a concession rather than an
oversight.** A connection takes one of `GateOptions.MaxConnections` slots when its socket is
accepted, before the ClientHello is read and before any name resolves, so a peer holding no gate
key, no certificate and no invitation, a web page open in a browser on the machine among them, takes
one by connecting, and enough of them, reopened as each is cut, keep every admitted client out. A
per-source cap would mean nothing here, since the gate binds loopback and every peer arrives from
`127.0.0.1`, whatever arrives through a tunnel included. Closing it
would mean reserving slots for connections whose name has resolved, or evicting the oldest that
has not, and that is a decision this design has not taken. The concession costs availability and
nothing else: no secret and no write is reachable from a slot. A name of the gate's shape costs
KeePass's thread a hold as well, for the read of the open stores the name is compared with, whoever
sent it; a name of any other shape, `localhost` from a browser among them, is dropped before that
read. `GateListener.Take` carries the same concession beside the code.

## 5. Identity and certificates §111

**A certificate proves who a client is. It grants nothing.** [`CA.md`](CA.md) is the reference;
this is what the rest of the design depends on.

- **Every database is its own certificate authority**, stored inside itself as a record of the
  plugin's store, an entry in a group of the plugin's own, `STORE.md` §614. That is what makes a
  malicious kdbx harmless: it vouches only for itself, and a certificate it issued opens exactly
  one door, its own. The admissions, the revocations, the profile names, the rules and the
  standing answers to a renewal are records of the same store, `STORE.md` §601, and nothing of the
  plugin's is in the database's own `CustomData`.
- **The issuer generates the key pair and builds every extension.** It never accepts a signing
  request, because a request can carry extensions and an issuer that copies them lets the client
  choose its own claims.
- **The anchor must be pinned explicitly.** Measured: the natural chain validation accepts a
  certificate signed by a completely different authority, because `ExtraStore` supplies candidates
  without constraining the anchor and `CustomRootTrust` is .NET 5 and later. So the pin builds
  no chain at all: the leaf has to name the resolved database's authority in its very bytes and
  carry its signature, that authority has to be one, signed by itself, and both have to be of the
  one shape this plugin writes, `CA.md` §214. A certificate that fails it is taken as none: the
  handshake completes, and every request is answered as one from a caller that presented nothing,
  which is `401 unpaired`.
- **The EKU is checked explicitly**, because the same authority signs both hosts and clients, and
  hostname verification is deliberately abandoned. The SNI rotates per connection and can therefore
  never appear in a SAN.
- **The authority key needs no passphrase.** It is reachable only when the database is decrypted,
  and no API path reaches it. An earlier draft wrapped it in Argon2 over AES-CBC with an
  encrypt-then-MAC construction and a DPAPI layer; all of that is deleted, because delegating to
  KeePass's own encryption is strictly better than cryptography written here.
- **Claims carry profile names only**: `kpg://profile/<name>`. The database is not named because the
  issuing authority already identifies it, which removes the wildcard and the escalation it carried.
- **The SAN is a convenience, not the authority.** The permitted profiles are read from the
  **admission record** in the database, checked on every connection. A certificate whose record is
  missing is inert.

That last point is the one that carries the design, and it exists because of a measured failure
rather than a preference: a record kept in a group's `CustomData` was destroyed by the OK of a group
dialog opened before it was written. The records are entries of the plugin's store now, `STORE.md`
§615, and a record can still be lost to a save the operator declined, to an older copy of the file
put back, or to a deletion by hand. Making the record load bearing turns each of those from an
invisible, irrevocable certificate into a client that must pair again.
[`PAIRING.md`](PAIRING.md) has the full sequence.

### The gate §112

Before any TLS work, the ClientHello is read off the socket and its `server_name` resolved against
every open database. The name is `nonce . HMAC(key, nonce) . kpg`, rebuilt per connection, matched
in fixed time against each database's gate key and each pairing token held in memory.

An unresolvable name **drops the connection with no response**, so an attacker who cannot compute a
tag never reaches the TLS, certificate selection, or the pairing dialog. It also means an expired
invitation is indistinguishable from one that never existed, which is deliberate and which the
client library has to explain, because nothing on the wire will.

### More than one host serving the same database §113

A replicated kdbx carries its authority, its host certificate and every pairing with it, so a second
machine serving the same file is already trusted by every client. Nothing needs copying and no
per-host certificate is issued.

That works because the name a client verifies is derived from the **authority**, not the host, so it
is identical wherever the database is served. Measured: a client connecting to `127.0.0.1` by
address while passing that name as the target host got no `RemoteCertificateNameMismatch`.

**Data that must not be shared this way.** An earlier draft moved the admission registry into the
kdbx so it would replicate, then withdrew it as exploitable, then reinstated it once the authority
itself moved inside. The distinction that makes it safe now: the records are only meaningful under
an authority that is in the same file, so a prepared database cannot admit a client to anything but
itself.

**An invitation does not replicate**, because pairing tokens live in plugin memory. A client pairs
against the host that issued its invitation.

**One hazard that is KeePass's, not ours.** Two KeePass instances writing one replicated kdbx is the
ordinary multi-writer problem, and this design does not solve it. An admission is a record of the
plugin's store for each certificate, an entry of its own, precisely so a merge is per certificate
rather than last-writer-wins, and a revocation and a retirement are further records that are only
ever added, each restated by the summary entry every write of the plugin's writes; see CA.md §204
and STORE.md §615. That replaced the admissions and the revocations as keys of the database's own
`CustomData`, a key for each certificate on the same argument, since a KeePass merge never removes
a key and never reads a value, which a KeePassXC merge defeats by replacing the whole dictionary.
And that had replaced a revocation written as an empty record, which a merge carried only while
the file kept its times. The safe arrangement is still one writer and any number of readers.

**Two copies of one database open at once** share an authority and a `SniKey` and are genuinely
indistinguishable. The plugin refuses to serve while that is true, rather than guessing, and logs
how many copies answered. It does not name their paths.

## 6. Authorization §114

Two independent answers, and a call needs both.

```text
permitted = record(from the kdbx)  INTERSECT  acl(from the kdbx)
```

Both halves live in the database, which is deliberate. The **admission record** carries the profiles
the operator approved when the client was admitted, at pairing or at a renewal, and it is what the
certificate's SAN once did. The SAN still carries them, but only as a convenience for a human
reading a certificate: a client that presents a valid certificate whose record is missing is refused
outright rather than falling back to the SAN. [`CA.md`](CA.md) §206 explains why that is the only
arrangement that survives a lost record. Of the record's profiles, only those the database's list
still names are handed on, so a name the operator removed grants nothing whatever rule still carries
it; §139 explains why that replaced purging the rules.

The ACL is `NodeRule`, `StoredRules`, `RuleText`, `AclResolver`, `AclGrant` and `AclVerb`, with
`KdbxNodes` adapting a `PwGroup` or a `PwEntry` to the one seam the rules need: a node's rules,
looked up by the node's identifier in the rules of a reading of the plugin's store, and the node
above it. It stays authoritative, so access can always be taken away by editing the database
rather than by reissuing a certificate. **This reverses `AclDocument` and `AclDefault`**, a
document of rules read off each node, §136.

**No KeePass policy binds the gate, the clipboard included.** The ACL is the gate's own policy.
KeePass's, under Tools, Options, Policy, whether set there or enforced by an administrator, governs
the person at KeePass's window and nothing the gate serves: a denied `UnhidePasswords` withholds no
protected value a rule opens, a denied `Export` shortens no listing, and a denied `CopyToClipboard`
leaves the KPG tab's button copying an invitation. `SaveFile` is the only flag the gate honors, and
only to keep KeePass's warning box off the screen: a save it disallows shows that box and writes
nothing, so a write that would meet it is refused `503 busy` before the save, §119.

An earlier draft of this list also named `AclProfiles`, `AclVerbView` and `KdbxFormat`. Two of those
turned out not to be types. The format was `AclDocument.Read` and `AclDocument.Write`, which is what
`KdbxFormat` would have held and nothing else, and is `RuleText` now, which composes and reads the
text of a version; and a set of profiles is an `IEnumerable<string>` argument rather than a class.
`AclVerbView` was real work that had not happened when this was written. The editor does that job
now, with `VerbMask` and `VerbKeys`, because how a person is shown a verb is a different question
from how one is decided. `VerbMask` is also how the API states what a client may do at a node, so it
sits with the verbs rather than with the editor.

**A grant is a record of the plugin's store that names its node**, `STORE.md` §617: a version of
a profile's rule at the node, and a version of the node's switch, each an entry in the group of
the plugin's own, under the check every record of the store carries. Nothing of a rule is on a
group or an entry, so a rule stays with its node wherever the node is moved, and a copy of a
node, an entry made from a template and an earlier version of an entry hold none.

**This reverses grants kept in group and entry `CustomData` under `KPG`**, a single key holding a
JSON document, chosen as this plugin's own namespace, since sharing a key with another plugin
would couple two schemas through a file format permanently, and as a single document since
`CustomData` is a flat string dictionary and a document kept a group's rules readable and atomic
to write. The reason for the reversal is what other programs and KeePass's own dialogs do to that
dictionary: a KeePassXC merge never merges a group's custom data, so a rule narrowed in a copy did
not arrive; KeePass's merge takes a node's whole dictionary from whichever copy touched the node
last; and the group and entry dialogs put their own copy of it back at OK, `CA.md` §204 and
`STORE.md` §604. With the store a rule is merged record by record, a rule changed apart in two
copies stands in both versions and grants what both allow, and nothing a dialog of KeePass's puts
back holds a rule.

### The rule, a record for each node and profile §136

**A node's rules are versions in the plugin's store**, `STORE.md` §617. A profile's rule at a
node is the standing versions of an object named by the node's identifier and the profile's
name, and the node's switch, "Refuse any profile not named here", the standing versions of an
object named by the node's identifier alone. The text of a version is short and read strictly,
by `RuleText`:

```text
row:RL            the rule grants read and list
row:              an empty rule: the profile may do nothing here
off:RL            the rule was taken off while read and list arrived from above
off:deny          the rule was taken off while the node refused every profile not named
sw:deny           the node refuses every profile it does not name
sw:inherit a=RL   the node lets the walk go on, and read and list arrived for the profile a
```

**A version that lets a profile through records what arrived**, which is what the letters after
`off:` and the letters for each profile after `sw:inherit` are, and the walk of §137 cuts what
arrives now to them. A rule taken off, or a box cleared, in a copy of a database could
otherwise come to give more than its writer ever saw at the node, once another copy widened a
rule above it: each change is a record of its own, both arrive at a synchronize, and the node
would give what neither copy's table gave. With the record the node gives at most what reached
it when the rule was taken off, and the KPG tab shows the limit, At most in its State column,
with an X that removes it, `STORE.md` §639 and §657. **A rule changed apart in two copies stands
in both versions and grants what both allow**, Unmerged on the tab, until the operator has
removed versions there. **A version that was deleted with its content nowhere, Missing, or whose
text cannot be read, Unreadable, refuses**: that profile at that node for a row, and every
profile the node does not name for the switch.

**This reverses the rule document on a node**, which this section was about and was named for:
one flat object of strings and arrays of strings in the node's `CustomData`, which is exactly
what `JsonBody` already reads, so that the ACL brought no parser with it:

```json
{"default":"deny","reader":["read"],"editor":["read","update"]}
```

Four things went with the document, each for its own reason. **Its storage**, §114: custom
data is what other programs and KeePass's own dialogs replace whole. **Its merge**: a node's
document came whole from a single copy, so a rule another copy had narrowed for another profile
at the same node was lost, where two copies that change different profiles at a node do not
meet now. **A document that would not read refusing at its node alone**: a record of a rule
that fails its check is damage to the store, which stops the store for the whole database
until it is sealed again with **Seal store again** on the KPG tab's first page, or started again
with **Start store again** beside it, `STORE.md` §621, §624, §625 and §632, and what refuses at a
node alone is a lost version or a text out of form. That is a
wider refusal than before, and deliberately the store's own rule: every record takes access away or
grants it under the same check. **And its ceiling**: a document held the default and 31 profiles,
and a 32nd made it unreadable; a node holds a rule for any number of profiles now, since a ceiling
could not hold across a synchronize, where two copies each add rows apart.

A rule holds **six verbs and two switches**, which is `CRUSDLAP` and is the order the editor shows
them in. The verbs are create, read, update, strip, delete and list. `list` is below `read` because
knowing an entry exists is not knowing what is in it, and an agent that may search a database without
opening it is a useful thing to be able to describe. `strip` sits beside `delete` for a related
reason: taking a field off an entry and taking the entry away are two sizes of loss, and with one
letter for both there is no way to allow the smaller one.

**`strip` is may remove the parts inside this node**, which are an entry's fields and its
attachments. It is one question asked at one node, because a field has no rule of its own.

**`delete` is removals are allowed here**, and removing a node asks for it **on both sides of the
move**: from the group the node is leaving, and from the node itself, by one profile on both sides.
A delete is literally a move, which is what makes that the honest shape rather than a contrivance. A
group that grants it has removable contents; a node that does not grant it cannot be removed, and
that is how one node is held back from a rule that frees its siblings.

So `....D...` on a group is a client that may create and remove entries and subgroups inside it,
including ones it creates after the rule was written, while the group itself stands, because nothing
above it allows removals. And `...S....` written on one entry leaves its fields open to stripping
and the entry itself exempt, while its siblings go on being removed under the group's rule.

**`delete` is therefore granted on the container whose contents may churn**, rather than broadly
at the root. Granting it at the root is what would create the need for exemptions, and under this
reading that instinct is simply wrong: a rule that allows removals here already names the place.

**A group is removed only once it is already empty.** A recursive delete would destroy entries that
were never individually decided or recorded, so a subtree comes apart one node at a time, each
removal asked on both sides and written to the audit on its own. An entry goes in one act, with its
fields and its attachments.

**Two costs, neither hidden.** A node removal is decided twice, so the audit records which side
refused; the resolver already answers with the node that decided, and the design already intersects
two independent answers for admission, so an AND here is the existing idiom rather than a new one.
And protecting a group freezes what is under it, since the exemption and the permission are the same
letter: the contents' container no longer allows removals. That reading is right for "this subtree
is off limits", and the case it cannot express, a protected group whose contents still churn while
its parent allows removals, is written instead by not granting `delete` on that parent.

**A switch is not a verb.** Each sets the reach of the verbs a rule already grants, so a rule
holding switches and no verb grants nothing at all: it is a scope over nothing.

**`attachments` reaches the attachments inside an entry** as well as its fields; without it they
reach the fields only, so an attachment is not listed, read, added or replaced however much else
the rule allows. So `.R...LA.` is read and list over entries and over the attachments inside
them, and `.R...L..` is the same two over the fields alone.

**`protected` reaches the values the database protects.** KeePass marks a string protected and keeps
it encrypted in memory; the password is one by default and any field can be another. Without the
switch, a rule that grants `read` still answers with the entry, its title, its dates, the names of
every field it holds and the values of the ones nothing protects, and the protected values come back
as `null`. With it, they come back as themselves.

**The gate leaves a protected value encrypted in KeePass's memory.** KeePass holds a protected value
a file was loaded with as encrypted bytes, and `ProtectedString.ReadString` decodes it, keeps the
string inside the object and lets the bytes go, so a value read that way is in memory in the open
for as long as the entry is loaded. Every value was read that way, and a tag reads every value in
its caller's sight: a listing of an entry's fields left every protected value of the entry in the
open, the values nobody asked for among them. So a protected value is never asked of KeePass as a
string. It was read with `ReadUtf8`, which hands back a copy and keeps nothing, a tag digesting that
copy and a route serving the value decoding it, and is read a piece at a time from the bytes KeePass
keeps for it since, §145, each copy of a piece overwritten; and a protected value written through
the gate is handed to KeePass as bytes, since a `ProtectedString` made from text keeps the text.
`StoredStrings` is the whole of it. **This protection has limits.** KeePass's protection covers
memory that leaves the process, a crash dump or the page file, and the guarantee here is that the
gate does not undo it for a value KeePass has not itself decoded. A value that is served is a string
in the process until the runtime reuses its memory, and so is the answer it is written into, and
neither can be overwritten; the same holds for a protected title or address a listing shows, for the
body a request carried, and for an attachment's bytes once they are written into an answer. KeePass
decodes a value itself when the operator uses the entry, and at a save for a string its settings
leave unprotected. Nothing here defends against code running as the user, which is conceded
throughout. A title or an address a caller is not shown is not read at all: an entry is described
without them, and a listing reads each only where it shows it. It costs a read of each protected
value in sight for the first tag taken over it, a piece at a time since §145 and a copy of the whole
before, and a copy of each protected title and address a listing shows, for every listing, where
KeePass keeping the text made every listing after the first cheaper. A read's tag is taken, and a
listing written, with KeePass's thread free; a change's tags are inside its turn. `FINDINGS.md` has
the numbers.

**A tag keeps a digest of each value, and the digest of a protected value is kept as the value is.**
A tag takes a value by its SHA-256, taken once for as long as KeePass keeps the object the value is
held in and kept against that object, so that a tag does not read megabytes for every request, §142.
A digest of a short secret is a way to guess the secret for whoever reads memory that left the
process, and kept in the open it would be weaker than the value, which KeePass keeps encrypted with
a key Windows holds. So the digest of a protected value is kept inside a `ProtectedBinary`, and a
tag is handed a copy that it overwrites; the digest of a value held in the open is kept in the open,
beside the value. An attachment's digest is kept the same way, encrypted where KeePass keeps the
attachment encrypted, since a protected attachment can be as short as a password: it was kept in the
open whatever the attachment until a string's was kept at all. The string's own flag decides which
of the two it is, as it decides how KeePass holds the value: a string the database protects by its
name alone is held as text, and so is its digest. **Whether a digest was already kept shows in how
long a tag takes**, for a long value: the first tag after KeePass puts a value in another object
digests it, and the tags after it do not. KeePass does that when the value changes, and with the
value unchanged when the database is locked and unlocked or closed and opened again, when the
operator accepts the entry's dialog, and when a synchronize takes the entry. So a client that sees
the value can tell from the timing whether anybody has been handed a tag over it since its object
was last replaced: that some other client that sees it read the entry, that a change was made by a
client that sees it, or that the operator locked the database or synchronized it in between. The
operator ruled on 2026-11-14 to accept that, over a digest kept for each client: the attachments'
digests and KeePass's own count of a value's characters show the same, it is about what clients, the
operator and KeePass did and never about a value, and no digest is taken for a caller the value is
withheld from. **Every value gets a digest, whatever its length**, the same ruling: a threshold,
with short values digested afresh for every tag, would have kept passwords out of the digests kept
and was refused as a second way through the tag for the sake of a saving nobody would notice, with
the digest of a protected value kept encrypted in its place. **Nothing bounds the digests kept and
nothing evicts any**: each lives as long as its value's object, so they come to no more than the
database holds, about 12 MB for ten thousand entries of six strings, and evicting a digest would be
a second thing a client could time. **Every entry's tag changed once with this**, since a tag is
made of other bytes, which the operator accepted: the bytes a tag is made of are no part of the
contract, `API.md` §410, and it costs a client one `412` and a read.

**Neither switch is asked about for a removal.** They set how far the verbs a rule grants see or
change inside an entry, and removing something shows nobody anything. A rule that may remove an
entry already takes every attachment and every protected value with it, so asking for a scope before
one of them can be stripped on its own would forbid the smaller act while allowing the larger.
`...S....` strips an attachment and a protected field alike, and a removal takes both away with the
entry around them.

**One removal is asked about, and it is a removal only in form.** A rule holding `strip` and
`create` can take a protected field away and write another under the same name, which is a
substitution rather than a removal: it ends with a protected field holding a value the
client chose, and `protected` is exactly the scope that governs writing one. So a strip is refused
when any rule the client holds could create in that field's place and could not have created a
protected value there, each profile asked on its own, whichever profile's rule allows the strip. The
question is asked about `create`, never about `strip`, which is what leaves the paragraph above
standing: a client whose rules may strip and may not create still takes a protected field off with
no switch at all. The refusal is a `404` worded as its route words something not there:
`no field` on the routes naming one string, this strip among them, and `no such route` on a
route naming the entry or creating, `openapi.yaml` §515. The audit records which it was.

**It governs writing too.** A rule holding `update` without `protected` may change a URL and may not
overwrite a password, and one holding `create` without it may add a field but not a protected one.
That half matters more than it first looks: reading a credential is the attack everybody pictures,
and replacing one with a credential the caller already knows is the quieter one, invisible in a log
that records only that an update happened. **Nor may such a rule leave the overwriting to KeePass**:
a URL can hold a text that makes KeePass replace the password as the operator opens it, so a text
KeePass would evaluate is refused whatever the rule grants, §146.

**`protected` goes by the database's own mark, not by what reads like a secret.** A password
somebody unprotected is not covered, and notes full of secrets that nobody protected are not covered
either. The alternative is this plugin deciding what is confidential on somebody's behalf, which it
would get wrong in both directions and could not explain.

**`.R...L..` is the shape this exists for.** An agent that has to recognize an entry from its context
needs more than `list` gives it and less than a credential: the values nothing protects, beside the
title, the URL and the field names a listing shows. `read` on its own overshot that, and `list`
undershot it, and there was nothing in between to grant.

Both are stored alongside the verbs rather than in members of their own, because a rule is one list
of what it grants and a reader who has to look in three places for one answer will look in one.

A grant is a **set**, not a rung on a ladder. A ladder where naming a verb carried everything weaker
would make for a smaller editor, and it would leave no way to grant `create` without `read`, which
is exactly the shape an append-only agent wants.

**The switch is a record of its own**, where it was the document's reserved member `default`,
which could not collide with a profile because `default` was already refused as a profile name
by the authority that puts profiles into certificates. The name stays refused, by the issuer,
the wire and the client alike. A node with no version of the switch lets the walk go on, and
so does a standing `sw:inherit`; a standing `sw:deny` refuses every profile the node does not
name, and so do versions of the switch that differ, a lost version and a text out of form.

**An empty rule is a rule, not an absence.** `row:` with no letter means that this profile may
do nothing from here down, which is how a grant made at the root is taken away in one group
without a deny syntax to get wrong, as `{"reader":[]}` was in the document. A profile the node
holds no rule for is a different thing: that is silence, and silence is what the switch
answers. **And a rule taken off is a third thing**, a version of its own: the node names the
profile no more and lets through what arrives, as far as it had arrived when the rule was
taken off. The three stay apart through every merge, `STORE.md` §617.

### The set of profiles is written down §139

A profile had no home for most of this design. A name became real by being approved at a pairing and
meant something by being named in a rule, and nothing anywhere held the set. That works until
somebody has to answer "what may I grant here", and the honest answer was "whatever you type,
spelled exactly as somebody else typed it". A typo made a profile that existed, granted nothing, and
looked exactly like the one that was meant.

So the set is `ProfileNames`, read from the plugin's store beside the authority and the
admissions, `STORE.md` §616. A name is added by a record of kind `profile` and taken off by a
record of kind `removed`, and it is on the list where an addition of it in force names, among the
removals it was written after, every removal of that name the store knows: by its record, by the
summary entry's item or by a deletion record. A merge therefore brings every addition and every
removal each copy wrote, a removal wins over every addition that did not see it, and a name added
again after it, naming it, stands. A write of the plugin's deletes the additions a removal has
defeated, and never deletes a removal.

**It holds names and nothing else.** The rules, as records that name their nodes (§136), decide what
a name reaches. The admission records show who holds it, and this list settles which names there
are. Three places, three questions, none of them duplicated, and no fourth place where they could
disagree.

**A name this list does not hold grants nothing.** A client is given the profiles its admission
record holds that the list still names, read uncached with the record in its hold on every
request, and the resolver is handed only those. So taking a name off the list is the whole of
taking it away: a rule for it that stays in the store, or comes back with a merge, answers for
nobody.
**This reverses what this section first stated**, that nothing is authorized by the list and the
resolver has never heard of it, which made losing the list cost an operator their pick list rather
than anybody their access. The intersection makes it load bearing, and fails closed the way
everything here does: a record of a name that will not read stops the store, `STORE.md` §621 and
§624, and every client is answered `stopped` until it reads again. An addition whose name is no
name a claim can carry names nothing, and is no damage.

**This reverses the list as a key of the database's own custom data**, `KPG.Profiles`, holding
`{"profiles":["reader","ops"]}`, and four things that came with it. A merge took that key whole
from one copy, so a name only the other copy added was lost and a name only the other copy took
out came back, `CA.md` §204, where records of the store are each carried. The settings tab and
pairing both wrote the key, so the tab replayed its edit at OK as a difference against the list
as it stood then; each press is an act of the store now, composed again at OK against the store
as it stands then, and a pairing writes its addition in the admission's own write. A list that
would not read was an empty set, every client staying admitted and reaching nothing, and pairing,
renewal and the Profiles page refused to write over it, the page offering one button that
replaced it, the identity route telling a client `profilesUnreadable` and the audit giving a
refusal the reason `profile list unreadable` (§120), the operator's ruling of 2026-11-08: a record
of the store that will not read stops the store, as every record of the store does, so no state
is left in which the names alone are lost, and all of that went with it. And the key held at most
32 names, so the Profiles page refused a further name, OK left out a name past that ceiling, and
a pairing left an approved name off the list, which its dialog stated: no write of the plugin's
refuses a name for how many the list holds now, and a pairing still asks for at most 32 names,
which is the request's own limit.

**A name needs the authority first**, which reverses a name written into a database with no
authority. A name is a record of the store, written under the store key that creating the
authority writes, so the Profiles page refuses a name until an authority stands or a creation of
an authority waits for the same dialog's OK, `STORE.md` §627.

**An Add never overrules a removal the operator was not shown.** An addition names the removals of
its name that the Profiles page held at the press, a removal that only a deletion record tells of
once the name is known among them, so an Add that meets at OK a removal merged in since is not
written: a removal wins over an addition that did not see it, on the tab as everywhere else. The
page's line states while the dialog is open that OK will not add the name, and the log names the
name at OK, `STORE.md` §627. The name comes back by being added on the page again, an addition
that names the removal, and the page asks before that wherever rules or clients regain the name,
as for any removed name typed back in. The page offers neither the row that adds a name nor an X if
the store takes no write in the session, or if the store is split or outdated, `STORE.md` §636.

The one rule it applies is the issuer's, `AuthorityIssuer.IsUsableProfileName`, because a name that
cannot travel as a claim is a name no client can ever hold: it would be granted here and refused at
the certificate. `default` is refused by that rule already, so there is no second reservation written
beside it to disagree with the first.

Two things follow from it existing, and both are what it was for:

**The editor picks rather than types**, on both columns. A mask spelled by hand is a rule nobody
meant and a profile spelled by hand is a rule for a name that may not exist, and the second one is
worse: it grants nobody anything and reads exactly like a rule that works. `GrantSheet.Available` is
what is offered, which is this list less every profile already on the table, explicit and inherited
alike, because a profile is one row however it got there and narrowing an inherited one is done on
the row that is already there.

**Removing a profile touches the list and nothing else**, and that reverses the purge this section
used to require. `ProfilePurge` walked the tree and took a removed name out of every rule, because
a name left in the documents went on being obeyed and a profile of the same name created later
would arrive holding permissions nobody wrote for it. Each way the name came back then needed a
rule of its own. The page refused to remove while a group or entry dialog was open, since that
dialog's OK would put the rule back for its node. The walk reached every revision in an entry's
history, since restoring one copies its rules back over the live entry. It rewrote a revision
without touching it, since KeePass matches revisions across a merge by modification time and keeps
the local one where both carry that time. And it ran a second time over the live tree at OK, since
an API update made while the removal waited put a new revision naming the profile into the history
and, at KeePass's history limit, moved every older one down a place. None of that closed a stale
copy merged in, which brings the old rule back with the node's own time.

**The intersection closes all of them at once**, because a rule for a name off the list grants
nothing wherever it comes from: kept by a dialog's OK, restored from a revision, or merged in from
an older copy. The grant editor strikes such a rule through rather than hiding it, with "No
profile" as its state, removal needs no walk and is refused under no node dialog, and the page
counted the live tree's rules only, since a revision's rule was in force for nobody. **With
the rules in the store two of those ways are gone**, §136: a node dialog holds no copy of a
rule, and an entry's revision holds none, so restoring a revision changes no rule. The page
counts, for each name, the groups and entries of the tree at which a standing version of its
rule grants, read from the store, outside the recycle bin and the plugin's own group,
`STORE.md` §636. **Adding the name back is a full undo** for every rule and every record still
naming it, so the page asks first, stating how many rules come back into force and
naming every client that regains the name, each once by its client key, `CA.md` §223, so that a
client holding two certificates is one client and two that chose one name are two, named apart. A
client that renewed while the name was off the list was given a record without it,
`PAIRING.md` §312, and the certificate it renewed to does not regain it. Approving a pairing for a
removed name that clients still hold warns the same way, because pairing writes the approved name
onto the list.

### Resolution §137

**Nearest wins, per profile.** The walk runs from the entry up through its groups to the root and
stops at the first node whose rule for that profile answers. That rule's grant is the answer, even
when something further up granted more.

**The walk carries a limit, and a node that lets a profile through cuts it**, `STORE.md` §617.
The limit starts as every letter. At each node, a row that refuses, for a lost version or a
text that cannot be read, gives nothing and ends the walk. A row whose standing versions all
grant answers with the letters all of them hold, cut to the limit, and ends the walk.
Otherwise the node's switch decides: if it refuses, the profile gets nothing; if it lets
the walk go on, the limit is cut to the letters of each standing version that lets the profile
through, a rule taken off and a box cleared each holding what had arrived when it was written,
and the walk goes on. Above the root nothing arrives. The limit and the granted letters are
whole masks and the walk only ever intersects them, so an answer is never wider than any
standing version on its way allows, and a verb never stands beside a switch that no single
mask held beside it. `AclResolver` makes that single walk for every question: a verb, the
view of an entry, what a client may do at a node, and what the editor shows as arriving.
**This reverses a walk that read a document at each node and stopped at the first that named
the profile**, with nothing recorded and nothing cut: under it a rule taken off in a copy and
a rule widened above it in another gave, once the copies met, what neither copy had given.
The walk reads 64 nodes at most, and a create is asked a level short of that, so that the client
reaches what it made.

**Each profile is resolved on its own, and then they are combined with or.** A client holding two
profiles is permitted when either of them is. Resolving them together would let the nearest rule
about one profile decide for another, so holding an extra profile could take a permission away.
**And one profile has to allow whatever a request changes**, the operator's ruling R10 as amended on
2026-11-03. A removal asks the group the node leaves and the node itself, and is permitted only when
one profile allows both, since otherwise one profile's grant would undo the hold-back another
profile's rule makes, and two profiles would do together what neither of them may. The strip guard
of §136 asks each profile the same way. **A listing is the exception, being a read.** It is taken
where some profile may list, and shows every item that some profile the client holds may list,
whichever profile that is: an item appears only to a client holding a profile entitled to it, and
what the profiles pool is the way to it. A protected title or URL is shown on an item where some
profile the client holds carries `protected` beside `list` or beside `read` on that entry, which is
the rule a read of the entry serves the title and the URL by, so a listing and a read show a client
the same of them.

**Every failure denies**: a version that was lost, a text that cannot be read, an unknown verb, a
node with no chain to a root, a profile that no rule on the node or on the 63 nearest nodes above it
answers for, a client holding no profiles, a database that is not open, a store that is split or
stopped. A version lost or out of form refuses where it is found rather than being skipped, because
carrying on up the tree would answer with a permission the broken rule may have been taking away,
and the refusal names what it was: a rule here was lost, a rule here could not be read, rules here
made apart do not all grant it, or a limit here does not let it through, each with the node, §120.
**A record of a rule that fails the store's check is not such a failure at a node**: it stops the
store, and every client of the database is answered `stopped`, `STORE.md` §624, where a document
that would not read refused at its node alone.

**The switch is asked at the same time as the verb.** An operation reaching an attachment needs the
verb and the switch from the same rule, so a rule granting `read` without the switch refuses where
it is found rather than sending the walk up to a rule that would have allowed it. `protected` is
answered the same way and at a different moment: an attachment is a route of its own, so the router
asks before dispatch, while a protected value arrives inside the body of a change that is allowed.
So that question is asked by the handlers of changes rather than the router: each one that takes a
field value from a body asks it, creating or updating an entry or a field, and stripping a field,
through one helper that puts it to the resolver and records a refusal. That is the arrangement
every other question is kept out of, a check each site has to remember, and it is where this one
has to be, since only the handler holds the values in question. A change added later that takes
field values has to ask it as well. **This used to be asked by the reads and the listings too**,
each where it wrote a value into an answer; a read now serves what the caller's view holds, below,
and a listing asks its own condition of each item without a line.

**For the view, the resolver is asked once more, silently, how far the caller may read.** Every
answer about an entry and the entry's tag are made from one view of it, and the handlers ask the
resolver what that view may hold: `read`, `read` with `protected`, `read` with `attachments`, `list`
with `attachments`, and `list` with `protected`, each as one rule has to grant it and with no audit
line, for every entry read and twice for every change to an entry, of the node the change found
and of the node it left. The vault leaves out of the view what that answer does not open, so a
value the rules withhold is not there to be rendered or tagged, `API.md` §410. **A view holds
everything any route shows its caller of the entry**: a listing of entries shows a protected
title or URL where `protected` stands beside `list` or beside `read` in one rule, so for a caller
holding `read` both are in the view on either, asked through the condition the listing itself
asks, and a read serves them. **The view decides what a read serves**, a value going out exactly
when the view holds it. **And a read records what its view withheld from the walk that decided
the view**: the refusal of `read` with `protected` that the sight was made of is kept and handed
to `AccessCheck.Withheld` through the router's `ProtectedWithheld`, which writes the line an
operator reads with nothing asked of the rules again, so the line cannot differ from what was
served. If everything withheld is a title or a URL, a removed profile is named on the listing's
reach as well as on the read's. The recorded helper is asked by changes only, where it still
decides whether a protected value may be set.

The verb comes from the routing table, as `x-kpg-verb`, and **an operation that declares none stops
the plugin loading**. That is what keeps authorization from being something a new route can be added
without: there is no permissive default to fall into, only a document that does not parse. `none` is
a decision and it is written down, for the status route and the caller's identity, which read
nothing a rule is about, for a client's revocation of its own certificate, which touches no group or
entry a rule is about, and for the two pairing routes and the renewal, which a person authorizes by
reading a dialog rather than by a grant.

**`any` is the one value no rule can hold.** The two routes asking what a caller may do at a node
declare it, and the router answers it with this same walk, put once for each verb and each switch to
each profile on its own, so nothing new decides it. It asks about the node alone, as the KPG tab
shows a rule there, so a `delete` the group above refuses and a `strip` on a group, which no
operation can use there, are still reported: a mask is what the rules grant at the node, not a
promise that every operation it names succeeds. Per profile, because a switch belongs to its rule:
one profile's `read` and another's `protected` do not add up to reading a protected value, and one
grant made of both would claim they do. It is refused, and recorded, as a verb is, unless some
profile is granted some verb at the node. The title and the URL are the exception a mask does not
show: a protected title or URL is also read where one profile's mask holds `read` and another's
holds `list` with `protected`, since a listing shows that client both, §137 above; every other
protected value needs `read` and `protected` in one mask.

**The answer carries the node's own switch as well**, as `sealed`: whether the switch refuses, which
is when the KPG tab shows **Refuse any profile not named here** on the node ticked, in its third
mark, or standing for a version lost or out of form. It comes from the same rules of the node as
the masks, read in the same hold, so the two describe the node at a single moment. It is read
beside the walk rather than taken from it, since the walk for a profile whose row answers at the
node never reads the switch there. A client is told only its own masks, and a program given a
group asked for a way to check that the group refuses every profile it was not given, since a
group that does not looks right until somebody adds a rule above it. It is about the node and no
profile: it names none, and a switch refusing further up is not reported at a node under it, as
the box on that node does not show it.

`AclResolver` returns why as well as whether, naming the node whose rule decided by its identifier
and never by its title, because those reasons reach the audit log, §120, and a log is meant to be
readable by somebody not entitled to know what the database holds.

### Texts a client may write §146

**A text KeePass would evaluate is refused wherever a client writes it**, `400 placeholder`. KeePass
replaces placeholders, references to other entries and environment variables in what a field holds,
whoever wrote it, as the operator selects, copies, types, opens or prints an entry, over the whole
open database and without regard to these rules. Some placeholders act. So a client allowed to
change a single entry could have the operator's own click hand it another entry's password or start
a program. This reverses storing every value as written and warning the operator: selecting an entry
evaluates it, so there was no moment to look first.

**The rule is the search KeePass makes, made before the text is stored**, `openapi.yaml` §516:

- KeePass searches for fixed strings, and they are **a list in the plugin**, `Placeholders`, since
  KeePass hands out only the names of the five standard fields and what other plugins announce,
  which are read at each write. The beginning of a placeholder is enough, since KeePass joins some
  texts before it searches them.
- **A name between two percent signs is refused for its look**, such as `%API_KEY%`, since another
  computer may have a variable this computer lacks. An address encoded in UTF-8 is stored, and an
  older encoding can be refused.
- The text is searched **as the pane under KeePass's entry list may show it**, since a link clicked
  there is evaluated as it is shown: without some tags, and with a brace for each of some 300
  characters, most of them Chinese or Japanese, `FINDINGS.md` section 27.
- **Everything else is ordinary text**: a brace, a percent sign, `${HOME}`, `{id}`. Of random
  passwords of 20 characters about 1 in 650 is refused, and none without `{` and `%`.

It is kept this simple, the ruling of 2026-12-24, because granular rules are hard to maintain and to
understand.

**A title, a user name, a password, a URL and the name of a group or an icon are one line**, as in
KeePass's own dialogs. A line break there, or another character KeePass would press a key for, is
`400 control character`: a user name of two lines moved the password typed after it into whatever
had the focus by then. Notes and custom fields keep line breaks and tabs.

**The answer never depends on what the database holds**, so a value that is there already is no
exception: a client that may write it and not read it could send guesses and be told by the
exception which was right. The handlers ask it rather than a schema, because what a text may hold
follows from the name of its field, which can be in the path.

**Given up**:

- the target of a URL, §140
- a placeholder of a later KeePass, until the list has it, `TESTING.md`
- the placeholders of other programs, and of a plugin that announces none
- a placeholder a plugin announces with a tag or one of those 300 characters in its own name
- a variable whose name does not look like `%API_KEY%`, such as Windows' own `OS`, or whose first
  two characters complete an encoded character that begins before it
- anything the operator builds on a client's values, the ruling of 2026-12-23: a URL or a field with
  placeholders in it, a URL override, a trigger or a reference is to take in only what clients
  trusted with the whole database write, since two harmless texts can make a placeholder together,
  `docs/access-control.md`
- the content of an attachment, though KeePass evaluates a link clicked in it
- texts that are in the database already, since nothing tells the operator's own texts from a
  client's
- that a refusal can tell a client what another plugin announces

**Weighed and not taken**: refusing any name between braces, `${HOME}` among them; the strings in
KeePass's program, which puts some together as it runs; KeePass's own evaluation, which passes over
the placeholders that act and depends on the computer; storing a text whose placeholders reduce to a
constant, since a client can store the constant; and a lookup of this computer's variables, since
another computer may have others.

### The target window of auto-type §147

**KeePass picks the entry for a window by its title.** When the operator presses the global
auto-type hot key, an entry matches by default where the title of the window in front holds the
entry's title, with no window associated with the entry, and a single match is typed at once: the
user name, a tab, the password and Enter. Auto-type is on for every entry until somebody switches it
off. So a client allowed to update an entry and not to read its password could give the entry the
title of a page of its own, and the operator's next press of the hot key there typed the password
into that page. §146 is no help, since such a title is an ordinary text and nothing in it tells it
from an honest one.

**So a write that decides the window switches auto-type off for the entry**: a create, whose title
is the client's, and a title or a URL that changes, the URL because an option of KeePass's matches
by it as well. It is the entry's own switch, which wins over what the groups above are set to, so
neither the hot key nor a command nor a trigger types the entry, and KeePass evaluates nothing of it
for a window either. The operator switches it on again in KeePass's entry dialog. No route serves
the switch or sets it, `API.md` §407.

**The text typed is §146's, and leaves the switch alone.** A user name and a password are one line
without a placeholder, and KeePass matches neither to a window by itself, so a new one goes into the
window the last one went into. So a program that rotates a password costs the operator nothing, which
is the point: a switch that went off at each rotation would be switched on again without a look at
the entry. Notes, custom fields, attachments and what a group is called KeePass neither matches nor
types by itself, and a title or a URL sent back as it was moves nothing.

This is the change of its own the ruling of 2026-11-01 left the renaming to, which until then was a
warning in the operator's pages.

The following is given up, and written down so that it is not rediscovered as a defect:

- **KeePass does not tell the operator why.** Its commands for such an entry are gray and the hot
  key passes it over, so `docs/access-control.md` explains it and names the column of the entry list
  that shows which entries have auto-type off.
- **An entry a client made or renamed before this keeps its switch as it is**, since nothing in the
  file tells whose title it is.
- **Once switched on again, an entry is typed by the title it has then**, until a client changes the
  title or the URL once more.
- **A title, a URL or a window of the operator's own that takes in another text moves with it.**
  KeePass evaluates all three, so where the operator put `{USERNAME}` or a reference into one of
  them, a client that may change what it takes in chooses the window, and the switch stays on, since
  what changed is another field or another entry. It is the operator's to answer for, as every text
  that draws on what a client wrote, §146.
- **KeePass asks less often.** It types at once where a single entry matches the window and shows
  its selection where several do, and an entry with its switch off does not match. So where two
  entries of one site matched, a new URL on the first leaves the second to be typed without a
  question. And a page can be named after an entry with nothing written at all, which no switch
  here reaches. The option that always shows the selection answers both, and
  `docs/access-control.md` gives it for them.
- **A sequence of the operator's that names a custom field types what a client wrote there**, §146.
- **A browser extension picks an entry by its URL and asks no such switch.**
  `docs/access-control.md` warns of it.

Refused as ways to do it:

- **Refusing a new title to a client without `protected`.** It would change what `update` means for
  every client, the honest ones first.
- **Switching it off at every write**, for the rotation above.
- **Asking first how KeePass is set**, whether it matches by URL or a group has auto-type off. Either
  can change after the write, and nothing would look again.
- **Switching off only the matching by title and URL**, which would leave the windows the operator
  associated with the entry and the commands for it working. KeePass has options for that, for all
  entries at once and in its own settings, and nothing for a single entry. A plugin can switch those
  options off and on again around the matching of a marked entry, in the events KeePass raises
  before and after it, and in a trial only the associated window still matched. That holds only
  where this plugin is loaded: the same file opened without it has the renamed entry typed into the
  client's window, while the entry's own switch is in the file and holds there too. It also needs a
  mark on the entry and a way for the operator to take it off.

### The icon of an entry §148

**A client can give an entry an icon, and can read which icon an entry has.** An icon is one of
KeePass's built-in icons, a picture the client sends, or a custom icon the database holds already,
chosen by its identifier or its name. The existing verbs cover it: `create` and `update` to set it,
`read` to see it. `openapi.yaml` §517 has the members.

**A custom icon belongs to the database and not to an entry**, and that is what the rules below
follow from. Entries and groups share icons, those a client cannot reach among them.

- **No icon is changed, renamed or removed by a request.** A change would show on entries the client
  may not write. An icon that no entry and no history of an entry uses any more stays until the
  operator removes it, with KeePass's **Delete Unused Custom Icons**.
- **An equal picture is used again, but only where its name is equal too.** Never used again, every
  create would add an icon. Used again under another name, the next read would hand the client that
  name, and with it that the picture was in the database already.
- **A name is stored only where KeePass would save the file as KDBX 4.1 already.** KDBX 4.0 holds no
  name of an icon, and one named icon makes KeePass write 4.1, measured with 2.62, while an icon
  without a name leaves the file at 4.0. KeePass is asked which format it would write,
  `EntryIcon.KeepsNames`. The answer to the request tells whether the name was stored, since the
  client cannot know the format.
- **The bytes of a plain PNG in KeePass's own size are stored as they came**, so a client can
  compare the SHA-256 a read answers with a picture of its own. KeePass's icon picker encodes every
  picture again, and a PNG sent through it came back with other bytes each time, so an icon the
  operator added there seldom equals a picture a client sends.

**A picture is a PNG or an ICO**, the ruling of 2027-01-02, so a favicon can be sent as it is.
KeePass's icon picker takes more, and BMP, GIF, JPEG and TIFF were built first. A program converts
any of these itself, outside the KeePass process, which is the better place for it.

**KeePass loads and scales the picture**, with the calls its icon picker makes, `GfxUtil`, so an
icon comes out as if the operator had chosen the file there. The stored picture is a PNG, as the
picker's is. A PNG of at most 64 KiB and 128 by 128 pixels, the size the picker scales down to, is
stored as it came, less a color profile, EXIF data and all else but the picture and short facts
about it. Three things differ from the picker:

- **Of a favicon, the picture closest to 32 pixels is taken**, the ruling of 2027-01-01, and of two
  equally close the larger. A favicon holds a picture drawn for each size, and a large one scaled
  down is less clear than the one drawn small, so nothing is scaled here as long as a small one is
  there. The picker takes the largest. KeePass shows an icon at 16 pixels times the scale of the
  screen, so 32 is shown as it is at 200 % and halved at 100 %. The size does not follow the screen,
  since the same favicon would be another icon on another computer.
- **A picture that is not square keeps its proportion** where the picker stretches it.
- **The PNG holds a fixed resolution** rather than the screen's, so the same picture sent again is
  the same PNG, and the update changes nothing.

**A picture is checked before anything is written**, and outside KeePass's own thread: at most
512 KiB, the limit of an attachment, and 1024 by 1024 pixels. KeePass itself takes any bytes for an
icon and draws nothing where they are no picture.

**Only what draws the picture is handed to KeePass's loader**, `PictureFile`. The picker trusts a file
the operator chose, and GDI+ does whatever work a file asks for. Each rule is for a file that was
made and measured:

| Format | Rule | Without it |
| --- | --- | --- |
| PNG, in an ICO too | whole by its own checksums | one that was cut short is drawn as far as it goes |
| PNG | only the chunks that draw it and short facts, and at most 100 beside the picture | 489 KB took 24 seconds, and a stored PNG of 56 KB 2.7 seconds in KeePass's window at every start |
| ICO | the chosen picture alone, and a bitmap of at most 256 listed colors | 15,000 entries took 2.4 seconds, and 4 KB reserved 2 GB |

The following is given up, and written down so that it is not rediscovered as a defect:

- **A client that may write can find out whether exactly one icon has a name it guesses**, since
  that is when the request succeeds. An icon no entry of the client's uses is found that way too,
  and a client that may read the entry as well then reads the identifier and the digest of that
  icon. Its name protects nothing, and choosing an icon by its name is what the operator asked for.
  A name no icon has and a name several have are refused alike.
- **A second picture under a name ends choosing an icon by that name**, for every client, until the
  operator renames or deletes one of the two: no request changes an icon, and a name several icons
  have is refused, with everything else the request names. A changed picture sent under its old name
  does that, and a client can do it to a name another uses. The identifier, and the picture sent
  with its name, choose the icon all the same.
- **Nothing bounds how many icons a client that may write adds**, §142.
- **A client also learns whether the file is KDBX 4.1**, from whether a name was stored.
- **Windows decodes a picture a client chose inside the KeePass process**, in the check and, for a
  PNG stored as it came, wherever KeePass draws the icon. The limits keep the picture small, and
  nothing here defends against a defect in the decoders of the two formats.
- **An icon named here keeps the file at KDBX 4.1**, even after the operator removes what made it
  4.1 before.
- **A save that fails can leave an entry naming an icon that is gone**: where the operator gave
  another entry the added icon in the picker during that save, which takes the icon back out, or
  where a merge inside that save deleted the icon the entry had before. A read and KeePass's entry
  dialog then show the built-in icon stored beside it, and KeePass's entry list shows the last of
  the built-in icons.
- **An added icon stays after a save that fails where a merge inside that save replaced the entry**,
  since the version of the merge is left as it is and its history can name the icon.
- **A PNG whose checksums are right and whose picture data is nonsense is stored and shows
  nothing.** Only a client that makes one on purpose sends it.
- **An ICO is refused where the chosen picture is a damaged PNG**, whatever its other pictures are.
  A bitmap in an ICO has no checksum, so damage to it is seen only where too much of it is missing,
  and is stored otherwise.

Refused as ways to do it:

- **The other formats of KeePass's picker.** GDI+ does the work of a GIF, a JPEG and a TIFF before
  anything can stop it, and each needed a parser here that finds what a file asks for. A GIF of 48
  bytes took 1.9 GB before its size was known, a JPEG of 100 KB 22 seconds for 25,000 empty
  segments, and a TIFF of 520 KB 32 seconds, past two earlier versions of its checks. A BMP needed
  none, and is left out to keep the rule at two formats. An EMF and a WMF are lists of drawing
  commands and no picture, and Windows would carry out the commands of a client inside the KeePass
  process. SVG and WebP are formats neither KeePass nor GDI+ reads.
- **Storing the name always.** It would take a KDBX 4.0 file to 4.1 for a name, which a request of a
  client should not decide.
- **Refusing a picture with a name in a KDBX 4.0 file.** The client would have to know the format
  beforehand, and the icon is what it asked for.
- **Serving the picture, or a list of the icons.** A digest is enough to compare, and a list would
  show names of icons that only entries out of reach use.
- **Encoding the picture again, as the picker does.** The digest would then match nothing the client
  has.

## 7. Spec-first routing §118

The OpenAPI document is the routing table, and it ships as an embedded resource.

- Handlers bind to **`operationId`**, never to a path.
- At startup, every declared operation must have a handler and every handler must answer to a
  declared operation. A mismatch is a **startup failure**, not a 404 discovered later.
- Path templates capture parameters. Bodies are validated against the declared schema **before a
  handler runs**.
- **No schema library validates the body**, because every candidate costs more than the subset this
  wire carries is worth: fourteen assemblies, twenty, or a license an MIT plugin cannot take. A
  checker for that subset takes its place, one object of strings and arrays of strings with a map
  where the schema declares a map, plus a **startup refusal of any schema it does not implement**: a
  body's, a path parameter's or a query parameter's, held keyword by keyword to a list of what each
  type there may state, so that anything the checker would not act on refuses to load. That is what
  keeps a subset from becoming a gap: a construct nobody implemented stops the plugin loading, and
  can never be a body that went unchecked because the checker did not recognize its schema. **A
  parameter's own fields are held the same way**: `required`, `style`, `explode`, `allowReserved`
  and `allowEmptyValue` stay as OpenAPI has them where the parameter sits, because the router reads
  a segment, one `name=value` pair or a header line as it arrives and keeps none of them. Only the
  schema used to be read, so a query parameter declared required loaded, and the router served a
  request without it. **A string may carry a `pattern`**, compiled as the document is read and held
  to what JSON Schema means by a pattern, which is ECMA-262's: there `$` is the end of the value,
  where .NET's also matches before a final line feed, so the checker writes it as `\z`. A pattern is
  held to the subset the two readers agree on, and a pattern stepping outside it stops the plugin
  loading: `.`, `\s`, `\a` and `\e` mean different things to each, and `\A`, atomic groups, inline
  options, class subtraction and the rest are .NET's alone. `BodyCheck.Portable` names them.
- **The grammar is `Newtonsoft.Json`'s and the policy is ours**, which is the split worth keeping.
  Parsing JSON correctly is solved better elsewhere than it would ever be solved here, and one
  assembly against nine decides which. Deciding what this wire may carry is a decision, and stays
  where it can be argued with. The trap named on the branch that measured this: refusing a schema
  library is a decision about validation, and letting it become a decision to own a grammar is a
  much worse trade on the wire an unauthenticated caller reaches first. The counts are on
  `spikes/json-reading`.
- **A body is flat except where its schema declares a map**, which is one construct: a member of
  `type: object` whose `additionalProperties` is the schema of each of its members, an object of
  strings with fixed names, and whose `maxProperties` bounds it. `createEntry` declares the one map
  there is, under `fields`, and that reverses the rule this section held from the start, one flat
  object of strings and arrays of strings, from which `API.md` §409 argued that an entry's fields
  are added one request at a time. A program making an entry with several protected fields then
  needed a request for each, and a failure between them left an entry missing a field, so
  `createEntry` takes the custom fields with the entry, the operator's ruling of 2026-12-18, and the
  entry with every field is one write. A map is read under the names the operation's schema declares
  a map under, `SpecOperation.Maps`, and an object under any other name is refused before a schema
  is asked, as it always was. The router refuses to load a document in which an operation declares a
  map its handler does not name, `VaultHandlers.Maps`, so a map reaches no handler that reads its
  body flat. `BodyCheck` implements those keywords in that place and refuses them in every other, a
  list or a map inside a map's member included. **Nothing else loosens**: the store's strings, the
  rules among them, are read by the flat reader, which refuses an object anywhere inside them. The
  subset grew by that one construct and is still small enough for a checker of its own, so the
  counts on `spikes/json-reading` still decide against a library.
- An undeclared path has no handler to reach, so **spec-first routing is default deny** by
  construction, which is the same posture as the ACL.

Each operation declares the verb it needs, and the authorization layer reads that from the document
rather than from an attribute in code, so the specification stays the single account of what the API
permits.

**The router asks the rules, not the handler**, because a handler that asked for itself could
forget to, and a route added later would then be a route with no rules on it. A route supplies only
the node it is about, as a selector beside its handler: an operation that declares a verb and names
no node stops the plugin loading, and so does a node named for an operation declaring `none`, since
a selector nothing consults reads as authorization that is happening and is not. So a route that
reads or changes the database arrives with no machinery of its own: a verb in the document, a node
beside the handler, and the router does the rest.

**Nodes that no route serves are left out before the router asks anything.** The node a route names
is found by the vault, and its lookups and listings leave out the recycle bin and every group the
store records as a bin, §138, and the plugin's own store, `STORE.md` §633, as nodes that are not
there. So the router's first question about any of them is the question about an absent node, the
rules are never asked about them, and no handler is handed such a node: a route added later reaches
none of them without code of its own, which `StoreOnEveryRouteTests` holds for every route the
document declares.

**It asks where the database stands still**, §119, which reverses asking once before any handler
ran: a rule taken away between that answer and the handler's read was served regardless. A
request that changes nothing is asked about inside the hold its handler reads in. A change is
asked about inside a hold of its own before its body is checked and before anything is queued,
where the answer can only refuse, and again inside the change's own turn, where the answer is
acted on.

**HEAD is decided, and the decision is that every GET declares one.** The two are declared
separately and bound to one handler, which is what makes RFC 9110 section 9.3.2's "identical to
GET, except no content" true by construction rather than by two implementations agreeing.
Deriving it instead would have left this document an incomplete account of what the API answers,
which is the one thing it is for; refusing it would have left an HTTP requirement unmet for no
gain. **A pair carries one verb between them**, one reach, one node it asks about, one answer about
needing a certificate, one bound on each segment it captures, one body or none, one set of query
parameters, one answer about taking `If-Match` and one guard. The plugin refuses to load a `get`
with no `head`, or a pair that disagrees about any of them, because a `head` governed differently
would answer whether a node exists to a caller its own `get` would have refused, which is an oracle
rather than a route. The answer carries no length, which section 9.3.2 permits: it asks for the
same header fields as GET and allows omitting the ones determined while generating the content.

**And a refusal to a HEAD carries none either, which is the part that was left implicit and was
therefore wrong.** RFC 9112 section 6.3 forbids content on a response to HEAD, and a refusal is a
response: the rule is about the method the client asked with, not about whether a handler ever ran.
So the transport carries the method from the moment the request line yields it, and every refusal
decided below the router answers a HEAD with headers alone, including the ones that judge the target
or the version before the head is believed. A refusal that made it out with a body would have been a
correct route breaking the rule its own answer keeps.

**One refusal is ordered by what it must not reveal.** A caller with no certificate is told the same
thing on a path that does not exist as on one that does, because answering 404 for the first and 401
for the second would let anybody who reaches the port map the API by asking. The exception is a path
whose operations need no certificate: those are declared in a document that ships inside the plugin,
so a 405 there reveals nothing that reading the document would not.

**An operation may have a precondition the document cannot state.** Pairing has one: its routes are
open to a connection that arrived on an invitation and to nothing else, which is neither identity
nor a body. The router asks the operation's own subsystem, before it looks at a body, so a caller
that may not reach a route never learns whether what it sent would have been accepted.

## 8. KeePass integration §119

The part with the most ways to go wrong, because a plugin shares the password manager's process.

**Reads happen on the connection's thread, with KeePass's thread held still, and writes run on
KeePass's thread.** That is the third answer this section has given, and it reverses the second.
An earlier draft marshaled every database read onto the UI thread, which bought a safety KeePass's
object model does not document anyway and created the deadlock risk it then had to mitigate. The
rule that replaced it let reads run beside KeePass's thread with nothing between them, and review 4
measured what that cost: lookups that missed nodes that were there, sweeps that met slots a removal
had emptied, and nothing on the reading side able to tell. A read still runs on the connection's
thread, and KeePass's thread now waits for it, in a turn of its own.

The platform's requirements for each operation, measured rather than assumed:

| Operation | Thread | Reason |
| --- | --- | --- |
| Read databases, entries, strings, binaries | **connection thread**, in KeePass's culture, with **KeePass's thread held still** | `DocumentManager.GetOpenDatabases()` answers from a background thread, which the end to end tests exercise from another process; KeePass's own thread changes the tree with no sign of it, as the first rule below explains; every dictionary in the tree is searched in the culture of the thread asking, as the second rule explains |
| Mutate in memory | **UI thread**, with the save | the objects belong to no thread, and this row read connection thread until the writer was built: a change and the save that keeps it are one marshaled call, so that nothing can open a dialog on the node between them |
| **Persist** | UI thread | `MainForm.SaveDatabase` blocks interaction, shows warnings and touches the window; disassembling it is what settled that |
| Ask the operator a question | UI thread | it puts a window on the screen |

So the rules here:

- **Reads happen on the request thread, and hold KeePass's thread still while they do.** Running
  them there is proven: KeePass's objects answer a background thread. That they can be read while
  KeePass's own thread changes them was not proven, and turned out to be false. That thread
  changes them with no sign of it, for an operator's edit, a merge or this plugin's writer.
  Measured: a lookup of the last group in its list missed it 20,762 times in two million while the
  list was being changed, a sweep met a slot a removal had emptied and threw inside KeePassLib, and
  asking `List<T>` for its version caught five to twenty-seven of twelve thousand misses, because
  the version moves after the size. Taken again, as the reads once were, a read answers only what
  threw.

  **So a read waits for a turn on KeePass's thread, which waits in the turn until the read is
  over.** Measured over the same churn, holding KeePass's thread missed nothing and threw
  nothing. It waits through `WaitForSingleObject`: a managed wait on a thread with windows runs
  the messages other processes send to them, and KeePass locks, exits and opens files on such
  messages, which happened inside a hold and left the read believed. A message sent to KeePass's
  window waits for the hold to end, as it waits for anything else that thread does.

  **One hold per request, which reverses a ruling.** A hold was one step, a sweep, a lookup or a
  walk up the rules, and between the steps of one request the tree could move as it always
  could. That was ruled acceptable and turned out not to be: a rule taken away after the router
  had asked still let the read through, and the read then served the database as it stood after
  the edit, so a value typed into an entry once its group was sealed went out to the client the
  seal was for. A client revoked or a profile taken off the list between the two was served the
  same way, and a tag was of one moment and the content beside it of another. So a request that
  changes nothing is decided inside one hold and answered with the database as it stood there,
  the operator's ruling of 2026-11-10:
  the caller's admission record and the profile list are read again, the node is found, the
  rules are asked, the handler reads what it serves, and the answer and its tag are made of
  that, all of one moment. The rules are asked once, there, and no longer before it. A caller the
  database stopped admitting while its request waited is answered inside the hold as its next
  request would be: `401 unpaired`, or the `503` of a database that locked or holds two
  authorities. **Work that is not a request keeps a hold per step**: the admission record a
  connection is judged on as it arrives, and the databases the gate is serving.

  **Everything derived from an entry's values is made once the hold has ended, and still describes
  that moment.** This reverses the handler reading an entry's values and taking its tag inside the
  hold, decided on 2026-11-13 on a measurement. No write is refused for an entry's size, §142,
  so reading an entry's values and digesting them into its tag grow with whatever a client wrote
  there, and inside the hold that work was KeePass's thread standing still for it: about
  forty-five milliseconds for every request handing out the tag of an entry of fifty strings of a
  million characters. Inside the hold a read takes nothing of the entry but the caller's view of it,
  `VaultEntryView`, which keeps the objects the strings and attachments were held in at that
  moment and reads none of them. KeePass replaces a `ProtectedString` and a `ProtectedBinary` and
  changes neither in place, and both are built to be read from a second thread;
  `KeePassContractTests` pins the public surface of both and that reading. So the values, the
  attachments' bytes and digests, the tag, the condition asked of it and the answer are made on the
  connection's own thread once the hold is over, of the entry as it stood inside, whatever the
  operator has done to it since: the same request then held KeePass's thread for under a tenth of a
  millisecond. A read measured an entry's strings there as well while it was held to a ceiling,
  §142. No length of a string is taken now, and the values of an answer written as it is sent are
  read later still, where the transport writes them, §143. Everything that reads the database stays
  inside the hold, the audit line for a withheld value with it, which is composed there and written
  where the answer is served. A change still takes its tags inside its own turn, where the
  comparison and the change are one step.

  **The strings of a view are made after the hold as well, and a listing is written after it.**
  Whether each of an entry's strings is protected and whether a listing shows it are several
  comparisons of its name by the culture's collation, and no write bounds how many strings an entry
  holds either: made as the view was taken, that held KeePass's thread four milliseconds for an
  entry of ten thousand strings and fifty-five for a hundred thousand. So what is taken inside the
  hold is a copy of the lists the entry keeps its strings and attachments in, which KeePass does
  change in place, and of the database's settings for which names it protects, which the operator
  can change in between; the view's strings and attachments are made of those the first time the
  view is asked for them, after the hold, and a name the entry does not hold is found missing there.
  The copy is what still grows with the entry: 0.3 milliseconds for ten thousand strings and three
  for a hundred thousand. A listing is parted the same way. The rules decide which groups and
  entries a caller is shown, and which titles and addresses of them, and are asked inside the hold.
  The listing is written once the hold has ended, from the descriptions taken inside it, and each
  title is read then, since writing a listing takes megabytes for a large database and a decrypted
  copy of every protected title it shows. A group, and what a client may do at a node, are read and
  answered inside the hold as before.

  **A whole request still holds the thread only briefly.** Over ten thousand entries, through the
  real router and vault and without the reading of the store, below: twenty-two to twenty-six
  milliseconds to list every entry, which is the sweep and the rules asked of each, and about
  thirty-one where the database protects titles and addresses, whether or not the caller is shown
  them, since whether it is shown them is asked of each entry. The 2.3 MB of JSON is written after
  the hold, which took the listing to fifty-five milliseconds of hold while it was written inside,
  and to about ninety where a copy of each protected title was decrypted there, §136. A read of an
  entry holds the thread to find the entry, ask the rules and copy its lists, and no longer for what
  the entry holds. `FINDINGS.md` has the table, under "Reading while KeePass changes the tree".

  **The plugin's store is read once for each hold**, `STORE.md` §620, and that reading is part of
  what a request holds the thread for. Every entry of the database is walked with its history,
  the recycle bin included, since a record counts wherever it sits, and every question of the hold
  is answered from that one reading: whether the store holds the gate back, and which entries the
  API's guard leaves out. `IReadHold.Stamp` names the hold, so a second question inside it reads
  nothing, and on KeePass's own thread, where the tree can move between two questions of a turn,
  every question reads afresh. Between two holds the plugin keeps the checked form of each
  version of the store, by the very string objects it holds, and nothing else: a version nothing
  changed is not read or decrypted again, and a string beyond the reader's ceiling is asked its
  length and never read. A request takes four holds that read the store: its name is resolved in
  one, whether the store holds the gate back is asked in the next, its client is admitted in the
  third and it is decided in the last. A change of the API's reads it once in its turn on
  KeePass's thread, from the lookup of its node to the change it hands the writer, however many
  questions that turn asks. No thread waits on a reading: a reading takes what is kept without
  waiting, and one beside a lapsed hold reads with nothing kept, so a lock never waits for a
  reading to end. A read whose hold lapsed ends at its next question of the store once a newer
  hold has asked one, answered `503 busy`, so it takes nothing kept away from that hold. And the
  work under each store key a file brings is bounded, `STORE.md` §649:
  past thirty-two keys nothing is judged and the store is split. The question of which store to
  keep, asked on KeePass's thread over the main window and never at a connection, reads each store
  once as if its key were kept, plans its keep over that reading and reads once what the keep
  leaves, each reading taking the checked forms of the reading it is made from, so that a version
  checked under every key found is not checked again for each key, and what is checked afresh is
  each keep's own records and a version of an entry's history the reading before did not check
  under every key: measured over thirty-two keys beside the ten thousand entries below it, in
  Release, it took 0.71 to 0.78 seconds at the median, where it took 2.55 with each reading
  checking every version afresh, and the keep written after it 0.33 to 0.43 seconds against 1.27,
  most of what is left the authority of each store read and each keep's own records checked under
  every key, a cost of the ceiling rather than of a split two copies leave.

  **Measured through the real router and vault**, over ten thousand entries in a hundred groups
  beside a store of 282 entries, in Release, the median of twenty-one runs: without history, the
  hold a connection is judged in 3.5 milliseconds, a read of an entry 3.5 and a listing of every
  entry 39; where every entry holds ten history items, KeePass's default limit, 21, 25 and 86.
  The first reading, with nothing kept, adds about forty milliseconds once. A change's turn reads
  the store once: 2.6 milliseconds, and 21 with full histories, where each of its two questions
  read it and it took 6.3. A file whose 1,000 entries each bring a key of their own is
  read again in a millisecond, where each key was asked of every version and it took nineteen
  seconds, which every hold would have outlasted. So the walk is what
  grows with the database, as `STORE.md` §620 estimated, and a database in which every entry
  carries a full history is where it shows: under a tenth of a second of KeePass's thread for that
  listing, against the five seconds a hold is let run. **A listing also grows with the depth of the
  tree and with the profiles a client holds**, since the rules are asked of each entry: ten thousand
  entries under twenty levels of groups, for a client of thirty-two profiles whose last alone is
  granted anything, took 291 milliseconds, and 905 under sixty levels with protected titles. Each
  question reads every node on its way once for all the profiles, and asks a profile only of the
  nodes that hold a rule. `FINDINGS.md` has the figures beside the
  table above.

  **A write of the operator's into the store is made on KeePass's thread, in memory**, `STORE.md`
  §627: the store read in the writer's turn, the plan, every entry the plan touches asked about
  (§124), and the entries changed, which marks the database as changed and saves nothing, the save
  being the operator's. Beside the same ten thousand entries and a store that starts at the same
  size and gains an entry with each write, the store's own write of a Recreate, which is that span
  and not the writer's own questions or the redraw of KeePass's window, took 13 milliseconds at the
  median and 32 where every entry holds ten history items; the first write of a run without
  history, 77 milliseconds, is warm-up, since every write reads the store afresh and keeps nothing.
  A write is made at the settings dialog's OK and at keeping an authority or a store over KeePass's
  main window, a single press each. A client's request writes into the store for a pairing, a
  renewal, a certificate given up and a change that has to record the recycle bin, and each of those
  is saved. `StoreReadingCostTests` measures it, and `FINDINGS.md` has the figures.

  **The rules a group's or an entry's dialog changed are such a write, made as that dialog
  closes**, `STORE.md` §629. The KPG tab of the dialog holds every press, and the handler of the
  dialog's close, where the dialog's result is OK, hands them to the writer: the store is read
  once with every entry in the writer's turn, the versions are composed over that reading, each
  mask a version records cut to what arrives at the node in it, and the write is planned and
  applied against the same reading, the database marked and nothing saved. It is made at the
  close and not at the press because KeePass's own handler has applied the dialog's fields by
  then, and because an OK pressed while a save of the plugin's own pumps under the dialog is
  handled inside that save: the close comes once the save has returned, where a write at the
  press would be made inside the save and lose its mark to it. Any other close writes nothing.
  A write that is refused, and every pressed change that was left out of a write, each with
  its reason, a version that no longer fits among them, is
  named in the log and told in a message box of the plugin's own, posted to KeePass's main
  window so that KeePass has handled the dialog's result first; a box of KeePass's own would
  count among the windows KeePass is waiting on, and every write of the API's would be refused
  while it stood. **This reverses a rule written into the dialog's own copy of the node's
  custom data at every press**, which KeePass put back onto the node at OK, §124. An OK above many
  nodes holds KeePass's thread, for a time measured beside ten thousand entries in Release: an OK at
  the root group above 200, 2,000 and 9,000 versions that follow it, each written anew, took 126,
  489 and 1,928 milliseconds at the median, `STORE.md` §643.

  **The rules are read in the hold that asks**, from the store's reading of that hold, worked
  out at the first question about a rule and kept with that reading alone, `STORE.md` §620. So a
  read of an entry, a listing and a question about access take a single hold and a single
  reading of the store, a change a single hold before its turn and a reading in each, and the
  hold a connection is judged in works out no rule. `RulesInTheHoldTests` holds the counts.
  **Every renewal a write above ever made costs every later hold and every later OK above it,
  for good**, since KeePass keeps the deletion record a renewal leaves and the list of the
  version written anew only grows: a hold passes a second after about 1,890 writes above 2,000
  versions, and an OK above them after about 110. `STORE.md` §643 has the line each follows,
  and §644 what would take the growth away.

  **Nothing that waits runs inside a hold**, since the operator's window waits with it: not the
  writer, which waits on that thread itself and is refused as a defect, not the audit's pacing or
  its file, not a dialog and not the network. So the answer is kept inside the hold and written
  to the connection once the hold has ended, each decision's audit line is composed where the
  decision is made and takes its turn once the hold is over, §120, and a line logged inside a hold
  is handed to the log's own writer, as every line the log is given is, §120.

  **Liveness now depends on KeePass's thread, which is the cost the earlier rule existed to
  avoid**, and it is bounded rather than denied: a hold whose turn has not come in ten seconds,
  and a hold that outlasts five, is answered `503 busy` rather than trusted, a read's and a
  change's asking before its turn alike. **The name of a connection is resolved in such a hold too,
  before TLS**, so where that hold fails the connection is closed with no answer: no certificate can
  be chosen for a name that was compared with nothing. A turn is normally under a millisecond away.
  With every connection the gate allows reading at once it is as far away as the holds in front of
  it are long together: under a second for reads of an entry in the largest database measured, and
  one to three seconds for listings.

  **An in-memory mutation travels with its save**, which is a correction to an earlier draft of
  this list rather than a refinement of it: the objects belong to no thread, as the reads show,
  but a change made on the request thread and saved on the UI thread has an instant between them
  for a dialog to open on the node, and the whole of the writer's argument is that there must not
  be such an instant.

  **And a change is decided inside its own turn**, for the reason a read is decided inside its
  hold. The router's answer was the only answer, given before the change was queued, and a
  change can wait behind a save for as long as the save takes: a string marked protected in the
  meantime was written over for a rule without `protected`, a rule taken away still permitted
  the write, and an entry moved under a narrower rule was removed by the rule of the group it
  had left. So the caller's record, the profile list and the rules are asked again in the turn,
  against the node as the change finds it, and that answer is the answer acted on. The router
  still asks before the change is queued, and that answer can only refuse: a request nothing
  permits is turned away before its body is checked and before it waits for the writer. **That
  asking is a single hold**, as a read's decision is: the node is found and the rules are asked,
  both sides of a removal among them, of one tree, where a lookup and each walk up the rules
  would otherwise be a hold of its own with the tree free to move between them. Its answer is
  kept until the hold has ended. A hold that cannot be taken is answered `503 busy` with nothing
  decided, and a hold that does not last is answered `503 busy` with the line of what was
  decided in it kept, §120. A caller no longer admitted by the turn is answered there as a
  read's is, and rules that cannot be read there are `503 busy`.

  **So a read sees a change before its save does.** Reads take no lock against the writer, and
  the writer's save pumps, so a read can be served in the middle of a write's turn: a change is
  in the tree for every other connection from the moment it is made, and a save that fails takes
  it back out: a read in between can be handed a node, and with `read` its values,
  that is then withdrawn and answered `404` like anything absent. It shows nothing the rules
  would not, and it is what the read would have returned had the save landed. That is accepted
  rather than locked against, because taking the writer's lock for a read is waiting on the user
  interface thread's save, which is what this rule exists to avoid; `openapi.yaml` §501 documents it
  for the client.
- **A read runs in KeePass's culture**, which corrects the first row rather than refining it: it
  ran in whatever culture the pool thread had. Every dictionary KeePass keeps by name, custom data
  and an entry's strings and attachments, is a sorted tree under the default comparer, which
  collates in the culture of the thread asking. KeePass's thread runs in its translation's, which
  `MainForm` sets from the language file, and a connection's thread in the regional format's,
  because KeePass.exe declares no target framework and .NET Framework then lets no culture flow to
  a new thread or a pool item. When the two collate differently, Danish and English among them, a
  tree sorted in one is searched in the other's order and a key that is there is missed: an admitted
  client was refused `401`, a listed field was served empty and a listed attachment answered `404`,
  a seal was walked past to the grant above it, and two authorities were read as one. So
  `GateListener` takes the culture of the thread that makes it, which is KeePass's, and serves
  every connection in it, and a lookup is the one KeePass would make, whether it is KeePass's code
  making it or this plugin's.
- **Persistence takes a turn on KeePass's thread and waits for it with a clock**, never
  `Control.Invoke`, which has no timeout. One writer owns every write, so a request thread does
  wait on the UI thread. The clock buys a wait that ends: a marshal that does not complete fails the
  request rather than deadlocking it. `DatabaseWriter` is that writer, and there is one of it rather
  than one per subject: it was pairing's alone while pairing was the only thing writing, and the
  database API took the same writer and the same rule rather than a second one.

  **Every turn on KeePass's thread comes from one queue, and starts when KeePass is idle.**
  `ControlUiThread` is the queue, served one turn at a time in the order it was joined, except that
  inside a pump a read goes ahead of a write queued before it, below. A turn
  starts on `Application.Idle`, which WinForms raises once everything in the thread's queue has been
  handled: posted work, input, repaints and timers. **Posted with `BeginInvoke`, as every write once
  was, a turn goes ahead of all of them**, because Windows hands out a posted message before input
  and makes a timer's message only once nothing else is queued. Measured with thirty-two threads
  each taking the thread for seventeen milliseconds at a time: turns posted one by one delivered one
  of sixty mouse moves to the window in three seconds; turns that first asked whether input was
  waiting let input through and held a timer off for six hundred milliseconds whenever no input
  came, which is what KeePass's inactivity lock and its clipboard clearing run on; turns started on
  Idle left input waiting at most for the turn it arrived during, eight to eleven milliseconds at
  the median, and a hundred-millisecond timer never more than 125 between ticks, against 112 with
  nothing queued. **A read also starts on a slow fallback timer**, because a loop that is not
  WinForms' never raises Idle, a message box's or `DoEvents` itself; a write never does, which
  the rule about KeePass's own operations below depends on. The timer starts over after every
  turn. Left running through a hold longer than its interval, it was due again as the hold ended:
  reads followed one another ahead of KeePass's own timers and of every write in the queue, and a
  save's `DoEvents` returned only when the reads stopped. **A
  dialog of Windows' own is answered before a write is queued**, since no turn comes round under
  one: a message box, a task dialog or a file dialog is a window of class `#32770` on the thread,
  which a form never is, and any thread can see one there in about twenty microseconds without
  asking the thread anything. `spikes/keepass-thread` holds the probes.

  **No turn starts inside a merge, and that reverses the reason the timer was given.** A read
  inside a pump was held to be harmless, and inside a save it is, because the tree stands still.
  A merge is the other case: `PwDatabase.MergeIn` adds and overwrites groups and entries first,
  then moves, reorders and deletes them in passes of their own, and the status logger it is
  given pumps through `DoEvents` between one step and the next. The timer ticked there, and the
  read it served was of a tree that was neither database: driven against KeePass's own merge of
  forty entries, a read asked for at the merge's first step was answered inside it, with none
  of the forty. Nothing KeePass announces is that question. `MainForm.UIIsInteractionBlocked`
  is raised around a synchronize and an import and around every save as well, where a read is
  welcome; the progress window is XML Replace's, and a synchronize's or an import's only where
  KeePass shows them in its status dialog; a merge another plugin runs raises
  neither. **So the queue looks for the merge where it cannot be missed, on the stack of
  KeePass's own thread**: every merge KeePass runs ends in the one method, whose body is far too
  long to be compiled into its caller, so a thread inside it has its frame, and `MergeWatch`
  finds it by name in twenty to fifty microseconds. Each round of the queue asks first, with
  something waiting and never otherwise, and serves nothing while the answer is yes, on Idle as
  on the timer, since a WinForms dialog shown from inside a merge raises Idle inside it. The
  read keeps its place: it is answered from the merged tree on the tick after the merge ends,
  or `503 busy` when its ten seconds run out first. **A KeePass with no method of that name
  leaves nothing to look for, and there the timer serves no read at all**: reads wait for Idle
  as work does, a read under a long save or a message box is answered `busy`, and the log names
  what is missing as the plugin starts. Two things the look cannot see. A merge on a thread
  other than KeePass's, which KeePass has none of. And a merge stopped part way: Cancel on XML
  Replace's progress window ends the method early, and the partly merged tree it leaves is from
  then on the database, for the operator's own eyes as for a client's.
  **An export that takes the parent groups along is looked for the same way**, in the overload of
  `ExportUtil.Export` that writes. For as long as that runs, KeePass has a copy of what is
  exported in the place of the database's root group, without the plugin's store, and a read
  served there would be answered `503 lost` for a database that has lost nothing.
  `ReadsDuringAMergeTests` drives KeePass's own merge under every merge method, and
  `KeePassContractTests` reads who calls it off the IL.

  **The bound has two halves, and only one of them is a timeout.** Work still sitting in the queue
  when the timeout expires is withdrawn, so the caller's "no" is true of the database as well: the
  alternative is a write that lands minutes after the client was refused and its certificate
  destroyed. Work that has already begun cannot be withdrawn, and there the wait runs to completion
  rather than to the clock, because releasing the writer's lock while its own write is still going
  on is the race the single writer exists to prevent. That half is bounded by the work instead,
  which for almost every write is a file save and a dialog that closes itself. **Two saves that
  have already gone wrong are the exception**, and they are named under the next rule rather than
  hidden here: both put a message box on the screen and both wait on a person, so a request that
  provokes one holds its thread and the writer's lock until somebody presses OK. Nothing here
  bounds that, and pretending otherwise is what this paragraph used to do.

  **For a database KeePass opened from a URL, the work is the network's.** The writer's check before
  the save reads the file. The save reads it again, uploads it beside the old file and by default
  reads it back, asks whether the old file exists, deletes it and moves the upload over it, so that
  for a moment the URL holds no database. The writer's check after the save reads the file once
  more. Each is a request on KeePass's thread, under the writer's lock, bounded by the timeout the
  operator set on the connection, or else by the framework's: 100 seconds for an answer and 300 for
  each read of it, and nothing for the whole. For a server that has stopped answering that is
  minutes, for every write and for every other write waiting behind it. A pairing and a renewal read
  the file on their connection thread as well, before the operator is asked and again after the
  dialog, at most five times in the two seconds a busy KeePass is given to settle.
- **A plugin-wide write lock.** It closes the one race this design can close cheaply: two requests
  mutating the same entry at once. It does nothing about a user editing in the UI at the same
  moment, which stays exactly as unprotected as it is today.
- **No API request raises a dialog of KeePass's own that could have been foreseen.** An
  unattended agent must not be able to prompt somebody's screen, so anything behind the spec
  router that would need a human answer is refused with a distinct status instead.
  `MainForm.SaveDatabase` asks three questions that can be seen coming, and a write that would
  meet any of them is refused `503 busy` before the save is attempted: saving disallowed by
  policy, a database with no file yet, and a file on disk that is not the one KeePass read. The
  third is the one an ordinary client provokes, because a database on a shared or synced path
  meets it without anybody having misconfigured anything. **It is refused whether KeePass would
  ask or merge.** With `SaveForceSync` on, KeePass asks nothing and synchronizes, and that merge
  still runs inside the request and underneath the write, and can still stop for the other
  file's key or to warn about what it found.

  **The third is refused on a read of the file the save does not share**, so it is narrowed rather
  than closed. The writer reads the file inside its marshaled call, before the change, and
  `MainForm.SaveDatabase` then pumps messages as it raises its block and raises `FileSavingPre` to
  every plugin before `PreSaveValidate` reads the file again, while another process rewrites a file
  without waiting for either. A sync client finishing its copy in that gap still puts the
  question, or the merge under `SaveForceSync`, inside the request, which holds the writer's lock
  until somebody answers. The gap is the length of the save's own start.

  **Two remain, and both are a save that has already failed.** `MessageService.ShowSaveWarning`
  when `PwDatabase.Save` throws, and the verification warning when the bytes on disk are not the
  bytes written. Neither can be known before the save, and both report damage the operator has to
  be told about, so neither is a dialog worth suppressing even if it could be. Their cost is
  stated rather than denied: the request that provoked one waits on a person, and the earlier
  claim that no request ever raises a dialog was false for exactly these two.

  **A manual proxy KeePass cannot build is a warning before the save.** With an address or a port
  in KeePass's proxy settings that makes no proxy, every read and write of a database opened from a
  URL shows a warning and goes on without the proxy. The operator meets it at every open and save
  of their own, and a client's write or pairing raises it again. It is not foreseen here: the save
  itself raises it, so leaving out the writer's own reads would not take it away, and correcting
  the setting does.

  **And the second cost is that KeePass does not lock while one of them is up**, which is worth
  writing down because it is the one that runs against the operator's own settings rather than
  against a request. `MainForm.SaveDatabase` brackets everything from `PreSaveValidate` to those two
  warnings in `UIBlockInteraction`, and while interaction is blocked the main timer restarts the
  inactivity countdown on every tick instead of locking, and `LockAllDocuments` returns without
  locking and without recording that a lock was wanted. That call is what a Windows lock, a user
  switch, a suspend and a remote-control change all reach, so KeePass drops each of those rather
  than deferring it, and the countdown starts again from zero once the box is answered. No lock
  means no `FileClosed`, so the gate is never told, and every admitted client goes on reading the
  unlocked database on its own connection thread for as long as the box stands. **This is KeePass's
  behavior for any failed save, and what this plugin adds is that an unattended agent can provoke
  such a save with nobody at the desk.** Nothing in a plugin can make KeePass lock while the box
  stands, since KeePass refuses for as long as it does. Two things narrow that: the three refusals
  above, which forestall the failures that can be seen coming, and the writer's own guard, which
  refuses a second write for as long as the box is counted. **The lock that was asked for is made
  once the box is answered**, by the plugin, as for every save of its own, below.

  **KeePass drops that lock during every save of this plugin's, and not only a failed save**,
  since every save blocks interaction for as long as it runs, and this plugin saves whenever a
  client writes. Measured on a running KeePass set to lock when Windows does: the message Windows
  sends when the session locks, arriving during a write's save, left KeePass unlocked and the
  gate answering, and the same message with KeePass idle locked it at once. So `WorkspaceLock`
  hears the same events through a `SessionLockNotifier` of its own, notes a lock asked for while
  the writer's own save is running and whose trigger the operator turned on, and makes it with
  KeePass's own `LockAllDocuments` once the save is over, so that
  KeePass's rules still decide. It is tried once a second on KeePass's thread, as KeePass tries its
  own timed locks, so it depends on no request arriving or ending and no connection waits for it.
  **Not at once**: a lock closes every connection the gate holds,
  and the write whose save delayed it is still building its answer as the save ends, so a client
  would lose the answer to a write that landed and might make it twice. The lock is made at the
  second try that finds no save running, which leaves that answer a second. Windows has locked the
  screen by then, since it waits for no program, so the lock is made behind it. A lock KeePass drops
  during an operation of its own, which the operator started, stays KeePass's behavior, and so do
  `KeePass.exe --lock-all` and the lock on minimize during any save, since neither reaches the
  notifier. KeePassXC defers a lock asked for during a save the same way, retrying until the save is
  over.

  **From the moment a lock is due, every request is answered `locked`**, the operator's ruling of
  2026-12-26. A lock is due while a dropped lock is still to be made, above, and once a deadline of
  KeePass's own has passed: after KeePass inactivity or after global user inactivity.
  `MainForm.OnTimerMainTick` compares both with the clock once a second and does nothing inside a
  save, so two clients whose saves follow each other kept a database open for as long as they went
  on, measured at 45 seconds with a deadline of ten. Nothing waits for the lock and nothing counts
  inactivity here. `WorkspaceLock.Due` reads the two moments out of KeePass's own fields and asks
  what KeePass asks beside them, whether its interaction is blocked and whether every window can be
  closed. It is asked where a request reads whether the database is served, as it arrives and again
  at its turn, at the write of an admission and of a certificate given up, and before an approval
  dialog comes up. It is never asked about anything the operator does at KeePass. Reads without a
  pause can still delay KeePass's check by a few seconds, during which they are answered `locked`,
  and somebody who comes back between the deadline and the check has a request answered `locked`
  over a database that stays open. The next request is served, since the answer is worked out afresh
  for each. In a KeePass without either field every write and every pairing is refused, as in one
  without a dialog the plugin watches, §124.

  **And the operator's own triggers run inside the save**, which makes them the one dialog a
  request can raise that somebody asked for. `SaveDatabase` raises KeePass's Saving database file
  and Saved database file events, so a trigger the operator set on either runs inside an agent's
  write exactly as it does inside their own save: a trigger that shows a message puts a box on the
  screen that the request waits on, and one that uploads, synchronizes or runs a command holds
  KeePass's thread and the writer's lock for as long as it works. That is the operator's
  configuration doing what it was set up to do, so it is run rather than refused, and it is
  mentioned here so that the list of what a write can wait on is not read as complete.

  **So do other plugins' own handlers.** `SaveDatabase` raises `FileSavingPre`, `FileSaving` and
  `FileSaved` to every plugin KeePass has loaded, on its own thread and inside the same marshaled
  call, so a plugin that uploads the file or shows a box of its own from one of them holds the
  request and the writer's lock for as long as it takes, as a trigger does. A plugin that cancels
  the save leaves the database marked as having changes to save, and that mark is what a write is
  believed on, so the change is taken back out and answered `500 not saved`.

  **A save that failed is `not saved` only where it left the file as it was.** KeePass writes some
  files directly, truncating them first, and a save that stops part way there leaves a file that
  opens and may hold the change or half of it. The file is hashed back after every save, and one
  that is not as KeePass last read or wrote it is answered `500 not verified`: the change stays in
  memory, the database stays marked as unsaved, and the window shows both. An admission is taken
  back out all the same and answered `500 not recorded`, with the mark left up.

  **Either can close the database inside the save**, a trigger with Close active database on
  either event or a handler that closes it, and nothing in KeePass refuses that while a save is
  running. A lock of KeePass's own never does: the save pumps only while its block is up, and a
  lock arriving then is dropped, above. The close clears the flag and the hashes the write is
  believed on, so the change is neither taken back out nor reported as verified: nothing knows
  whether the file holds it. It is written down as in force only when KeePass raised `FileSaved`
  for a save of that database that landed, which a close after the file was written follows and a
  close that discarded the changes before it does not. **And the client is answered nothing**,
  since the close closes the connections to the database, the write's own among them, before the
  write has an answer to give. Sparing that connection would leave a socket thread serving a
  database KeePass has closed, which is what closing them is for. A pairing's and a renewal's
  connections are spared, `PAIRING.md` §308, and answered `500 not recorded`, with nothing known
  about the file here either.
- **No write lands inside an operation KeePass is already running.** Being on the UI thread is not
  being alone on it, which the writer's own remarks claimed for a while and which is the one
  assumption in this section that cost data. Everything KeePass takes a noticeable time over pumps
  that thread's queue while it runs: `MainForm.SaveDatabase` pumps before the save and once per
  percent of the serialization, an import or a synchronize pumps from the merge's status logger, an
  export pumps from the exporter's, and a message box pumps by definition. A marshaled call is a
  message, so a write queued by a connection thread is delivered in the middle of whichever of them
  is running, against the tree that operation is walking.

  The cost of that was measured rather than reasoned. Inside KeePass's own save, the nested save
  lands and the outer save then commits the serialization it took before the change: the client was
  answered `200` or `201`, the change is in memory, it is not on the disk, and `Modified` is false,
  so nothing will ever write it again. Inside an import, the nested save writes a half-merged
  database and clears `Modified`, so the rest of the operator's import exists only in memory with
  no asterisk in the title and no question on lock, close or exit. Inside an export, the list being
  enumerated moves and KeePass shows the operator a failed export over a truncated file.

  **A turn that starts only on Idle keeps a queued write out of all of them.** Each of these
  pumps through `Application.DoEvents`, read off the IL of KeePass 2.61.1: the save through its
  status bar logger and `UIBlockInteraction`, the merges through their status loggers, XML Replace
  through its progress window, and the export through `ExportUtil` itself. WinForms never raises
  Idle inside `DoEvents`, measured, so a queued write waits for the operation to end where a
  posted one was delivered inside it.

  So the writer still asks a third question, beside the dialogs and the save's own three, inside
  the marshaled call, for what does raise Idle part way through one of these, a dialog of WinForms'
  own that one shows: **is KeePass part way through something of its own**, and a write that meets
  it is refused `503 busy` before anything is touched. It takes two answers rather than one, because
  the operations do not announce themselves the same way: `MainForm.UIIsInteractionBlocked` covers
  the save and both merges, and an export raises `MessageService.CurrentMessageCount` instead,
  which also covers every message box KeePass is waiting on. **A third operation raises neither**:
  XML Replace, under Tools then Database Tools, merges into the live database with KeePass's
  progress window as its status logger, and that window pumps on every step of the merge. A group
  created under the root there makes the merge throw out of `ApplyDeletions`, with the write's own
  save already on the disk. So the dialog watch also answers whether that window is open, and the
  writer asks it after KeePass's two signals. **And a merge shown in KeePass's status dialog
  raises its block late**: a synchronize or an import with `ShowImportStatusDialog` set, and any
  that runs before KeePass's main window has loaded, opens that same progress window first, which
  pumps as it starts logging, and blocks interaction only after, so for those pumps the window is
  the only sign of them as well. The question of which authority to keep, which is posted rather
  than queued, was delivered there, and waits on the writer's whole answer for that reason,
  `CA.md` §204. **Reads are not refused by it**: the queue's own look at the thread, above, keeps a
  read out of a merge, and out of an export that swaps the root group. **And a database with unsaved
  changes is not refused either**: an API write still saves what is in memory, the operator's own
  edits included, which is a documented consequence rather than something to guard against.

  **One write takes no turn, and that question is all that keeps it out.** The operator's answer
  to which authority to keep is written on KeePass's own thread already, from a post or a timer's
  tick, so the queue runs it where it stands: neither the start on Idle nor the queue's look for a
  merge applies to it, and a post and a tick are delivered inside whatever KeePass is pumping in.
  The paragraphs above read as covering every write and covered every write but this. KeePass's
  own operations refused it through those answers, and a merge another plugin runs, which
  raises none of them, did not: driven against KeePass's own merge under a logger that pumps, the
  question was put and the retirements written inside `MergeIn`. So the writer's question takes
  the queue's look at the stack as well, before its other answers, and the question of which
  authority to keep waits on the same answer, `CA.md` §204.

  **A dialog of KeePass's own is answered inside this plugin's save too.** The save pumps KeePass's
  messages as it blocks interaction, again once the key is derived, and then after each entry it
  writes once fifty milliseconds have passed since the last time, and a modal dialog is not part of
  the window it blocks, so that dialog's OK can be handled part way through the save. Nearly every
  dialog changes only the node it holds there, or changes the tree once its own modal loop has
  returned, which is after the save. The TAN wizard adds its entries to its group from inside its
  OK, and an OK handled while the save walks that group moves the list the walk is in. Measured on a
  running KeePass with twenty thousand entries in the group and OK pressed through UI automation:
  the save threw, KeePass showed its save warning, and the write was answered `500 not saved`. An OK
  waiting while the key was derived is handled before the walk and goes into the save harmlessly,
  which was measured too, so the window is as long as the group takes to write. XML Replace merges
  into the tree from inside its OK too: an OK handled inside a save left part of the replacement out
  of the file, with the database marked as saved, measured in a real KeePass. So nothing is saved to
  a database either is open on, nor under the other windows §124 lists.

  **KeePass's custom icon picker does the same and is not watched.** Its buttons delete and rename
  icons in the open database at once. A press handled after the save has written the icons is in
  memory alone, and the end of the save clears the mark, so closing the database before another save
  loses that press. An icon or its name is all that can be lost, and any later save writes it.

  **A command of KeePass's own can run inside that save as well.** A menu that is open as a write
  begins to save stays open, and the command chosen from it runs in the pump, though the window
  behind it is disabled. Measured with 40,000 entries: an entry deleted that way was gone from
  memory and still in the file, with the client answered `200` and nothing in the title bar to tell
  the operator. No command is refused and no menu is looked for. `OwnSave` lowers the modified flag
  as KeePass opens the file to write it, so the flag up again before the save has ended means that
  something else changed the database. `UIStateUpdated`, which KeePass raises after its commands, is
  where it is read, and the end of the save once more, for a trigger or another plugin that changes
  the database after the file is written. Until the file is opened the flag stays up, since a
  trigger on Saving database file can ask whether the database has unsaved changes, and a change
  made that early is in the file. The write is answered by what its own save did, and the database
  stays marked as unsaved for the other change. A write that has to be taken back out leaves the
  mark up for it too. The flag is raised again as KeePass begins to close the database before the
  file is written, so that its question about unsaved changes is asked there as always.

  **An approval dialog is a turn too**, and while it was posted it was delivered inside a save the
  same way: the dialog then held the save, the writer's lock and KeePass's interaction block for as
  long as the operator took, every other write was refused after its twenty seconds, and a
  workstation lock was dropped rather than deferred, because KeePass does not lock while its
  interaction is blocked. Queued, it waits for the save as a write does. The prompt still asks the
  same question on KeePass's thread just before it shows anything, and answers KeePass's own work
  `503 busy` at once, and a message box before the dialog is queued at all. **This plugin's own
  save is not KeePass's work**, although it raises the same block: a pairing or a renewal
  arriving while another client's write is saving waits for that save, inside the wait for the
  screen it already had, and is shown once the save is over. The writer's check made from a
  connection thread tells that save apart for the same reason, where it used to turn pairings and
  renewals away for a write that would simply have taken its turn.
- **Every `503` this gate sends carries `Retry-After: 2`**, whichever word it has. One number for
  all of them, written by the response writer rather than by the places that answer, so a refusal
  added later cannot be the one that forgets. The body names the refusal, for a client that treats a
  lock differently from a busy window; the delay is the same because how long any of these lasts is
  a person's business rather than this gate's, and two numbers would invite reading a meaning into
  the difference that nothing here measured.
- **Pairing and renewal are the two deliberate exceptions, and they are real ones.** `/pair/request`
  and `/gate/renew` exist to ask the operator, and issuance writes the admission record and saves it
  before the certificate is handed over, because a certificate must not leave here until its record
  is on disk. [`PAIRING.md`](PAIRING.md) phase 5 is the sequence, and §312 keeps it for a renewal.

  **A refusal that stands is saved the same way.** "Refuse until a date..." and "Refuse forever"
  on the renewal dialog are written in a turn of the writer, through the writer's change, saved
  through `MainForm.SaveDatabase` and believed on the flag and the file, before the client is
  answered `403 refused`, as the dialog's second line states. A write that is refused, or whose
  save does not land, is taken back out, and the answer holds for this session instead, with the
  operator told at once by a message of the plugin's own; a save over a file that does not hold
  what KeePass wrote leaves the answer in force with the database marked, and the operator is
  told of that the same way. **No answer waits for a later save**, which reverses an answer held
  in memory and written by whichever save of its database came next, with a listener on
  KeePass's `FileSavingPre` and a message at exit: whether an answer was kept turned on a save
  nothing promised. `PAIRING.md` §312.

  **Built as `MainForm.SaveDatabase(db, null)` rather than `UIFileSave`**, which is a correction
  to the sentence above rather than a departure from it: `UIFileSave` saves whichever document is
  active, and pairing has to save the database the connection resolved to. Both are the same save
  underneath, and neither tells its caller anything, so what "it worked" is made of is the record
  still being there afterwards and the database no longer being marked as having unsaved changes.

  **The record is an entry of the plugin's store, so the write is the store's**, `STORE.md` §627.
  In the writer's turn the store is read afresh with every entry of the tree, the admission is
  planned with the summary entry over what is then in force, every entry the plan deletes or sets
  back is asked about, the approval and the invitation are spent last, the entries are changed,
  and the database is saved. Afterwards each entry the write added is looked up in the tree with
  the strings it was written with, beside the flag and the file, and a write that did not land is
  taken back out by the undo its application handed back: the entries added, the additions of a
  name the approval brought among them, the entries deleted with their deletion records, and an
  addition that a removal had defeated among them. **A write whose plan adds no admission is
  refused before the approval and the invitation are spent**: looked up by its own entries, a
  write that added nothing would find nothing missing, and a save of nothing would hand a
  certificate over with no admission in the file, `AdmissionActs.AddsAdmission`. A plan that
  leaves the admission out because the authority that issued its certificate is not the
  authority served alone is told apart, as an authority recreated or deleted since the operator
  answered: the writer answers it as unserved,
  and a pairing is answered `409 no invitation` and a renewal `401 unpaired`, with the approval
  used up and nothing written, `PAIRING.md` §311. Held by
  `PairingInRealDatabaseTests.A_write_whose_plan_leaves_the_admission_out_is_not_believed_and_spends_nothing`.
  A certificate its client gives up is written the same way through the writer's change, and
  believed as a change is. **Its application marks the database, and the mark is put back
  before the change is handed to the writer**, so the writer decides the mark as for every
  change, from what the database held before and from the file: taken back out over a file that
  did not change, a certificate given up leaves nothing to save, held by
  `GiveUpInRealDatabaseTests.A_certificate_given_up_that_no_save_kept_is_taken_back_out_and_stays_admitted`.
  This reverses a write that set a key of the database's custom data and read that key back.
  Ahead of its save the turn walks every entry of the tree once, for its reading, and the write
  finds each entry it touches by its identifier in the entries that walk passed, `STORE.md`
  §627; it walks the groups of the tree once more for the group it writes into, and the reading
  walks the tree again only where a deletion record is left that nothing the file names
  explains, `STORE.md` §620. After the save, the record is read back by a search of the tree
  for each entry the write added. **Those steps add little beside the save, and the save is what
  grows**, measured beside ten thousand entries in Release, the median of twenty-one pairings after
  a first: the writer's whole turn with a save that writes nothing, from the reading with every
  entry to the record read back and the file hashed back, took 7.1 milliseconds, and 34 where every
  entry holds ten history items; with KeePass's own save of the database, 125 milliseconds, and 1.13
  seconds, 1.19 at worst, with the histories. That is a figure, on a developer's machine, for the
  save no sum of this plugin's timeouts bounds, above. A write that walked the tree again for each
  step that finds entries took 55 milliseconds and 77 in the same series, `FINDINGS.md` section 22.
  A pairing that approves 32 names the list does not hold, the most a request can ask for, each an
  addition of the same write, took 18.6 milliseconds where a pairing for a name the list held took
  7.1 in the same series, and 49 against 34 with the histories. And the hold a connection is judged
  in, which reads the names with the admission, took 2.8 milliseconds beside 32 names against 2.7
  without them, and 8.9 beside a name added again after 7,936 removals, the most an addition's
  content holds. `StoreReadingCostTests.The_time_a_pairing_s_write_holds_the_thread`,
  `The_time_a_pairing_s_write_approving_32_new_names_holds_the_thread` and
  `The_cost_of_a_connection_s_hold_with_the_names_it_reads`, `STORE.md` §620 and §627, and
  `FINDINGS.md` section 22.

  So the deadlock case is **mitigated rather than absent**, and earlier versions of this section
  claimed otherwise twice over: first that it was absent, then that pairing was the only path that
  waited on the UI thread. Neither is true. Every write marshals the same way, through the same
  bounded wait, so **every** write can hold a request thread. The case stays closed because the wait
  ends, not because most writes avoid it: a write that does not complete fails its request, and a
  pairing attempt that cannot obtain the lock, or whose save does not complete, fails the pairing
  rather than waiting on it.

  **A pairing connection is also given a longer socket deadline**, which is a third correction. The
  transport closes a connection that takes more than `GateOptions.Budget`, and phase 4 exceeds that
  by design because it is waiting on a person rather than on the wire. Closing the socket there does
  not cancel anything: the invitation is still spent and the record still saved, and only the answer
  is lost. `GateOptions.PairingBudget` covers what a pairing waits for ahead of its write: the
  screen and its turn on KeePass's thread, because one pairing is put to the operator at a time and
  a second waits as long again just to get in front of them, then the dialog, the grace on it and a
  busy KeePass settling. The write is not among them, for the reason given below.

  **A dialog that comes up late is given only what is left of that budget**, which reverses a
  decision rather than refining it. The sum used to count the dialog as two minutes and the grace,
  while the dialog's own countdown starts when the dialog is built. A request could wait two minutes
  for the screen and then, counted afresh, two minutes and the grace for its turn, and the operator
  was still given the whole of their two minutes after that, on purpose. The worst case came to 427
  seconds against the 360 the connection is given, and the deadline then closed the socket under the
  write: the invitation spent and the record saved, with no certificate handed back. The operator's
  ruling of 2026-11-16 keeps the budget and shortens the dialog instead. Each dialog is given the
  operator's two minutes or what is left of the budget, counted from when the request arrived, less
  what follows the dialog as the budget adds it up, whichever is less: the grace of fifteen seconds,
  the two a busy KeePass is given to settle, and the twenty and thirty of the writer's lock and
  turn, sixty-seven seconds in all. The countdown on the dialog starts from the shorter time, so the
  operator is shown how long they have. The deadline is dropped before the writer's two waits, where
  the record is handed to the writer, so the connection outlives them whatever they take; they are
  set aside all the same because the client counts them, and a client waiting as long as the budget,
  as the reference client does, is then still waiting when the save begins. Everything ahead of the
  save ends inside the six minutes, and only the save is left to a longer connection timeout.

  **And a dialog left less than thirty seconds is not shown**: the request is answered `503 busy`
  with nothing spent, as a request that never got the screen is. Thirty seconds is enough to read
  the request once and press a button, which a dialog that flashed up and closed again is not. **The
  waits for the screen and for the turn are a single wait**, two minutes, with the grace beyond it
  for KeePass's thread to take the turn, so a dialog delayed by nothing else comes up within two and
  a quarter minutes, with 158 seconds of the budget left for it, and is given the whole of its two
  minutes. Only a request that lost time before it reached the screen as well, or whose write found
  its approval stale, gets a shorter dialog or none. `GateOptionsTests` pins that relation.

  **A pairing whose write finds its approval stale puts the dialog up again inside the same
  budget**, `PAIRING.md` §311. The deadline was dropped before that write, and is taken up again
  before the dialog after it, to the end of the same budget counted from the request, so that the
  gate bounds a dialog shown again as it bounds the first; the arithmetic keeps the dialog inside
  that end: each is given what is left of the budget as a late dialog is, nothing ahead of a
  dialog is waited for past the moment it could still be shown for thirty seconds, and a dialog
  with less than that left is not shown. The request keeps the screen
  from its first dialog on, so no other dialog stands between its writes and its further dialogs.
  Whatever the number of further dialogs, everything ahead of the last save ends inside the six
  minutes, and the client waiting as long as the budget is still waiting.

  **And the ordinary budget stops at the end of the request**, which is the half that was got wrong
  while pairing was being counted. A connection's deadline is dropped the moment the whole request
  is off the wire, because that is where the peer stops being able to make the connection take any
  longer: only this plugin's own write and save are left, and closing the socket under them frees
  neither the thread, which runs on to the end of the save, nor the connection slot, which is given
  back when that thread finishes. All it destroys is the answer to a write that lands anyway,
  leaving a client unable to tell a create that happened from one that did not and holding no
  identifier either way. That is the same loss pairing is protected from, arriving on every other
  route.

  **And it starts again when the answer is written**, counted afresh, because how fast an answer
  is read is the peer's doing as much as how fast a request is sent. The socket's send timeout
  does not bound it, since it bounds one send, which is one TLS record: a peer reading a record
  inside every timeout held a thread and a connection slot for as long as a large answer lasted,
  minutes for an attachment. For an answer handed over whole the plugin's own work is over by
  then, so closing the socket there costs only an answer its peer was not reading. An answer
  written as it is sent has its values read inside that span as well, so the deadline can cut
  short an answer its peer was reading: the answer to a read and never a change, §143.

  **This section used to claim a floor instead**, `DatabaseWriter.LockTimeout +
  DatabaseWriter.WriteTimeout`, and held that a budget above the sum prevented the loss. It does
  not, and the paragraph above this one explains why: `WriteTimeout` bounds the wait for the
  marshaled call to start, and a call that has started is waited out with no clock on it. No sum of
  this plugin's timeouts bounds a save, so no budget could be chosen that outlasts one; raising it
  from thirty seconds to ninety made the loss rarer and nothing else. **Pairing keeps its deadline
  until its write**, because what a pairing waits for ahead of its write is a sum somebody can
  write down, and `PairingBudget` is what it is added up against. **Its write is no different
  from any other**, and the deadline is dropped where the record is handed to the writer: the
  handler marks it through `ConnectionDeadline`, and the listener disarms the deadline there as it
  does at the end of an ordinary request, giving the answer's write the ordinary budget again.

  **This reverses keeping it through the save.** The deadline used to run until the answer, on
  the ground that the write's own timeouts made the whole pairing a sum. They do not, for the
  reason above: `WriteTimeout` bounds the wait for the turn and not the save, and the invitation
  is spent inside the write, before the save. A save that outlasted what was left of the budget
  closed the socket over a record that landed, with the invitation gone and the certificate handed
  to nobody, which is the loss this section removed from every other write.

  **And so does a renewal**, `PAIRING.md` §312, for the same reason: between the end of its request
  and its write it still waits for the screen, in turn with every pairing, for the dialog, for the
  grace on it and for a busy KeePass to settle, so it is measured against `PairingBudget` too, and
  its deadline is dropped at its write as a pairing's is. The listener tells it apart by what it
  asked for, which is known only once the request is off the wire, and that is where the deadline is
  set either way.

- **A write that landed is told to the window as well as to the client.** KeePass's save ends in
  `MainForm.UpdateUIState`, which redraws the title bar and the menus and rebuilds neither the
  group tree nor the entry list, so an operator watching the window sees the database as it was
  before the request: an entry created through the API is not listed, one deleted is still listed,
  and one renamed still reads as it did. `DatabaseWriter` therefore calls
  `MainForm.UpdateUI(false, null, true, null, true, null, false)` after a change that was made and
  saved, on the thread it made it on and inside its own lock, when the database it changed is the
  one in front. For a database in another tab it makes the same call with both lists left alone,
  since the tree and the list show the active document only and KeePass rebuilds them when another
  is brought forward.

  **Those seven arguments are `UpdateUISyncPost`'s**, which is the call KeePass makes to itself
  after a synchronize: the same situation, a database changed by something other than somebody
  typing in the window and already written to disk. Its own editing paths pass different arguments
  because they know more, adding one row or removing the rows they deleted. Naming neither a group
  nor an entry source is what keeps the operator's selection and scroll position, since both
  rebuilds fall back to what is selected now, and the last argument is false because the writer has
  saved already.

  **Two costs, stated rather than denied.** A rebuild replaces whatever the entry list is showing
  with the selected group's entries, so an operator looking at search results when a write lands
  in that database loses them; KeePass accepts that for a synchronize, and there is no cheaper call
  that would show an entry that was created or deleted. And it resets the inactivity timer, which
  changes nothing, because `UpdateUIState` inside the save already does. **A redraw that fails
  never fails the request**: by then the change is on disk, and a client told its create failed
  sends it again, which without a create key makes a second entry under an identifier it was never
  given.

  **A change taken back out is told as well, and only as far as it needs to be.** A save that got
  as far as writing ended in `UpdateUIState` while the change was still in, so the title bar and the
  save button show something to save, and taking the change out clears the flag over a file the
  save left alone. A save KeePass abandoned before writing, at its own look at a file another
  program rewrote or at a cancel from a `FileSavingPre` or `FileSaving` handler, returned without
  drawing at all, and over a file that is not what KeePass read the flag stays up. Either way the
  window is given the call with both lists left alone, drawn from the flag as the put back leaves
  it, which is all that is wrong on it. It used to be given the call only when the flag was
  cleared, which left a database marked unsaved showing nothing to save.

  **For an admission record as well, which reverses redrawing nothing for it.** A record was a
  key of the database's own custom data, which the main window has no view of, so a pairing that
  landed redrew nothing. It is an entry of the plugin's group now, written with a summary entry in
  place of the summary entry it deletes, so a pairing or a renewal that lands rebuilds the tree and
  the list as any change that adds or removes an entry does, and so does a certificate that its
  client gives up, which deletes its admission: a list left as it was could show an entry that is
  no longer in the tree. The cost is the rebuild's own, above, an operator's search results. Held
  by `PairingInRealDatabaseTests.A_pairing_that_lands_rebuilds_the_tree_and_the_entry_list` and
  `GiveUpInRealDatabaseTests.A_certificate_given_up_that_lands_rebuilds_the_tree_and_the_entry_list`.
  A write taken back out redraws the title bar and the menus for the reason a change does. **And
  so for a standing answer to a renewal**, a version of the plugin's store that adds and deletes
  entries of its group, `STORE.md` §618: once it lands it rebuilds both lists and tells the
  Clients page, which draws from it. This reverses an answer kept in the custom data that rebuilt
  neither list.
- **Nothing throws to the transport.** A handler failure becomes `500 internal error` and an
  incident, counted on the plugin's window under Tools and logged at `UNEXPECTED`, because an
  unhandled exception in this process takes KeePass with it. It is not audited, which this bullet
  used to claim: the request's audit line is the permitted line its decision got, since the audit
  records the authorization and not what the request then did (§120). **The content of an answer
  written as it is sent is the exception**, since it runs once the status is on the wire and has
  no `500` left to become: an exception it throws comes out of the write as `AnswerContentFailed`,
  the connection is closed with the last chunk never sent, and the failure is counted as an incident
  the same way, §143.
- Distribution is a **plain DLL** targeting .NET Framework 4.8, not a `.plgx`, which is what allows
  modern C# and what the packaging measurement showed.

### Handlers that catch everything §141

**A handler catches what it named**, from the lists `Diagnostics/Expected` keeps, and a few kinds of
place catch everything instead, each because of what an exception escaping there would do. This is
the only account of them. Nothing else counts them: each CodeQL suppression of
`cs/catch-of-all-exceptions` at a place of a listed kind names its kind and this section, so a kind
added or taken away is an edit here and at the places of that kind. Everything each kind catches is
reported through `GateIncidents`, which counts on the plugin's window under Tools, logs at
`UNEXPECTED`, and stops a debugger attached, with the exception in hand.

**An exception that escapes on KeePass's thread raises WinForms' own error dialog**, since KeePass
gives WinForms no handler for an unhandled exception, and the cost of that was measured in KeePass
2.61.1 for review 4 rather than assumed: `FINDINGS.md` records it. KeePass pumps messages in the
middle of its own work, a save, a lock and the closing of its windows among it, so the dialog can
come up inside that work, and while it stands there KeePass refuses every lock, the inactivity
timer's, a session switch's and the operator's own, while the gate goes on serving reads. Its Quit
closes KeePass as its own close does, asking about unsaved changes, except that Cancel on that
question, the option that makes closing minimize, and a close asked for inside KeePass's own work
all end KeePass anyway, with nothing saved; a letter typed into it presses the button it underlines,
and `q` is Quit. **Raising what a catch-all caught again, for that dialog to ask the operator
about**, was tried for review 4 and taken back before it landed, for those reasons: a raise lands
wherever KeePass next pumps, inside its save or lock, and on the connection thread a client chooses
when.

The kinds:

- **The handlers of KeePass's own events**, the close of the settings dialog and of every dialog
  the plugin puts a tab on among them, and the timer `WorkspaceLock` makes a lock from, whose tick
  arrives the same way. KeePass raises its events with nothing around them, so an
  escape stops KeePass's own work where it was: a lock of every database stops at the database being
  closed and leaves the databases after it unlocked, and a lock the inactivity timer began leaves
  that timer's critical section held, since KeePass releases it outside a `finally`, so the timer
  locks nothing again that session, which is read off KeePass 2.61.1 and not driven.
- **The Tools menu item**, from KeePass asking for it, which it does while its main window loads
  with nothing around the call, so that an escape stops the load before any database is opened, to
  its click, which would bring up that dialog.
- **The handlers of the plugin's own windows**, through `WindowHandlers`: every handler and every
  override on every window and page of the plugin's own, their pickers and menus among them, and
  what they post to run later, except a handler or override that only asks WinForms for a repaint or
  passes the call on. WinForms runs them with nothing of the plugin's above them, wherever
  KeePass pumps, so a click, a timer's tick or a repaint can be handled inside KeePass's own save or
  lock. A handler itself catches what it names and puts it on its window; the rest is recorded, and
  the handler's work stops there with the window left standing. A test that sets nothing to record
  to sees the failure as it was thrown.
- **The connection thread**, where an escape ends the process.
- **Each step of `Terminate`**: KeePass throws away whatever `Terminate` throws, so an escape would
  cost the steps after it, among them what lets go of KeePass's static window events, the socket and
  the keys, and `Initialize` runs it too, with KeePass carrying on.

**Roots kept safe another way.** The accept thread and a connection's deadline timer have nothing
above them, like the connection thread, and rather than catching everything, every call they make
is total or filtered. `GateListener.Drop` explains what keeps that true, and what a change to the
accept loop has to do if it cannot. The audit's own writer, which writes every line the audit is
handed, is a root of the same kind: shaping a line catches everything, as a reporter, and every
file call it makes is filtered, as `LineWriter.WriteInTurn` and `JsonLinesAudit.Write` explain. So
is the plugin log's own writer, which writes every line the log is handed, as the `TraceGateLog`
constructor explains. The handlers that only hand KeePass's events on, `MainWindowDatabases`' and
`GlobalWindowManagerWindows`', read properties and forward to a handler of a kind above, and the
two `WindowEnabling.ShowDialog` subscribes ask and set whether one window is enabled.

**Places that catch everything without being a kind**, since each throws what it caught again where
a place of a kind sees it, must add no exception of its own, or records what it caught as a kind
does, once where a kind would record it over and over:

- `GateTlsServer`'s callbacks, because Bouncy Castle turns whatever a callback throws into a fatal
  alert, and the call `ControlUiThread` marshals, because WinForms would answer an exception
  escaping it with that dialog, both keeping what they caught for a place of a kind to see.
- `HttpResponse.Write`, around the content of an answer written as it is sent, which throws what
  the content threw again as `AnswerContentFailed`, for the connection thread to count, since
  the filters around the write of an answer are written for what a connection throws, §143.
- `Initialize`, which calls `Terminate` and throws what it caught to KeePass, since KeePass warns
  the operator that the plugin cannot be loaded, with the exception's message, and undoes nothing.
- The reporters, none of which may add an exception of its own: the log, `TraceGateLog`, which the
  catch-alls report through and whose formatting and trace listeners run code nobody here wrote,
  `GateIncidents.Record`, which they report to, and the audit line its writer shapes, which may
  end neither the writer nor the lines queued behind it. The audit is no part of how an incident
  is reported, so what it catches is recorded through `GateIncidents` as a kind's is.
- `Unattended.Post`, which catches what its posted work throws as the catch-all of the handler that
  posted it, followed across the post to KeePass's message queue, and what its reporter throws, for
  the reason the log does.

**A pairing dialog's reading of the store adds no such place.** It runs at each tick of the
dialog's countdown, inside a handler of the plugin's own windows, whose catch-all counts what no list
names: the dialog marks the database unreadable in a `finally` where the reading did not complete,
`PairingApprovalForm.Reading`, and reads nothing more, so that the defect is counted once and no
Approve is taken over a reading nobody made.

**The plugin's store adds no kind and no such place.** A write the application cannot finish is
taken back in a `finally`, `StoreEntries.Apply`, so what was thrown goes on untouched to the
writer's own filters, and every write is made inside a place of a kind already listed: the settings
dialog's OK in the handler of that dialog's close, the rules a group's or an entry's dialog changed
in the handler of that dialog's close, keeping an authority or a store in its chooser's handlers,
and a write made for a request, which comes back to its connection thread. The message of rules an
OK did not keep is posted from that handler through `Unattended.Post`, and where KeePass is part way
through work of its own it is shown from a handler of `Application.Idle` run through
`WindowHandlers`, so it adds no place either. **That close handler never runs inside a save of the
plugin's own.** A modal dialog's `FormClosed` is raised by the dialog's own loop and never by a pump
running under it, so an OK pressed while a pairing's save pumps under the settings dialog is handled
inside the pump, and the close comes once the save has returned: the writer's guard against a write
inside a save does not meet the tab's OK there, `STORE.md` §627, and no place has to catch a refusal
of it. Held by `ModalDialogCloseTests` and `TabOkBesideOwnSaveTests`, and for the close of a group's
dialog by `NodeDialogOkBesideSaveTests`.

**The message of a standing answer to a renewal that was not kept as given adds no place
either.** The renewal handler asks for it on the connection thread, a kind already listed, once
the answer's write has returned, and `FreeMessage` posts it through `Unattended.Post` and shows
it from a handler of `Application.Idle` run through `WindowHandlers` where KeePass is busy, as
the message of rules an OK did not keep. **The events KeePass raises around a save of the plugin's
own are listened to for that save alone**, `OwnSave`, whose handlers only read and set flags and
have nothing in them that throws; nothing of the plugin's writes into a save it did not start.

CodeQL reports each of these places but the places that throw again from inside the catch and
`WindowHandlers`, which catches through a filter: its query accepts both. Each place it reports
carries a suppression naming where it stands in this account.

## 9. Audit §120

Every decision, allowed or refused, as JSON Lines outside the database: the admission key and the
client key, operationId, entry UUID, the node whose rule answered, decision, reason. The node asked about
and the node that decided are both there because nearest wins, so they are usually not the same
one: a line naming only the first sends an operator to an entry that carries no rule. Never a
title, never a value, because a log of titles is an inventory of the database sitting beside it.
A write failure is reported, not fatal, so a full disk cannot silently revoke every agent's
access, and its end is reported too, with how many decisions went unrecorded while it lasted.
A line records the authorization and not what the request then did, so a permitted line also stands
for a request answered afterwards with a malformed body, `404 no field` or `404 no attachment`, a
conflict, `409 already created` among them, `412`, `503 busy` or a failure, none of which gets a
line of its own. A create's `createKey` is in no line, nor the identifier it gives, `API.md` §413:
its line names the group, and a random value would tell the operator nothing. **A refused line can
stand beside `503 busy` as well.** A request decided in a hold that does not last is answered `busy`
whatever was decided there, and keeps the line of what was decided: a request the rules refuse, a
read or a change asked about before its turn alike, leaves a `refused` line while its client is told
`busy`, and asked again it leaves a second `refused` line beside the `404` it is answered with. **A
line is composed where the decision is made and written once KeePass's thread is free again**, which
reverses writing it before the handler ran: a request is decided inside the hold of its read, or
inside the hold a change is asked about in before its turn and again in the turn it is made in,
§119, and the pace a client's lines are held to is a wait that belongs on the caller's connection.
So a line carries the moment of its decision, takes its turn after the handler, and is handed to
the audit's own writer before the answer goes out, reaching the file a moment later, below. **A
request is still one decision.** A change is asked about twice, and the answer inside its turn
replaces the router's, so a change permitted before its turn and refused inside it leaves only the
refused line, and a change that never reached its turn keeps the router's. A client revoked while
its request waited leaves the refused certificate's line in place of a decision. **A lock is not a
decision either.** A request that meets the database locked or closed before the rules have been
asked about it, whether it was locked when the request arrived or locked while the request was being
read, is answered `503 locked` and written down nowhere, because no rule was asked, and a change
that meets a lock inside its turn keeps the line the router's answer got; a node that is simply not
there while the database is open is still decided about, refused and recorded. `openapi.yaml` §502
states the rule for the caller.

**And what happens to the database's admissions, in the same file and form.** No rule decides any
of it, and it is what an operator opening this file to see what reached the database needs first: a
client's history used to begin with its first request, while the pairing that admitted it was a
line in the plugin's own log. So every pairing the operator answers is written, `approved`,
`refused` or `unanswered`, naming the invitation it arrived on under `invitation` and, approved,
the admission key it issued under `issued`; its asker holds no certificate yet, so its
`admissionKey` is null. A renewal is written against the certificate that asked, with the key
issued in its place when approved, which of the operator's four answers it got when refused, and
its own reason when an answer given before refused it without asking anybody. A revocation is
written as `revoked`. A client's own is of the certificate it gave up, and names that key once
the record is in the database, answered `200`, `500 not verified`, or `500 internal error` where a
defect followed the save; its `reason` adds that the file was not verified to hold it wherever that
is so, since the next open may admit the certificate again. The operator's is of a client, and its
record names no certificate, `STORE.md` §615, so when the settings dialog's OK puts it into the
database, which is when it takes effect, it is written as a line for each certificate of that
client the OK ended in this copy, and as a single line with the client key and no `admissionKey`
where the copy admitted none, or where the store could not be read as OK was applied. A certificate
the OK ended is a certificate this copy admitted before it, so an admission under an authority that
is not served, a certificate several admissions name and a record that does not read get no line.
The lines are written once the store's write is taken, after the log's own line of what that write
came to, and what the tab does after them runs in a `finally` around them, the lines of the lifts
that landed, the answers lifted for this session and the invitations kept, with the tab's buffer
let go last, so a defect in writing the lines loses nothing else of the OK and reaches the
catch-all of the dialog's close afterwards, §141. A defect inside the write itself, as out of the
writer's redraw of KeePass's window, comes before any of that order and leaves no line, `STORE.md`
§648. This reverses a single line for the certificate of the row pressed, which a revocation used
to name. **A single certificate that the operator took away on the page** is written at the same
place and reads as a revocation's line does, decision `revoked`: a single line with its
`admissionKey`, and with the `clientKey` of the admission that admitted the certificate before the
OK, or with no `clientKey` where the certificate admitted nobody then, so that the operator's act
is on record and no client is named as having held what admitted nobody. A certificate whose client
the same OK revokes has the revocation's line and no second line, and a certificate given up or
taken away before the OK, for which the OK wrote nothing, has none. Held by
`GateWiringTests.A_revocation_writes_a_line_for_each_certificate_of_the_client_and_the_client_key_alone_where_the_copy_holds_none`,
`GateWiringTests.A_revocation_writes_lines_only_for_the_certificates_this_copy_admitted`,
`GateWiringTests.A_defect_writing_a_revocation_s_lines_loses_nothing_else_of_the_OK`,
`GateWiringTests.A_revocation_is_written_down_when_the_dialogs_OK_lands_it_and_never_on_Cancel`,
`GateWiringTests.A_certificate_taken_away_is_written_down_when_the_dialogs_OK_lands_it_and_never_on_Cancel`,
`GateWiringTests.A_certificate_taken_away_and_its_client_revoked_on_one_OK_is_written_down_once`,
`GateWiringTests.A_certificate_that_admitted_nobody_before_OK_is_written_down_once_with_no_client`
and `GateWiringTests.A_certificate_its_client_gave_up_before_OK_writes_nothing_at_OK_and_no_line`.
The operator's word, or the act's, is the decision, so `permitted` keeps meaning only that the
rules allowed something; `node` and `decidedAt` are null, and so is `operation` on the operator's
revocation, which no route asked for. **`approved` always names a key that was admitted.** An
approval whose record never landed, whose invitation was spent elsewhere or whose certificate could
not be issued admitted nobody, was answered as a failure, which the plugin's log records, and gets
no line; nor does a request nobody could be asked about. A dialog a lock, a close of its database or
KeePass's exit takes away is written `unanswered` as it goes, on KeePass's thread, since at an exit
nothing waits for the connection that would otherwise write it, `PAIRING.md` §308. Recreating or
deleting the authority, which takes every record away, the operator's changes to rules and profiles,
**Allow renewal** and the release of a former recycle bin are not recorded: they wait for a design
of audit levels. Never a profile: the one place the file names profiles is a refusal that a removed
profile would have permitted, below.

**Every line names the client as well as the certificate**, under the two names `/gate/whoami`
answers with, so one word means one thing wherever it is read. `admissionKey` is the certificate on
the connection, or the one a revocation took away, and a renewal changes it. `clientKey` is the
client it belongs to, `CA.md` §223, which every one of its records carries and a renewal copies, so
one value finds every line a client caused however often it renewed; the audit used to name only the
certificate, under `client`, and the client was found by following each renewal's `issued` back to
the pairing. The client key comes from the admission record the request already read, so it costs no
read of its own: an approved pairing's is made from the certificate it issued, and the operator's
revocation is of the client key itself, with the certificates it ended read from the store just
before OK is applied, since the write that revokes deletes their records. **The client key is null
where no record stands behind a line**: a pairing nobody approved, which admitted nobody, and a
certificate the gate refuses, whose record a decision refuses, or is deleted or absent, or is never
read because the certificate was refused before it. Reading the database again to name a client
there would cost a read per request for a certificate that reaches nothing, and the revocation's
line already names both keys.

**A line about a change that landed is written by the write that landed it.** An approved
pairing's, an approved renewal's, a standing answer's and a client's own revocation's are written by
`DatabaseWriter`, on its own path for a change left in force and before anything drawn from the
records is told, and so are the lines of an authority or a store kept over KeePass's main window.
The operation that asked writes none of its own, except for a standing answer that did not land.
Written by the operation once the write returned, a defect in the Clients page's listener went past
every filter to the connection thread's catch-all, and the line about a change already on the disk
was never written. Catching that defect instead would have made a place that catches everything of
no kind §141 lists.

**And nothing that records a line waits on the file**, the operator's ruling of 2026-12-19, which
reverses writing a connection's lines in place. Every line is handed to the audit's own writer,
which appends every line waiting at once, in order. KeePass's thread handed its lines over already,
a landed write's and those of the operator's revocation the settings dialog's OK applies, because
written in place an audit on slow or unreachable storage held KeePass's window for that file's I/O
and for the line of every connection waiting on its lock. A connection's lines were still appended
where they were recorded, after their turn and before the answer, each first writing every line
queued before it so that the file kept them in order. That left the disk on every answer, and every
line ahead of it on the file's lock as well, and it left a difference in time between two cases
answered alike: a refused protected value's line was appended before its answer where a name the
entry does not hold appended nothing, below. Now what recording a line runs on the thread that
records it is the queue's lock, the line added and the writer's event set, so what a connection runs
for a turn charged with nothing written and for a line written differs by that step alone. The
step's own cost depends on the writer and never on the request: the queue is made with room for its
bound, below, so a line goes into room already made for it, and setting the event costs a little
more where the writer waits on it than where it is busy. Past the bound the line waits for room
first, and so does the turn charged with nothing written, so a full queue holds the two alike.

**The writer is started with the audit and waits for work between passes**, rather than started
whenever a line found it idle, as it was while KeePass's thread alone handed lines over. Started on
demand with every line handed over, a thread would start on nearly every request, and a thread
started for a refused value's line against nothing for an absent name would be a smaller copy of the
very difference being taken away. One queue and one writer keep the lines in the order they were
handed over: a pairing's line is handed over inside the write that admits the client, before the
client holds its certificate, so it is never written after that client's first request. The writer
is a background thread, so storage that does not answer never keeps KeePass's process alive or holds
up a logoff. The plugin's unload tells it to end once it has written what it was handed, and
KeePass's exit waits for it, and for the plugin log's, two seconds at most, `PluginFiles.ExitWait`,
so that what is recorded as KeePass closes is not lost. The unload also comes at a load the plugin
refused, which waits as long, and after which KeePass carries on with no writer of the plugin's left
waiting. A line still queued when the process ends is lost. **So is every line recorded once the
writer has ended, always**, which it does once the unload has closed the audit and it has written
every line handed over before: such a line, from a connection the stopping gate did not wait for, is
counted with the lines that could not be written and stated once in the log, where a line recorded
that late used to be appended if the process lived long enough. **And so is a line still waiting for
room in a full queue as the unload closes the audit**: the close lets every connection waiting for
room go, so that the unload waits for no connection and no connection waits on a writer that is
ending, and its line is counted and stated in the log the same way, in the same single statement.

**The writer runs at normal priority throughout, and Windows never raises it above that**, the
operator's ruling of 2026-12-22: as it starts, it turns off for its own thread the raise Windows
gives a thread whose wait ends, `SetThreadPriorityBoost`. That holds with the process in the
foreground too: measured with a program of its own holding the foreground on the same two busy cores
as below, a thread woken for lines handed over fifty a second reached each line within 0.1
milliseconds at the 99th percentile with the raise, ahead of the thread that handed it over, and a
median of 22.7 and 22.8 milliseconds after it with the raise turned off, 33.4 and 34.0 at the 99th
percentile. Windows raises a thread a wait released, and with that raise a writer at normal priority
outranked the connection that handed it a line: on a host with no idle core the writer could run at
once and append before the connection sent its answer, so a request handing over two lines could
wait for two appends where a request handing over a single line waited for a single append. Lines
queued before the writer takes them share an append, below, so what makes that difference is the
writer running between two hand-offs, which takes the first line alone. Without the raise, a woken
writer waits for a processor as any thread at normal priority does, and the connection runs on until
it waits or its time slice ends. **That is not a guarantee**: a time slice can end between a
hand-off and its answer, and on a host with no idle core the scheduler can then run the writer
between the two. The plugin does not control that; in what the connection's own thread runs, the
hand-off is the only difference.

**It used to wait for work and touch the file below normal priority, and that could stop every
managed thread in KeePass for seconds at a time**, which is what the ruling reverses. Below normal
was how the raise above was kept off the connection: the raise brought a writer below normal no
higher than the connection, and Windows hands the processor to a thread made ready only when it
outranks the thread running. That reasoning missed the garbage collector. A collection stops every
managed thread, and waits for each to reach a point where it may stop, and on a host whose cores
other programs keep busy at normal priority a thread below normal that is ready to run runs only
when the balance set manager raises it, about four seconds later. So a writer below normal that
Windows took the processor from inside managed code could hold every collection that came meanwhile,
and with it every managed thread of KeePass: KeePass's own, which runs its window, and every
connection. Lowering itself is managed code, and Windows takes the processor from a thread as it
lowers itself below a thread that is ready, so every lowering was such a moment. No lock of the
plugin's takes part, so the paragraph below about locks was right and beside the point, and the
concession this section made, that the runtime's own locks are not the plugin's to control, was
this, unmeasured. Measured with a program of its own on the same two cores, kept busy the same way,
for a minute a run: a thread waking every fifty milliseconds to allocate and lowering itself below
normal after each saw every managed thread of its process stopped five and six times a run, for 2.1
to 9.4 seconds, each stop a single collection; a thread living below normal and allocating as it
woke stopped them once a run, for 2.3 and 2.4 seconds, and a thread below normal that only woke and
touched memory it already held, once in a run, for 7.3 seconds. A thread at normal priority with the
raise turned off, waking for lines handed over fifty a second, stopped nothing in two runs, its
process's longest gap 17 milliseconds where below normal it was 0.2 and 3.1 seconds; the hand-off
took a median of 0.021 milliseconds, against 0.005 below normal and 0.024 with the raise, and the
thread reached each line within 4 to 5 milliseconds at the 99th percentile and 34 at most, where
below normal the 99th percentile was 4.7 seconds. Under the probe above, with the plugin's own audit
below normal, the probe's sampler, above normal, stopped for 4.3 seconds as the build that writes in
passes wrote a pass of about 400 lines at twenty lines a second, its connections and its main thread
stopping with it, and for 2.0 seconds as the build before passes caught up after five a second.
Neither stop counted a collection, so what stopped them there is not traced, and no stop came in any
run with the writer at normal priority. At normal priority with the raise turned off, the same
probe, over eight runs from twenty lines a second to two hundred and a burst of a thousand handed
over at once, queued at most 11 lines, held no call into `Record` longer than 1.3 milliseconds, had
every line in the file as the load ended, and never left its sampler waiting longer than 111
milliseconds. A call took a median of 0.021 to 0.024 milliseconds where the writer waited for each
line, at twenty and fifty a second, against 1.267 to 1.510 for the same build with the raise left on
and 0.006 to 0.009 below normal, and 0.003 and 0.004 where it was mostly busy, at two hundred a
second and in a burst, under 0.05 at the 99th percentile, where the build with the raise took a
median of 0.006 at two hundred a second and 4.1 at the 99th percentile: with the raise, the woken
writer ran ahead of the call and appended before it returned, and without it, what is left fits
Windows readying a thread at the connection's own priority. `FINDINGS.md` section 26 has the runs.

**Below normal, the writer can fall far behind, and this paragraph claimed it could not.** The claim
rested on two things: Windows' balance set manager raises a thread that has been ready for about
four seconds without running to the top of the dynamic range for a time slice, and connections
waiting for room at the bound, below, run nothing meanwhile, which was taken to leave the processor
to the writer. The first bounds how long a single call below normal waits, not how far the writer
falls behind. The second is false where other programs are what keep the cores busy: a connection
waiting for room leaves the processor to them, and the writer, below them, still does not run.
Measured with the plugin's Release build, the audit made as the plugin makes it and thirty-two
threads recording lines the way the connections do, while two threads of another program kept two of
the host's twelve cores busy at normal priority, both programs held to those two, and no process was
in the foreground: handed fifty lines a second, the writer kept up for one to ten seconds and then
wrote about a line every 9.4 to 13 seconds, the queue reached its thousand lines 21 to 30 seconds
in, every connection thread was held from then on, and the longest call waited 96 to 151 seconds.
Handed two hundred a second, the queue was full at nine and a half seconds and the longest call
waited 183 seconds, with 22 calls still held two minutes after the load ended. The same load with
the writer at normal priority never queued more than eleven lines and held no call longer than 34
milliseconds. The cadence matches two calls below normal for every line, the roll and the append,
each waiting the balance set manager's four seconds or so, which is inferred from the cadence and
not traced. Two busy threads were enough, where the log's measurement below used four. `FINDINGS.md`
section 26 has the runs.

**So each pass of the writer takes every line waiting and writes them with a single roll and a
single append**, the operator's ruling of 2026-12-21, which left the priorities as they were. The
cadence above points to a wait per file call and not per byte, so a writer that has fallen behind
should pay it twice a pass rather than twice a line. The lines a pass takes stay in the queue until
the append has returned and count against the bound meanwhile, so the thousand is every line handed
over and not yet in the file, and a connection waiting for room is let in as the next pass begins by
removing them. **The bound is also the cap on a pass**: the pass's text is built whole for a single
write, so a cap in lines bounds the memory it takes, and the file can pass its eight megabytes by
the lines of a pass, below, which a pass bounded in lines keeps bounded. A smaller cap would bring
back a pass for every so many lines, which is the cost being taken away; the only lines past the cap
are those the callers that may not wait queued past the bound, which the next pass takes. A line
that cannot be shaped is counted and left out, and the rest of its pass is written; an append the
file refuses costs every line of its pass, and is reported as a single failure, as a single line's
was. **An append that fails part way can leave the start of its text in the file**, which a share
can do, so a line counted lost can be in the file, whole or cut short. So the pass after a failed
append begins with a line break wherever the file ends partway through a line, so that its first
line is never joined onto what was left, and wherever the file cannot be read to find out, which
gives an append-only file an empty line there. The first pass after the audit opens does the same
where the file can be read, since a KeePass that ended in the middle of an append leaves part of a
line as well, and not where it cannot, which would give an append-only file an empty line at every
start. Every other pass reads none of what the file holds, since each call that touches it costs the
writer a wait for the disk and, on a busy host, another for the scheduler. The plugin's log writes
in passes too, through the same `LineWriter`. Below normal, passes made the longest hold of the
measurement above five to seven times shorter and did not end it, `FINDINGS.md` section 26.

**And the writer takes every lock it shares at the priority of the threads it shares it with**,
because a monitor lends no priority to the thread holding it. A writer below normal preempted inside
the queue's lock held KeePass's thread, recording a landed pairing or the settings dialog's OK, and
every connection behind it, until Windows ran the writer again, which on a host with no idle core
could be the four seconds the balance set manager waits. KeePass's own thread waits for nothing
here, and that is not conceded. So while the writer still lowered itself, it did so only where it
held no lock of the plugin's, waiting for work and the roll and the append, which kept its locks and
missed the collector, above. At normal priority, the queue's lock, where it takes the lines of a
pass, removes the lines written and wakes whoever waits for room, and the locks of the log and the
incidents, which KeePass's thread and the connections take as well, are taken at the priority those
threads run at. Recording a line and closing the audit set the event under the queue's lock, so
nothing sets the event once the writer has ended, which is when the writer, its only waiter,
releases it. No wake is lost: a line queued after the writer found the queue empty sets the event,
which stays set until the writer waits on it, and the close sets it too. **Closing the audit no
longer raises the writer**, which it did so that a writer below normal, woken for the close or
coming back from the disk, was not left about four seconds from running, past the exit's two: a line
KeePass's thread recorded as it closed was lost on storage that answers. At normal priority, a woken
writer waits for a processor no longer than any thread at that priority does.

**The cost is accepted**: an answer can reach its client a few milliseconds before its line is in
the file, or a few tens of milliseconds where other programs keep the processors busy, and a process
that ends in between, by a crash or past the exit's two seconds, loses the line. On storage that
answers, that is the few lines the writer had not reached. **On storage that has stopped answering,
it is the whole queue**: up to the bound's thousand lines, each of them already answered, and
whatever KeePass's own thread queued past the bound, while a line still waiting for room is lost
with an answer that never went out. Keeping the connection's write in place was refused, and so was
making the line's write a condition of the answer, since either puts the disk back on every answer.

**Storage that does not answer is waited for in memory, and past a bound by the connections**, the
operator's ruling of 2026-12-20, because locking clients out is better than losing audit lines. A
write takes as long as the storage makes it take, and every line handed over meanwhile waits in the
queue behind the lines it is writing, up to a thousand with those lines counted among them,
`JsonLinesAudit.QueueBound`. Past that, a line recorded on a connection waits for room, with no
limit on the wait, and is then queued, so no line is ever dropped for the bound; the turn charged
with nothing written, below, waits for room the same way and queues nothing. On storage that
answers, the writer keeps the queue near empty, so the bound is met once the storage has stopped
answering, or for as long as a burst outruns the writer. Every line held to it is a line already
answered that a crash would lose: the bound is what that cost is counted in. A thousand is the burst
a single client is allowed at once, so a client spending its whole burst against a writer that has
stopped meets the bound and goes no further. **KeePass's own thread waits for nothing**: a line it
records is queued past the bound at once, since a window waiting on the file is what handing lines
over took away. That covers a pairing's, a renewal's and a client's own revocation's line as each
lands, the operator's revocation at OK, a dialog taken away unanswered, and every line about the
store or an authority kept. A pairing's line is queued that way before its client holds its
certificate, so it still comes before that client's first request.

**A full queue locks clients out, and that is accepted.** A connection waiting for room keeps its
thread and its place among the thirty-two connections the gate serves at once,
`GateOptions.MaxConnections`, with nothing to cut the wait short: a connection's ordinary deadline
ends with its request, §119, and a deadline that closes a socket does not end the wait of the thread
behind it. The key material of a database locked meanwhile stays in memory with it.
Storage that stays stalled long enough therefore ends with every place held until the
storage answers and the writer makes room. Each connection after that is refused as it is accepted,
whatever the log's own storage does, since the plugin's log waits for nothing, below; such refusals
are logged once a minute at most, the first at once and the rest as a count, and those lines reach
the log's file once that storage answers, unless the log had to drop them and count them instead.
While a connection wrote its own lines, each waited on the file's lock in the same way, so
the gate had this lockout then as well, with the difference that the queue's thousand lines are
answered before it begins. Two other answers were refused. **Dropping a line at the bound**, the
oldest queued or the newest recorded, keeps every client answered and loses audit lines, which is
the loss the ruling refuses: the oldest takes a line already answered out of the record, and the
newest leaves a request answered with no line at all. **A queue with no bound** answers every client
while it grows, and loses every line in it to a crash, however many that has become.

**No line is handed to the audit while a thread holds KeePass's thread still**, since the window
waits for the reader as it waits for its own thread. The router keeps the lines of a request decided
inside a hold, §119, and hands them over once the hold has ended, and they wait for room there.

**The plugin's log waits for nothing, and past a bound of its own it drops lines and counts them**,
the operator's ruling of 2026-12-21, which reverses a concession made with the audit's bound. Each
thread wrote its own log line in place, under a lock of the log's, and only KeePass's thread and a
thread holding it still handed theirs to a writer of the log's own. By default the log is in the
audit's directory, so where that storage stalled, every connection waited on the log's file as well
as on the audit's queue, and the accept thread waited on it as it logged the first connection it
refused at the ceiling: every connection after that waited unaccepted, with nothing logged, where
the lockout above rests on those connections being refused. That was conceded, with the log left as
it was, and the concession is withdrawn because it took away the very refusal the audit's bound
relies on. Now every line goes to the trace at once, on the thread that logs it, which .NET holds
every other thread writing to the trace behind, so a trace listener that does not answer holds
KeePass and the gate; KeePass and this plugin attach none, and another plugin or a configuration
file can. And every line is handed to the log's own writer, the audit's `LineWriter` with a
different answer at the bound: past 4096 queued lines, `TraceGateLog.QueueBound`, a line is dropped,
whichever thread logs it, rather than waited for. **The two answers differ because the lines do.**
An audit line is evidence, and holding a request for room is the price of keeping it; a log line is
a diagnostic the trace has already had, and a thread held for a log line was the fault. The bound
counts the lines the writer is writing, as the audit's does, and the count is kept on the line
queued last and not yet taken by a pass, which the dropped lines would have followed. When every
line queued is in the pass being written, the next line is queued past the bound to carry the count,
so a full queue holds a line more than its bound at most. Once the file takes the line keeping the
count it is followed by a single line naming how many were dropped and when the first of them was
logged, stamped as the last was, in the same append, so the file reads in the order its lines were
handed over and setting the file aside never parts the two. If the file refuses that line, the
count is carried to the next pass it takes and written ahead of that pass's lines, since every line
it counts was handed over before them; a count still carried when the writer can no longer write is
lost, which is only as the process ends with the file still refusing. Each append gives the file its
whole text in a single write, through a stream that keeps none of it back to write again as it
closes, so a count reaches the file once, unless Windows keeps part of a write that then fails,
which a share can, and the count is then written again with the next pass the file takes, which
begins on a line of its own as the audit's pass does after a failed append. 4096 is more than the
requests the audit holds make by themselves while the same storage stalls, since each of the audit's
thousand lines comes from a request whose connection logged a line or two as it was served, the
connections held past that are capped by the ceiling, and the refusals beyond it are logged once a
minute at most. **It bounds nothing else**: every connection naming a database logs a line as it is
served or turned away, a handshake that fails and a database that is locked or cannot be served
among them, and no such line is paced, so a program that can name the database, as every paired
client can, fills the queue within seconds by making such connections as fast as it can. A
connection past the ceiling is still refused then, and the line refusing it is dropped and counted
like any other. A typical line is a few hundred bytes, so a full queue holds about a megabyte. **Two
such lines are the resolver's**, each for a connection it turns away before TLS: an invitation whose
database is not open, and a name two open copies of a database answer to. Each needs a name only a
secret makes, an invitation's token or a database's gate key, and each writes a single line for the
connection, no more than the handshake that fails writes for the same name where its database is
open and served alone, so neither adds to what the holder of that secret can already write. **The
line for a name nothing answers to is paced instead**, since such a connection costs a peer one
packet and proves nothing: the first of a run is written at once and the rest are counted into the
next, once a minute at most for each reason. Any name still reaches the resolver's line for open
databases it could not read, because KeePass's thread could not be held still for the read, and that
line is not paced. It comes once the connection has waited `ControlUiThread.HoldWait` in its place
among the thirty-two the gate serves at once, so at most thirty-two every ten seconds from all peers
together, or once a read that was let in has outlasted `HoldLimit`, one read at a time. Two more
lines are not paced and wait for nothing: a listing of the open databases that throws, and a reading
of a database's authorities that throws. No content of a database is known to make either throw. **A
drop is no incident** and the window under Tools counts none, since storage that does not answer is
no defect of the plugin's, and the trace is told once as a run of drops begins, decided under the
writer's own lock, and again once the writer has caught up and drops begin anew. **The log's writer
is never ended.** The exit waits for it once the audit's has been waited for, since the audit's
writer reports to the log as it ends, within what is left of the same two seconds, and then leaves
it running. So a line logged after that, such as the audit's statement that a decision went
unrecorded, is still written while the process lives, and after a refused load for as long as
KeePass carries on, at the cost of a thread waiting for lines. **A line still queued when the
process ends is lost**, however it ends: an exit waits for it, as above, and a crash, another
plugin's among them, does not, where each line was in the file before the thread that logged it went
on. The trace had it.

**The log's writer runs at normal priority throughout**, waiting for work and touching the file
alike, as the audit's does, above, and it never lowered itself, where the audit's did until that was
reversed. The audit's lowered itself so that what a connection's own thread runs did not differ by
how many lines it handed over, because the audit's lines differ by what the rules decided. The log's
lines do not. Every connection logs a line as it is served or turned away, whatever it asks, and
beyond that what a request logs differs by what it sent, by the state of the database or of KeePass,
or by the client's own standing, such as the certificate it presented, the answer to a pairing or a
renewal it asked for, or whether the client is handed tags, which a `412`'s warning names. A node
the rules refuse and a node that is not there log the same, which is nothing either way. So lowering
the log's writer bought nothing, and on a busy host it cost the log its file. Measured with the log
in a program of its own and four threads busy at normal priority in another, both held to the same
two of the host's twelve
cores, and the queue sampled once a second straight after a line was handed over: a writer lowering
itself for each file call fell behind in stretches, catching up, or nearly, within a few seconds
between them. Handed five lines a second, it wrote four of the first 236 and held 232 at the 47th
second, and in a run of 120 seconds 164 lines were still queued at the end; handed fifty a second,
it wrote four lines while its queue grew from 108 to 1904 over 36 seconds, so a longer stretch
reaches the bound and drops lines while the storage answers. At normal priority, under the same
conditions, the writer described here kept up: no sample found more in its queue than the line just
handed over, at five a second over 60 seconds or at fifty over 90, and every line was in the file.
And since the writer is never below normal, the exit's wait for it is never spent on a writer the
scheduler has not run, whatever the audit's wait left of it. **Windows' raise is turned off for the
log's writer as well**, since a single `LineWriter` serves both: no line of the log differs by a
decision of the rules, so there the raise cost nothing but an append ahead of an answer now and then
on a busy host.

Three things are settled about it. It defaults to this user's own application data rather than
beside the `.kdbx`, because a database is often on a share or in a cloud folder and a record of
which agent read which entry belongs in neither; `KEEPASSGATE_AUDIT_FILE` names another. It rolls at
eight megabytes keeping one previous file, which is the smallest thing that stops an unbounded file
while leaving the recent past readable. The size is checked before each pass of the writer rather
than before each line, so a file set aside has passed eight megabytes by at most the lines of a
pass. And **the decision is a word**, so a line has
`"decision":"refused"` rather than `false` and a person skimming the file
reads a word rather than a flag whose sense they have to remember. A member every line has is
written as an explicit `null` where it does not apply rather than
left out, because a reader that has to tell "absent" from "not applicable" is a reader that will
guess, and a missing member reads as a log written by a different version; `docs/audit.md` lists
the members, and those that a single kind of line has.

**That null is why `JsonBody` cannot read a line back**, and this corrects a claim made here
earlier. The all-strings shape was argued for partly on the plugin being able to read its own audit
with the reader it already has, and it cannot: that reader takes strings and arrays of strings, so
the lines it refuses are precisely the interesting ones, a question that never reached a node, which
every refused certificate is. A decision of the rules always names an admission key, since a caller
that proved nothing to this authority is not written down at all. The shape is kept on its first
reason alone. The plugin reads the audit back for one thing only, when each client last made a
request, which the window asking which authority to keep shows, and it finds the members that needs,
`at`, `admissionKey` and `operation`, by position rather than with `JsonBody`, in the last eight
megabytes of each file and no more, since a file that could not be set aside has no bound of its own
and that window waits on the read. **The read waits on the storage as well**: when the audit is on
a share or a disk that has stopped answering, KeePass's window stands still from the moment that
question is composed until the storage answers, which a file in the account's own profile, the
default, does not meet. A file set aside can have passed eight megabytes by the lines of its last
pass, so the first of its lines can go unread, and a client seen only there is answered as not seen,
as it is once a roll has taken its lines away; the reader the file is written for is whatever the
operator already greps with.

**The file is opened with the right to append and no other**, so that an administrator can make it
append only and every decision is still written. That was measured rather than assumed: on .NET
Framework 4.8, `File.AppendAllText`, which the audit used, asks for every write right at once and is
refused by such a file, so nothing was recorded at all, while a `FileStream` asking for
`FileSystemRights.AppendData` alone is let in, provided the ACL also grants the synchronize and read
attributes rights Windows asks for on every open. Setting the file aside then fails, as the
administrator meant it to, which is the failure the next paragraph already survives. The ACL is
something the plugin works under and not a control it provides: code running as the user is
conceded, and what keeps the file append only is an owner that is not the account.

**Every KeePass of the account writes the same audit and the same log**, so each opens either file
letting the others write it, read it and set it aside. A handle holding the append right alone
writes at the end as the end is at that moment, and each pass is one write, so lines of two
processes land whole and beside each other. Opened for the audit without sharing the write, each
pass that met the other's was lost, and opened for the log with every write right, a later write
landed on an earlier one. **The file is measured through the handle it is renamed by**, since two
processes that measured it by its path could both find it full, and the second then renamed the file
just begun over the file just set aside. `FINDINGS.md` has the measurement of two processes writing.

**And it is set aside by what the ACLs allow, whatever privileges the account holds.** `File.Delete`
and `File.Move` open what they change for backup, so in a process with the backup and restore
privileges enabled they pass any ACL, and Git Bash run elevated enables both in every process it
starts. In the directory the paragraph above has the administrator seal, the previous file was
deleted and the current file moved, and then the next could not be made, so a KeePass started from such a
shell recorded nothing from its first roll on. The file is now renamed through a handle opened for
the right to delete and nothing else, without asking for backup, which Windows holds to the file's
ACL and the directory's alike, privileged or not. And in one rename that replaces the previous
file, so a directory that lets a file be removed and not added no longer loses the previous file to
a removal before refusing the rename. `FINDINGS.md` has the measurement.

**Rolling is a bound on the file and not permission to write to it.** A roll fails when the
previous copy is held open by whatever is tailing the audit, and what that costs is the bound rather
than the decision, because an audit that grows past eight megabytes is a smaller failure than an
audit that silently stops.

**A bound by size is a bound the caller can spend, so each client's lines are paced.** Every
decision about a request an admitted client sends writes a line, a lookup of a node that is not
there included, and with nothing holding it back one client rolled the file twice in under two
minutes and took every earlier line out of both files, its own earlier reads among them. The threat
model includes the caller, and a caller covering its tracks is the one the audit exists for. So
`DecisionPace` lets a client be recorded a thousand times at once and ten times a second after that,
per client key, and a decision past that **waits** on the caller's own connection rather than being
dropped or refused: a line left out is the loss being prevented, and a refusal would be a status the
API does not have. That is a floor rather than a guarantee, since one flooding client now needs
about half an hour to push a decision out of both files, a file holding about twenty thousand lines,
and an hour only for a decision written at the start of a file. A refusal naming removed profiles is
longer, by the names, so a client holding many of them gets there sooner; shipping the lines
elsewhere is still what makes the record durable. The wait keeps the connection's slot, so a paced
client with many connections open holds them while it waits, which is conceded, the operator's
ruling R6.

**Per client key, and not per admission key as it first was.** A renewal gives a client a new
certificate and so a new admission key, and an allowance kept by admission key started again at a
whole burst after every renewal, so a client could spend the burst once per certificate. The client
key is the same on every record of one client, `CA.md` §223, and the router holds it already, on
the identity the credential check built from the record, so counting by it costs no read. A
certificate the gate refuses has no record behind it and so no client key, and every such
certificate of a database is counted against one allowance they share. Counted by its own admission
key, as it first was, each certificate a client renewed out of brought a whole burst of its own
once it was revoked or had expired, so a client that kept them wrote as many times the pace as it
had certificates.

**That shared allowance is apart from every client's own, so a client keeping refused
certificates is recorded at up to twice the pace, and that is conceded.** Counting a refused
certificate against its client would need the client named, and nothing names it: the record of a
revoked client or of a certificate taken away admits nobody and is deleted by the plugin's next
write, a certificate refused for its usage or its dates is refused before its record is read,
and reading the database again there would cost a read per request for a certificate that
reaches nothing. Twice is the whole of it, however many certificates a client kept or however
many clients keep them, since every refused certificate of a database shares the one allowance;
a client flooding on both pushes a decision out of both files in about a quarter of an hour
rather than half an hour, and every line on the way still names the certificate that wrote it.

**A client's lines about its own admission count against the same allowance.** A renewal an answer
given before refuses is answered at once and as often as a client asks, so its lines, and the line
for a client revoking itself, are paced with that client's decisions rather than on an allowance of
their own, which would let one client spend two. A pairing's line is not counted: it waits on a
person, who is its pace, and the operator's revocation is recorded from KeePass's own thread,
which must never be held. So are an approved renewal's line and a client's own revocation's, by
the writer, so those two are recorded without waiting and the client's turn for each is taken once
the write returns, on its own connection, against the same allowance.

A line carries neither the profiles the client holds nor the verb it asked for. The profiles a
client has are in the database already, and a log repeating them is a second copy of the thing worth
stealing. A refusal that the client's whole record would have permitted names the profiles the
operator removed, under the reason `profile removed`, and that is not the copy: a removed name
grants nothing, so writing it down shows why a request failed without showing what anybody can
reach. **That is the single reason for a name withheld**, which reverses a second, `profile list
unreadable`, the operator's ruling of 2026-11-08, written where the list would not read and so
named fewer than it held. The names are records of the plugin's store now, and a record of a
name that will not read stops the store, §139, so no request is decided over a list that lost
names to damage.

**A certificate this authority issued is written down when an operation refuses it**, by its
admission key, with the reason the credential check gave and no node. No admission of it is in
force, or it is outside its dates, or is not a client certificate, so no rule is asked; but a
revoked client still trying is exactly what the operator who revoked it opens this file to see, and
until this it was answered `401` and left a line nowhere. A caller with no certificate, or with one
from another authority, names nobody the operator issued and is not written down, because a line for
it would let anybody who reaches the port grow the file.

**And an admitted certificate turned away on an invitation's connection is written down too**, by
both its keys, with the reason `this connection arrived on an invitation` and no node. That
connection reaches the pairing routes alone, and a client holding an invitation beside its
certificate that asks there for any other operation gains no permission by it, but gets the pairing
budget on the thread; the line is how the operator sees it.

**The caller is told less than the audit records.** A node it may not reach and a node that is not
there answer the same 404, because telling them apart would let a client that may reach nothing map
the database by asking, one identifier at a time, which is what `list` exists to be able to
withhold. The audit records which it was.

**Nor is it told by the pace of the answer, so two cases answered alike are paced alike**, the
operator's ruling of 2026-12-19. A change of a protected string its caller may not set or take away
and a change naming a string the entry does not hold are both `404 no field`, so that a caller
holding `update` alone cannot tell which of an entry's custom names hold secrets, and only the
refusal writes a line beside the request's decision. The five standard names are on every entry
KeePass or the gate makes, and `API.md` §410 concedes what a condition tells about them. Every line
waits for its turn once a client has spent its burst, so the protected name was answered a turn
later than the absent name,
and the difference the answer withholds was there in the time it took. So where the gate answers two
cases alike to withhold a difference the caller has no other way to learn, and writes a line for
only the first, the second is charged the turn that line would take. `AccessCheck.Reaches`, asked
not to write, asks the question the refusal asks, of the same profiles, and keeps the turn with the
request's lines where the refusal's line would be kept, so it is paid where those lines take their
turns, on the caller's own connection once KeePass's thread is free, and only where the audit keeps
lines, as a line is. A turn is charged only where the rules would refuse a protected value on that
entry, and it spends the allowance inside the burst as well, so such a change counts as two of the
thousand, as the refusal does. **Nothing is written for it**, because a line for a refusal that was
never made would be untrue, and the pace itself, a thousand lines at once and ten a second after
that, is unchanged. **Paced alike now runs alike but for a hand-off and a few rule questions**, some
ten microseconds, which reverses a concession
made here the same day: the refusal's own line was appended to the file before its answer, a
fraction of a millisecond inside the burst as well as past it, and the answer to a name that is not
there made no such append. Every line now goes to the audit's own writer, above, so the refusal's
connection hands over a line, the absent name's asks a few more questions of the rules, and the disk
is paid by no answer: waking the writer never raises it above the connection that woke it, so its
append seldom comes ahead of the answer, though on a host with no idle core the scheduler can put it
there, which is its part and not the plugin's, as above. **A full queue holds the two alike as
well**: the absent name's charge waits for room as the refusal's line does,
`IGateAudit.WaitForRoom`, and queues nothing.

**The other writes that ask the switch need nothing of the kind.** A protected value refused on
`createEntry`, `createField` or `updateEntry` is answered as a node out of reach is, with a line
more, and nothing is charged for the cases answered alike: only a caller that reaches the node meets
that refusal, and `getGroupAccess` and `getEntryAccess` already tell it what it may do there, so the
time gives away nothing those routes do not. The same holds for the charge itself on `updateField`
and `stripField`: when a protected value would be refused, a name on an entry the caller reaches
pays two turns and is answered `404 no field`, and an entry out of reach pays a single turn and is
answered `404 no such route`. The answer tells the two apart before the time does, and only a caller
that reaches the entry meets the charge, which is what `getEntryAccess` answers as well. A protected
value a read withholds writes its line too, and is not charged either. The `GET` of `readField` or
`readEntry` answers a `200` naming the value as withheld, which differs from the answer to every
case without it. Its `HEAD` omits the body, so it answers a withheld value and an open value alike
while only the first writes a line, and that is harmless, because the `GET` under the same rule
shows the difference.

**The plugin's log names the audit's path as the audit opens, and reports an audit that has none.**
Nothing on a screen names this file, so a machine where `KEEPASSGATE_AUDIT_FILE` is set, or where
the default resolved elsewhere, left the record of what an agent reached to be guessed at; the path
now goes into the plugin's log as the audit is opened. The case that had to be made audible is the
one that made no sound at all: with no path there is nothing to record to, every request is still
answered, nothing is counted as lost because nothing was attempted, and an audit that is not being
written looks exactly like an audit with nothing in it. That is reported as an error and names the
variable that fixes it. `docs/audit.md` is the same answer written for whoever runs this.

---

# Challenging this design

This part argues against the design above, deliberately. Objections that stand are listed as
standing.

## The objections that stand §121

### C1. Two plugins will both want an "Access control" tab §122

**Answered, by owning one namespace and naming the tab for this plugin.**

The storage question was never the hard half: this plugin wrote its own `CustomData` key, `KPG`,
holding a JSON document, and touched nothing another plugin owns. The objection was about the
screen. Two "Access control" pages on the same dialogs, governing different clients, guaranteed to
disagree, with nothing to tell them apart.

**The resolution is that this plugin owns one namespace and claims nothing else.** Grants lived
under `KPG` and the tab is labeled for this plugin, so a user running something else that also
edits access control sees two clearly separate things rather than two pages competing to mean the
same thing. There was no defense against another plugin choosing to write into the same key, since
nothing in `CustomData` could prevent that. **The storage half has moved since**: a grant is a
record of the plugin's store, an entry in a group of the plugin's own under a check keyed by a
secret of the database, §114, so no other plugin's key can meet it and nothing of the plugin's is in
a node's custom data. The half about the screen stands as it was.

The label is settled: the tab is captioned **"KPG"** with the plugin's icon beside it, and not
"Access control". The caption names the plugin rather than the subject, so two pages that both edit
access control are told apart by the one thing that distinguishes them, and whoever is looking for
these rules can see what installed them. It is short because the strip is shared: every plugin that
adds a page takes room from the next, and a caption spelling the product out would crowd them all to
repeat what the icon beside it already tells. `KPG` is also what the name of every string of the
plugin's store begins with, as it was the key these rules were stored under, so
the caption and the namespace are one word rather than two things to learn. The name in full belongs
where there is room for it, which a tab strip is not.

### C2. Carrying 922 KB to use perhaps a fifth of it §123

**Dissolved, by removing the dependency.** The objection was that taking websocket-sharp meant
owning a WebSocket implementation, a cookie stack and an authentication stack: code carried and kept
unreachable forever.

Section 4 records why it went, and the reasoning there had to be corrected once. Owning TLS left
websocket-sharp parsing only a header block, which does not justify a submodule and reflection into
an `internal static`. But the candidate that genuinely fits the new seam is **uHttpSharp**, which
needs no changes at all, and it is ruled out on **license** rather than on fit: LGPL-2.1 against a
project that chose MIT so a compiled release carries no copyleft obligation.

Instead, the plugin carries about a thousand lines of its own bounded parsing, comments aside, in
two pieces: a ClientHello reader, about 320 of them, and an HTTP request reader, the rest, which
takes the head, the body and the path's escapes. The first is the one that matters, because it faces
unauthenticated bytes. `SniProbe.cs` on `spikes/tls-and-certificates` measured that a peek of its
own in front of a TLS stack works, and `ClientHelloTests` holds the one that ships.

### C3. Reading the database off the UI thread is a data race §124

**This objection was originally the reverse**, and investigating it changed the design rather than
mitigating it. The first draft marshaled every read onto the UI thread and then had to answer for
the bottleneck and the deadlock that created. Neither cost turned out to be necessary: reads answer
from a background thread, and only a write has to marshal, the change together with its save.

The real objection remained, and it looked smaller. KeePass documents no thread safety
for `PwDatabase`, so a request reading an entry while the user edits that entry in KeePass's own
dialog is a race in principle.

**It was accepted, for two reasons, and review 4 measured both away.** KeePass's dialogs work on a
copy and write back on OK, so the window looked narrow; but the race is not with the dialogs, it is
with every change KeePass's thread makes to a list, an edit accepted, a merge, this plugin's own
writer, and a read on the connection thread met it as a missed node, an empty slot or an exception
in KeePassLib, without any sign it could check for. And the alternative weighed against it,
marshaling everything, was not the only one. **So the race is closed now, by holding rather than
marshaling**, §119: a read still runs on the connection's thread, and KeePass's thread waits in a
turn of its own until the read is over. The cost is a turn a read, started when
KeePass is idle, or on a timer of the queue's where KeePass runs a loop that never tells it is idle.
So the operator's input and KeePass's timers wait at most for the read they arrived during, and a
read whose turn does not come is answered `503 busy`.

**A plugin-wide write lock is added.** It closes the one race that can be closed cheaply, so two
requests cannot interleave mutations of the same entry.

**And whatever a record is written with is read again under that lock**, the operator's ruling R11
for a value read off KeePass's thread. A renewal reads the names the database holds from the
plugin's store to build its dialog, in a hold of KeePass's thread. A pairing's dialog reads them
on KeePass's thread itself, afresh and with the store key, as the writer's turn reads, in the turn
that puts it up and on each tick while it stands, and shows a change only on Refresh, with
Approve disabled until then, `PAIRING.md` §303: from a single reading each time, the names on the
list and, for each name asked for off it, the clients that regain it and the removals of it. The
operator answers what the dialog showed; the store can change between its last reading and the
write. So the write, on KeePass's thread and under the writer's lock, reads the store again and
compares every name the answer rested on with what the dialog showed, a renewal's dropped names
included, every removal of an approved name off the list with the removals the dialog held, and
every client regaining such a name with the clients the dialog showed regaining it. A name put on
or taken off the list since the dialog last read the store, a removal of such a name that the
dialog did not hold, or a client regaining it that the dialog did not show regaining it, makes the
approval stale rather than part of a record: it is used up, nothing is spent, and the log names
every cause the write found, and no profile. A renewal's request then answers
`503 busy`, and the next request is put to the operator again. A pairing's request is answered
nothing there: the same request puts the dialog to the operator again, from a reading taken
afresh, which holds every removal its writes found while the store holds it, stating that it is
shown again, and nothing of
the cause, and opening with what the operator approved before, and is answered once an approval
is written, the operator refuses, or the pairing budget is used up, `PAIRING.md` §311.

**And a write that a dialog would take back is refused rather than raced.** A dialog open on a node
puts its copy back on OK, so a write to that node answers `503 busy` while it is open. Add Entry
fills a group it does not hold, so that group is not removed while the dialog is open.

**Nothing is saved to a database while one of the windows below is open on it.** Every write, every
pairing and every renewal ends in a save, so each is answered `503 busy`, whatever it is about. This
is the list of these windows. The other design documents and the code point to it, and the
operator's manual has it in the operator's words, `docs/access-control.md`.

- **The TAN wizard and XML Replace** change the tree from inside their OK, which can be handled part
  way through a save of the plugin's own (§119).
- **Edit Entries** keeps a custom icon of its own in the database where the icons of the entries
  differ. A save writes that icon, and with it a KDBX 4.1 file.
- **Add Group** has put its group into the tree before it opens. Its Cancel takes the group out
  again, with whatever was created in it and without a deletion record.
- **The window that collects entropy** stands between the two steps of Generate Password, under
  Tools: the command has added its entry, and after the window it sets the password over whatever a
  client wrote there, with no revision kept, or takes the entry out where no password could be made.
  The window shows neither its database nor the command that opened it, so no open database is saved
  while it is open.

**The last three take back without marking the database**, so what a save in between wrote stayed in
the file where the database was closed without another save, and a group that had reached another
copy by then came back with the next synchronize. **This reverses two narrower answers**,
`DECISIONS.md`.

The plugin watches the windows above and those below, which refuse less. A KeePass that lacks any of
them, or a deadline of its lock, §119, starts no watch, and every write and every pairing is
refused.

- **The group dialog**, Edit Group and Add Group, puts its copy of the group's name, notes and
  custom data back on OK, so a write to that group is refused.
- **The entry dialog**, one entry's and Edit Entries over several, puts its copy of the strings,
  attachments and custom data back on OK, so a write to that entry is refused, and under Edit
  Entries a write to any entry of that database. Add Entry fills its group on OK, so that group is
  not removed.

  **Neither dialog holds anything of the plugin's any more.** A rule was a key of the node's
  custom data, so both dialogs' copies held it, and the grant editor wrote into the dialog's own
  copy, `m_sdCustomData`, for the dialog's OK to keep the rule and its Cancel to discard it. A
  rule is a record of the store now (§136), the editor is a buffer that the dialog's close
  applies (§119), and the plugin reaches for no field of either dialog's copy. The copy stays a
  fact about KeePass, which `SnapshotHazardTests` keeps measured, and what the two dialogs are
  watched for is what the bullets above name: the fields of KeePass's own that a change of the
  API's would lose. The write of rules that a node dialog's close makes is not refused for the
  dialog it comes from, which holds its own node and no entry of the store, and it is refused
  where the store write of the settings dialog's OK is.
- **OTP Generator Settings** is handed a copy of every string of an entry, and the command that
  opened it assigns the copy to the entry on OK. The dialog holds nothing that tells which entry
  that is, so a write to any entry of that database is refused.
- **Database Settings** puts its recycle bin choice back on OK, so a removal that would make the
  database's first bin is refused.
- **KeePass's attachment editor** holds an attachment's name and bytes and nothing of the entry,
  which the main window keeps and writes the edited bytes back onto as the editor closes. So a
  write to any entry holding an attachment of that name is refused.
- **KeePass's progress window** holds nothing, and shows that KeePass is part way through an
  operation of its own that pumps messages inside the tree, XML Replace among them, so every
  write is refused while it is open (§119).

**A few commands of KeePass's take a group before they ask anything, and no removal is refused for
them.** Move to Group offers the groups that were there as its menu opened; Generate Password List
and the two Duplicate commands take the selected group and then show dialogs of their own. A client
allowed to delete can remove that group, once it is empty, while the menu or the dialog is open, and
the command then puts its entries into the removed group. With the recycle bin on they are in that
group inside the bin. With the recycle bin off the group is in no tree, and the entries are lost
with the next save, seen in a real KeePass for Move to Group. Both need the same empty group within
the seconds the menu or the dialog is open, which is why the operator's page names the case and the
gate guards nothing.

**Database Maintenance is not watched, and no write is refused while it is open** (measured,
`STORE.md` §626). It puts its copy of the database's own custom data back as it closes, and
nothing of the plugin's is in that dictionary: the records were keys of it, the profile names, a
revocation and a standing answer to a renewal with them, until they moved into the plugin's store.
Its buttons remove history items from entries and clear the deletion records, and it puts no
entry back. A press of a button can be handled inside a save of the plugin's own, since that save
pumps messages; run through the window's own handlers at each point it pumps, for a pairing, a
renewal, a certificate given up and a standing answer to a renewal, and in a real KeePass with the
pointer, every write landed and the store stayed whole. **This reverses a refusal** of those four
writes while the window stood open, kept until a press inside the plugin's save was measured, and
the watch of the window that refused them.

**A write into the plugin's store meets these windows by entry**, since its records are entries,
`STORE.md` §626, measured by `StoreWritesUnderDialogsTests` over each window's own code and every
type nested in it. Of the windows above only the entry dialog's code puts an entry's strings,
history or attachments back, so once a write's plan exists it is refused while an entry dialog holds
any entry the plan deletes, sets back or protects again, and while OTP Generator Settings is open on
the database, which may hold any of them. Database Maintenance removes history items from entries at
the press of a button and puts no copy of an entry back over a write, so no write is refused for it:
pressed where a record counts by its history, the removal is the loss `STORE.md` §622 describes.
Keeping an authority saves nothing, so a window that holds saves back does not refuse it, and Edit
Entries does as a dialog that may hold any entry of the database. The store write of the settings
dialog's OK is refused under each window that holds saves back, and none can stand beside that
dialog, each being modal. A pairing's and a renewal's admission, a certificate given up and a
standing answer to a renewal are writes into the store as well: each is answered `503 busy` while an
entry dialog holds an entry its plan deletes or sets back, the summary entry among them, with a
pairing's or a renewal's approval held, and a standing answer held for this session instead,
`PAIRING.md` §312.

### C4. The plugin as its own CA puts the CA key beside the database §125

**The objection was right, and the answer is now structural rather than defensive.** Its point was
that an authority's key concentrates value: stealing it mints identities rather than borrowing one.

An earlier draft answered with layers, a passphrase through Argon2 over AES-CBC, with a MAC over the
result, inside DPAPI, and claimed two independent factors. That is deleted. It was cryptography
written here to protect a key that was sitting beside an encrypted database anyway, and its backup
story was broken: a DPAPI-wrapped blob cannot be restored on another machine, so the recommended
backup restored nowhere.

The key now lives **inside the database**, under the database's own encryption. Three consequences:

1. **Possession of the file is possession of the key**, and that is correct, because possession of
   the file is already possession of every secret the authority protects. There is nothing left to
   defend at that layer.
2. **Backup and restore are backup and restore of the kdbx**, which the operator already does and
   already tests.
3. **The blast radius is one database.** The earlier design had a single authority spanning all of
   them, so a stolen key was a total loss. Now it is not.

The exposure that genuinely remains is an authority reachable from any process running as the user
while the database is open. That is the conceded local-code-execution case, and no layering answered
it before either.

### C9. A write verb reaches whatever KeePass does with a URL §140

**The objection stands for where a URL leads, and is accepted until one checker can answer it.** A
URL holding a placeholder, a reference to another entry or an environment variable is refused as any
other text KeePass would evaluate, §146, so a client that may change one entry can no longer have
the operator's double-click send another entry's value to a host of the client's. That leaves what
KeePass does with the URL as it stands:

- it hands a path, a network share or any scheme Windows has a program for to that program, with
  nothing asked;
- it runs a `cmd://` URL as a command line, and asks first only while that question is switched on;
- an enabled URL override puts the URL into a command line, with the entry's user name or password
  where its template names them.

An override that names a field needs no URL write at all: KeePass's built-in PuTTY template for
`ssh` leaves `{USERNAME}` unquoted, so a user name a client wrote adds arguments to the program it
starts.

Two refusals were tried. The first refused `{` and `cmd://` and was a deny-list that every reading
of KeePass found short. An allow-list of plain `http` and `https` addresses followed, reading
KeePass's overrides and environment to decide, and it still left open the field an override names.
The safety of a URL depends on what KeePass is set to do as much as on what the URL holds, and on
which client wrote it, so what is to answer this is **one URL checker given the context of the gate
and of KeePass**, applying different controls by it. Until that exists, a URL is stored wherever it
leads, `docs/access-control.md` warns the operator against opening a URL a program may have written,
and nothing here claims more. A refusal for one more kind of address is not the fix: it is the shape
this replaced.

### C10. A client that may write can grow an entry as far as it likes §142

**The objection stands, and is accepted: it is what closing a leak cost.** An entry's strings were
held to 524288 characters, names and values together, read and written alike, so that what the
gate let a client write it also handed back whole. The write half of that was a refusal that
depended on values its caller may not read. It named what the entry's strings would come to,
protected values included, so a client that may write and not read padded an entry up to the
ceiling and was told how long the values it was withheld were, and a refusal naming no count
would have told it the same by where it began. `FINDINGS.md` has the measurement.

The operator ruled on 2026-11-10: **no write is refused for what an entry's strings come to, and
the ceiling is a read's, measured over what that reader would be handed.** A view of an entry,
`VaultEntryView`, neither read nor measured a value it withheld, so the count a read was refused
with was made of nothing its caller may not read, and a single field the caller is withheld was
answered as withheld whatever its length. The listing of an entry's fields was held to the same
number by being served in parts, and was never refused: refused, it left an entry whose names
alone pass the ceiling with no route naming its strings.

The operator ruled on 2026-11-14 that **a read is held to no ceiling either**: its answer is
written as it is sent, a value at a time, §143, so the memory the ceiling held down is no
longer spent, and no view measures a value. The listing of an entry's fields is written the
same way and is no longer parted. `API.md` §412 has the order of a read's refusals.

The following is given up, and written down so that it is not rediscovered as a defect:

- **A read costs what the entry holds, and is refused for none of it.** Reading an entry a client
  has grown reads and writes all of it on the connection's own thread: for fifty protected strings
  of a million characters, about a quarter of a second and 401 MB of short-lived pieces for the
  writing alone, `FINDINGS.md`, beside the tag before it and the TLS under it, within the budget a
  connection is given to have its answer read. A read keeps alive only a piece of the value being
  written, §145. A client reads as much of an answer as its own limit allows, and reads a larger
  entry a field at a time.
- **Nothing bounds what a client holding `update` or `create` adds to an entry** beyond what a
  request carries, 65536 characters in a value and 1 MiB in a body. The entry grows in the
  database's memory, in the file and in the time every save takes, a request at a time, and each of
  those writes is in the audit. Every hold walks its string names and its history's as well, §119, a
  few milliseconds for each 100,000 of them. Nothing bounds how many entries and groups such a
  client makes either, or how many icons: an update a time leaves one, §148, which outlives the
  history that names it, and KeePass draws all of them again after each that is added, 140 ms for
  1,000 icons of 128 by 128 pixels.
- **A tag is taken over a caller's whole view, however large.** Every answer handing a tag out
  covers every value in sight. A value enters by
  a digest taken once for as long as KeePass keeps the value's object, §136, so the first tag
  over an entry of fifty protected strings of a million characters reads them a piece at a time,
  §145, sixty to ninety milliseconds measured while a copy of each was made and overwritten, and
  every tag after it does not. A read's first tag is taken on the connection's own thread once the
  hold has ended, §119; a change that is the first to take a tag over a value pays for it inside its
  turn, beside its save, and so does a change that is the first to take a tag over an attachment its
  caller may read, whatever the attachment's size, §144. No ceiling was added for it.

Refused as ways to keep the write's refusal, and not to be proposed again without new evidence: a
floor or a rounding for each string, a ceiling for each protection class, the message without its
count, random slack in the ceiling, and pacing the refusals. Each leaves an answer to a write
that moves with a value the writer may not read, which a patient client reads all the same.

## The objections that do not stand §126

### C5. "Terminating TLS ourselves is riskier than letting a library do it" §127

The opposite, here. The server offers TLS 1.3 and nothing else, decided in `GateTlsServer` rather
than by the operating system's version, which is the same offer a library would make with one less
layer between the setting and the wire. §133 records why the stack under it is Bouncy Castle. We add
only the ClientHello peek in front of it, and that is unavoidable: no library on .NET Framework can
select a certificate by SNI, because the platform exposes no hook for it.

The genuine new risk is the peek itself, which parses unauthenticated bytes. It is bounded, total,
and returns no name rather than throwing; `SniProbe.cs` is the evidence that a peek works in front
of a TLS stack, `ClientHelloTests` holds the one that ships, and `HmacSniProbe.cs` is the evidence
that a forged name is dropped before any TLS work.

### C6. "Spec-first routing is slower than a switch statement" §128

It is, and the document declares forty-four operations over eighteen paths, fourteen of them the
`HEAD` that answers for a `GET`. The property being bought, that an undeclared path has nowhere to
go and that the document cannot disagree with the implementation, is worth more than the
microseconds.

### C7. "The ceiling in the certificate is redundant if the ACL decides anyway" §129

It is not, though the shape of the answer changed. The certificate no longer names databases,
because the issuing authority does that. An **admission record** remains, and it is not redundant
with the ACL: the record states whether this client exists at all and which profiles it was granted,
and the ACL decides what those profiles reach. Two independent answers that fail independently, and
the record additionally fails **closed** when it goes missing, which is what makes a lost record
survivable, whether a declined save, an older copy of the file or a deletion by hand took it.

### C8. "A removal is a removal, so the rules have decided everything" §138

Not quite, and this is independent of which letters a rule holds. `KdbxVault.Discard` removes an
entry the way KeePass does: to the recycle bin when the database keeps one, and permanently only
when it does not. So a removal is usually a **move**, and a
move crosses an ACL boundary. The bin is an ordinary group under the root, governed by whatever rule
reaches it there, so a client granted removal on one group and no `read` could relocate an entry it
may not read into a group where a rule at the root may well let it read what it just could not.

**The recycle bin is therefore off limits to this API.** It is not listed, not readable, not
writable and not addressable: a request naming it is answered the way any other node the rules
refuse is answered, with the 404 that tells a client nothing about what is there. That closes the
relocation path, because what a removal moves an entry into is somewhere no client can reach,
while that group is the bin and after, since the plugin's store records it, below.

It is the right answer for a second reason, which would hold even without the escalation. The bin is
where the operator's own deletions land, and it is the one place in the database whose contents are
there precisely because somebody decided they were finished with them. Nothing about it belongs in an
agent's view.

**A removal stamps what KeePass's own delete stamps, and no more**: the access time and the use of
the node removed, and no modification time, the node's or its parent's. A merge reads a modification
time as the newer edit and takes a group whole by it, so a parent stamped by its child's removal won
the next synchronize over a name or notes the operator had given it in another copy, and an entry
stamped on its way to the bin filed another copy's edit to it in its history. Nor does the first bin
a removal makes stamp when the bin was last decided about, which a merge reads the same way: an
agent's first removal outranked the operator turning the bin off on another copy, which is how an
operator makes agent removals final.

Two consequences to keep in mind rather than to fix. A removal through the API is not destruction
while the database keeps a bin, so an operator who wants agent removals to be final turns the bin off
in KeePass's own settings, which is a KeePass decision rather than one this plugin should make for
them. And an entry that goes into the bin leaves the reach of every rule, so its rule is no longer
consulted for anything: recovering it is the operator's job, in KeePass, where they can see it.

**A dialog reopens the question, and that is refused rather than repaired.** A database that uses a
bin and holds none gets a bin the next time something is removed, and the database settings dialog
holds a copy of that choice from the moment it opens: a bin made underneath it is undone by its OK,
which would leave the entry sitting in a group that is no longer the bin, out of reach by its
record and left for the operator to release. So a removal that would make the first bin is refused
with `503 busy` while that dialog is open, the way every other write a dialog would take back is
refused. A database that already has a bin is unaffected, because the dialog is putting back the
same answer it copied.

**A merge reopens it as well, and the plugin's store closes that.** A synchronize or an import keeps
a single `RecycleBinUuid`: it takes the other copy's only when that copy's `RecycleBinChanged` is
later, or under an import that overwrites existing data, and it never brings two bins together.
KeePass stamps `RecycleBinChanged` when the operator changes the bin in Database Settings and not
when it makes a bin, so two copies that each made a bin tie, and the copy synchronized into keeps
its own. Either way the group that loses stays in the tree as an ordinary group, holding everything
removed into it, the operator's deletions as much as a client's. **So the store records the bin**,
`STORE.md` §619: every write of the plugin's own records the group `RecycleBinUuid` names where no
record holds it yet, a client's removal that made the bin among them, Create and Start store again
make the bin where the database uses a recycle bin and has no bin yet, and record it, and every
group a record holds is out of reach, wherever it sits, with everything in it, as the bin is. A
record is kept for good, survives the group being deleted and brought back by a merge, and only the
operator takes it away, by releasing the group on the Store page.

**A bin no write of the plugin recorded stays open, and this is stated rather than closed.** Closing
it would take what the operator ruled out: recognizing a bin by how it was built, writing at
KeePass's own delete, or repairing after a merge. `docs/access-control.md` lists the examples and
what the operator checks.

## Findings that would falsify the design §131

Written down so that it is possible to be wrong about this on purpose rather than by drift.

- **If the ACL model does not survive contact with real grants.** The plan assumed a document per
  node resolves cleanly against a real database. If it needs reshaping once it meets one, the cost
  estimate is wrong and the design should be revisited before more is built on it. **It was
  reshaped, and for copies of a database rather than for a single database**: the model of verbs,
  switches and nearest wins stands, and a rule is a record for each node and profile that
  records what arrived where it lets a profile through, §136 and §137, because a document per
  node did not survive two copies changing rules apart.
- **If the synchronous marshal on the pairing path proves unusable**, the issuance ordering needs
  replacing rather than adjusting. The wait is there because handing over a certificate before its
  record is saved would tell a client it is paired that can be refused from then on. It is not the
  only place a request thread waits on the UI thread, which this bullet once claimed: every write
  waits there the same way, for a turn and with a bounded wait (§119), and so does every read now.
  If that wait cannot be made reliable, the alternative is to issue only from the UI thread outright
  and let the request poll.
- **If our own request parser accumulates cases.** It is justified only while the HTTP subset stays
  trivial. If chunked request bodies, keep-alive or upgrade become necessary, writing it here
  stops being the cheaper trade, and uHttpSharp is the candidate to reopen, with its license the
  question to answer first, §107.
- **If records turn out to be lost often enough to be a support burden.** This bullet was about
  `CustomData`, and it has been met, on a measurement of other programs rather than on lost records:
  a KeePassXC merge replaces the custom data of the database it merges into whole and never merges a
  group's, `CA.md` §204, and a record that fails closed absorbs none of that for a rule that
  narrows. The plugin's data is entries in a group of its own instead: `STORE.md` §601 holds what is
  decided and §604 what it reverses.
