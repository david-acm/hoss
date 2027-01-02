"""Renders the wooden table's texture tiles, and the mission path's land, into src/Hoss.Ui/wwwroot/textures.

    python3 tools/textures/render.py [out_dir]          (default: src/Hoss.Ui/wwwroot/textures)

Needs numpy and Pillow (with WebP), in a scratch venv; nothing here is a dependency of the app. Every pixel is computed
here from seeded noise: no photographs, no borrowed images, so the files are our own work and reproducible (the same
seeds give the same bytes for a given Pillow/libwebp).

Every tile is seamless by construction: all noise is spectral (filtered white noise through an FFT), which is periodic
over the tile, and every shape (rings, plank seams, the felt's fibres) is built from functions with a whole number of
periods across the tile or wrapped around its edges. render.py checks the seams itself (seam_error) and fails if a
tile's opposite edges differ more than its own neighbouring rows and columns do.

The files and what lays them out (the CSS in HossThemes.Wood; for the mission path, TILES in hoss-missions-art.js) go together: each tile is drawn at SCALE device pixels per
CSS pixel, so a 2x phone sees it close to 1:1, and the CSS size is the tile's pixel size / SCALE.
"""
import os
import sys

import numpy as np
from PIL import Image, ImageDraw

OUT = sys.argv[1] if len(sys.argv) > 1 else os.path.join(os.path.dirname(__file__), "..", "..", "src", "Hoss.Ui", "wwwroot", "textures")


def spectral(shape, rng, beta=2.0, ax=1.0, ay=1.0, lo=0.0, hi=None):
    """Periodic fractal noise (zero mean, unit std): white noise shaped by 1/f^beta, anisotropic (ax stretches along x)."""
    h, w = shape
    fy = np.fft.fftfreq(h)[:, None] * h
    fx = np.fft.rfftfreq(w)[None, :] * w
    f = np.sqrt((fx * ax) ** 2 + (fy * ay) ** 2)
    f[0, 0] = 1
    amp = 1 / f ** (beta / 2)
    amp[0, 0] = 0
    if lo:
        amp[f < lo] = 0
    if hi:
        amp *= np.exp(-(f / hi) ** 2)
    spec = (rng.standard_normal((h, w // 2 + 1)) + 1j * rng.standard_normal((h, w // 2 + 1))) * amp
    n = np.fft.irfft2(spec, s=(h, w))
    return (n - n.mean()) / (n.std() + 1e-9)


def smoothstep(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def hex_rgb(h):
    h = h.lstrip("#")
    return np.array([int(h[i:i + 2], 16) for i in (0, 2, 4)], dtype=np.float64)


def ramp(v, stops):
    """Maps v in [0, 1] through colour stops [(pos, '#RRGGBB'), ...] (linear in sRGB, as CSS does)."""
    v = np.clip(v, 0, 1)
    out = np.zeros(v.shape + (3,))
    pos = [p for p, _ in stops]
    cols = [hex_rgb(c) for _, c in stops]
    for i in range(3):
        out[..., i] = np.interp(v, pos, [c[i] for c in cols])
    return out


def luminance(rgb):
    c = rgb / 255
    c = np.where(c <= 0.03928, c / 12.92, ((c + 0.055) / 1.055) ** 2.4)
    return 0.2126 * c[..., 0] + 0.7152 * c[..., 1] + 0.0722 * c[..., 2]


def contrast(a, b):
    la, lb = luminance(np.asarray(a, dtype=np.float64)), luminance(np.asarray(b, dtype=np.float64))
    return (max(la, lb) + 0.05) / (min(la, lb) + 0.05)


def seam_error(img):
    """How much more a tile's wrap-around edges differ than its own neighbouring pixels do (1 = no visible seam)."""
    a = img.astype(np.float64)
    inner_x = np.abs(np.diff(a, axis=1)).mean()
    inner_y = np.abs(np.diff(a, axis=0)).mean()
    wrap_x = np.abs(a[:, 0] - a[:, -1]).mean()
    wrap_y = np.abs(a[0] - a[-1]).mean()
    return max(wrap_x / (inner_x + 1e-9), wrap_y / (inner_y + 1e-9))


# --- the walnut planks (the page ground on wood) -----------------------------------------------------------------------

WOOD_SCALE = 1.5                   # device pixels per CSS pixel
PLANKS_CSS = [150, 176, 162, 184]  # plank widths, top to bottom (CSS px): boards are never all alike
WOOD_W_CSS = 720                   # the tile's width in CSS px (plank ends are staggered across it)
# Walnut, dark to light; the mean stays on the theme's Background (#3A2416), the contrast reference.
WALNUT = [(0.0, "#1E1008"), (0.22, "#2C190D"), (0.5, "#3C2516"), (0.78, "#4C301D"), (1.0, "#5C3B24")]


def wood(seed=11):
    rng = np.random.default_rng(seed)
    w = int(WOOD_W_CSS * WOOD_SCALE)
    heights = [int(round(p * WOOD_SCALE)) for p in PLANKS_CSS]
    h = sum(heights)
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float64)

    # Shared, tile-wide noise (periodic): slow bends of the grain, fine streaks along it, and the pores.
    # (A small ay stretches a feature along x, the way the grain runs.)
    bend = spectral((h, w), rng, beta=3.0, ax=1.0, ay=0.15, hi=6)
    wobble = spectral((h, w), rng, beta=2.0, ax=1.0, ay=0.2, hi=40)
    streak = spectral((h, w), rng, beta=1.6, ax=1.0, ay=0.025, hi=h / 3)
    pores = spectral((h, w), rng, beta=0.4, ax=1.0, ay=0.12, hi=h / 1.4)
    mottle = spectral((h, w), rng, beta=2.8, hi=6)

    v = np.zeros((h, w))
    shade = np.zeros((h, w))       # light and shadow at the seams, added after the colour ramp
    tone = np.zeros((h, w))        # per-plank tone shift
    top = 0
    for i, ph in enumerate(heights):
        band = (yy >= top) & (yy < top + ph)
        y = yy - top
        # Rings: flat-sawn, so the growth rings sweep across the board in long arches (cathedrals) whose spacing varies.
        # The arch is a sum of whole periods over the tile width, so it wraps; each plank gets its own.
        k = rng.integers(1, 3)
        phase = rng.uniform(0, 2 * np.pi)
        arch = (np.cos(2 * np.pi * k * xx / w + phase) * rng.uniform(0.05, 0.14) * ph
                + np.cos(2 * np.pi * (k + 2) * xx / w + rng.uniform(0, 2 * np.pi)) * 0.05 * ph)
        centre = rng.uniform(-0.3, 1.3) * ph
        dist = np.abs(y - centre - arch) + bend * 4 * WOOD_SCALE + wobble * 0.7 * WOOD_SCALE
        density = rng.uniform(0.045, 0.07) / WOOD_SCALE * (1 + 0.2 * mottle)
        rings = dist * density * 2 * np.pi + rng.uniform(0, 2 * np.pi)
        f = (rings / (2 * np.pi)) % 1.0
        # Earlywood light and wide, latewood a narrower darker band with a soft edge on one side and a sharper one on the other.
        late = smoothstep(0.40, 0.80, f) * (1 - smoothstep(0.84, 1.0, f))
        grain = 0.58 - 0.18 * late + 0.16 * streak + 0.05 * mottle
        # Pores: short dark dashes along the grain, more of them in the latewood.
        pore = smoothstep(2.1, 3.1, pores) * (0.4 + 0.6 * late)
        grain -= 0.20 * pore
        v[band] = grain[band]
        tone[band] = rng.uniform(-0.10, 0.10)

        # The seam at the plank's foot (wraps to the top of the tile): a dark gap, the board's rounded edge in shade
        # above it and the next board's edge catching the light below it.
        g = ph - y                      # distance up from the foot
        shade[band] += (-0.70 * smoothstep(2.0 * WOOD_SCALE, 0, g)          # the gap
                        - 0.16 * smoothstep(6 * WOOD_SCALE, 0, g))[band]   # the rounded edge
        shade[band] += (0.16 * smoothstep(2.6 * WOOD_SCALE, 0, y) * (y >= 1))[band]   # the arris catching the light

        # One butt joint per board, staggered: where two lengths meet, a hairline and a faint step in tone.
        jx = rng.uniform(0.1, 0.9) * w
        d = np.abs(((xx - jx + w / 2) % w) - w / 2)
        shade[band] += (-0.30 * smoothstep(1.3 * WOOD_SCALE, 0, d) - 0.05 * smoothstep(4 * WOOD_SCALE, 0, d))[band]
        top += ph

    v = (v - np.median(v)) * 1.25 + 0.5 + tone
    rgb = ramp(v, WALNUT) * (1 + shade[..., None])
    rgb = np.clip(rgb, 0, 255)
    # The last seam falls on the tile's edge; roll it half a plank down so the edge runs through a board, where the
    # check can see a mismatch (rows that were neighbours stay neighbours).
    return np.roll(rgb, heights[0] // 2, axis=0)


# --- the felt (the play area on wood) ----------------------------------------------------------------------------------

FELT_SCALE = 2.0      # device pixels per CSS pixel
FELT_CSS = 256        # the tile's size in CSS px (fine structure only, so a small tile never shows as a repeat)
FELT = "#1F4D3A"      # the theme's TableBase: the tile's mean


def blur(a, sigma):
    """A periodic Gaussian blur (through the FFT, so it wraps like the tile)."""
    h, w = a.shape
    fy = np.fft.fftfreq(h)[:, None]
    fx = np.fft.rfftfreq(w)[None, :]
    k = np.exp(-2 * (np.pi * sigma) ** 2 * (fx ** 2 + fy ** 2))
    return np.fft.irfft2(np.fft.rfft2(a) * k, s=a.shape)


def fibres(size, rng, count, length, width, curl=0.12):
    """Short curly fibres lying every which way, wrapped round the tile: their density, blurred to their width."""
    acc = np.zeros((size, size))
    for _ in range(count):
        x, y = rng.uniform(0, size, 2)
        angle = rng.uniform(0, np.pi)
        bend = rng.normal(0, curl)
        n = int(rng.uniform(0.5, 1.0) * length * 3)
        for _ in range(n):
            acc[int(y) % size, int(x) % size] += 1
            angle += bend
            x += np.cos(angle) / 3
            y += np.sin(angle) / 3
    acc = blur(acc, width)
    return (acc - acc.mean()) / (acc.std() + 1e-9)


def felt(seed=5):
    rng = np.random.default_rng(seed)
    size = int(FELT_CSS * FELT_SCALE)
    # Wool: a fine fuzz (no large blotches: the light on the felt is the CSS's), light fibres on top and darker ones
    # under them, so the nap has depth instead of one-level static.
    fuzz = spectral((size, size), rng, beta=0.9, lo=6, hi=size / 3)
    light = fibres(size, rng, count=4200, length=8 * FELT_SCALE, width=0.5)
    dark = fibres(size, rng, count=2600, length=7 * FELT_SCALE, width=0.7)
    v = 0.06 * fuzz + 0.065 * np.clip(light, 0, None) - 0.045 * np.clip(dark, 0, None)
    base = hex_rgb(FELT)
    rgb = base * (1 + v[..., None])
    # A touch warmer where the fibres catch the light (wool is never one flat green).
    rgb[..., 0] += 6 * np.clip(light, 0, None) * 0.05 * 10
    return rgb - (rgb.reshape(-1, 3).mean(axis=0) - base)


# --- the card stock (the face of every card on wood) -------------------------------------------------------------------

PAPER_SCALE = 2.0     # device pixels per CSS pixel
PAPER_CSS = 128       # the tile's size in CSS px
CARD_FACE = "#FBF6E9" # the theme's CardFace: the tile's mean


def paper(seed=3):
    rng = np.random.default_rng(seed)
    size = int(PAPER_CSS * PAPER_SCALE)
    # Card stock: a fine tooth (the pressed pulp), a few faint fibres, and a slight cloudiness; a couple of percent at
    # most, so the ranks and pips stay crisp on it.
    tooth = spectral((size, size), rng, beta=0.6, lo=10, hi=size / 2.5)
    cloud = spectral((size, size), rng, beta=2.2, lo=2, hi=24)
    hair = fibres(size, rng, count=160, length=14 * PAPER_SCALE, width=0.45, curl=0.015)
    v = 0.012 * tooth + 0.008 * cloud - 0.007 * np.clip(hair, 0, None)
    base = hex_rgb(CARD_FACE)
    rgb = base * (1 + v[..., None])
    rgb[..., 2] -= 3 * np.clip(hair, 0, None) * 0.1   # the fibres a touch warmer than the white
    return rgb - (rgb.reshape(-1, 3).mean(axis=0) - base)


# --- the land of the mission path (hoss-missions-country.js, hoss-missions-vegas.js) -------------------------------------
#
# The table has none of these, so they are made the way its own are. Each is drawn over a colour of the drawing's at some
# opacity (a far hill and a near one share the grass), so only its light and dark matter much, and its mean is near the middle.

LAND_SCALE = 1.5      # device pixels per unit of the drawing (hoss-missions-art.js, TILES)


def strokes(size, rng, count, length, width, lean, tones, shade):
    """Tapered strokes that grow from a foot to a tip, one over the other from the back to the front, wrapped round the tile."""
    img = Image.new("RGB", (size * 2, size * 2), tuple(int(c) for c in shade))
    draw = ImageDraw.Draw(img)
    blades = []
    for _ in range(count):
        foot, x, tall, bend = rng.uniform(0, size), rng.uniform(0, size), rng.uniform(0.55, 1.0) * length, rng.normal(0, lean) * length
        rest = (x, tall, bend, tones[rng.integers(len(tones))] * rng.uniform(0.86, 1.12), rng.uniform(0.7, 1.2) * width)
        blades += [(foot, *rest), (foot + size, *rest)]
    for foot, x, tall, bend, tone, wide in sorted(blades, key=lambda b: b[0]):   # both copies in one order, or the tile's edge shows as a hedge
        ks = np.linspace(0, 1, 7)
        side = [(x + bend * k ** 1.8, foot - tall * k, wide * (1 - k) ** 0.7) for k in ks]
        for part in range(6):
            (x0, y0, w0), (x1, y1, w1) = side[part], side[part + 1]
            light = 0.62 + 0.5 * (part + 1) / 6          # dark at the foot, in the light at the tip
            colour = tuple(int(c) for c in np.clip(tone * light, 0, 255))
            for dx in (0, size):
                draw.polygon([(dx + x0 - w0, y0), (dx + x0 + w0, y0), (dx + x1 + w1, y1), (dx + x1 - w1, y1)], fill=colour)
    return np.asarray(img, dtype=np.float64)[size // 2:size // 2 + size, size // 2:size // 2 + size]


def grass(seed=21):
    rng = np.random.default_rng(seed)
    over = 2                                             # drawn twice as large, then halved: soft edges
    size = int(256 * LAND_SCALE)
    tones = [hex_rgb(c) for c in ("#3F7446", "#4C8350", "#35663F", "#5C9153", "#6E9F58")]
    big = strokes(size * over, rng, count=15000, length=20 * LAND_SCALE * over, width=0.95 * LAND_SCALE * over, lean=0.33, tones=tones, shade=hex_rgb("#22482F"))
    rgb = big.reshape(size, over, size, over, 3).mean(axis=(1, 3))
    # Here and there a thicker patch, and a drier one.
    patch = spectral((size, size), rng, beta=2.6, hi=7)
    return rgb * (1 + 0.05 * patch[..., None]) + np.array([4.0, 1.5, -2.0]) * np.clip(patch, 0, None)[..., None]


def leaves(seed=8):
    """A tree's leaves close together: small round clumps, lit from the top left, the gaps between them dark."""
    rng = np.random.default_rng(seed)
    size, over = int(96 * LAND_SCALE), 2
    big = size * over
    img = Image.new("RGB", (big * 2, big * 2), (20, 47, 33))
    draw = ImageDraw.Draw(img)
    tones = [hex_rgb(c) for c in ("#33683F", "#427A47", "#2B5A3E", "#5A8F4E", "#78A958")]
    for _ in range(2600):
        x, y = rng.uniform(0, big, 2)
        r, turn = rng.uniform(2.2, 4.2) * LAND_SCALE * over, rng.uniform(0, np.pi)
        tone = tones[rng.integers(len(tones))] * rng.uniform(0.85, 1.15)
        for grow, light, off in ((1.0, 0.6, 0.0), (0.86, 1.0, -0.16), (0.42, 1.2, -0.34)):
            pts = [(x + off * r + grow * r * (np.cos(a) * np.cos(turn) - 0.55 * np.sin(a) * np.sin(turn)),
                    y + off * r + grow * r * (np.cos(a) * np.sin(turn) + 0.55 * np.sin(a) * np.cos(turn))) for a in np.linspace(0, 2 * np.pi, 12)]
            for dx in (0, big):
                for dy in (0, big):
                    draw.polygon([(px + dx, py + dy) for px, py in pts], fill=tuple(int(c) for c in np.clip(tone * light, 0, 255)))
    cut = np.asarray(img, dtype=np.float64)[big // 2:big // 2 + big, big // 2:big // 2 + big]
    return cut.reshape(size, over, size, over, 3).mean(axis=(1, 3))


def stones(size, rng, count, low, high):
    """Pebbles half in the ground: how much each pixel is in the light (+) or in a stone's shade (-), wrapped round the tile."""
    acc = np.zeros((size, size))
    yy, xx = np.mgrid[0:size, 0:size].astype(np.float64)
    for _ in range(count):
        x, y = rng.uniform(0, size, 2)
        r = low + (high - low) * rng.random() ** 3
        flat, tone = rng.uniform(0.6, 0.95), rng.uniform(-0.35, 0.55)
        dx, dy = (xx - x + size / 2) % size - size / 2, ((yy - y + size / 2) % size - size / 2) / flat
        d = np.sqrt(dx ** 2 + dy ** 2) / r
        inside = smoothstep(1.05, 0.8, d)
        under = smoothstep(1.55, 0.9, np.sqrt((dx - 0.35 * r) ** 2 + (dy - 0.45 * r) ** 2) / r)
        acc = acc * (1 - inside) + inside * (tone - 0.6 * (dx + dy) / r * (d < 1.2)) - 0.6 * under * (1 - inside)
    return acc


def dirt(seed=14):
    """A country road: packed earth with grit and a few pebbles."""
    rng = np.random.default_rng(seed)
    size = int(160 * LAND_SCALE)
    grit = spectral((size, size), rng, beta=0.5, lo=8, hi=size / 3)
    worn = spectral((size, size), rng, beta=2.4, lo=1, hi=16)
    v = 0.055 * grit + 0.05 * worn + 0.19 * stones(size, rng, 210, 1.0 * LAND_SCALE, 4.2 * LAND_SCALE)
    return hex_rgb("#C39A64") * (1 + v[..., None]) + np.array([0.0, 1.0, 3.0]) * worn[..., None]


def sand(seed=31):
    """The desert at night: ripples the wind left, and the grain of the sand."""
    rng = np.random.default_rng(seed)
    size = int(192 * LAND_SCALE)
    yy, xx = np.mgrid[0:size, 0:size].astype(np.float64) / size
    bend = spectral((size, size), rng, beta=3.2, ax=1.0, ay=0.6, hi=6)
    f = (yy * 15 + 0.3 * bend + 0.2 * np.sin(2 * np.pi * (2 * xx + yy))) % 1.0
    ripple = smoothstep(0.0, 0.62, f) * (1 - smoothstep(0.66, 0.98, f))      # a long slope to the wind, a short one in its lee
    grain = spectral((size, size), rng, beta=0.3, lo=12, hi=size / 2.6)
    v = 0.17 * (ripple - ripple.mean()) + 0.075 * grain
    return hex_rgb("#5A3D86") * (1 + v[..., None]) + np.array([10.0, 2.0, 6.0]) * (ripple - ripple.mean())[..., None] * 3


def asphalt(seed=44):
    """A boulevard: small stones in tar, here and there worn paler. Grey, so the drawing gives it its colour; cast iron is as rough."""
    rng = np.random.default_rng(seed)
    size = int(128 * LAND_SCALE)
    chips = blur(rng.standard_normal((size, size)), 0.9)
    chips /= chips.std()
    fine = spectral((size, size), rng, beta=0.2, lo=20, hi=size / 2.4)
    worn = spectral((size, size), rng, beta=2.4, lo=1, hi=12)
    v = 0.2 * np.clip(chips - 0.5, 0, None) - 0.16 * np.clip(-chips - 0.7, 0, None) + 0.05 * fine + 0.04 * worn
    return hex_rgb("#56565C") * (1 + v[..., None])


def write(name, rgb, quality, alpha=None):
    os.makedirs(OUT, exist_ok=True)
    arr = np.clip(np.round(rgb), 0, 255).astype(np.uint8)
    img = Image.fromarray(arr, "RGB") if alpha is None else Image.fromarray(
        np.dstack([arr, np.clip(np.round(alpha * 255), 0, 255).astype(np.uint8)]), "RGBA")
    err = seam_error(arr)
    if err > 1.6:
        raise SystemExit(f"{name}: the tile's edges don't meet (seam error {err:.2f})")
    path = os.path.join(OUT, name)
    img.save(path, "WEBP", quality=quality, method=6)
    print(f"{name}: {img.width}x{img.height}, {os.path.getsize(path)} bytes, seam {err:.2f}")
    return arr


def main():
    write("grass.webp", grass(), quality=58)
    write("leaves.webp", leaves(), quality=60)
    write("dirt.webp", dirt(), quality=60)
    write("sand.webp", sand(), quality=58)
    write("asphalt.webp", asphalt(), quality=58)
    write("card-stock.webp", paper(), quality=82)
    write("felt.webp", felt(), quality=78)
    planks = write("walnut-planks.webp", wood(), quality=72)
    mean = planks.reshape(-1, 3).mean(axis=0)
    light = np.percentile(planks.reshape(-1, 3), 99, axis=0)
    print(f"walnut: mean #{''.join(f'{int(c):02X}' for c in mean)}, 99th pct #{''.join(f'{int(c):02X}' for c in light)}")
    for fore in ("#F6EEDC", "#D2BF9F", "#D9B36A", "#9CCBEB", "#F2AE6B"):
        c = contrast(hex_rgb(fore), light)
        if c < 4.5:
            raise SystemExit(f"walnut: {fore} only {c:.2f}:1 on the lightest grain")


if __name__ == "__main__":
    main()
