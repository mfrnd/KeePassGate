#!/bin/sh
# cspell:ignore abilist adbd getprop keyguard stayon WAKEUP
# Wait until the emulator reports that it has booted, then root adb, keep the screen on, turn the
# animations off and print the device's facts. Every adb call is bounded and given no input: an
# emulator that ended before adb saw it leaves `adb wait-for-device` waiting for ever, and an
# emulator that runs without answering leaves any call waiting. A wait that runs out ends the
# script with exit 1 and a line naming what it waited for, `NOT BOOTED` before the boot and
# `NOT READY` after it, for the caller to start the emulator again.
#   sh wait-boot.sh [timeout seconds]
. "$(dirname "$0")/env.sh"
T=${1:-600}
echo "### $(ts) waiting for boot (up to $T s)"
start=$(date +%s)
# bounded <seconds> <mark> <what> <adb arguments>: adb, waited for <seconds> at most; a call left
# unanswered ends the script with a line under <mark> naming what it waited for, and otherwise
# returns adb's own exit status.
bounded() {
  s=$1 mark=$2 what=$3
  shift 3
  timeout -k 5 "$s" adb "$@" < /dev/null
  rc=$?
  case $rc in
    124 | 137) echo "### $(ts) $mark: $what, \`adb $*\` unanswered in $s s"; exit 1 ;;
  esac
  return "$rc"
}
# prop <name>: a property of the device, empty where adb leaves it unanswered for 30 s.
prop() { timeout -k 5 30 adb shell getprop "$1" < /dev/null | tr -d '\r'; }
bounded "$T" 'NOT BOOTED' "the device $ANDROID_SERIAL" wait-for-device
while [ "$(timeout -k 5 10 adb shell getprop sys.boot_completed < /dev/null 2>/dev/null | tr -d '\r')" != 1 ]; do
  [ $(( $(date +%s) - start )) -gt "$T" ] && { echo "### $(ts) NOT BOOTED after $T s: sys.boot_completed not 1"; exit 1; }
  sleep 3
done
echo "### $(ts) booted after $(( $(date +%s) - start )) s"
bounded 30 'NOT READY' 'adbd as root' root; sleep 3
bounded 60 'NOT READY' "the device $ANDROID_SERIAL after adbd restarted as root" wait-for-device
bounded 30 'NOT READY' 'the screen kept on' shell svc power stayon true
bounded 30 'NOT READY' 'the animations off' shell settings put global window_animation_scale 0
bounded 30 'NOT READY' 'the animations off' shell settings put global transition_animation_scale 0
bounded 30 'NOT READY' 'the animations off' shell settings put global animator_duration_scale 0
bounded 30 'NOT READY' 'the screen off timeout' shell settings put system screen_off_timeout 1800000
bounded 30 'NOT READY' 'the screen woken' shell input keyevent KEYCODE_WAKEUP
bounded 30 'NOT READY' 'the keyguard dismissed' shell wm dismiss-keyguard 2>/dev/null
echo "android $(prop ro.build.version.release) api $(prop ro.build.version.sdk) abi $(prop ro.product.cpu.abilist)"
bounded 30 'NOT READY' "the device's clock" shell date -u
date -u
