#!/usr/bin/env python3
"""Is a simulator screenshot more than the plain page ground? (ios-shell.yml, job "iOS app renders")

The Hoss app that shipped blank showed only its ground colour (#3A2416). This reads a BMP screenshot
(`xcrun simctl io <device> screenshot --type=bmp`) and counts the pixels of the screen's middle (the status bar and
home indicator strips left out) that differ clearly from that colour. Rendered: at least MIN_FRACTION of them.

Usage: ios-screen-check.py <screenshot.bmp> [ground hex, default 3A2416] [min fraction, default 0.02]
Exit: 0 rendered, 1 blank, 2 not a readable BMP. Tested by tests/scripts/ios-screen-check.test.sh.
"""
import struct
import sys

TOLERANCE = 48          # per channel: the wood grain over the ground stays within it, text and cards don't
TOP, BOTTOM = 0.12, 0.92  # the band checked, as fractions of the height


def read_bmp(path):
    with open(path, "rb") as f:
        data = f.read()
    if data[:2] != b"BM":
        raise ValueError("not a BMP file")
    offset = struct.unpack_from("<I", data, 10)[0]
    width, height = struct.unpack_from("<ii", data, 18)
    bpp = struct.unpack_from("<H", data, 28)[0]
    compression = struct.unpack_from("<I", data, 30)[0]
    if bpp not in (24, 32) or compression not in (0, 3):
        raise ValueError(f"unsupported BMP ({bpp} bits per pixel, compression {compression})")
    top_down = height < 0
    height = abs(height)
    step = bpp // 8
    stride = (width * step + 3) & ~3

    def pixel(x, y):  # y counted from the top of the image; BMP pixels are stored B, G, R(, A)
        row = y if top_down else height - 1 - y
        i = offset + row * stride + x * step
        return data[i + 2], data[i + 1], data[i]

    return width, height, pixel


def main(argv):
    if len(argv) < 2:
        print(__doc__, file=sys.stderr)
        return 2
    ground = bytes.fromhex(argv[2] if len(argv) > 2 else "3A2416")
    minimum = float(argv[3]) if len(argv) > 3 else 0.02
    try:
        width, height, pixel = read_bmp(argv[1])
    except (OSError, ValueError, struct.error) as e:
        print(f"ios-screen-check: {argv[1]}: {e}", file=sys.stderr)
        return 2

    checked = differing = 0
    for y in range(int(height * TOP), int(height * BOTTOM), 2):
        for x in range(0, width, 2):
            checked += 1
            if any(abs(c - g) > TOLERANCE for c, g in zip(pixel(x, y), ground)):
                differing += 1
    fraction = differing / checked if checked else 0.0
    verdict = "rendered" if fraction >= minimum else "blank"
    print(f"ios-screen-check: {argv[1]}: {width}x{height}, {fraction:.1%} of the screen differs from #{ground.hex()}: {verdict}")
    return 0 if verdict == "rendered" else 1


if __name__ == "__main__":
    sys.exit(main(sys.argv))
