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
  cp -r "$K/B" "$K/runs" "$W/"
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
fi
