#!/bin/sh
# cspell:ignore mfStale DXMFPD DXSAVE DXAES DXEDIT kpPD
# The console steps that follow the cases of a fresh record, each through its family's own scripts
# unchanged, in Git Bash on the Windows side (RUN.md 18.10):
#
# - the first measurement's step 8, `sync-all.sh` over the fresh `runs\`: the labels whose phone
#   file the fresh runs hold, the others named as not made. It writes into the branch's
#   `work\sync\`, which must not be there; the labels are moved into the fresh record's `sync\`.
# - the KeePassDX measurement's way back (keepassdx 8.1 and 8.2, 6.5), into `keepassdx\sync\`:
#   `item7.sh` over every fresh run but the stale merge `mfStale-r<n>`, for which the record made
#   no way back; `sync.sh` for Keepass2Android's five runs on the DX bases and for the two stale
#   labels, each with the phone file, KeePass's copy and the base the record's `inputs.txt` names.
#   The scripts read the bases' files from their work directory, which a fresh record does not
#   hold: <work> is made with the probe's bases (`work\keepassdx\base\`), the DX bases the run made
#   and the runs' files, and only the labels' text files are put into the fresh record.
# - the KeePassDX measurement's `final-verdicts.sh`, its part about the two overwrite runs it read
#   back (`ow-lock-diff-plus60-r1`, `ow-noauto-save-plus60-r2`), into `keepassdx\logs\`.
# - the KeePassDX measurement's item 8 (its paper's section 9), `item8.sh` over the first
#   measurement's files the fresh `runs\` holds, those it lacks named as not made (RUN.md 18.13):
#   its labels' text files into `keepassdx\sync\item8-*`, its inputs' dumps and their list into
#   `keepassdx\item8\`, the list's paths written `<work>/work` as the record writes them.
# - the synchronize and background measurements' `expect.sh` (RUN.md 18.12): KeePass 2.62's own
#   Synchronize of the phone's copy before the synchronize and the run's own SNEW, both ways, for
#   every fresh run that holds both, into the run's `keepass-sync\`, after `layout.py --dump`; the
#   background measurement's printed lines into `logs\expect-<run>.txt`, where its record has them.
#
#   sh console.sh <fresh record> <work>
A=$(cd "$(dirname "$0")/.." && pwd)
F=$1; W=$2
t() { date +%s.%N; }
el() { awk -v a="$1" -v b="$(t)" 'BEGIN { printf "%.1f s", b - a }'; }
labels() {   # <from> <to>: each label's text files
  rm -rf "$2"; mkdir -p "$2"
  for d in "$1"/*; do
    mkdir -p "$2/$(basename "$d")"
    cp "$d"/*.txt "$2/$(basename "$d")/"
  done
  echo "labels: $(ls "$2" | wc -l)"
}
if [ -d "$F/runs" ]; then
  [ -d "$A/work/sync" ] && { echo "work/sync is there: step 8 not run"; exit 1; }
  t0=$(t)
  sh "$A/scripts/sync-all.sh" "$F/runs" "$A/work/base" < /dev/null | grep '^== '
  echo "sync-all.sh: $(el "$t0")"
  labels "$A/work/sync" "$F/sync"
  rm -rf "$A/work/sync"
fi
K=$F/keepassdx; X=$A/scripts/keepassdx
if [ -d "$K" ]; then
  rm -rf "$W"; mkdir -p "$W/base" "$W/expect/PD"
  cp "$A"/work/keepassdx/base/*.kdbx "$A"/work/keepassdx/base/*.dump.txt "$W/base/"
  cp "$K"/base/DX*.kdbx "$K"/base/DX*.dump.txt "$W/base/" 2>/dev/null
  cp "$A/work/keepassdx/expect/PD/kp-PHONE-open-DESK-arriving.kdbx" "$W/expect/PD/"
  for x in B runs; do [ -d "$K/$x" ] && cp -r "$K/$x" "$W/"; done
  export KPDX_WORK="$W"
  t0=$(t)
  dirs=""
  for d in "$W"/B/kpdx/* "$W"/runs/kpdx/*; do
    case "$(basename "$d")" in mfStale-r*) continue ;; esac
    [ -d "$d" ] && dirs="$dirs $d"
  done
  [ -n "$dirs" ] && sh "$X/item7.sh" $dirs < /dev/null | grep -c '== ' | sed 's/^/item7.sh: summary lines /'
  echo "item7.sh: $(el "$t0")"
  t0=$(t)
  for p in "DXMFPD DESK DXMFPD" "DXSAVE B41 DXSAVE" "DXAES B41aes DXAES" "DXEDIT B41 DXEDIT" \
           "merge-DXEDIT-DESK DESK DXEDIT"; do
    set -- $p
    f="$W/runs/k2a/k2a-$1/k2a-k2a-$1.kdbx"
    [ -f "$f" ] || { echo "back-k2a-$1: no $(basename "$f"), not made"; continue; }
    sh "$X/sync.sh" "back-k2a-$1" "$f" "$W/base/$2.kdbx" "$W/base/$3.kdbx.dump.txt" < /dev/null > /dev/null
  done
  if [ -f "$W/B/kpdx/mfPD-r1/kpdx-mfPD.kdbx" ]; then
    sh "$X/sync.sh" stale-mfPD "$W/B/kpdx/mfPD-r1/kpdx-mfPD.kdbx" "$W/base/B41.kdbx" "$W/base/PHONE.kdbx.dump.txt" \
      < /dev/null > /dev/null
    sh "$X/sync.sh" stale-kpPD "$W/expect/PD/kp-PHONE-open-DESK-arriving.kdbx" "$W/base/B41.kdbx" \
      "$W/base/PHONE.kdbx.dump.txt" < /dev/null > /dev/null
  else
    echo "stale-mfPD, stale-kpPD: no mfPD-r1 file, not made"
  fi
  echo "sync.sh: $(el "$t0")"
  labels "$W/sync" "$K/sync"
  # final-verdicts.sh's overwrite part, for the two overwrite runs it read back (the KeePassDX
  # measurement's check reads its verdict and devstat lines and its count of dialogs): written as it
  # wrote them, from the fresh step log and the probe's owverdict of the fresh file.
  fv=$K/logs/final-verdicts.txt
  : > "$fv.new"
  for r in ow-lock-diff-plus60-r1 ow-noauto-save-plus60-r2; do
    f="$W/runs/kpdx/$r/kpdx-$r.kdbx"; l="$K/logs/runs/kpdx/$r.log"
    [ -f "$f" ] && [ -f "$l" ] || continue
    { echo "### $r dialogs $(grep -c 'dialog message' "$l")"
      grep -o 'devstat [a-z-]*: [0-9]* bytes, mtime [^s]*sha256 [0-9a-f]\{16\}' "$l"
      "$A/probe/keepassdx/bin/Release/net48/StoreProbe.exe" owverdict "$(cygpath -w "$f")" 2>/dev/null | tr -d '\r'
    } >> "$fv.new"
  done
  if [ -s "$fv.new" ]; then mv "$fv.new" "$fv"; echo "final-verdicts.txt: $(grep -c '^### ' "$fv") runs"
  else rm -f "$fv.new"; fi
fi
if [ -d "$F/runs" ]; then
  W8=$(mktemp -d)
  t0=$(t)
  KPDX_WORK="$W8" sh "$X/item8.sh" "$F/runs" "$A/work/base" < /dev/null | grep '^== '
  echo "item8.sh: $(ls "$W8/sync" 2>/dev/null | wc -l) labels, $(el "$t0")"
  mkdir -p "$F/keepassdx/item8/base" "$F/keepassdx/item8/files" "$F/keepassdx/sync"
  cp "$W8"/item8/base/*.dump.txt "$F/keepassdx/item8/base/"
  cp "$W8"/item8/files/*.dump.txt "$F/keepassdx/item8/files/" 2>/dev/null
  sed "s#\*$W8/#*<work>/work/#" "$W8/item8/inputs.sha256" > "$F/keepassdx/item8/inputs.sha256"
  for d in "$W8"/sync/item8-*; do
    [ -d "$d" ] || continue
    rm -rf "$F/keepassdx/sync/${d##*/}"; mkdir -p "$F/keepassdx/sync/${d##*/}"
    cp "$d"/*.txt "$F/keepassdx/sync/${d##*/}/"
  done
  rm -rf "$W8"
fi
for p in k2a-synchronize:scripts k2a-background:scripts/k2a-background; do
  part=$F/${p%%:*}; s=$A/${p#*:}
  [ -d "$part/runs" ] || continue
  for d in "$part"/runs/*; do
    [ -f "$d/phone-before-sync.kdbx" ] && [ -f "$d/SNEW.kdbx" ] || continue
    out=$(bash "$s/expect.sh" "$d" < /dev/null)
    [ "${p%%:*}" = k2a-background ] && echo "$out" > "$part/logs/expect-$(basename "$d").txt"
    echo "expect.sh ${p%%:*} $(basename "$d"): $(echo "$out" | grep -c ': ') lines"
  done
done
