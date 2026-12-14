#!/usr/bin/env bash
# Does the built iOS app show the landing page on a simulator? (ios-shell.yml, job "iOS app renders")
#
# Boots an iPhone simulator, installs and launches the app with its render probe on (src/Hoss.Shell/Diagnostics/
# RenderProbe.cs: logs what the web view's page holds, then "render-probe: landing page rendered"), and passes only when
# the probe saw the landing page AND the screenshot then is more than the plain ground (ios-screen-check.py). An app
# that opens on the brown ground only, as TestFlight build 2c5b3ba did, fails.
# Then the haptics relay: the probe hands a "turn" cue to hoss-feedback.js (the page's own dispatch), and the check
# passes only when the app's native haptics log "haptic: turn" (src/Hoss.Shell/Platforms/iOS/NativeHaptics.cs). The
# simulator can't vibrate; the line shows the cue crossed from the page to UIKit. A web view whose cues stay in the
# browser (navigator.vibrate, which WKWebView lacks), as before #17's haptics, fails.
# Last the audio session: the app must log "audio session: ambient" (Platforms/iOS/AmbientAudio.cs), the category that
# lets the ring/silent switch mute the table's sounds and mixes them with the player's music.
#
# Usage: ios-render-check.sh <path to .app> <bundle id> <output dir>
# Leaves in <output dir>: screenshots (NN-*.png, final.png), console.txt (the app's stderr), os_log.txt (the app's and
# WebKit's os_log), device.txt, bundle-files.txt, crash reports if any.
# Environment: RENDER_TIMEOUT seconds to wait for the landing page (default 180), HAPTIC_TIMEOUT seconds to wait for the
# relayed haptic after it (default 60).
set -euo pipefail

app="$1"
bundle="$2"
out="$3"
timeout="${RENDER_TIMEOUT:-180}"
haptic_timeout="${HAPTIC_TIMEOUT:-60}"
here="$(cd "$(dirname "$0")" && pwd)"
marker="render-probe: landing page rendered"
haptic="haptic: turn"
ambient="audio session: ambient"
mkdir -p "$out"

find "$app" -type f | sed "s|^$app/||" | sort >"$out/bundle-files.txt"
echo "The bundle holds $(wc -l <"$out/bundle-files.txt") files; its web root:"
grep -E '^wwwroot/' "$out/bundle-files.txt" | grep -vE '^wwwroot/_content/MudBlazor/' || echo "  (no wwwroot/ in the bundle)"

# The newest iOS runtime's first iPhone.
read -r udid name runtime < <(xcrun simctl list devices available -j | python3 -I -c '
import json, re, sys
devices = json.load(sys.stdin)["devices"]
def version(rt):
    m = re.search(r"iOS-(\d+)-(\d+)", rt)
    return (int(m.group(1)), int(m.group(2))) if m else None
ios = sorted((rt for rt in devices if version(rt)), key=version, reverse=True)
for rt in ios:
    for d in devices[rt]:
        if d["name"].startswith("iPhone"):
            print(d["udid"], d["name"].replace(" ", "_"), rt.rsplit(".", 1)[-1])
            sys.exit(0)
sys.exit("no available iPhone simulator")
')
echo "Simulator: $name ($runtime) $udid" | tee "$out/device.txt"

xcrun simctl boot "$udid" 2>/dev/null || true
xcrun simctl bootstatus "$udid" -b >/dev/null
xcrun simctl install "$udid" "$app"

pids=()
cleanup() {
  for pid in "${pids[@]}"; do kill "$pid" 2>/dev/null || true; done
  xcrun simctl terminate "$udid" "$bundle" 2>/dev/null || true
  find "$HOME/Library/Logs/DiagnosticReports" -name 'Hoss*' -newer "$out/device.txt" -exec cp {} "$out/" \; 2>/dev/null || true
  echo "::group::The app's own log lines"
  grep -h '\[Hoss\]' "$out/console.txt" 2>/dev/null || echo "(none on stderr)"
  echo "::endgroup::"
}
trap cleanup EXIT

xcrun simctl spawn "$udid" log stream --style compact --level debug \
  --predicate 'process == "Hoss.Shell" OR process BEGINSWITH "com.apple.WebKit"' >"$out/os_log.txt" 2>&1 &
pids+=($!)

SIMCTL_CHILD_HOSS_RENDER_PROBE=1 SIMCTL_CHILD_HOSS_LOG_LEVEL=Debug \
  xcrun simctl launch --console-pty --terminate-running-process "$udid" "$bundle" >"$out/console.txt" 2>&1 &
pids+=($!)

shot() { xcrun simctl io "$udid" screenshot --type="$2" "$out/$1.$2" >/dev/null 2>&1 || true; }

rendered=false
for (( elapsed = 0, n = 1; elapsed <= timeout; elapsed += 5, n++ )); do
  shot "$(printf '%02d-%03ds' "$n" "$elapsed")" png
  if grep -qF "$marker" "$out/console.txt" "$out/os_log.txt" 2>/dev/null; then
    rendered=true
    break
  fi
  sleep 5
done

sleep 3   # the landing page's own entrance animation
shot final png
shot final bmp
echo "Last probe reading:"
grep -h 'render-probe at' "$out/console.txt" | tail -1 || echo "  (the probe never ran: the web view was not initialized)"

if [ "$rendered" != true ]; then
  echo "::error title=iOS app did not render::No '$marker' in ${timeout}s. See the app's log lines below and the screenshots in the artifact."
  python3 -I "$here/ios-screen-check.py" "$out/final.bmp" || true
  exit 1
fi
if ! python3 -I "$here/ios-screen-check.py" "$out/final.bmp"; then
  echo "::error title=iOS app screen is blank::The probe found the landing page in the page, but the screen shows only the ground colour."
  exit 1
fi
echo "The landing page rendered."

felt=false
for (( waited = 0; waited <= haptic_timeout; waited += 2 )); do
  if grep -qF "$haptic" "$out/console.txt" "$out/os_log.txt" 2>/dev/null; then
    felt=true
    break
  fi
  sleep 2
done
grep -hF 'haptic:' "$out/console.txt" | head -3 || true
if [ "$felt" != true ]; then
  echo "::error title=iOS app plays no haptics::The probe sent a turn cue to hoss-feedback.js, but no '$haptic' from the native haptics in ${haptic_timeout}s."
  exit 1
fi
echo "The turn cue reached the native haptics."

grep -hF 'audio session:' "$out/console.txt" | head -3 || true
if ! grep -qF "$ambient" "$out/console.txt" "$out/os_log.txt" 2>/dev/null; then
  echo "::error title=iOS app audio ignores the silent switch::No '$ambient' in the app's log: the table's sounds would not follow the ring/silent switch."
  exit 1
fi
echo "The audio session is ambient."
