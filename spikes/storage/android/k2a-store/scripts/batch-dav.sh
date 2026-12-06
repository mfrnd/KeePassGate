#!/bin/sh
# Several run-dav.sh runs one after another, a line of a batch file each:
#   <flow> <opened base> <arriving base or -> <tag> [VAR=value ...]
#   sh batch-dav.sh <batch file>
. "$(dirname "$0")/env.sh"
F=$D/files
B=$1; S="$D/out/batch-$(basename "$B" .txt).txt"
mkdir -p "$F/logs"
grep -v '^#' "$B" | while read -r line; do
  [ -n "$line" ] || continue
  # shellcheck disable=SC2086
  sh "$P/run-dav.sh" $line </dev/null >> "$S" 2>&1
  cp "$S" "$F/logs/"
done
echo "### batch $(basename "$B") done $(ts)" >> "$S"
cp "$S" "$F/logs/"
