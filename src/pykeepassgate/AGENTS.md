# PyKeePassGate

`DECISIONS.md` has the reasons under "The client", and `docs/pykeepassgate.md` the user's manual.

- **Every route has a method in the library and a command.** `test_reference.py` and
  `test_cli_routes.py` compare both with the routing document.
- **The vectors in `tests/pykeepassgate/test_protocol.py` come from the plugin**, and those in
  `tests/Shared/ReferenceVectors.json` from KeePass. Neither is ever made from the client.
- **A method that resembles `pykeepass` behaves like it or does not exist.** There is no `save`, a
  missing feature is a missing attribute, and a withheld value raises `Withheld`, never `None` or an
  empty text.
- **`refs.py` follows KeePass's order and refuses in doubt.** Python's `upper` maps the Turkish i
  without a dot and the long s to ASCII letters, and .NET Framework does not, so only ASCII is
  compared without case.
- **A chunked answer is read by the client's own strict reader**, never by `http.client`. An answer
  without its last chunk was cut short and is an error.
- **A date in a certificate can be in the year 9999.** Moving it to a zone ahead of UTC raises
  `OverflowError`.
- **The client works with the gates `API.md` §411 names** and refuses every other gate.
- **`uv.lock` is committed**, and it pins the build tools as well. `mypy` runs with `--strict`.
