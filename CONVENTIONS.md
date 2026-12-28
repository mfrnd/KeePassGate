# Conventions

The rules that hold on every branch of this repository, whatever a branch is being used for. They
are here rather than in any one branch's own guidance because a branch that holds a proof and a
branch that holds the product are still the same project, read by the same people and published
together.

**Nothing here depends on a language, a build system or a tool.** Those rules live with the thing
they configure.

## Visibility

**Written as public from the start.** Write every file as if it were already read by anybody,
because it will be: the repository is written to be published, and a history is published whole,
so a file pushed while the repository was private is still in it on the day it is not. That
mainly means: nothing about the author's actual database. No credentials, no host names, no
entry titles, no group layout, no subject identities, no examples lifted from a real `.kdbx`.
Examples and tests use invented names, obviously invented.

**A `.kdbx` is never committed**, on any branch, for any reason. Anything that needs a database
builds its own, throwaway, somewhere temporary.

## Branches

**One topic per pull request**, on a branch of its own from `master`, such as `fix/<topic>` for a
fix, and merged into `master` by that pull request. A set of changes gathered by kind, such as the
fixes from one review, is split by subject before it is pushed.

**Every commit on a branch has to stand on its own**, not merely the state the branch ends in. A fix
that lands later than the thing it fixes leaves the commits in between failing, and a reader who
checks one out gets that failure rather than the work.

**A spike gets its own branch from `master`, named `spikes/<topic>`**, and, unlike every other
branch, is never merged. A proof that lands on a branch carrying the product has to be deleted
again later, and the deletion then sits in the history of everything downstream. The branch that
carries the product keeps what a proof established, not the code that established it.

## Prose

- **No dashes as punctuation, anywhere.** Not em-dashes, not en-dashes, and not the ASCII
  substitutes `--` and ` - `. This covers prose, code comments, commit messages, documents and any
  string a user reads. When a dash feels wanted, rewrite the sentence. Hyphenated compounds
  (`fail-closed`, `top-down`) and command-line flags (`--noresult`) are unaffected. ASCII
  punctuation only otherwise.
- **American English**: authorize, behavior, recognize, analyze, license as both noun and verb.
  Names belonging to somebody else keep their own spelling: a property, a quoted button, a
  third-party option.
- **Backtick code references** in prose and commit messages alike: file paths, identifiers and
  literals, but not product names.
- **No second person, anywhere.** Not `you`, not `your`, not `yourself`. This covers prose, code
  comments, commit messages, documents and any string an operator reads. Name whoever is meant, or
  nobody: an imperative reaches the reader without pointing at them, and most sentences read better
  once the pronoun goes. A quotation keeps its own words, because a reported sentence, an example
  error message and an instinct being argued with are not the document addressing anybody.
- **No `say` for a thing without a voice.** A rule grants, a name identifies, a section settles, and
  none of them says anything. The verb that names the effect is shorter and more exact.
- **No statement opens with `what`, `which`, `where`, `who`, `why` or `how`**, a title or a heading
  included. Such an opening holds back the subject, so the sentence starts with the subject instead:
  "Entries deleted without a record cannot be shown", not "What was deleted without a record cannot
  be shown". A question may open that way. `When` is fine as the conjunction of a full sentence.
- **A title names the actual change or subject.** This holds for the title of a pull request, the
  subject of a commit, a heading and the first line of a comment. Verbs such as `Make`, `Tell`, `Say`
  and `Ask` hide what happens: "Import `AGENTS.md` from `CLAUDE.md`", not "Make `AGENTS.md` the
  instructions". An exact verb such as `Fix`, `Add`, `Remove` or `Rename` is fine. No verb is followed
  by a question word: "Measure the calls that block a save", not "Measure which calls block a save".
- **The noun, not `one`.** "Keep another authority", not "keep another one": a reader at the moment
  of a decision should not have to look for the noun. `One` as a number is fine.
- **A count fits every number there can be.** A text about copies of a database holds for three
  copies as well as for two, unless the code allows no more than two.
- **A set of cases is listed in one place.** Every other place points to the list and gives no
  count, because the next case would make each such count wrong.
- **The names of functions follow these rules too.** The name of a test gives the condition and the
  outcome the test proves: `The_time_left_is_never_negative`, not `What_is_left_is_never_negative`.
  A rename takes every reference with it, in comments and in documents.

The rules from `say` on hold for every text that is new or changed. Older text is reworded in pull
requests that change the wording and nothing else. `ANALYSIS.md` and the released sections of
`CHANGELOG.md` keep their words.

## References

**A reference to a decision names the section that settles it.** These documents settle things:
`DESIGN.md`, `CA.md`, `PAIRING.md`, `API.md` and `STORE.md`. Every section of each carries a
number, and everything else points at the number rather than at a title: code comments, the
operator's pages, `AGENTS.md` and commit messages alike. The form is a section sign and three
digits. One grep then finds the paragraph that decides something and every place leaning on it,
in one answer, which is what a reference by title never gives. **The routing document settles
things as well**, `src/KeePassGate/Spec/openapi.yaml`, which settles what each route answers, and
it carries a number only where something cites it.

**The numbers are flat and permanent.** Each document allocates from its own hundred, `DESIGN.md`
from 100, `CA.md` from 200, `PAIRING.md` from 300, `API.md` from 400, `openapi.yaml` from 500 and
`STORE.md` from 600, so a number tells which document it is in before anything is looked up. A new
section takes the next number above the highest that document has used, wherever in the document
it is inserted.
**A number is never renumbered and never reused.** Renumbering silently rewrites every reference
that was correct the day before, and reusing a number that a deleted section held sends an old
reference somewhere plausible and wrong, which is worse than sending it nowhere.

**A number is defined by sitting at the end of a heading and nowhere else**, so that what it names
is always a section and never a sentence about one. `openapi.yaml` has no headings, so there it sits
at the end of a comment line between keys, beside the operation, schema, parameter or response it
names. A `#` inside a description is part of the text a client reads, so a number is never written
there, and neither is a reference.

**Nothing else is anchored.** `CONVENTIONS.md`, `AGENTS.md`, `DECISIONS.md`, `TESTING.md`,
`FINDINGS.md` and the pages a reader goes through start to finish are read rather than cited, and
numbering them would put a handle on every paragraph in the repository for the sake of the few that
are ever pointed at. A document that is historical and frozen is not anchored either.

## Versions

**One version, for the plugin, PyKeePassGate and the routing document, moved together.** A client
and a gate meet in somebody's install, and one number is what lets anybody tell which halves belong
together, where three would each need an answer to which of the other two they work with. It is
written in one place and everything else takes it from there, the routing document included,
which the build writes it into, so there is no second place for a version to be moved in and not
the first.

**The number a change moves is a rule of the API's contract, and [`API.md`](API.md) §411 holds
it**, together with which client works with which gate. It is a design rule rather than a
convention a release checks, so it is not repeated here. The contract does not cover the
operator, and a change the operator has to act on is a minor version as well: a patch is a fix
that nobody has to do anything about.

**A minor version releases both halves, and a patch releases only the half it fixes.** An `x.y.0`
publishes the plugin, with the routing document inside it, and PyKeePassGate together. A patch moves
the one number, since it is written once, and publishes only the half whose files it changed, which
are what the half is built from and what its package holds: the plugin for anything under
`src/KeePassGate`, `global.json`, `keepass.version`, `THIRD-PARTY-NOTICES.md`, `LICENSE` and the
settings in `Directory.Build.props` other than `Version`, the client for anything under
`src/pykeepassgate`, `pyproject.toml` and `LICENSE`. An `AGENTS.md` or `CLAUDE.md` in either folder
is in no package and does not count. A patch that changed neither has nothing to release, and that
includes a change to `build.ps1` alone, which a minor version carries. So a patch number may exist
on one side only, and the client at `0.1.2` beside the plugin at `0.1.1` is a pair, because patches
are not compared. A full split, with a protocol version the gate serves apart from the release,
waits for a second client: until then the release's version is the protocol's. A 0.x release may
break an earlier 0.x release, and from 1.0.0 on a change that breaks an existing client moves the
major whatever else it brings, as §411 has it. [`RELEASING.md`](RELEASING.md) is how a version is
published.

**From the first release on, every change goes into [`CHANGELOG.md`](CHANGELOG.md)**, under the
version it will ship in and in the same commit as the change, as the design documents do. Until
then everything is the first version, and the changelog records as much. **A dependency's update
is the one exception**: Dependabot makes it and cannot write the changelog, so the pull request
that makes the version names every shipped dependency that moved, as
[`RELEASING.md`](RELEASING.md#a-release) has it.

## Terminology

**One thing has one name, everywhere.** Prose, identifiers, commit messages and the pages written
for whoever runs the result all use the same word for the same thing, because a reader who meets
two names for one thing spends the paragraph deciding whether they are the same thing. The design
documents settle a name that is genuinely contested and hold the list; nothing else introduces a
synonym for something already named there.

A name belonging to somebody else keeps their spelling: a property on a library type, a quoted
button, a third-party option.

## Controls

- **Every control this plugin builds carries a `Name`**, on every window and every tab, whether or
  not anything automates it today. WinForms reports that name to UI automation as the
  `AutomationId`, so a control without a name cannot be pointed at from outside the process at
  all, and the next person who needs to point at it has to change the product before they can write
  the test. A name costs a line and removes the question. They begin `Kpg`, so a control of ours is
  recognizable in a tree that also holds KeePass's own and any other plugin's.
- **`AccessibleName` is not a test hook, and using it as one does harm.** It replaces what a
  control reports as its name, so a button carrying it announces that instead of its caption, to a
  screen reader as much as to a test. The desktop tests point at a control by its
  `AutomationId`, which comes from `Name`, so a hook was never what it was for. Set it only where a
  control has no text that already names it, a box or a grid or a spin control, and then set it to a
  phrase somebody would want read aloud rather than to the control's name.
- **A tab page looked like the exception and is not.** Its accessible name was set to its own
  caption, and taking that off broke a unit test that asserted the property, which reads like the
  desktop tier needing it and is not the same claim at all. Measured by removing it and running the
  desktop tier, which was forty-seven tests on the day: all of them passed, because a tab already
  reports its caption as its name. The count is what that run had, not a standing number.
- **A dialog or a tab shows what changes and what has to be acted on.** A fact that reads the same
  on every visit goes into a tooltip and into `docs/`. A press that went through puts no message on
  the screen, since its effect shows there, and a press that was refused gets the reason.

## Files

- **Dead code is removed**, not switched off and not kept for later, also where that means rewriting
  its callers. A reader takes everything in the tree for intended.
- **The files describe the present state.** A tool or a setting that was dropped leaves no trace in
  them, and the commit message has the history. A decision that was reversed is the exception, a
  decision about a tool included: the document that records it, `DECISIONS.md` among them, keeps the
  argument.
- **The steps for moving from a particular version to the next are in `CHANGELOG.md` alone.**
- **A file is added to a commit by its name**, never with `git add -A`, which takes whatever lies in
  the working tree.

## Commits

- **One logical unit each**, imperative mood, subject starting with a capital letter, no
  `component:` prefix. Split file hunks and introduce intermediate deltas where a commit would
  otherwise claim something that is not true yet.
- **Each commit stands alone and gives its reason**, not merely the change. The history is read as
  if it were a pull request, by somebody who was not here.
- **A forward reference belongs in a design document and nowhere else.** Describing what is to be
  built is what a design document is for, so `DESIGN.md`, `CA.md`, `PAIRING.md` and `STORE.md` may
  name what does not exist yet. Anywhere else, a comment, a page or a commit message describes
  what is, and a pull request brings whatever its own lines refer to.
- **A professional tone.** Plain technical language: no anthropomorphism, no rhetorical openers, no
  cuteness. A gate does not answer "civilly", and a test does not "assume". The subject states what the
  commit does and the body gives the reason, both in the register a reviewer would use.
- **No link to a session and no footer of a tool**, in a commit message or in the text of a pull
  request: no `Claude-Session:` trailer, no `claude.ai` link and no "Generated with" line, also
  where the tool that writes the text asks for them. Only one person can open such a link, and this
  history is written for anybody to read. `Co-Authored-By` stays, because it tells a reader who
  wrote the change.

## Pull requests

- **The template is filled in**, section by section, also where the text is sent from a command
  line, which applies no template.
- **The title is short and names the change plainly**, in standard engineering terms.
- **The text starts with the problem and its effect**, for a reader who has to decide on the merge
  and has not read the design documents. A term of the project is explained at its first use, and
  section numbers and class names wait for the parts written for reviewers.
- **The text has no wrapped lines.** GitHub shows every line break in the text of a pull request, an
  issue or a comment, so each paragraph and each bullet is a single line. The files of the repository
  and commit messages stay wrapped.
- **Title and text match the content at the merge.** A pull request that gained a commit or changed
  its scope has both corrected before it is merged.
