#!/bin/sh
# Fetch the UI driver into the tools directory, as the user, nothing installed system-wide: each
# file held to its line in tools.sha256 and to the value its publisher lists beside it.
#   sh fetch-tools.sh maestro    Maestro 2.12.1, into $T/maestro-2.12.1
#   sh fetch-tools.sh appium     Node.js 24.22.3, then Appium 4.0.0 and its UiAutomator2 driver
#                                9.2.0 through npm, into $T/node-24.22.3 and $T/appium
. "$(dirname "$0")/env.sh"
set -e
PINS=$F/tools.sha256
pinned() { awk -v n="$1" '!/^#/ && NF >= 4 && $2 == n { print $1 }' "$PINS"; }
url() { awk -v n="$1" '!/^#/ && NF >= 4 && $2 == n { print $4 }' "$PINS"; }
fetch() {
  out="$T/dl/$1"; mkdir -p "$(dirname "$out")"
  [ -f "$out" ] || curl -fsSL -o "$out" "$(url "$1")"
  got=$(sha256sum "$out" | cut -d' ' -f1)
  [ "$got" = "$(pinned "$1")" ] || { echo "$1 has SHA-256 $got, pinned $(pinned "$1")"; exit 1; }
  echo "$1 sha256 $got: the pinned value"
}
case "$1" in
  maestro)
    fetch maestro-2.12.1/maestro.zip
    pub=$(curl -fsSL https://github.com/mobile-dev-inc/maestro/releases/download/cli-2.12.1/checksums_sha256.txt | awk '$2 == "maestro.zip" { print $1 }')
    [ "$pub" = "$(pinned maestro-2.12.1/maestro.zip)" ] || { echo "published checksum $pub is not the pinned one"; exit 1; }
    echo "maestro.zip: the published checksum too"
    rm -rf "$T/maestro-2.12.1"; mkdir -p "$T/maestro-2.12.1"
    unzip -q "$T/dl/maestro-2.12.1/maestro.zip" -d "$T/maestro-2.12.1"
    "$T/maestro-2.12.1/maestro/bin/maestro" --version
    ;;
  appium)
    fetch node-24.22.3/node-v24.22.3-linux-x64.tar.xz
    pub=$(curl -fsSL https://nodejs.org/dist/v24.22.3/SHASUMS256.txt | awk '$2 == "node-v24.22.3-linux-x64.tar.xz" { print $1 }')
    [ "$pub" = "$(pinned node-24.22.3/node-v24.22.3-linux-x64.tar.xz)" ] || { echo "published checksum $pub is not the pinned one"; exit 1; }
    echo "node: the published checksum too"
    rm -rf "$T/node-24.22.3"; mkdir -p "$T/node-24.22.3"
    tar -xJf "$T/dl/node-24.22.3/node-v24.22.3-linux-x64.tar.xz" -C "$T/node-24.22.3" --strip-components=1
    PATH=$T/node-24.22.3/bin:$PATH; export PATH
    node --version
    mkdir -p "$T/appium"
    APPIUM_HOME=$T/appium; export APPIUM_HOME
    cd "$T/appium"
    # Appium keeps the driver's install path in a manifest of its own, which a tools directory moved
    # elsewhere leaves naming the place it was moved from: taken away, Appium writes it again from
    # what npm installed, at the listing below (RUN.md 5.1).
    rm -f node_modules/.cache/appium/extensions.yaml
    [ -f package.json ] || echo '{"name":"kpg-appium-home","private":true}' > package.json
    npm install --no-audit --no-fund --save-exact appium@4.0.0 appium-uiautomator2-driver@9.2.0
    for p in appium appium-uiautomator2-driver; do
      v=$(node -e "const l=require('./package-lock.json');const q=l.packages['node_modules/$p'];console.log(q.version+' '+q.integrity)")
      want=$(pinned "npm/$p@${v%% *}")
      [ "${v#* }" = "$want" ] || { echo "$p ${v%% *}: integrity ${v#* }, pinned $want"; exit 1; }
      echo "$p ${v%% *}: the pinned integrity"
    done
    npx appium --version
    npx appium driver list --installed 2>&1 | tail -3
    ;;
  emulator)
    # Another emulator release beside the SDK's own, for measuring the snapshot's load only: Google
    # publishes a SHA-1 for each archive in its SDK repository, which the line in tools.sha256 holds
    # beside the SHA-256 of the file that arrived.
    fetch emulator-37.3.10/emulator-linux_x64-16970787.zip
    sha1=$(sha1sum "$T/dl/emulator-37.3.10/emulator-linux_x64-16970787.zip" | cut -d' ' -f1)
    pub=$(curl -fsSL https://dl.google.com/android/repository/repository2-3.xml | python3 -c '
import sys, xml.etree.ElementTree as ET
for c in ET.parse(sys.stdin).getroot().iter("complete"):
    if c.findtext("url") == "emulator-linux_x64-16970787.zip":
        print(c.findtext("checksum"))')
    [ "$sha1" = "$pub" ] || { echo "SHA-1 $sha1 is not the published $pub"; exit 1; }
    echo "emulator 37.3.10: the published SHA-1 too"
    rm -rf "$T/emulator-37.3.10"; mkdir -p "$T/emulator-37.3.10"
    unzip -q "$T/dl/emulator-37.3.10/emulator-linux_x64-16970787.zip" -d "$T/emulator-37.3.10"
    "$T/emulator-37.3.10/emulator/emulator" -version | head -1
    ;;
  *) echo "fetch-tools.sh maestro|appium|emulator"; exit 2 ;;
esac
