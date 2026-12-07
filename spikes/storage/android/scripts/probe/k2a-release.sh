#!/bin/sh
# Puts one release of Keepass2Android on kpg30, in place of whichever is there. As root inside WSL
# (KVM is opened first), the rest as the measuring user: the APK fetched if it is not there, held
# to its line of pins (the file's SHA-256, and by apksigner the SHA-256 of the one certificate
# that signed it), the emulator started, the program uninstalled and this APK installed, the
# device's version and the installed file's hash printed, the emulator stopped. The device keeps
# what was installed: the measurement's release is put back the same way.
#   sh k2a-release.sh <user> k2a-1.16-r2    pinned in ../tools.sha256, fetched into the tools' dl
#   sh k2a-release.sh <user> k2a-1.15-r6    pinned in ../k2a/android.sha256, in the family's dl
U=$1; N=$2
H=$(getent passwd "$U" | cut -d: -f6)
S=$(cd "$(dirname "$0")/.." && pwd)
PKG=keepass2android.keepass2android
sh "$S/k2a/root-setup.sh" "$U" > /dev/null 2>&1
if [ "$N" = k2a-1.15-r6 ]; then PINS=$S/k2a/android.sha256; DLD=$H/storage-measure/dl; else PINS=$S/tools.sha256; DLD=$H/kpg-emulator/tools/dl; fi
LINE=$(awk -v n="$N" '!/^#/ && NF >= 4 { split($2, p, "/"); if (p[1] == n) print }' "$PINS")
[ -n "$LINE" ] || { echo "$N has no line in ${PINS##*/}; nothing fetched or installed"; exit 1; }
set -- $LINE
WANT=$1; FILE=${2#*/}; SIGNER=$3; URL=$4
APK=$DLD/$N/$FILE
BT=$(ls -d "$H"/android-sdk/build-tools/* | sort -V | tail -1)
ENVS="export ANDROID_HOME=$H/android-sdk ANDROID_SDK_ROOT=$H/android-sdk ANDROID_AVD_HOME=$H/.android/avd ANDROID_SERIAL=emulator-5554; export PATH=$BT:$H/android-sdk/platform-tools:$H/android-sdk/emulator:\$PATH"
as() { su "$U" -s /bin/sh -c "$ENVS; $1"; }
[ -f "$APK" ] || as "mkdir -p '$DLD/$N' && curl -fsSL -o '$APK' '$URL'"
GOT=$(sha256sum "$APK" | cut -d' ' -f1)
[ "$GOT" = "$WANT" ] || { echo "$FILE has SHA-256 $GOT, pinned $WANT; nothing installed"; exit 1; }
CERTS=$(as "apksigner verify --print-certs '$APK'" 2>&1) || { echo "apksigner does not verify $FILE: $CERTS"; exit 1; }
SIGNED=$(echo "$CERTS" | sed -n 's/^.*certificate SHA-256 digest: //p' | sort -u)
[ "$SIGNED" = "$SIGNER" ] || { echo "$FILE is signed by $SIGNED, pinned $SIGNER; nothing installed"; exit 1; }
echo "$N: $FILE, $(wc -c < "$APK") bytes, sha256 $GOT, signed by $SIGNED: both as pinned"
as "( emulator -avd kpg30 -port 5554 -no-window -no-audio -no-boot-anim -no-snapshot-load -no-snapshot-save > /dev/null 2>&1 & ); sh $S/k2a/wait-boot.sh 600 | grep booted"
echo "before: $(as "adb shell dumpsys package $PKG" | grep -E 'versionName' | head -1 | tr -d ' \r')"
as "adb uninstall $PKG; adb install -r '$APK'" 2>&1 | tr '\n' ' '; echo
echo "after: $(as "adb shell dumpsys package $PKG" | grep -E 'versionName|versionCode' | head -2 | tr -d '\r' | tr -s ' \n' ' ')"
P=$(as "adb shell pm path $PKG" | head -1 | sed 's/package://' | tr -d '\r')
echo "installed file sha256 $(as "adb shell sha256sum $P" | cut -d' ' -f1)"
as "adb shell sync"; sleep 2
as "python3 $S/probe/console.py kill" > /dev/null
sleep 8
as "adb kill-server" > /dev/null 2>&1
pgrep -fa qemu-system > /dev/null && echo "EMULATOR LEFT RUNNING" || echo "no emulator left"
