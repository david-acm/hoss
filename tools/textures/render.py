"""Renders the wooden table's texture tiles into src/Hoss.Ui/wwwroot/textures.

    python3 tools/textures/render.py [out_dir]          (default: src/Hoss.Ui/wwwroot/textures)

Needs numpy and Pillow (with WebP), in a scratch venv; nothing here is a dependency of the app. Every pixel is computed
here from seeded noise: no photographs, no borrowed images, so the files are our own work and reproducible (the same
seeds give the same bytes for a given Pillow/libwebp).

Every tile is seamless by construction: all noise is spectral (filtered white noise through an FFT), which is periodic
over the tile, and every shape (rings, plank seams, the felt's fibres) is built from functions with a whole number of
periods across the tile or wrapped around its edges. render.py checks the seams itself (seam_error) and fails if a
tile's opposite edges differ more than its own neighbouring rows and columns do.

The files and the CSS that lays them out (HossThemes.Wood) go together: each tile is drawn at SCALE device pixels per
CSS pixel, so a 2x phone sees it close to 1:1, and the CSS size is the tile's pixel size / SCALE.
"""
import os
import sys

import numpy as np
from PIL import Image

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
        arch = (np.cos(2 * np.pi * k * xx / w + phase) * rng.uniform(0.12, 0.28) * ph
                + np.cos(2 * np.pi * (k + 2) * xx / w + rng.uniform(0, 2 * np.pi)) * 0.05 * ph)
        centre = rng.uniform(-0.3, 1.3) * ph
        dist = np.abs(y - centre - arch) + bend * 7 * WOOD_SCALE + wobble * 0.8 * WOOD_SCALE
        density = rng.uniform(0.045, 0.07) / WOOD_SCALE * (1 + 0.2 * mottle)
        rings = dist * density * 2 * np.pi + rng.uniform(0, 2 * np.pi)
        f = (rings / (2 * np.pi)) % 1.0
        # Earlywood light and wide, latewood a narrower darker band with a soft edge on one side and a sharper one on the other.
        late = smoothstep(0.40, 0.80, f) * (1 - smoothstep(0.84, 1.0, f))
        grain = 0.60 - 0.24 * late + 0.13 * streak + 0.05 * mottle
        # Pores: short dark dashes along the grain, more of them in the latewood.
        pore = smoothstep(2.1, 3.1, pores) * (0.4 + 0.6 * late)
        grain -= 0.20 * pore
        v[band] = grain[band]
        tone[band] = rng.uniform(-0.07, 0.07)

        # The seam at the plank's foot (wraps to the top of the tile): a dark gap, the board's rounded edge in shade
        # above it and the next board's edge catching the light below it.
        g = ph - y                      # distance up from the foot
        shade[band] += (-0.55 * smoothstep(1.6 * WOOD_SCALE, 0, g)          # the gap
                        - 0.12 * smoothstep(5 * WOOD_SCALE, 0, g))[band]   # the rounded edge
        shade[band] += (0.10 * smoothstep(2.2 * WOOD_SCALE, 0, y) * (y >= 1))[band]   # the arris catching the light

        # One butt joint per board, staggered: where two lengths meet, a hairline and a faint step in tone.
        jx = rng.uniform(0.1, 0.9) * w
        d = np.abs(((xx - jx + w / 2) % w) - w / 2)
        shade[band] += (-0.40 * smoothstep(1.3 * WOOD_SCALE, 0, d) - 0.06 * smoothstep(4 * WOOD_SCALE, 0, d))[band]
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
