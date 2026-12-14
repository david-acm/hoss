"""The two tunes, as notes. Both melodies are our own, written for Hoss (no traditional or borrowed tune).

A note is (beat, midi, beats): its start within the bar, its pitch (60 = middle C) and its length in beats.
Every pass of a loop is the same, so the loop cut from the second pass repeats without a seam (render.py).
"""

# ---------------------------------------------------------------------------------------------------------------
# Wood: "Brass Rail Waltz". D major, 3/4, 16 bars. Mountain dulcimer melody over its drone strings, a low guitar
# bass on 1, autoharp strums on 2 and 3; a fiddle joins for the second eight bars with a counter-line.
# The loop is exactly 32.75 s (16 bars of 2.046875 s, about 88 bpm), a whole number of samples at 44.1 and 48 kHz.
# ---------------------------------------------------------------------------------------------------------------
WALTZ = {
    "name": "brass-rail-waltz",
    "loop_seconds": 32.75,
    "bars": 16,
    "beats_per_bar": 3,
    "chords": ["D", "D", "G", "D", "Bm", "G", "A", "A", "D", "D", "G", "D", "G", "A", "D", "D"],
    # chord: bass root and the autoharp's strings (two octaves of chord tones)
    "chord_tones": {
        "D": {"root": 38, "harp": [57, 62, 66, 69, 74, 78]},
        "G": {"root": 43, "harp": [55, 59, 62, 67, 71, 74]},
        "A": {"root": 45, "harp": [57, 61, 64, 69, 73, 76]},
        "Bm": {"root": 47, "harp": [54, 59, 62, 66, 71, 74]},
    },
    "melody": [
        [(0, 66, 2), (2, 69, 1)],
        [(0, 74, 2), (2, 69, 1)],
        [(0, 71, 1), (1, 74, 1), (2, 71, 1)],
        [(0, 69, 3)],
        [(0, 66, 1), (1, 71, 1), (2, 74, 1)],
        [(0, 76, 2), (2, 74, 1)],
        [(0, 73, 2), (2, 71, 1)],
        [(0, 69, 3)],
        [(0, 66, 2), (2, 69, 1)],
        [(0, 74, 2), (2, 78, 1)],
        [(0, 76, 1), (1, 74, 1), (2, 71, 1)],
        [(0, 69, 2), (2, 66, 1)],
        [(0, 67, 1), (1, 71, 1), (2, 74, 1)],
        [(0, 76, 1), (1, 73, 1), (2, 69, 1)],
        [(0, 74, 3)],
        [(2, 69, 1)],
    ],
    # The fiddle's counter-line, bars 9 to 16 only (index = bar), under the melody.
    "fiddle": {
        8: [(0, 62, 3)],
        9: [(0, 66, 2), (2, 69, 1)],
        10: [(0, 67, 3)],
        11: [(0, 66, 2), (2, 64, 1)],
        12: [(0, 62, 2), (2, 66, 1)],
        13: [(0, 64, 2), (2, 61, 1)],
        14: [(0, 62, 3)],
        15: [(0, 57, 2)],
    },
}

# ---------------------------------------------------------------------------------------------------------------
# Neon: "Night Shift". A minor, 96 bpm, 4/4, 16 bars = exactly 40 s. Stepped-triangle bass, a thin pulse arpeggio
# through a ping-pong echo, a pulse lead (with a soft octave layer), a pulse-width pad, kick, noise snare and hats
# from a 15-bit noise register. The lead rests in bars 9 to 12 and the pad and a high counter-arp carry them.
# ---------------------------------------------------------------------------------------------------------------
NIGHT = {
    "name": "night-shift",
    "loop_seconds": 40.0,
    "bars": 16,
    "beats_per_bar": 4,
    "chords": ["Am7", "Fmaj7", "C", "G", "Am7", "Fmaj7", "C", "E"] * 2,
    "chord_tones": {
        "Am7": {"root": 45, "arp": [69, 72, 76, 79], "pad": [57, 60, 64, 67]},
        "Fmaj7": {"root": 41, "arp": [65, 69, 72, 76], "pad": [57, 60, 64, 65]},
        "C": {"root": 48, "arp": [67, 72, 76, 79], "pad": [55, 60, 64, 67]},
        "G": {"root": 43, "arp": [67, 71, 74, 79], "pad": [55, 59, 62, 67]},
        "E": {"root": 40, "arp": [68, 71, 76, 80], "pad": [56, 59, 64, 68]},
    },
    "lead": [
        [(0, 76, 1.5), (1.5, 74, 0.5), (2, 72, 1), (3, 69, 1)],
        [(0, 72, 1.5), (1.5, 74, 0.5), (2, 76, 2)],
        [(0, 79, 1), (1, 76, 1), (2, 74, 1), (3, 72, 1)],
        [(0, 74, 3), (3, 71, 0.5), (3.5, 74, 0.5)],
        [(0, 76, 1.5), (1.5, 79, 0.5), (2, 81, 1), (3, 79, 1)],
        [(0, 76, 1), (1, 74, 1), (2, 72, 2)],
        [(0, 74, 1), (1, 76, 1), (2, 79, 1), (3, 76, 1)],
        [(0, 71, 2), (2, 68, 1), (3, 71, 1)],
    ],
    # bar index of the lead (bars 1-8 and 13-16 play lead bars 0-7 and 4-7; 9-12 rest)
    "lead_bars": [0, 1, 2, 3, 4, 5, 6, 7, None, None, None, None, 4, 5, 6, 7],
}
