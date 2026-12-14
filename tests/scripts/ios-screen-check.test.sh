#!/usr/bin/env bash
# Tests .github/scripts/ios-screen-check.py on generated screenshots: a plain ground is blank, a page is rendered.
set -euo pipefail

root="$(cd "$(dirname "$0")/../.." && pwd)"
check="$root/.github/scripts/ios-screen-check.py"
work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT
failures=0

# make_bmp <file> <bits> <top-down 0|1> <width> <height> <ground hex> <block: x0 y0 x1 y1 hex, or "">
make_bmp() {
  python3 -I - "$@" <<'PY'
import struct, sys
path, bits, top_down, w, h, ground = sys.argv[1], int(sys.argv[2]), sys.argv[3] == "1", int(sys.argv[4]), int(sys.argv[5]), sys.argv[6]
block = sys.argv[7].split() if len(sys.argv) > 7 and sys.argv[7] else None
step = bits // 8
stride = (w * step + 3) & ~3
def bgr(hexcolour):
    r, g, b = bytes.fromhex(hexcolour)
    return bytes([b, g, r] + ([255] if step == 4 else []))
rows = []
for y in range(h):  # y from the top
    row = bytearray()
    for x in range(w):
        inside = block and int(block[0]) <= x < int(block[2]) and int(block[1]) <= y < int(block[3])
        row += bgr(block[4] if inside else ground)
    rows.append(bytes(row) + b"\0" * (stride - len(row)))
pixels = b"".join(rows if top_down else reversed(rows))
header = struct.pack("<2sIHHI", b"BM", 54 + len(pixels), 0, 0, 54)
info = struct.pack("<IiiHHIIiiII", 40, w, -h if top_down else h, 1, bits, 0, len(pixels), 2835, 2835, 0, 0)
open(path, "wb").write(header + info + pixels)
PY
}

expect() {  # expect <exit code> <name> <args...>
  local want="$1" name="$2"; shift 2
  local got=0
  python3 -I "$check" "$@" >"$work/out" 2>&1 || got=$?
  if [ "$got" = "$want" ]; then
    echo "ok   $name"
  else
    echo "FAIL $name: exit $got, wanted $want"; sed 's/^/     /' "$work/out"
    failures=$((failures + 1))
  fi
}

make_bmp "$work/blank.bmp" 32 1 60 120 3A2416 ""
expect 1 "a plain ground is blank" "$work/blank.bmp"

make_bmp "$work/status-bar.bmp" 32 1 60 120 3A2416 "5 0 55 10 FFFFFF"
expect 1 "white status-bar text over the ground is still blank" "$work/status-bar.bmp"

make_bmp "$work/grain.bmp" 32 1 60 120 3A2416 "0 0 60 120 4A3020"
expect 1 "a ground a little lighter (wood grain) is still blank" "$work/grain.bmp"

make_bmp "$work/page.bmp" 32 1 60 120 3A2416 "10 40 50 80 F6EEDC"
expect 0 "a page with content is rendered" "$work/page.bmp"

make_bmp "$work/bottom-up.bmp" 24 0 61 120 3A2416 "10 40 50 80 F6EEDC"
expect 0 "a 24-bit bottom-up BMP with padded rows is read too" "$work/bottom-up.bmp"

make_bmp "$work/other.bmp" 32 1 60 120 2060C0 ""
expect 0 "a screen of another colour counts as rendered" "$work/other.bmp"
expect 1 "a ground passed as an argument is blank" "$work/other.bmp" 2060C0

make_bmp "$work/small.bmp" 32 1 60 120 3A2416 "10 40 50 80 F6EEDC"
expect 1 "below the minimum fraction is blank" "$work/small.bmp" 3A2416 0.5

printf 'not a bmp' >"$work/text.bmp"
expect 2 "a file that is not a BMP is an error" "$work/text.bmp"
expect 2 "a missing file is an error" "$work/missing.bmp"

[ "$failures" = 0 ] || { echo "$failures failed"; exit 1; }
echo "all passed"
