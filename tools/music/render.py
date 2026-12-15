"""Renders Hoss's two background loops from scores.py into seamless, compressed files, and the Christmas carols from
carols.py (each in both styles, played through rather than looped).

    python3 tools/music/render.py [--tunes | --carols] [out_dir]    (default: both, into src/Hoss.Ui/wwwroot/music)

Needs numpy and scipy (pip, in a scratch venv; nothing here is a dependency of the app) and ffmpeg with libopus and
its built-in AAC encoder. Every sound is synthesized here: plucked strings and the fiddle by physical modelling
(Karplus-Strong waveguides with tuned fractional delay, pick position and a resonant body; a bowed sawtooth with
vibrato through violin body resonances), the neon voices as band-limited pulse and stepped-triangle waves and a
15-bit noise register. No samples, no recordings, no borrowed tunes (the carols' melodies are public domain, the
arrangements our own): our own work (docs/sound-and-haptics.md).

How the loop is seamless: the tune is the same every pass, so three passes are rendered and the middle one is kept,
with the first pass's ringing and reverb flowing into its start and the third's early notes at its end. The file holds that loop plus PAD seconds of the
same periodic signal before and after it, so codec edges and encoder priming fall outside the loop, and any stretch
of loop_seconds inside it loops without a seam. A lossy codec rebuilds a sharp pluck a little differently each time,
so the loop point is put where both decoded files are quietest and most alike (seam()): render.py writes it into
hoss-music.js's `seams`, which loops from there to there + loop_seconds. The loop lengths are whole samples at both
44.1 and 48 kHz.
"""
import json
import re
import os
import subprocess
import sys
import tempfile
import wave

import numpy as np
from scipy import signal

sys.path.insert(0, os.path.dirname(__file__))
from carols import CAROLS  # noqa: E402
from scores import NIGHT, WALTZ  # noqa: E402

SR = 48000
PAD = 0.5
LOUDNESS = -16.0  # LUFS of the files; hoss-music.js sets the playing level
OPUS_KBPS = 64
AAC_KBPS = 96
# The carols are about twice a loop's length; a little leaner, so each file stays as small as a theme tune's.
CAROL_OPUS_KBPS = 40
CAROL_AAC_KBPS = 64


def hz(m):
    return 440.0 * 2 ** ((m - 69) / 12)


def det(seed):
    """A small deterministic random generator per note, so every render is identical."""
    return np.random.default_rng(seed)


class Track:
    """A stereo bus of `seconds`, with equal-power panning."""

    def __init__(self, seconds):
        self.buf = np.zeros((2, int(round(seconds * SR)) + SR * 4))

    def add(self, at, mono, gain=1.0, pan=0.0):
        i = int(round(at * SR))
        if i < 0:
            mono = mono[-i:]
            i = 0
        n = min(len(mono), self.buf.shape[1] - i)
        if n <= 0:
            return
        a = (pan + 1) * np.pi / 4
        self.buf[0, i:i + n] += mono[:n] * gain * np.cos(a)
        self.buf[1, i:i + n] += mono[:n] * gain * np.sin(a)


# ----------------------------------------------------------------------------------------------- plucked strings
def ks_string(f, seconds, t60, bright, pos, seed, excite=None):
    """A Karplus-Strong string with an allpass-tuned fractional delay (in tune to a cent), a one-zero loss filter
    (`bright` 0..1: how fast the highs die) and a pick-position comb on the excitation. `excite` may be a function of
    the loop's length in samples (a pluck shape, which already holds its pick position: no comb then)."""
    d = SR / f
    b1 = 0.5 - 0.42 * bright  # loss filter (1 - b1) + b1 z^-1: phase delay ~ b1 at low frequencies
    n = int(np.floor(d - b1 - 0.5))
    frac = d - n - b1
    c = (1 - frac) / (1 + frac)  # first-order allpass for the fractional delay
    g = 0.001 ** (1 / (f * t60))
    length = int(seconds * SR)
    if excite is None:
        r = det(seed)
        excite = r.uniform(-1, 1, n)
        excite = signal.lfilter([1 - 0.5 * (1 - bright)], [1, -0.5 * (1 - bright)], excite)
    if callable(excite):
        ex = excite(n)
    else:
        p = max(1, int(round(pos * n)))
        ex = excite.copy()
        ex[p:] -= 0.9 * excite[:-p]
    ex -= ex.mean()
    ex /= np.max(np.abs(ex)) or 1
    x = np.zeros(length)
    x[:len(ex)] = ex
    # y = x + g z^-n L(z) A(z) y, L = (1-b1) + b1 z^-1, A = (c + z^-1)/(1 + c z^-1)
    # => y (1 + c z^-1) - g z^-n ((1-b1) + b1 z^-1)(c + z^-1) y = x (1 + c z^-1)
    den = np.zeros(n + 3)
    den[0] = 1
    den[1] = c
    den[n] -= g * (1 - b1) * c
    den[n + 1] -= g * ((1 - b1) + b1 * c)
    den[n + 2] -= g * b1
    y = signal.lfilter([1, c], den, x)
    fade = int(0.02 * SR)
    y[-fade:] *= np.linspace(1, 0, fade)
    return y


def body_ir(modes, seconds=0.35, seed=1):
    """A resonant body: the direct sound plus decaying modes (frequency, gain at its peak, decay in s)."""
    t = np.arange(int(seconds * SR)) / SR
    ir = np.zeros_like(t)
    ir[0] = 1.0
    r = det(seed)
    for f, a, d in modes:
        ir += a * 2 / (d * SR) * np.exp(-t / d) * np.sin(2 * np.pi * f * t + r.uniform(0, np.pi))
    return ir


DULCIMER_BODY = body_ir([(196, 0.9, 0.06), (290, 1.0, 0.05), (410, 0.8, 0.04), (620, 0.6, 0.03), (880, 0.4, 0.025), (1500, 0.25, 0.015), (2400, 0.15, 0.01)])
GUITAR_BODY = body_ir([(98, 1.2, 0.08), (196, 0.9, 0.06), (240, 0.7, 0.05), (380, 0.5, 0.04), (520, 0.3, 0.03)], seed=2)
HARP_BODY = body_ir([(260, 0.7, 0.05), (480, 0.6, 0.04), (950, 0.4, 0.03), (1800, 0.3, 0.02)], seed=3)


def dulcimer(f, length_beats, beat, seed, vel):
    """A mountain dulcimer note: the melody course is two strings a few cents apart (it shimmers), quill-plucked."""
    t60 = 1.0 + 0.45 * length_beats
    s = ks_string(f, t60 * 1.1, t60, 0.85, 0.11, seed)
    s += 0.8 * ks_string(f * 2 ** (2.5 / 1200), t60 * 1.1, t60 * 0.95, 0.82, 0.12, seed + 1)
    return vel * s


def bass(f, seed, vel):
    return vel * ks_string(f, 2.8, 2.6, 0.18, 0.22, seed)


def harp(f, seed, vel):
    return vel * ks_string(f, 1.2, 0.85, 0.8, 0.09, seed)


# The wood sound of the carols and the waltz (render_waltz(warm=False) keeps the waltz's earlier voices), measured
# against real recordings (docs/sound-and-haptics.md#how-the-wood-voices-were-checked): the same instruments, built
# closer to the real ones. The autoharp's strings are plucked dark (a low-passed pick, away from the bridge), the bass
# strings strummed too and weighted like a real strum, ringing for seconds through a body with strong low modes until
# the chord bar damps them; the dulcimer's melody string rings like a steel string until the next fret stops it, and
# its drones ring on. The guitar bass rings longer with more of its low-mid body.
def soft_attack(x, ms=6):
    n = int(ms / 1000 * SR)
    x[:n] *= np.linspace(0, 1, n) ** 1.5
    return x


def warm_bass(f, seed, vel):
    """The guitar's bass strings, thumbed: a round pluck (pluck_shape) whose fundamental carries, ringing 3.4 s."""
    return 0.22 * vel * soft_attack(ks_string(f, 3.6, 3.4, 0.3, 0.25, 0, excite=pluck_shape(0.25, 0.3, seed, 2000)), 12)


RING = 8.0  # the longest a string is left ringing, in seconds (by then it is about 50 dB down)
_rings = {}


def _ring(kind, f, seed, make):
    """One string's full ring, made once per pitch and pluck (four plucks per string: real plucks differ a little)."""
    key = (kind, round(f, 3), seed % 4)
    if key not in _rings:
        _rings[key] = make(f, seed % 4)
    return _rings[key]


def pluck_shape(pos, noise, seed, lp=None):
    """A pluck as the bridge feels it: the slope of a string pulled aside at `pos` (two levels, so the partials fall
    as 1/n with the pick position's notches, as a real pluck's do), plus a little of the pick's own noise (low-passed
    at `lp`). A function of the loop's length, for ks_string."""
    def shape(n):
        x = (np.arange(n) + 0.5) / n
        slope = np.where(x < pos, 1 / pos, -1 / (1 - pos))
        slope -= slope.mean()
        slope /= np.max(np.abs(slope))
        r = det(seed).uniform(-1, 1, n)
        if lp:
            r = signal.lfilter(*signal.butter(2, lp / (SR / 2)), r)
        r -= r.mean()
        r /= np.max(np.abs(r)) or 1
        return slope + noise * r
    return shape


def autoharp(f, seed):
    """An autoharp string: plucked a fifth of the way along (pluck_shape, its noise low-passed at 3.4 kHz), a long
    ring (14 s t60 for the lowest strings to 7 s for the highest)."""
    def make(f, variant):
        m = 69 + 12 * np.log2(f / 440)
        shape = pluck_shape(0.2, 0.8, variant * 7919 + int(f), 3400)
        s = ks_string(f, RING, float(np.interp(m, [43, 79], [14, 7])), 1.0, 0.2, variant, excite=shape)
        return float(np.interp(m, [43, 74], [1.0, 0.7])) * soft_attack(s, 4)
    return _ring("autoharp", f, seed, make)


def mountain_dulcimer(f, seed):
    """A mountain dulcimer course: two steel strings 2 cents apart, picked near the end (bright, as a real one is) and
    ringing long (8 s t60); the player's next fret or damping hand stops it (Ringing)."""
    def make(f, variant):
        s = ks_string(f, RING, 8.0, 1.12, 0.07, 0, excite=pluck_shape(0.07, 0.6, 40 + variant))
        s += 0.75 * ks_string(f * 2 ** (2 / 1200), RING, 7.8, 1.10, 0.07, 0, excite=pluck_shape(0.075, 0.6, 50 + variant))
        m = 69 + 12 * np.log2(f / 440)
        return float(np.interp(m, [62, 81], [1.0, 0.72])) * soft_attack(s, 4)  # the high frets a little softer
    return _ring("dulcimer", f, seed, make)


def radiating(ir, fc):
    """A body that radiates its lowest notes weakly, as a soundboard does below its first resonances: high-passed."""
    return signal.lfilter(*signal.butter(2, fc / (SR / 2), "high"), np.concatenate([ir, np.zeros(SR // 4)]))


AUTOHARP_BODY = radiating(body_ir([(110, 3.6, 0.12), (150, 4.8, 0.11), (210, 4.2, 0.10), (290, 3.9, 0.09), (400, 1.1, 0.07),
                                   (560, 0.9, 0.05), (800, 0.4, 0.03), (1400, 0.15, 0.02)], seconds=0.6, seed=4), 280)
FOLK_DULCIMER_BODY = radiating(DULCIMER_BODY, 330)


_TOUCH = signal.butter(1, 1500 / (SR / 2))


def pick_noise(level, lo, hi, ms):
    """The sound of the pick or nail itself, heard on a real recording as a short hiss at each pluck: noise band-passed
    lo-hi, dying over `ms`, at `level` of the string's first peak (Ringing(pick=...); each pluck its own noise)."""
    return {"level": level, "ms": ms, "band": signal.butter(2, [lo / (SR / 2), hi / (SR / 2)], "band")}


AUTOHARP_PICK = pick_noise(1.1, 2500, 9000, 14)  # a pick across steel strings: about 6 dB of hiss over the ring
DULCIMER_PICK = pick_noise(0.8, 3000, 10000, 9)  # a thin quill: about 5 dB (the real recording: 6)


class Ringing:
    """Plucked strings that ring on until something stops them, as on the real instruments: the same string (or
    course) plucked again, or, on the autoharp, a chord bar pressed that leaves the string out (`damp_at`: the times
    the chord changes and the pitch classes it leaves open). A stopped string dies in 45 to 85 ms, as under a felt pad
    or a finger. A harder pluck (`vel` above 1) is a little brighter as well as louder, a softer one a little darker,
    as a real pick or thumb is: the part of the ring above about 1.5 kHz is scaled by 1 + 2.5 (vel - 0.97)."""

    def __init__(self, voice, damp_at=(), pick=None):
        self.voice = voice
        self.damp_at = sorted(damp_at)
        self.pick = pick
        self.plucks = []

    def pluck(self, at, m, gain, pan, seed, vel=1.0, course=None):
        self.plucks.append((at, m, gain, pan, seed, vel, m if course is None else course))

    def render(self, track, end=None):
        by_course = {}
        for p in sorted(self.plucks):
            by_course.setdefault(p[6], []).append(p[0])
        for at, m, gain, pan, seed, vel, course in self.plucks:
            later = [t for t in by_course[course] if t > at + 1e-6]
            stop = min([at + RING - 0.1] + later[:1] + [t for t, keep in self.damp_at if t > at + 1e-6 and m % 12 not in keep][:1])
            if end is not None:
                stop = min(stop, end)
            ring = self.voice(hz(m), seed)
            damp = 0.045 + 0.04 * det(seed * 7 + 3).random()
            n = min(len(ring), int((stop - at + damp) * SR))
            note = ring[:n] * vel
            if self.pick:
                k = min(n, int(self.pick["ms"] * 4 / 1000 * SR))
                hiss = signal.lfilter(*self.pick["band"], det(seed * 11 + 5).normal(0, 1, k))
                hiss *= np.exp(-np.arange(k) / (self.pick["ms"] / 1000 * SR)) / (np.max(np.abs(hiss)) or 1)
                note[:k] += self.pick["level"] * vel * np.max(np.abs(ring[:960])) * hiss
            highs = note - signal.lfilter(*_TOUCH, note)
            note += 2.5 * (vel - 0.97) * highs
            fade = min(n, int(damp * SR))
            note[n - fade:] *= np.linspace(1, 0, fade)
            track.add(at, note, gain, pan)


def folk_room(mix):
    """The room the wood carols play in: a soft reverb that blends the ringing strings, a little low-mid weight and
    only the very top taken off (the instruments are dark enough by themselves now)."""
    mix = add_reverb(mix, reverb_ir(3.0, 2.0, 9, 4500), 0.28)
    mix = mix + 0.2 * signal.lfilter(*signal.butter(2, 320 / (SR / 2)), mix, axis=1)
    mix = signal.lfilter(*signal.butter(2, 7500 / (SR / 2)), mix, axis=1)
    return signal.lfilter(*signal.butter(2, 40 / (SR / 2), "high"), mix, axis=1)


def round_off(x, fc):
    """Takes the corners off a chip voice: a gentle two-pole low-pass at `fc`."""
    return signal.lfilter(*signal.butter(2, fc / (SR / 2)), x)


# ---------------------------------------------------------------------------------------------------- the fiddle
def fiddle(f, seconds, seed, vel, glide_from=None):
    """A bowed string: band-limited sawtooth (Helmholtz motion) with a slow bow attack, delayed vibrato, bow noise
    and a little pressure swell, shaped by violin body resonances afterwards (fiddle_body)."""
    n = int((seconds + 0.25) * SR)
    t = np.arange(n) / SR
    r = det(seed)
    vib = 1 + 0.0055 * np.sin(2 * np.pi * 5.4 * t + r.uniform(0, 6)) * np.clip((t - 0.25) / 0.35, 0, 1)
    freq = f * vib
    if glide_from:
        g = np.clip(t / 0.07, 0, 1)
        freq = freq * (glide_from / f) ** (1 - g)
    phase = 2 * np.pi * np.cumsum(freq) / SR
    out = np.zeros(n)
    k = 1
    while k * f < 9000:
        out += np.sin(k * phase) / k * (1.0 if k < 6 else 0.8)
        k += 1
    env = np.minimum(1, t / 0.14) ** 1.5
    env *= 0.85 + 0.15 * np.sin(np.pi * np.clip(t / max(seconds, 0.1), 0, 1))
    rel = np.clip((seconds + 0.18 - t) / 0.18, 0, 1)
    env *= rel
    noise = signal.lfilter(*signal.butter(2, [1500 / (SR / 2), 6000 / (SR / 2)], "band"), r.normal(0, 1, n))
    return vel * env * (out * 0.6 + noise * 0.035)


def fiddle_body(x):
    y = 0.35 * x
    for f, q, a in [(280, 6, 1.0), (460, 5, 0.9), (1050, 3, 0.5), (2600, 1.6, 0.9), (3600, 2.5, 0.4)]:
        b, a2 = signal.iirpeak(f, q, SR)
        y += a * signal.lfilter(b, a2, x)
    return signal.lfilter(*signal.butter(2, 7000 / (SR / 2)), y)


# --------------------------------------------------------------------------------------------------------- reverb
def reverb_ir(seconds, rt60, seed, bright=6000):
    """A stereo room: decorrelated noise with an exponential decay whose highs die faster, after a short predelay."""
    r = det(seed)
    n = int(seconds * SR)
    t = np.arange(n) / SR
    irs = []
    for ch in range(2):
        noise = r.normal(0, 1, n)
        lo = signal.lfilter(*signal.butter(2, 900 / (SR / 2)), noise) * np.exp(-6.9 * t / rt60)
        hi = signal.lfilter(*signal.butter(2, 900 / (SR / 2), "high"), noise) * np.exp(-6.9 * t / (rt60 * 0.6))
        ir = signal.lfilter(*signal.butter(1, bright / (SR / 2)), lo + hi)
        pre = int(0.018 * SR) + ch * 37
        ir = np.concatenate([np.zeros(pre), ir])[:n]
        irs.append(ir / np.sqrt(np.sum(ir ** 2)))
    return irs


def add_reverb(buf, irs, wet):
    out = buf.copy()
    for ch in range(2):
        out[ch] += wet * signal.fftconvolve(buf[ch], irs[ch])[: buf.shape[1]]
    return out


# --------------------------------------------------------------------------------------------------------- waltz
def render_waltz(score, passes=3, warm=True):
    loop = score["loop_seconds"]
    bar_s = loop / score["bars"]
    beat = bar_s / score["beats_per_bar"]
    total = loop * passes
    melody, strings, bassline, fid = Track(total), Track(total), Track(total), Track(total)
    if warm:  # the carols' wood voices (the shipped waltz, the owner's pick; warm=False renders the earlier voices)
        bar_down = [((p * score["bars"] + bar) * bar_s, {m % 12 for m in score["chord_tones"][ch]["harp"]})
                    for p in range(passes) for bar, ch in enumerate(score["chords"])]
        harp_strings, dulcimer_strings = Ringing(autoharp, bar_down, AUTOHARP_PICK), Ringing(mountain_dulcimer, pick=DULCIMER_PICK)

    def jitter(bar, i):
        return (det(bar * 31 + i * 7 + 1).random() - 0.5) * 0.018

    def vel(bar, i):
        return 0.86 + det(bar * 17 + i * 13 + 5).random() * 0.22

    def spread(i):  # a strum's pace, string to string: 8 to 13 ms, never quite the same twice
        return 0.008 + 0.005 * det(i * 13 + 7).random()

    for p in range(passes):
        for bar in range(score["bars"]):
            t = p * loop + bar * bar_s
            c = score["chord_tones"][score["chords"][bar]]
            if warm:
                bassline.add(t + jitter(bar, 0), warm_bass(hz(c["root"]), bar * 3 + 11, vel(bar, 0)), 0.72, -0.15)
            else:
                bassline.add(t + jitter(bar, 0), bass(hz(c["root"]), bar * 3 + 11, vel(bar, 0)), 0.5, -0.2)
            # the dulcimer's drone strings, brushed softly on the downbeat
            for k, m in enumerate([50, 57]):
                if warm:
                    dulcimer_strings.pluck(t + 0.012 * k + jitter(bar, 1), m, 0.05, 0.05, bar * 5 + k, course=("drone", k))
                else:
                    strings.add(t + 0.012 * k + jitter(bar, 1), ks_string(hz(m), 1.6, 1.4, 0.6, 0.13, bar * 5 + k), 0.035, 0.05)
            # autoharp strums on 2 and 3 (an upstroke on 3), strings 14 ms apart
            for b in (1, 2):
                if warm:  # with the bass strings: the chord's tones from G2 up
                    tones = [m for m in range(43, 75) if m % 12 in {x % 12 for x in c["harp"]}]
                    order = tones if b == 1 else tones[len(tones) // 2:][::-1]
                    for k, m in enumerate(order):
                        harp_strings.pluck(t + b * beat + k * spread(bar * 3 + b) + jitter(bar, b), m, 0.03 if b == 1 else 0.022, 0.35, bar * 97 + b * 13 + k, vel(bar, b + k))
                    continue
                order = c["harp"][2:] if b == 1 else c["harp"][2:][::-1]
                for k, m in enumerate(order):
                    pluck = harp(hz(m), bar * 97 + b * 13 + k, vel(bar, b + k))
                    strings.add(t + b * beat + k * 0.014 + jitter(bar, b), pluck, 0.05 if b == 1 else 0.04, 0.35)
            for i, (bt, m, ln) in enumerate(score["melody"][bar]):
                if warm:
                    dulcimer_strings.pluck(t + bt * beat + jitter(bar, i + 3), m, 0.57, 0.0, bar * 53 + i, vel(bar, i + 3), course="melody")
                    continue
                note = dulcimer(hz(m), ln, beat, bar * 53 + i, vel(bar, i + 3))
                melody.add(t + bt * beat + jitter(bar, i + 3), note, 0.42, 0.0)
            prev = None
            for i, (bt, m, ln) in enumerate(score["fiddle"].get(bar, [])):
                fid.add(t + bt * beat + 0.03, fiddle(hz(m), ln * beat * 0.97, bar * 71 + i, 0.9, prev), 1.0, -0.3)
                prev = hz(m)

    if warm:
        harp_strings.render(strings, total)
        dulcimer_strings.render(melody, total)
    mix = np.zeros_like(melody.buf)
    for tr, body in ((melody, FOLK_DULCIMER_BODY if warm else DULCIMER_BODY), (strings, AUTOHARP_BODY if warm else HARP_BODY), (bassline, GUITAR_BODY)):
        for ch in range(2):
            mix[ch] += signal.fftconvolve(tr.buf[ch], body)[: tr.buf.shape[1]]
    for ch in range(2):
        mix[ch] += 0.11 * fiddle_body(fid.buf[ch])
    if warm:
        return folk_room(mix)
    mix = add_reverb(mix, reverb_ir(2.2, 1.5, 9, 5500), 0.22)
    # a warm top: rolled off from 9 kHz
    mix = signal.lfilter(*signal.butter(2, 9000 / (SR / 2)), mix, axis=1)
    mix = signal.lfilter(*signal.butter(2, 45 / (SR / 2), "high"), mix, axis=1)
    return mix


# ---------------------------------------------------------------------------------------------------------- neon
def poly_blep(t, dt):
    dt = np.broadcast_to(dt, t.shape)
    out = np.zeros_like(t)
    m = t < dt
    x = t[m] / dt[m]
    out[m] = x + x - x * x - 1
    m2 = t > 1 - dt
    x = (t[m2] - 1) / dt[m2]
    out[m2] = x * x + x + x + 1
    return out


def pulse(f, seconds, duty, vibrato=0.0, glide_from=None):
    """A band-limited pulse wave (polyBLEP), optionally with delayed vibrato and a glide into the note."""
    n = int(seconds * SR)
    t = np.arange(n) / SR
    freq = np.full(n, f)
    if vibrato:
        freq *= 1 + vibrato * np.sin(2 * np.pi * 5.2 * t) * np.clip((t - 0.18) / 0.25, 0, 1)
    if glide_from:
        freq *= (glide_from / f) ** (1 - np.clip(t / 0.06, 0, 1))
    phase = np.cumsum(freq) / SR % 1.0
    dt = freq / SR
    naive = np.where(phase < duty, 1.0, -1.0)
    naive += poly_blep(phase, dt)
    naive -= poly_blep((phase - duty) % 1.0, dt)
    return naive - (2 * duty - 1)


def triangle(f, seconds):
    """The console's 32-step triangle: stepped, so it has that soft buzz."""
    n = int(seconds * SR)
    phase = (np.arange(n) * f / SR) % 1.0
    tri = 1 - 4 * np.abs(phase - 0.5)
    return np.round(tri * 7.5) / 7.5


def lfsr_noise(seconds, period, short=False, seed=1):
    """A 15-bit noise register clocked every `period` samples (short mode: the metallic 93-step loop)."""
    n = int(seconds * SR)
    steps = n // period + 2
    reg = 1 + seed
    bits = np.empty(steps)
    tap = 6 if short else 1
    for i in range(steps):
        fb = (reg & 1) ^ ((reg >> tap) & 1)
        reg = (reg >> 1) | (fb << 14)
        bits[i] = 1.0 if reg & 1 else -1.0
    return np.repeat(bits, period)[:n]


def adsr(n, attack, release_at, release, peak=1.0):
    t = np.arange(n) / SR
    env = np.minimum(1, t / max(attack, 1e-4))
    env *= np.clip((release_at + release - t) / release, 0, 1) ** 2
    return env * peak


def render_night(score, passes=3):
    loop = score["loop_seconds"]
    bar_s = loop / score["bars"]
    beat = bar_s / score["beats_per_bar"]
    total = loop * passes
    dry, echo_send, pad_bus = Track(total), Track(total), Track(total)

    for p in range(passes):
        for bar in range(score["bars"]):
            t = p * loop + bar * bar_s
            c = score["chord_tones"][score["chords"][bar]]
            # bass: stepped triangle, octave bounce in eighths
            for e in range(8):
                ln = beat / 2 * 0.72
                n = triangle(hz(c["root"] + (12 if e % 2 else 0)), ln + 0.03)
                dry.add(t + e * beat / 2, n * adsr(len(n), 0.004, ln, 0.03), 0.30, 0.0)
            # arpeggio: 12.5% pulse sixteenths through the echo, a little left of centre
            for x in range(16):
                ln = beat / 4 * 0.6
                n = pulse(hz(c["arp"][x % 4]), ln + 0.03, 0.125)
                note = n * adsr(len(n), 0.003, ln, 0.025)
                dry.add(t + x * beat / 4, note, 0.035, -0.35)
                echo_send.add(t + x * beat / 4, note, 0.03, -0.35)
            # in the rest bars a high 25% sparkle answers on the off-beats, all echo
            if score["lead_bars"][bar] is None:
                for x in (2, 6, 10, 14):
                    ln = beat / 4 * 0.7
                    n = pulse(hz(c["arp"][(x // 2) % 4] + 12), ln + 0.03, 0.25)
                    echo_send.add(t + x * beat / 4, n * adsr(len(n), 0.003, ln, 0.04), 0.04, 0.4)
            # pad: two 50%/30% pulses a few cents apart per chord tone, slow in and out, low-passed below
            for k, m in enumerate(c["pad"]):
                for cents, duty in ((-6, 0.5), (6, 0.3)):
                    n = pulse(hz(m) * 2 ** (cents / 1200), bar_s + 0.4, duty)
                    pad_bus.add(t, n * adsr(len(n), 0.35, bar_s - 0.1, 0.45), 0.018, -0.5 + k / 3)
            # drums: kick on 1 and 3, noise snare on 2 and 4, short-mode hats on the off-beats
            for b in (0, 2):
                ln = 0.16
                tt = np.arange(int(ln * SR)) / SR
                kick = np.sin(2 * np.pi * np.cumsum(45 + 95 * np.exp(-tt / 0.03)) / SR) * np.exp(-tt / 0.06)
                dry.add(t + b * beat, kick, 0.38, 0.0)
            for b in (1, 3):
                n = lfsr_noise(0.12, 12, seed=bar * 4 + b)
                tone = triangle(hz(50), 0.12)
                env = np.exp(-np.arange(len(n)) / SR / 0.04)
                dry.add(t + b * beat, (0.7 * n + 0.5 * tone) * env, 0.07, 0.1)
            for e in range(1, 8, 2):
                n = lfsr_noise(0.04, 3, short=True, seed=bar * 8 + e)
                env = np.exp(-np.arange(len(n)) / SR / 0.012)
                dry.add(t + e * beat / 2, n * env, 0.045, 0.3)
            # lead: 25% pulse with vibrato and glides, an octave-down 50% layer under it
            li = score["lead_bars"][bar]
            if li is not None:
                prev = None
                for bt, m, ln in score["lead"][li]:
                    dur = ln * beat * 0.92
                    n = pulse(hz(m), dur + 0.08, 0.25, vibrato=0.006, glide_from=prev)
                    lay = pulse(hz(m - 12), dur + 0.08, 0.5, vibrato=0.006, glide_from=prev / 2 if prev else None)
                    env = adsr(len(n), 0.006, dur, 0.06)
                    note = (n + 0.35 * lay) * env
                    dry.add(t + bt * beat, note, 0.075, 0.1)
                    echo_send.add(t + bt * beat, note, 0.05, 0.1)
                    prev = hz(m)

    # ping-pong echo, dotted eighth, its repeats darker
    d = int(round(beat * 0.75 * SR))
    wet = np.zeros_like(echo_send.buf)
    src = echo_send.buf.sum(axis=0)
    src = signal.lfilter(*signal.butter(1, 2600 / (SR / 2)), src)
    level = 1.0
    for k in range(1, 7):
        level *= 0.42
        shifted = np.zeros(src.shape)
        shifted[k * d:] = src[: -k * d]
        wet[k % 2] += level * shifted
        src = signal.lfilter(*signal.butter(1, 3400 / (SR / 2)), src)
    pad = signal.lfilter(*signal.butter(2, 1800 / (SR / 2)), pad_bus.buf, axis=1)
    mix = dry.buf + wet + pad
    mix = add_reverb(mix, reverb_ir(1.6, 0.9, 21, 7000), 0.12)
    mix = signal.lfilter(*signal.butter(2, 9000 / (SR / 2)), mix, axis=1)
    mix = signal.lfilter(*signal.butter(2, 30 / (SR / 2), "high"), mix, axis=1)
    return mix


# ------------------------------------------------------------------------------------------------------------ carols
# The carols (carols.py) are played through, not looped: one render from the intro to the last chord's ring, faded at
# the very end. Each is arranged in both styles from the same notes, with the theme tunes' own instruments.
NAMES = {"C": 0, "C#": 1, "D": 2, "D#": 3, "E": 4, "F": 5, "F#": 6, "G": 7, "G#": 8, "A": 9, "A#": 10, "B": 11}
TAIL = 4.0  # seconds after the last note: the ring and the reverb, faded out over its last part


def chord(name):
    """A chord's root (in the bass's octave) and its tones by range: autoharp strings, arpeggio and pad."""
    root = name[:2] if name[1:2] == "#" else name[:1]
    kind = name[len(root):]
    steps = {"": [0, 4, 7], "m": [0, 3, 7], "7": [0, 4, 7, 10]}[kind]
    pcs = {(NAMES[root] + s) % 12 for s in steps}

    def between(lo, hi):
        return [m for m in range(lo, hi + 1) if m % 12 in pcs]

    return {
        "root": next(m for m in range(38, 50) if m % 12 == NAMES[root]),
        "fifth": next(m for m in range(43, 57) if m % 12 == (NAMES[root] + 7) % 12),
        "harp": between(55, 79),
        "strum": between(43, 74),
        "arp": between(64, 81)[:4],
        "pad": between(55, 67)[-4:],
    }


def carol_notes(c):
    """The melody as (unit, midi, units) from the intro's end, every pass, and the length of one pass in units."""
    notes, at = [], 0.0
    for _ in range(c["passes"]):
        for m, ln in c["melody"]:
            if m is not None:
                notes.append((c["intro"] + at, m, ln))
            at += ln
    return notes, at / c["passes"]


def carol_chord_at(c, unit, pass_len):
    """The chord sounding at a unit from the start (the first chord through the intro; each pass repeats the chart)."""
    u = max(0.0, unit - c["intro"]) % pass_len
    name = c["chords"][0][1]
    for at, ch in c["chords"]:
        if at <= u + 1e-9:
            name = ch
    return name


def counter_line(c, pass_len, lo, hi):
    """Our own counter-line: from `counter_from`, one long note per chord, the chord tone nearest the last one."""
    out, prev = [], (lo + hi) // 2
    end = c["intro"] + pass_len * c["passes"]
    starts = sorted({c["intro"] + p * pass_len + at for p in range(c["passes"]) for at, _ in c["chords"]} | {end})
    for a, b in zip(starts, starts[1:]):
        if a < c["intro"] + c["counter_from"]:
            continue
        pcs = {t % 12 for t in chord(carol_chord_at(c, a, pass_len))["harp"]}
        tones = [m for m in range(lo, hi + 1) if m % 12 in pcs]
        m = min(tones, key=lambda t: (abs(t - prev), t))
        out.append((a, m, b - a))
        prev = m
    return out


def sleigh_bell(seed, gain=1.0):
    """A shake of small bells: a few short bursts of inharmonic metal partials over a breath of high noise."""
    r = det(seed)
    n = int(0.16 * SR)
    t = np.arange(n) / SR
    out = np.zeros(n)
    for k in range(3):
        at = int((k * 0.018 + r.uniform(0, 0.006)) * SR)
        tt = t[: n - at]
        hit = sum(np.sin(2 * np.pi * f * r.uniform(0.98, 1.02) * tt + r.uniform(0, 6)) for f in (3900, 5300, 6600, 7400))
        out[at:] += (0.6 if k else 1.0) * hit * np.exp(-tt / 0.03)
    out += 0.4 * signal.lfilter(*signal.butter(2, 6000 / (SR / 2), "high"), r.normal(0, 1, n)) * np.exp(-t / 0.04)
    return gain * out / 4


def render_carol_folk(c):
    """Wood: the dulcimer sings the tune over its drones, the guitar bass and the autoharp; the fiddle's counter-line and
    (Jingle Bells) sleigh bells join on the second pass. The strings ring on until stopped (Ringing)."""
    u = c["unit"]
    notes, pass_len = carol_notes(c)
    end = c["intro"] + pass_len * c["passes"]
    total = end * u + TAIL
    melody, harp_bus, bassline, fid, bells = (Track(total) for _ in range(5))
    changes = sorted({(c["intro"] + p * pass_len + at) * u for p in range(c["passes"]) for at, _ in c["chords"]})
    bar_down = [(t, {m % 12 for m in chord(carol_chord_at(c, t / u + 1e-6, pass_len))["strum"]}) for t in changes]
    harp_strings = Ringing(autoharp, bar_down, AUTOHARP_PICK)
    dulcimer = Ringing(mountain_dulcimer, pick=DULCIMER_PICK)

    def jitter(i):
        return (det(i * 31 + 1).random() - 0.5) * 0.018

    def vel(i):
        return 0.86 + det(i * 17 + 5).random() * 0.22

    def spread(i):  # a strum's pace, string to string: 8 to 13 ms, never quite the same twice
        return 0.008 + 0.005 * det(i * 13 + 7).random()

    bar = c["bar"]
    for b in range(int(np.ceil(end / bar))):
        t0 = b * bar
        for k, m in enumerate(c["drone"]):  # the drones, brushed on each downbeat, ringing on to the next
            dulcimer.pluck(t0 * u + 0.012 * k + jitter(b), m, 0.05, 0.05, b * 5 + k, course=("drone", k))
        for beat in range(bar):
            at = t0 + beat
            if at >= end:
                break
            ch = chord(carol_chord_at(c, at, pass_len))
            i = b * 16 + beat
            if c["feel"] == "lilt":  # 6/8: bass on 1 and 4, the autoharp picked string by string on every eighth
                if beat in (0, 3):
                    bassline.add(at * u + jitter(i), warm_bass(hz(ch["root"] if beat == 0 else ch["fifth"]), i + 11, vel(i) * (1 if beat == 0 else 0.7)), 0.72, -0.15)
                if beat == 0:  # the chord's low strings, brushed with the thumb as the bar goes down
                    for k, m in enumerate(ch["strum"][:3]):
                        harp_strings.pluck(at * u + k * 0.012 + jitter(i), m, 0.03, 0.35, i * 7 + k, vel(i + k))
                strings_up = ch["harp"][1:6]
                m = strings_up[[0, 2, 3, 4, 3, 2][beat] % len(strings_up)]
                harp_strings.pluck(at * u + jitter(i + 1), m, 0.05, 0.35, i * 7 + 3, vel(i + 1))
            else:  # 4/4: bass on 1 and 3 (root, fifth), autoharp strums on 2 and 4 (an upstroke on 4)
                if beat in (0, 2):
                    bassline.add(at * u + jitter(i), warm_bass(hz(ch["root"] if beat == 0 else ch["fifth"]), i + 11, vel(i)), 0.72, -0.15)
                else:  # a down-strum from the bass strings up; the upstroke catches only the upper half
                    order = ch["strum"] if beat == 1 else ch["strum"][len(ch["strum"]) // 2:][::-1]
                    for k, m in enumerate(order):
                        harp_strings.pluck(at * u + k * spread(i) + jitter(i), m, 0.03 if beat == 1 else 0.022, 0.35, i * 97 + k, vel(i + k))
                if c["bells"] and at >= c["intro"] + c["counter_from"]:
                    bells.add(at * u + jitter(i + 2), sleigh_bell(i, 1.0 if beat % 2 else 0.6), 0.03, 0.45)
    # the last chord, strummed once more and left to ring
    last = chord(carol_chord_at(c, end - 0.01, pass_len))
    bassline.add(end * u, warm_bass(hz(last["root"]), 7, 0.9), 0.72, -0.15)
    for k, m in enumerate(last["strum"]):
        harp_strings.pluck(end * u + k * 0.03, m, 0.03, 0.35, 900 + k, 0.9)
    for i, (at, m, ln) in enumerate(notes):
        dulcimer.pluck(at * u + jitter(i + 3), m, 0.57, 0.0, i * 53, vel(i + 3), course="melody")
    harp_strings.render(harp_bus, total)
    dulcimer.render(melody, total)
    prev = None
    for i, (at, m, ln) in enumerate(counter_line(c, pass_len, 57, 69)):
        fid.add(at * u + 0.03, fiddle(hz(m), ln * u * 0.97, i * 71, 0.8, prev), 1.0, -0.3)
        prev = hz(m)

    mix = np.zeros_like(melody.buf)
    for tr, body in ((melody, FOLK_DULCIMER_BODY), (harp_bus, AUTOHARP_BODY), (bassline, GUITAR_BODY)):
        for ch_ in range(2):
            mix[ch_] += signal.fftconvolve(tr.buf[ch_], body)[: tr.buf.shape[1]]
    for ch_ in range(2):
        mix[ch_] += 0.09 * fiddle_body(fid.buf[ch_])
    mix += signal.lfilter(*signal.butter(2, 7000 / (SR / 2)), bells.buf, axis=1)
    mix = folk_room(mix)
    return mix[:, : int(round(total * SR))]


def render_carol_arcade(c):
    """Neon: a pulse lead (with its soft octave layer) through the ping-pong echo, the stepped-triangle bass and a thin
    pulse arpeggio; the pad, the drums and (Jingle Bells) noise-register sleigh bells join on the second pass. Silent
    Night keeps no drums, only a soft hat. Rounded for a fuller sound: wider pulses with their corners filtered off, the
    lead doubled a few cents sharp, a weighty filtered triangle bass, softer noise, and more room."""
    u = c["unit"]
    notes, pass_len = carol_notes(c)
    end = c["intro"] + pass_len * c["passes"]
    total = end * u + TAIL
    dry, echo_send, pad_bus = Track(total), Track(total), Track(total)
    second = c["intro"] + c["counter_from"]
    bar = c["bar"]
    lilt = c["feel"] == "lilt"
    for b in range(int(np.ceil(end / bar))):
        for beat in range(bar):
            at = b * bar + beat
            if at >= end:
                break
            ch = chord(carol_chord_at(c, at, pass_len))
            t = at * u
            # bass: lilt plays root and fifth on 1 and 4; march an octave bounce in eighths
            if lilt:
                if beat in (0, 3):
                    ln = 3 * u * 0.85
                    n = round_off(triangle(hz(ch["root"] + 12 if beat == 0 else ch["fifth"]), ln + 0.12), 1100)
                    dry.add(t, n * adsr(len(n), 0.008, ln, 0.12), 0.29, 0.0)
            else:
                for e in range(2):
                    ln = u / 2 * 0.72
                    n = round_off(triangle(hz(ch["root"] + (12 if e else 0)), ln + 0.06), 1100)
                    dry.add(t + e * u / 2, n * adsr(len(n), 0.006, ln, 0.05), 0.29, 0.0)
            # arpeggio: 12.5% pulse, an eighth each (lilt: one per unit, up and back)
            steps = [(0, 0)] if lilt else [(0, 0), (0.5, 1)]
            for off, k in steps:
                idx = ([0, 1, 2, 3, 2, 1][beat] if lilt else (beat * 2 + k)) % len(ch["arp"])
                ln = (u if lilt else u / 2) * 0.6
                n = round_off(pulse(hz(ch["arp"][idx]), ln + 0.06, 0.3), 2400)
                note = n * adsr(len(n), 0.006, ln, 0.06)
                dry.add(t + off * u, note, 0.026, -0.35)
                echo_send.add(t + off * u, note, 0.026, -0.35)
            if at >= second:
                # drums: march only; kick on 1 and 3, noise snare on 2 and 4, hats on the off-beats; lilt a soft hat
                if lilt:
                    if beat in (0, 3):
                        n = lfsr_noise(0.04, 3, short=True, seed=at)
                        dry.add(t, round_off(n, 5000) * np.exp(-np.arange(len(n)) / SR / 0.01), 0.02, 0.3)
                else:
                    if beat % 2 == 0:
                        tt = np.arange(int(0.16 * SR)) / SR
                        kick = np.sin(2 * np.pi * np.cumsum(45 + 95 * np.exp(-tt / 0.03)) / SR) * np.exp(-tt / 0.06)
                        dry.add(t, kick, 0.3, 0.0)
                    else:
                        n = lfsr_noise(0.12, 12, seed=at)
                        tone = triangle(hz(50), 0.12)
                        dry.add(t, round_off(0.7 * n + 0.5 * tone, 4000) * np.exp(-np.arange(len(n)) / SR / 0.04), 0.035, 0.1)
                    n = lfsr_noise(0.04, 3, short=True, seed=at * 3)
                    dry.add(t + u / 2, round_off(n, 5000) * np.exp(-np.arange(len(n)) / SR / 0.012), 0.022, 0.3)
                    if c["bells"]:  # sleigh bells: a short-mode noise shake on every eighth
                        for e in range(2):
                            n = lfsr_noise(0.07, 2, short=True, seed=at * 5 + e)
                            env = np.exp(-np.arange(len(n)) / SR / 0.025)
                            dry.add(t + e * u / 2, round_off(n, 6000) * env, 0.02 if e == 0 else 0.014, 0.45)
    # pad: two pulses a few cents apart per chord tone, from the second pass, swelling with each chord
    for at, m, ln in counter_line(c, pass_len, 55, 67):
        for k, tone in enumerate(chord(carol_chord_at(c, at, pass_len))["pad"]):
            for cents, duty in ((-6, 0.5), (6, 0.42)):
                n = pulse(hz(tone) * 2 ** (cents / 1200), ln * u + 0.4, duty)
                pad_bus.add(at * u, n * adsr(len(n), 0.35, ln * u - 0.1, 0.45), 0.015, -0.5 + k / 3)
    prev = None
    for at, m, ln in notes:
        dur = ln * u * 0.92
        n = pulse(hz(m), dur + 0.16, 0.38, vibrato=0.006, glide_from=prev)
        n += 0.5 * pulse(hz(m) * 2 ** (7 / 1200), dur + 0.16, 0.45, vibrato=0.006, glide_from=prev * 2 ** (7 / 1200) if prev else None)
        lay = pulse(hz(m - 12), dur + 0.16, 0.5, vibrato=0.006, glide_from=prev / 2 if prev else None)
        note = round_off(n + 0.4 * lay, 3000) * adsr(len(n), 0.015, dur, 0.14)
        dry.add(at * u, note, 0.075, 0.1)
        echo_send.add(at * u, note, 0.05, 0.1)
        prev = hz(m)
    # the last chord, an arpeggio rising and held
    last = chord(carol_chord_at(c, end - 0.01, pass_len))
    for k, m in enumerate(last["arp"]):
        n = round_off(pulse(hz(m), 2.2 - k * 0.08, 0.3), 2400)
        dry.add(end * u + k * 0.09, n * adsr(len(n), 0.004, 1.6 - k * 0.08, 0.5), 0.04, -0.35 + k * 0.2)
        echo_send.add(end * u + k * 0.09, n * adsr(len(n), 0.004, 1.6 - k * 0.08, 0.5), 0.03, 0.0)
    n = round_off(triangle(hz(last["root"]), 2.4), 1100)
    dry.add(end * u, n * adsr(len(n), 0.008, 1.8, 0.5), 0.29, 0.0)

    d = int(round(u * (1.0 if lilt else 0.75) * SR))
    wet = np.zeros_like(echo_send.buf)
    src = signal.lfilter(*signal.butter(1, 2600 / (SR / 2)), echo_send.buf.sum(axis=0))
    level = 1.0
    for k in range(1, 7):
        level *= 0.42
        shifted = np.zeros(src.shape)
        shifted[k * d:] = src[: -k * d]
        wet[k % 2] += level * shifted
        src = signal.lfilter(*signal.butter(1, 3400 / (SR / 2)), src)
    pad = signal.lfilter(*signal.butter(2, 1800 / (SR / 2)), pad_bus.buf, axis=1)
    mix = dry.buf + wet + pad
    mix = add_reverb(mix, reverb_ir(2.2, 1.4, 21, 4500), 0.24)
    mix = signal.lfilter(*signal.butter(2, 6500 / (SR / 2)), mix, axis=1)
    mix = signal.lfilter(*signal.butter(2, 30 / (SR / 2), "high"), mix, axis=1)
    return mix[:, : int(round(total * SR))]


# ------------------------------------------------------------------------------------------------- loudness + I/O
def lufs(x):
    """Integrated loudness (ITU-R BS.1770: K-weighting, 400 ms blocks, absolute and relative gates)."""
    b1, a1 = [1.53512485958697, -2.69169618940638, 1.19839281085285], [1.0, -1.69065929318241, 0.73248077421585]
    b2, a2 = [1.0, -2.0, 1.0], [1.0, -1.99004745483398, 0.99007225036621]
    if SR != 48000:
        raise ValueError("K-weighting coefficients are for 48 kHz")
    k = signal.lfilter(b2, a2, signal.lfilter(b1, a1, x, axis=1), axis=1)
    block, hop = int(0.4 * SR), int(0.1 * SR)
    ms = np.array([np.sum(np.mean(k[:, i:i + block] ** 2, axis=1)) for i in range(0, k.shape[1] - block, hop)])
    loud = -0.691 + 10 * np.log10(ms + 1e-12)
    g = ms[loud > -70]
    rel = -0.691 + 10 * np.log10(g.mean()) - 10
    g = g[(-0.691 + 10 * np.log10(g + 1e-12)) > rel]
    return -0.691 + 10 * np.log10(g.mean())


def cut_loop(mix, loop):
    """The second pass, with PAD seconds of the periodic signal on each side (wrapped from the loop itself)."""
    n = int(round(loop * SR))
    one = mix[:, n:2 * n]
    p = int(round(PAD * SR))
    return np.concatenate([one[:, -p:], one, one[:, :p]], axis=1), one


def write_wav(path, x):
    pcm = (np.clip(x, -1, 1) * 32767).astype("<i2").T.copy()
    with wave.open(path, "wb") as w:
        w.setnchannels(2)
        w.setsampwidth(2)
        w.setframerate(SR)
        w.writeframes(pcm.tobytes())


def encode(wav, out_base, opus=OPUS_KBPS, aac=AAC_KBPS):
    ff = ["ffmpeg", "-loglevel", "error", "-y", "-i", wav, "-map_metadata", "-1", "-fflags", "+bitexact"]
    subprocess.run(ff + ["-c:a", "libopus", "-b:a", f"{opus}k", "-vbr", "on", "-flags", "+bitexact", out_base + ".ogg"], check=True)
    subprocess.run(ff + ["-c:a", "aac", "-b:a", f"{aac}k", "-flags", "+bitexact", "-movflags", "+faststart", out_base + ".m4a"], check=True)


def decoded(path):
    raw = subprocess.run(["ffmpeg", "-loglevel", "error", "-i", path, "-f", "f32le", "-ac", "2", "-ar", str(SR), "-"],
                         check=True, capture_output=True).stdout
    return np.frombuffer(raw, "<f4").reshape(-1, 2).T


def seam(base, loop):
    """The point (seconds into the file) where both decoded formats repeat most exactly one loop later."""
    files = [decoded(base + ext) for ext in (".ogg", ".m4a")]
    n = int(round(loop * SR))
    best = None
    for off in np.arange(0.1, 2 * PAD - 0.1, 0.005):
        s = int(round(off * SR))
        err = max(np.abs(x[:, s - 16:s + 16] - x[:, s + n - 16:s + n + 16]).max() for x in files)
        if best is None or err < best[0] - 1e-9:
            best = (err, round(float(off), 3))
    return best


def write_seams(module, seams):
    text = open(module).read()
    for name, at in seams.items():
        text, count = re.subn(rf"('{name}': )[0-9.]+(,? // seam)", rf"\g<1>{at}\g<2>", text)
        if count != 1:
            raise SystemExit(f"hoss-music.js has no seam line for {name}")
    open(module, "w").write(text)


def render_carols(out, keep_wav, report):
    """Each carol in both styles: normalized like the tunes, its last seconds faded to silence, no loop points."""
    for carol in CAROLS:
        for style, render in (("folk", render_carol_folk), ("arcade", render_carol_arcade)):
            name = f"{carol['title']}-{style}"
            mix = render(carol)
            fade = int(2.5 * SR)
            mix[:, -fade:] *= np.linspace(1, 0, fade) ** 2
            mix *= 10 ** ((LOUDNESS - lufs(mix)) / 20)
            if np.max(np.abs(mix)) > 0.89:
                mix = np.tanh(mix / 0.89) * 0.89
            with tempfile.TemporaryDirectory() as tmp:
                wav = os.path.join(keep_wav or tmp, name + ".wav")
                write_wav(wav, mix)
                encode(wav, os.path.join(out, name), CAROL_OPUS_KBPS, CAROL_AAC_KBPS)
            report[name] = {
                "seconds": round(mix.shape[1] / SR, 2),
                "lufs": round(lufs(mix), 1),
                "peak": round(float(np.max(np.abs(mix))), 3),
                "ogg": os.path.getsize(os.path.join(out, name + ".ogg")),
                "m4a": os.path.getsize(os.path.join(out, name + ".m4a")),
            }


def main():
    """python3 tools/music/render.py [--tunes | --carols] [out_dir]: both by default."""
    root = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
    args = [a for a in sys.argv[1:] if not a.startswith("--")]
    only = {a for a in sys.argv[1:] if a.startswith("--")}
    out = args[0] if args else os.path.join(root, "src", "Hoss.Ui", "wwwroot", "music")
    keep_wav = os.environ.get("KEEP_WAV")
    os.makedirs(out, exist_ok=True)
    report = {}
    seams = {}
    if "--tunes" not in only:
        render_carols(out, keep_wav, report)
    for score, render in ((WALTZ, render_waltz), (NIGHT, render_night)) if "--carols" not in only else ():
        mix = render(score)
        file, one = cut_loop(mix, score["loop_seconds"])
        gain = 10 ** ((LOUDNESS - lufs(one)) / 20)
        file *= gain
        peak = np.max(np.abs(file))
        if peak > 0.89:  # about -1 dBFS: soft-limit only the rare peak
            file = np.tanh(file / 0.89) * 0.89
        with tempfile.TemporaryDirectory() as tmp:
            wav = os.path.join(keep_wav or tmp, score["name"] + ".wav")
            write_wav(wav, file)
            encode(wav, os.path.join(out, score["name"]))
        err, at = seam(os.path.join(out, score["name"]), score["loop_seconds"])
        seams[score["name"]] = at
        report[score["name"]] = {
            "seam": at,
            "seamError": round(float(err), 4),
            "loopSeconds": score["loop_seconds"],
            "padSeconds": PAD,
            "lufs": round(lufs(file[:, int(PAD * SR):-int(PAD * SR)]), 1),
            "ogg": os.path.getsize(os.path.join(out, score["name"] + ".ogg")),
            "m4a": os.path.getsize(os.path.join(out, score["name"] + ".m4a")),
        }
    if not args and seams:  # the shipped files: keep the module's loop points in step
        write_seams(os.path.join(root, "src", "Hoss.Ui", "wwwroot", "hoss-music.js"), seams)
    print(json.dumps(report, indent=2))


if __name__ == "__main__":
    main()
