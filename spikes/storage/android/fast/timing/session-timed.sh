#!/bin/sh
# One timed session of the old harness, as root: KVM, the emulator started as the family's
# session.sh starts it, booted, then add-r1, merge-AB-r1 and dav-AB-r1 run by the timed copies of
# run-m.sh and run-dav.sh, then everything stopped. PART lines carry /proc/uptime. <old> is a copy
# of the family's k2a-store directory as RUN.md 17.3 stages it (scripts\, batches\, files\bases\),
# with its <home>/k2a-store written as <old> and its WebDAV password set.
#   sh session-timed.sh <user> <old>
U=$1
D=$2
S=$D/scripts
T=$(cd "$(dirname "$0")" && pwd)
mt() { cut -d' ' -f1 /proc/uptime; }
echo "PART session-start $(mt) $(date -u +%H:%M:%S)"
sh "$S/root-setup.sh" "$U"
su "$U" -s /bin/sh -c "
. '$S/env.sh'
export KPG_OLD='$D'
mt() { cut -d' ' -f1 /proc/uptime; }
echo \"PART emu-start \$(mt)\"
nohup sh '$S/emu-start.sh' kpg30 5554 > '$D/out/emu-start.txt' 2>&1 &
sh '$S/wait-boot.sh' 600 || { sh '$S/teardown.sh'; exit 1; }
echo \"PART booted-and-set \$(mt)\"
adb shell dumpsys package keepass2android.keepass2android | grep -m1 versionName
echo \"PART runs \$(mt)\"
sh '$T/run-m-timed.sh' k2a k2a-A.flow keepass2android.keepass2android big-A - add-r1
echo \"PART after-add \$(mt)\"
sh '$T/run-m-timed.sh' k2a k2a-merge.flow keepass2android.keepass2android big-A big-B merge-AB-r1
echo \"PART after-merge \$(mt)\"
sh '$T/run-dav-timed.sh' k2a-dav-merge.flow big-A big-B dav-AB-r1
echo \"PART after-dav \$(mt)\"
sh '$S/dav.sh' stop
sh '$S/teardown.sh'
echo \"PART torn-down \$(mt)\"
"
echo "PART session-done $(mt) $(date -u +%H:%M:%S)"
