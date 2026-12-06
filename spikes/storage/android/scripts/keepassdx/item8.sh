#!/bin/sh
# Windows side, Git Bash: item 8, the gaps of the first measurement. Files Keepass2Android 1.15-r6
# and KeePassDX 4.5.8 saved on 2026-11-15 (measured-android.md, steps 1, 4, 5 and 6), copied from
# that measurement's working directory with the bases they were given, each synchronized back into
# KeePass (KeePassLib 2.62) in both directions with the base KeePass would hold, by sync.sh.
#   sh item8.sh <runs dir, as work/runs> [<base dir, as work/base>]
# The runs directory holds <program>/<run>/<program>-<run>.kdbx, as recorded/runs/ does, and the
# base directory the first measurement's bases, which run.ps1 makes in work/base/. Results go to
# <W>/item8/ and <W>/sync/item8-*/, where W is $KPDX_WORK or work/keepassdx/ of this family.
M=$(cd "$(dirname "$0")/../.." && pwd)
S=$1; SB=${2:-$M/work/base}
X="$M/probe/keepassdx/bin/Release/net48/StoreProbe.exe"
W=${KPDX_WORK:-$M/work/keepassdx}
I="$W/item8"; mkdir -p "$I/base" "$I/files"
for b in S-argon S-aes S-aes-nocd S-aes-plain; do cp "$SB/$b.kdbx" "$I/base/"; done
cp "$S/k2a/rename-g/k2a-rename-g.kdbx" "$S/k2a/delete/k2a-delete.kdbx" "$S/k2a/move/k2a-move.kdbx" \
   "$S/k2a/save-aes/k2a-save-aes.kdbx" "$S/k2a/save-aes-nocd/k2a-save-aes-nocd.kdbx" "$S/k2a/save-aes-plain/k2a-save-aes-plain.kdbx" \
   "$S/kpdx/move/kpdx-move.kdbx" "$S/kpdx/save-aes/kpdx-save-aes.kdbx" "$S/kpdx/save-aes-nocd/kpdx-save-aes-nocd.kdbx" \
   "$S/kpdx/save-aes-plain/kpdx-save-aes-plain.kdbx" "$I/files/"
sha256sum "$I"/base/*.kdbx "$I"/files/*.kdbx > "$I/inputs.sha256"
"$X" dumpdir "$(cygpath -w "$I")" >/dev/null 2>&1
for f in k2a-rename-g:S-argon k2a-delete:S-argon k2a-move:S-argon k2a-save-aes:S-aes k2a-save-aes-nocd:S-aes-nocd k2a-save-aes-plain:S-aes-plain \
         kpdx-move:S-argon kpdx-save-aes:S-aes kpdx-save-aes-nocd:S-aes-nocd kpdx-save-aes-plain:S-aes-plain; do
  n=${f%%:*}; b=${f##*:}
  sh "$M/scripts/keepassdx/sync.sh" "item8-$n" "$I/files/$n.kdbx" "$I/base/$b.kdbx" "$I/base/$b.kdbx.dump.txt"
done
