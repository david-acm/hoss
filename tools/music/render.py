"""Renders Hoss's two background loops from scores.py into seamless, compressed files.

    python3 tools/music/render.py [out_dir]          (default: src/Hoss.Ui/wwwroot/music)

Needs numpy and scipy (pip, in a scratch venv; nothing here is a dependency of the app) and ffmpeg with libopus and
its built-in AAC encoder. Every sound is synthesized here: plucked strings and the fiddle by physical modelling
(Karplus-Strong waveguides with tuned fractional delay, pick position and a resonant body; a bowed sawtooth with
vibrato through violin body resonances), the neon voices as band-limited pulse and stepped-triangle waves and a
15-bit noise register. No samples, no recordings, no borrowed tunes: our own work (docs/sound-and-haptics.md).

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
from scores import NIGHT, WALTZ  # noqa: E402

SR = 48000
PAD = 0.5
LOUDNESS = -16.0  # LUFS of the files; hoss-music.js sets the playing level
OPUS_KBPS = 64
AAC_KBPS = 96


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
    (`bright` 0..1: how fast the highs die) and a pick-position comb on the excitation."""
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
def render_waltz(score, passes=3):
    loop = score["loop_seconds"]
    bar_s = loop / score["bars"]
    beat = bar_s / score["beats_per_bar"]
    total = loop * passes
    melody, strings, bassline, fid = Track(total), Track(total), Track(total), Track(total)

    def jitter(bar, i):
        return (det(bar * 31 + i * 7 + 1).random() - 0.5) * 0.018

    def vel(bar, i):
        return 0.86 + det(bar * 17 + i * 13 + 5).random() * 0.22

    for p in range(passes):
        for bar in range(score["bars"]):
            t = p * loop + bar * bar_s
            c = score["chord_tones"][score["chords"][bar]]
            bassline.add(t + jitter(bar, 0), bass(hz(c["root"]), bar * 3 + 11, vel(bar, 0)), 0.5, -0.2)
            # the dulcimer's drone strings, brushed softly on the downbeat
            for k, m in enumerate([50, 57]):
                strings.add(t + 0.012 * k + jitter(bar, 1), ks_string(hz(m), 1.6, 1.4, 0.6, 0.13, bar * 5 + k), 0.035, 0.05)
            # autoharp strums on 2 and 3 (an upstroke on 3), strings 14 ms apart
            for b in (1, 2):
                order = c["harp"][2:] if b == 1 else c["harp"][2:][::-1]
                for k, m in enumerate(order):
                    strings.add(t + b * beat + k * 0.014 + jitter(bar, b), harp(hz(m), bar * 97 + b * 13 + k, vel(bar, b + k)), 0.05 if b == 1 else 0.04, 0.35)
            for i, (bt, m, ln) in enumerate(score["melody"][bar]):
                melody.add(t + bt * beat + jitter(bar, i + 3), dulcimer(hz(m), ln, beat, bar * 53 + i, vel(bar, i + 3)), 0.42, 0.0)
            prev = None
            for i, (bt, m, ln) in enumerate(score["fiddle"].get(bar, [])):
                fid.add(t + bt * beat + 0.03, fiddle(hz(m), ln * beat * 0.97, bar * 71 + i, 0.9, prev), 1.0, -0.3)
                prev = hz(m)

    mix = np.zeros_like(melody.buf)
    for tr, body in ((melody, DULCIMER_BODY), (strings, HARP_BODY), (bassline, GUITAR_BODY)):
        for ch in range(2):
            mix[ch] += signal.fftconvolve(tr.buf[ch], body)[: tr.buf.shape[1]]
    for ch in range(2):
        mix[ch] += 0.11 * fiddle_body(fid.buf[ch])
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


def encode(wav, out_base):
    ff = ["ffmpeg", "-loglevel", "error", "-y", "-i", wav, "-map_metadata", "-1", "-fflags", "+bitexact"]
    subprocess.run(ff + ["-c:a", "libopus", "-b:a", f"{OPUS_KBPS}k", "-vbr", "on", "-flags", "+bitexact", out_base + ".ogg"], check=True)
    subprocess.run(ff + ["-c:a", "aac", "-b:a", f"{AAC_KBPS}k", "-flags", "+bitexact", "-movflags", "+faststart", out_base + ".m4a"], check=True)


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


def main():
    root = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
    out = sys.argv[1] if len(sys.argv) > 1 else os.path.join(root, "src", "Hoss.Ui", "wwwroot", "music")
    keep_wav = os.environ.get("KEEP_WAV")
    os.makedirs(out, exist_ok=True)
    report = {}
    seams = {}
    for score, render in ((WALTZ, render_waltz), (NIGHT, render_night)):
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
    if not sys.argv[1:]:  # the shipped files: keep the module's loop points in step
        write_seams(os.path.join(root, "src", "Hoss.Ui", "wwwroot", "hoss-music.js"), seams)
    print(json.dumps(report, indent=2))


if __name__ == "__main__":
    main()
