# AGENTS.md

Instructions for anyone, human or AI assistant, working in this repository. `CLAUDE.md` only imports
this file, for Claude Code. `src/KeePassGate`, `src/KeePassGate/Ui`, `src/pykeepassgate` and `tests`
each have an `AGENTS.md` with the traps of that folder: read it before changing a file there.

KeePassGate is a KeePass 2.x plugin that serves a small HTTP API over mutual TLS on loopback, so
that automation and AI agents each get a narrow, revocable, audited slice of a database.
PyKeePassGate is its reference client. The project is released, runs on Windows only, and changes
through pull requests into `master`.

## Documents

Read the document of a subject before proposing a change to it.

| Document | Subject |
| --- | --- |
| `DECISIONS.md` | every settled decision with its argument and what it reversed |
| `DESIGN.md` | the contract, and a section attacking it |
| `STORE.md`, `CA.md`, `PAIRING.md` | the plugin's data in a database, the certificates, how a stranger becomes a client |
| `API.md`, `src/KeePassGate/Spec/openapi.yaml` | the reasoning behind the routes, and the routes |
| `FINDINGS.md` | measurements, most of which contradict the documentation of the measured product |
| `TESTING.md` | the test tiers, the build and the checks on GitHub |
| `CONVENTIONS.md` | the rules for prose, files, commits and pull requests |
| `RELEASING.md`, `docs/` | publishing a version, and the operator's manual |

`ANALYSIS.md` is historical and partly reversed: nothing is built from it. A reference such as §617
is the number of a section: `git grep '^ *#.*§617'` finds it.

## Commands

`build.ps1` is the gate, and CI runs the same script. It needs the .NET SDK, Node and `uv`, and it
fetches the pinned KeePass itself.

```powershell
.\build.ps1                # prose, the client, the build, and every test that needs no running KeePass
.\build.ps1 -Task Lint     # markdownlint, cspell, links, anchors, commit messages, suppressions
.\build.ps1 -Task Client   # ruff, mypy and pytest for PyKeePassGate
.\build.ps1 -Task Build    # the C# alone
.\build.ps1 -Task Live     # the end to end tests, which type into a throwaway KeePass on this desktop
.\build.ps1 -Task All      # the default and the end to end tests
```

The unit, host and client tests run at the same time; `-Runners <n>` limits how many, and
`-Sequential` runs them one after the other.

A change to prose alone needs `Lint`. A change to behavior needs the end to end tests before a push.

## Security

The plugin guards every secret its operator has, and it runs inside the KeePass UI process, so a
defect can hang or crash the password manager.

- **Fail closed, always.** A malformed marker, an unknown subject, an unparseable claim and a
  missing record all deny. There is no permissive default anywhere.
- **The caller is part of the threat model.** An AI agent can be prompt-injected, so the rules
  defend against a legitimate client that asks for more than it should have.
- **Local code execution as the user is conceded.** No control defends against that alone, and no
  text claims that a control does.
- **The target of a URL is not checked, on purpose.** No refusal is added for one more kind of
  address, and no text claims that the address is checked. `DESIGN.md` §140.
- **Nothing of a pull request is ever checked out or run by `suppressions.yml`**, which runs on
  `pull_request_target` with a token that may write.
- **A hash goes into `keepass.sha256` only after a person has checked the signature** of the
  `KeePass.exe` in that archive.
- **Every file is written as if it were public**, on every branch. Nothing about the author's own
  database reaches any file, and no test or script ever opens that database. A `.kdbx` is never
  committed.

## Settled decisions

These are settled unless there is new evidence. A change that reopens a decision names the decision
and the evidence, and never designs around it quietly. `DECISIONS.md` has the argument for each,
under the heading given here.

### The store and the authority

- Every database is its own certificate authority. No authority and no registry on the host.
- The plugin's data is entries in a group of its own. Nothing goes into custom data, and nothing
  onto the operator's own entries or groups.
- Admissions and revocations are records. A revocation names the client, is never removed, and
  nothing is removed for its age.
- An authority is written once and retired by a second record. More than one in force serves nothing
  until the operator decides.
- A paired database stays a KDBX 4.0 file.
- The admission record decides, not the certificate: the profiles come from the record, less any
  name the list of profiles no longer holds.
- A claim is `kpg://profile/<name>` and nothing more. There is no wildcard.
- The authority key has no passphrase of its own. The encryption of the database protects it.

### Pairing and renewal

- Invitations and approvals that wait for a busy KeePass live in memory only, never in the database.
- The approval dialogs are not registered with `GlobalWindowManager`, and a lock closes them.
- A refusal that stands is saved before the client is answered. Nothing waits for a later save.
- The proofs hash the certificate in use and need nothing from the transport.

### The settings tab and the dialogs

- Everything on the KPG tab waits for the dialog's OK, revocations included, and is composed again
  then against the store as it stands. The rules on a group or an entry are a buffer in the same
  way. An invitation is the exception: it works at once, and any close but OK withdraws it.
- Settings of the plugin itself are in the window under Tools, not on the tab. The version is on
  neither.
- Nothing on a tab scrolls. A page that does not fit becomes a dialog.
- The pictures in `docs/images` are made by `build.ps1 -Task Screenshots`, never by hand.

### The transport and defects

- The plugin owns the transport, with Bouncy Castle for TLS and for issuing certificates. No
  `SslStream` on the server and no third-party HTTP library.
- No key of the plugin's own reaches Windows or the disk outside the database.
- A locked database is answered by a responder certificate held in memory, which gives `503 locked`.
- A handler catches the exceptions it names. `DESIGN.md` §141 lists the only places that catch
  everything.
- A connection waits for room in the audit rather than losing a line. A line of the plugin's log may
  be dropped, and nothing waits for it.
- The plugin is a plain DLL for .NET Framework 4.8, never a `.plgx`.

### The API

- `openapi.yaml` is the routing table. A route without a handler, a handler without a route, or a
  schema keyword that `BodyCheck` does not implement stops the plugin loading.
- Newtonsoft.Json owns the JSON grammar and all escaping. The plugin owns the policy: one flat
  object, and a map only where the schema declares it. No schema library.
- Every GET declares its HEAD with the same handler and verb.
- An `ETag` is a keyed digest of exactly what the caller may read, and `If-Match` is optional.
- Reads are streamed at any size, and an attachment is never refused for the way KeePass keeps it.
  No write is refused for the size of the entry, because the refusal would show the length of values
  the caller may not read.
- An update that changes nothing is skipped only for a client that may read every value it names.
  For any other client it is written, since a skip would confirm a guess.
- A text KeePass would evaluate is refused in every field a client writes. The rule is a fixed
  search: no parsing, no exception and no switch for a client.
- A client's write that decides the window for auto-type switches auto-type off for that entry.
- A refused node and an absent node get the same 404.

### The rules

- A rule belongs to a node and a profile. The nearest rule wins, for each profile, and an empty rule
  grants nothing. No subject is exempt from the rules.
- `protected` and `attachments` are switches that extend the verbs of the same rule, not verbs.
- A change is allowed by one profile alone, never by the union of several.
- A lost or unreadable version of a rule refuses, and a version that lets a profile through always
  records what had arrived.
- `STORE.md` §617 is the contract, §629 the write at OK, §657 the editor and §644 the list of what
  is not measured yet.

### The client

- PyKeePassGate covers every route, and the command line does nothing the library cannot.
- Its protocol code is pinned to vectors the plugin made, never the reverse.
- It is no `pykeepass` backend and has no `save`. A withheld value raises `Withheld`.

## Working here

`CONVENTIONS.md` has the rules in full. These are missed most often:

- **One topic for each pull request**, on a branch from `master`, merged with a merge commit. Every
  commit passes the gate on its own.
- **Commit messages** are in the imperative and give the reason. No link to a session and no footer
  of a tool, in a commit or in a pull request; the lint refuses both in a commit.
- **The text of a pull request has no wrapped lines**, since GitHub shows every line break there.
- **American English, plain sentences.** No second person, no dash as punctuation, and no statement
  that opens with `what`, `which`, `where`, `who`, `why` or `how`.
- **Titles, headings and commit subjects name the actual change.** No `Make`, `Tell`, `Say` or `Ask`,
  and no verb followed by a question word.
- **Documents change with the code**, in the same commit. A reversed decision keeps its argument in
  `DECISIONS.md`, with the new evidence.
- **Dead code is removed**, not switched off or kept for later.
- **A CodeQL finding is fixed or suppressed** by a comment of its own directly above the line, `//
  codeql[cs/rule-id] why` in C# and `# codeql[py/rule-id] why` in Python. No other form is accepted.
- **Paths are joined with `Paths.Join`**, never `Path.Combine`. Calls into Windows go through
  `Ui/NativeMethods` in the plugin and `Shared/TestNativeMethods` in the tests.
- **`ruff format` is not run**: most files were never formatted with it. `ruff check` is the gate.
- **The version is written once**, in `Directory.Build.props`.
- **A new `AGENTS.md` gets a `CLAUDE.md` beside it** that only imports it, and the lint refuses an
  `AGENTS.md` without it. An entry is a line or two with a pointer, and the reason goes into the
  document of its subject. This file stays under 200 lines, because every session loads all of it.
