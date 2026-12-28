# The tests

`TESTING.md` has the tiers and how to run them, and `FINDINGS.md` section 28 the measurements.

- **No test touches the author's own database or the author's own KeePass.** The end to end tier
  makes a KeePass and a database of its own under `%ProgramData%\KeePassGateLive`.
- **`-pw:` puts a password in the process list**, so it is used for a throwaway database alone. Ad
  hoc work may use `pykeepass` through `uv run --no-project --with pykeepass`, with its scripts
  outside the repository.
- **A unit test never loads KeePass.** A test that needs a type of KeePass's belongs in
  `KeePassGate.Host.Tests`, and a test that needs a running KeePass in its `Live` folder, under the
  category `Live`.
- **A filter that matches nothing passes.** `dotnet test` exits 0 after running no test, so read the
  number of tests that ran.
- **`Button.PerformClick()` does nothing on a form that was never shown.** Test the decision behind
  the button, or show the form.
- **A key has to be posted through a real message loop.** A test that calls the handler passes
  whether the key arrives there or not.
- **A refused handshake is checked in the gate's log.** Under TLS 1.3 the client can see a reset in
  place of the alert.
- **A control is found by its `AutomationId`**, which is `Name`, never by its text.
- **UI automation cuts the help of a button after 127 characters.** Ask the accessible object for
  all of it.
- **`WM_SETTEXT` changes a `TextBox` and not a `Label`**, and reports success for both.
- **A caret of another process cannot be hidden.** Move the focus to a control without a caret.
- **UI automation leaves a thread that keeps the AppDomain from unloading.**
  `ClientSideProviderQueue` ends it, and `build.ps1` refuses a run with the warning.
- **A shell with backup and restore privileges passes every ACL**, an elevated Git Bash among them.
  A test of an ACL that fails there alone is no defect.
- **NUnit 4.6 needs C# 13**, or every `Assert.Throws` with a lambda is ambiguous.
- **`KeePassContractTests` pins the behavior of KeePass the plugin relies on**, and
  `ProtocolVectorsTests` the behavior of the plugin the client relies on.
