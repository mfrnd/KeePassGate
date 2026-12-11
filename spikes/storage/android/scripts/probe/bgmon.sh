#!/bin/sh
# Beside a run of the background cases, as root: the packets of port 8080 on the host's loopback,
# where the emulator's network side meets the server (tcpdump, Ubuntu's), and bgmon.py as the run's
# user, both into <out dir>; stop ends both. The device's own packets are bgmon.py's, taken on
# the device's wlan0: the emulator's -tcpdump keeps eth0's, which the program's connections to
# 10.0.2.2 do not take (they leave by wlan0 and reach the host through netsimd).
#   sh bgmon.sh start <out dir> <user> | stop <out dir>
# cspell:ignore nohup bgmon tcpdump wlan netsimd
case "$1" in
  start)
    mkdir -p "$2"; chown "$3" "$2"
    nohup tcpdump -i lo -nn -U -w "$2/lo.pcap" 'tcp port 8080' >"$2/tcpdump.txt" 2>&1 &
    echo $! > "$2/tcpdump.pid"
    su "$3" -s /bin/sh -c "nohup python3 '$(cd "$(dirname "$0")" && pwd)/bgmon.py' '$2' '/home/$3/kpg-emulator' \
      >'$2/bgmon-out.txt' 2>&1 &"
    sleep 2
    echo "bgmon started: tcpdump $(cat "$2/tcpdump.pid"), $(pgrep -f bgmon.py | head -1)"
    ;;
  stop)
    touch "$2/stop"; sleep 3
    [ -f "$2/tcpdump.pid" ] && kill "$(cat "$2/tcpdump.pid")" 2>/dev/null; rm -f "$2/tcpdump.pid"
    sleep 1
    echo "bgmon stopped: $(pgrep -fa 'bgmon.py|tcpdump -i lo' || echo nothing left)"
    ;;
esac
