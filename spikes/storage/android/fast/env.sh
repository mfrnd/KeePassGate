# Sourced by every script here. F is this directory; W the work directory, $KPG_FAST_WORK or
# ~/kpg-fast, with files\ (bases in, pulled out), out\ (logs) and tools\ (what fetch-tools.sh
# fetched); the SDK and the APKs where k2a/root-setup.sh, k2a/sdk-setup.sh and
# probe/k2a-release.sh put them, as k2a/env.sh has it.
F=$(cd "$(dirname "$0")" && pwd)
W=${KPG_FAST_WORK:-$HOME/kpg-fast}
T=$W/tools
DL=$HOME/storage-measure/dl
ANDROID_HOME=${ANDROID_HOME:-$HOME/android-sdk}; export ANDROID_HOME
ANDROID_SDK_ROOT=$ANDROID_HOME; export ANDROID_SDK_ROOT
ANDROID_AVD_HOME=${ANDROID_AVD_HOME:-$HOME/.android/avd}; export ANDROID_AVD_HOME
PATH=$ANDROID_HOME/platform-tools:$ANDROID_HOME/emulator:$PATH; export PATH
export ANDROID_SERIAL=${ANDROID_SERIAL:-emulator-5554}
mkdir -p "$W/files" "$W/out"
ts() { date -u +%Y-%m-%dT%H:%M:%S.%3NZ; }
up() { cut -d' ' -f1 /proc/uptime; }
