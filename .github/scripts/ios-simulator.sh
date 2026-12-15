#!/usr/bin/env bash
# The iPhone simulator of the "iOS app renders" check (.github/actions/ios-render, ios-render-check.sh).
#
#   start  picks the simulator and boots it IN THE BACKGROUND, so it boots while the Release simulator build runs (the
#          boot took most of the ~7 minutes after the build, serially). Never fails the step: with no simulator found
#          or a boot that fails, `ready` picks or boots it itself.
#   ready  waits until the simulator has booted (simctl bootstatus -b), starting it first when `start` did not run, and
#          booting it again when the background boot failed. Prints "<udid> <name> <runtime>".
#   stop   shuts the simulator down, so the signed AOT build that follows in the release job does not share the runner
#          with a running iOS simulator (it took 21.3 min there against 12.8 on a runner of its own). The device is one
#          the image ships (none is created), so it is shut down, not deleted. Never fails.
#
# Usage: ios-simulator.sh start|ready|stop [state dir]
# State dir (default $RUNNER_TEMP/hoss-simulator): device (udid, name, runtime), boot.log, boot.status (the background
# boot's exit code once it has finished).
# Tested by tests/scripts/ios-release.test.sh (fake xcrun).
set -euo pipefail

cmd="${1:?usage: ios-simulator.sh start|ready|stop [state dir]}"
state="${2:-${RUNNER_TEMP:-${TMPDIR:-/tmp}}/hoss-simulator}"
mkdir -p "$state"

# The newest iOS runtime's first iPhone.
pick() {
  local listing chosen
  listing="$(xcrun simctl list devices available -j)" || return 1
  chosen="$(python3 -I -c '
import json, re, sys
data = json.load(sys.stdin)
devices = data.get("devices", {})
def version(rt):
    m = re.search(r"iOS-(\d+)-(\d+)", rt)
    return (int(m.group(1)), int(m.group(2))) if m else None
ios = sorted((rt for rt in devices if version(rt)), key=version, reverse=True)
for rt in ios:
    for d in devices[rt]:
        if d["name"].startswith("iPhone"):
            print("use", d["udid"], d["name"].replace(" ", "_"), rt.rsplit(".", 1)[-1])
            sys.exit(0)
sys.exit("no available iPhone simulator")
' <<<"$listing")" || return 1
  read -r _ udid name runtime <<<"$chosen"
  echo "$udid $name $runtime" > "$state/device"
}

# boot returns once the device is starting; bootstatus -b waits until it has booted. boot.status gets the exit code.
boot_in_background() {
  local udid="$1" begin=$SECONDS status=0
  xcrun simctl boot "$udid" || true
  xcrun simctl bootstatus "$udid" -b || status=$?
  echo "booted in $(( SECONDS - begin ))s (exit $status)"
  echo "$status" > "$state/boot.status"
}

device() { [ -s "$state/device" ] && cat "$state/device"; }

case "$cmd" in
  start)
    rm -f "$state/boot.status"
    if ! pick; then
      echo "::warning::No iPhone simulator found before the build; the render check looks again after it."
      exit 0
    fi
    read -r udid name runtime < "$state/device"
    echo "Booting $name ($runtime) $udid in the background"
    # Detached from the step's output, so the step ends at once; the boot carries on while the build runs.
    boot_in_background "$udid" < /dev/null > "$state/boot.log" 2>&1 &
    ;;

  ready)
    # stdout is the device line only (ios-render-check.sh reads it); everything else goes to stderr.
    if ! device > /dev/null; then pick || { echo "ios-simulator: no available iPhone simulator" >&2; exit 1; }; fi
    read -r udid name runtime < "$state/device"
    status="$(cat "$state/boot.status" 2>/dev/null || true)"
    if [ -n "$status" ] && [ "$status" != 0 ]; then
      echo "::warning::The background boot of $name failed (exit $status); booting it now." >&2
      sed 's/^/  boot.log: /' "$state/boot.log" >&2 2>/dev/null || true
      xcrun simctl shutdown "$udid" > /dev/null 2>&1 || true
    fi
    # Harmless when it is booted or booting already (then simctl boot refuses and bootstatus waits).
    start=$SECONDS
    xcrun simctl boot "$udid" > /dev/null 2>&1 || true
    xcrun simctl bootstatus "$udid" -b > /dev/null
    echo "Simulator ready after waiting $(( SECONDS - start ))s here" >&2
    echo "$udid $name $runtime"
    ;;

  stop)
    device > /dev/null || exit 0
    read -r udid name _ < "$state/device"
    xcrun simctl shutdown "$udid" > /dev/null 2>&1 || true
    echo "Simulator $name shut down"
    ;;

  *) echo "usage: ios-simulator.sh start|ready|stop [state dir]" >&2; exit 2 ;;
esac
