#!/bin/sh
# One emulator session for the k2a-store measurement, run as root from Windows: KVM opened to the
# user, then as that user the emulator started headless on kpg30 without wiping, booted, the
# program's version checked (installed from the pinned APK when missing), each batch file named
# run by batch-m.sh, and everything stopped again. One session per invocation, so that the WSL
# instance stays up for as long as the emulator runs.
#   sh session.sh <batch file or -> [<batch file> ...]
D=<home>/k2a-store
S=$D/scripts
echo "### $(date -u +%Y-%m-%dT%H:%M:%SZ) session $*"
sh "$S/root-setup.sh" probe
su probe -s /bin/sh -c "
. '$S/env.sh'
nohup sh '$S/emu-start.sh' kpg30 5554 > '$D/out/emu-start.txt' 2>&1 &
sh '$S/wait-boot.sh' 600 || { sh '$S/teardown.sh'; exit 1; }
v=\$(adb shell dumpsys package keepass2android.keepass2android | grep -m1 versionName | tr -d ' \r')
echo \"installed: \$v\"
if [ \"\$v\" != versionName=1.15-r6 ]; then sh '$S/install.sh' k2a-1.15-r6; fi
adb shell dumpsys package keepass2android.keepass2android | grep -E 'versionName|versionCode' | head -2
apk=\$(adb shell pm path keepass2android.keepass2android | head -1 | sed 's/^package://' | tr -d '\r')
echo \"installed apk \$apk sha256 \$(adb shell sha256sum \$apk | cut -d' ' -f1), pinned \$(pin k2a-1.15-r6 1)\"
for b in $*; do
  [ \"\$b\" = - ] && continue
  echo \"### \$(date -u +%Y-%m-%dT%H:%M:%SZ) batch \$b\"
  case \"\$(basename \$b)\" in dav*) sh '$S/batch-dav.sh' \"\$b\"; sh '$S/dav.sh' stop ;; *) sh '$S/batch-m.sh' \"\$b\" ;; esac
  cat \"$D/out/batch-\$(basename \$b .txt).txt\"
done
sh '$S/teardown.sh'
"
echo "### $(date -u +%Y-%m-%dT%H:%M:%SZ) session done"
