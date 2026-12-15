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
# Then the audio session: the app must log "audio session: ambient" (Platforms/iOS/AmbientAudio.cs), the category that
# lets the ring/silent switch mute the table's sounds and mixes them with the player's music.
# Last the tilt: the app must log "motion: the page reads the tilt (granted)" (Platforms/iOS/MotionPermission.cs): the
# season's snow follows the phone's tilt with no prompt.
#
# Usage: ios-render-check.sh <path to .app> <bundle id> <output dir>
# Leaves in <output dir>: screenshots (NN-*.png, final.png), console.txt (the app's stderr), os_log.txt (the app's and
# WebKit's os_log), device.txt, bundle-files.txt, crash reports if any.
# Environment: RENDER_TIMEOUT seconds to wait for the landing page (default 180), HAPTIC_TIMEOUT seconds to wait for the
# relayed haptic after it (default 60), RENDER_POLL seconds between screenshots (default 5), RENDER_SETTLE seconds for the
# entrance animation (default 3), MOTION_TIMEOUT seconds to wait for the tilt's answer (default 30), SIM_STATE the simulator's state dir (ios-simulator.sh; default $RUNNER_TEMP/hoss-simulator).
# The simulator is shut down when the check ends, pass or fail (ios-simulator.sh stop). Tested by
# tests/scripts/ios-release.test.sh (fake xcrun).
set -euo pipefail

app="$1"
bundle="$2"
out="$3"
timeout="${RENDER_TIMEOUT:-180}"
haptic_timeout="${HAPTIC_TIMEOUT:-60}"
poll="${RENDER_POLL:-5}"
settle="${RENDER_SETTLE:-3}"
here="$(cd "$(dirname "$0")" && pwd)"
sim_state="${SIM_STATE:-${RUNNER_TEMP:-${TMPDIR:-/tmp}}/hoss-simulator}"
marker="render-probe: landing page rendered"
haptic="haptic: turn"
ambient="audio session: ambient"
motion="motion: the page reads the tilt (granted)"
motion_timeout="${MOTION_TIMEOUT:-30}"
mkdir -p "$out"

find "$app" -type f | sed "s|^$app/||" | sort >"$out/bundle-files.txt"
echo "The bundle holds $(wc -l <"$out/bundle-files.txt") files; its web root:"
grep -E '^wwwroot/' "$out/bundle-files.txt" | grep -vE '^wwwroot/_content/MudBlazor/' || echo "  (no wwwroot/ in the bundle)"

# The simulator .github/actions/ios-render started booting before the build (ios-simulator.sh start); waits for it,
# or picks and boots one when none was started.
read -r udid name runtime < <(bash "$here/ios-simulator.sh" ready "$sim_state")
echo "Simulator: $name ($runtime) $udid" | tee "$out/device.txt"
cp "$sim_state/boot.log" "$out/simulator-boot.log" 2>/dev/null || true

pids=()
cleanup() {
  for pid in "${pids[@]}"; do kill "$pid" 2>/dev/null || true; done
  xcrun simctl terminate "$udid" "$bundle" 2>/dev/null || true
  find "$HOME/Library/Logs/DiagnosticReports" -name 'Hoss*' -newer "$out/device.txt" -exec cp {} "$out/" \; 2>/dev/null || true
  echo "::group::The app's own log lines"
  grep -h '\[Hoss\]' "$out/console.txt" 2>/dev/null || echo "(none on stderr)"
  echo "::endgroup::"
  # Pass or fail, the simulator goes: the release job's signed AOT build runs next on this runner.
  bash "$here/ios-simulator.sh" stop "$sim_state" || true
}
trap cleanup EXIT

xcrun simctl install "$udid" "$app"

xcrun simctl spawn "$udid" log stream --style compact --level debug \
  --predicate 'process == "Hoss.Shell" OR process BEGINSWITH "com.apple.WebKit"' >"$out/os_log.txt" 2>&1 &
pids+=($!)

SIMCTL_CHILD_HOSS_RENDER_PROBE=1 SIMCTL_CHILD_HOSS_LOG_LEVEL=Debug \
  xcrun simctl launch --console-pty --terminate-running-process "$udid" "$bundle" >"$out/console.txt" 2>&1 &
pids+=($!)

shot() { xcrun simctl io "$udid" screenshot --type="$2" "$out/$1.$2" >/dev/null 2>&1 || true; }

rendered=false
for (( elapsed = 0, n = 1; elapsed <= timeout; elapsed += poll, n++ )); do
  shot "$(printf '%02d-%03ds' "$n" "$elapsed")" png
  if grep -qF "$marker" "$out/console.txt" "$out/os_log.txt" 2>/dev/null; then
    rendered=true
    break
  fi
  sleep "$poll"
done

sleep "$settle"   # the landing page's own entrance animation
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

# The tilt (#213): after the haptics the probe asks for the page's tilt as the season's snow does; the app's UI delegate
# (src/Hoss.Shell/Platforms/iOS/MotionPermission.cs) must answer, so the page reads it with no prompt. Left to iOS, a
# prompt waits on the screen and the line never comes.
read_tilt=false
for (( waited = 0; waited <= motion_timeout; waited += 2 )); do
  if grep -qF "$motion" "$out/console.txt" "$out/os_log.txt" 2>/dev/null; then
    read_tilt=true
    break
  fi
  sleep 2
done
grep -hF 'motion:' "$out/console.txt" | head -3 || true
if [ "$read_tilt" != true ]; then
  echo "::error title=iOS app asks for the tilt::No '$motion' in ${motion_timeout}s: the app did not answer the web view's motion question, so iOS asks the player."
  exit 1
fi
echo "The page reads the tilt with no prompt."
