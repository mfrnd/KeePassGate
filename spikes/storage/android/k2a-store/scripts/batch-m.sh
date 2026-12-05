#!/bin/sh
# Several run-m.sh runs one after another, each a line of a batch file:
#   <prog> <flow> <package> <opened base> <arriving base or -> <tag> [VAR=value ...]
# Lines starting with # are skipped. A summary line per run goes to out/batch-<name>.txt and to
# the measurement's logs directory on the Windows side.
#   sh batch-m.sh <batch file>
. "$(dirname "$0")/env.sh"
F=$D/files
B=$1; S="$D/out/batch-$(basename "$B" .txt).txt"
mkdir -p "$F/logs"
grep -v '^#' "$B" | while read -r line; do
  [ -n "$line" ] || continue
  # shellcheck disable=SC2086
  sh "$P/run-m.sh" $line </dev/null >> "$S" 2>&1
  cp "$S" "$F/logs/"
done
echo "### batch $(basename "$B") done $(ts)" >> "$S"
cp "$S" "$F/logs/"
