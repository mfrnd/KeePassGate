#!/bin/sh
# cspell:ignore urandom
# One run, from Windows, as root inside WSL: KVM opened to the user (the family's root-setup.sh),
# then as that user run.py over the batch files named, in one wsl.exe invocation so that the
# instance stays up while the emulator runs. The WebDAV password is the environment's
# KPG_DAV_PASSWORD, or one invented here for this run. What follows the user is run.py's, a
# Keepass2Android release other than the measurement's among it (`--k2a 1.16-r2`, RUN.md 5.1).
#   wsl.exe -d Ubuntu-24.04 -u root -- sh <home>/kpg-emulator/scripts/session.sh <user> \
#     [--k2a <release>] <batch file>...
U=$1; shift
S=$(cd "$(dirname "$0")" && pwd)
sh "$S/k2a/root-setup.sh" "$U"
PWD_FILE=$(mktemp)
if [ -n "$KPG_DAV_PASSWORD" ]; then printf %s "$KPG_DAV_PASSWORD" > "$PWD_FILE"; else head -c 12 /dev/urandom | od -An -tx1 | tr -d ' \n' > "$PWD_FILE"; fi
chown "$U" "$PWD_FILE"
su "$U" -s /bin/sh -c "KPG_DAV_PASSWORD=\$(cat '$PWD_FILE') python3 '$S/run.py' $*"
rc=$?
rm -f "$PWD_FILE"
exit $rc
