#!/bin/sh
# The snapshot load, looked at closely, as the WSL user with KVM opened: kpg30 started with the
# flags given, booted, the snapshot `kpg-probe` saved and then loaded through the console twice,
# every line the emulator prints stamped with the time it arrived, and the console's answers timed.
# With `startup` as the first argument instead, the emulator is started on the saved snapshot
# (`-snapshot kpg-probe -no-snapshot-save`) and the time to adb answering is printed; the
# snapshot is left for that and deleted at the end of it.
#   sh snapload.sh console <emulator flags...>
#   sh snapload.sh startup <emulator flags...>
. "$(dirname "$0")/../env.sh"
F=$(cd "$(dirname "$0")/.." && pwd)
MODE=$1; shift
EMU=${KPG_EMULATOR:-$ANDROID_HOME/emulator/emulator}
L=$W/out/emu-snapload-$MODE.log
now() { date +%s.%N | cut -c1-14; }
stamp() { while IFS= read -r l; do echo "$(now) $l"; done; }
echo "emulator: $($EMU -version 2>/dev/null | head -1)"
if [ "$MODE" = startup ]; then
  echo "start $(now)"
  ( $EMU -avd kpg30 -port 5554 -no-window -no-audio -no-boot-anim -snapshot kpg-probe -no-snapshot-save "$@" 2>&1 | stamp > "$L" ) &
  until adb shell echo ok 2>/dev/null | grep -q ok; do sleep 0.2; done
  echo "adb answers $(now), boot_completed=$(adb shell getprop sys.boot_completed | tr -d '\r')"
  adb shell 'dumpsys activity activities | grep -m1 mResumedActivity'
  python3 "$F/probe/console.py" "avd snapshot delete kpg-probe"
  python3 "$F/probe/console.py" kill
else
  ( $EMU -avd kpg30 -port 5554 -no-window -no-audio -no-boot-anim "$@" 2>&1 | stamp > "$L" ) &
  sh "$F/k2a/wait-boot.sh" 600 | grep booted
  sleep 5
  echo "save $(now)"; python3 "$F/probe/console.py" "avd snapshot save kpg-probe"
  Q=$(pgrep -f qemu-system | head -1)
  for i in 1 2; do
    # The emulator's own input and output while it loads, every 2 s: bytes read and written, its
    # processor time, and the main thread's state and where it waits.
    ( for s in $(seq 1 25); do
        echo "  io $(now) $(awk '/^read_bytes|^write_bytes/{printf "%s=%s ", $1, $2}' /proc/$Q/io) cpu=$(awk '{print $14+$15}' /proc/$Q/stat) main=$(awk '{print $3}' /proc/$Q/stat):$(cat /proc/$Q/wchan)"
        sleep 2; [ -f "$W/out/loaded" ] && break
      done ) &
    rm -f "$W/out/loaded"
    echo "load $i $(now)"; python3 "$F/probe/console.py" "avd snapshot load kpg-probe"; touch "$W/out/loaded"; sleep 2
    until adb shell echo ok 2>/dev/null | grep -q ok; do sleep 0.2; done; echo "adb answers $(now)"
    sleep 3
  done
  [ -n "$KEEP" ] || python3 "$F/probe/console.py" "avd snapshot delete kpg-probe"
  python3 "$F/probe/console.py" kill
fi
sleep 8
rm -rf "$ANDROID_AVD_HOME/kpg30.avd/snapshots/default_boot"
pgrep -fa qemu-system || echo "no emulator left"
echo "log: $L"
