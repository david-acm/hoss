"""The Christmas carols, as notes: three public-domain melodies, each arranged here twice, for the wooden table (folk:
dulcimer, autoharp, guitar bass, fiddle) and for neon (arcade: pulse lead, stepped-triangle bass, pulse arpeggio).

Only the traditional melodies are taken, written down from the tune itself, with no modern arrangement, recording, MIDI
or score file copied; the harmony, accompaniment, counter-lines, intros and endings are our own (docs/sound-and-haptics.md):
  - Silent Night (Stille Nacht): Franz Xaver Gruber, 1818.
  - Deck the Halls: the Welsh New Year's melody Nos Galan, traditional (printed in the 18th century).
  - Jingle Bells: James Lord Pierpont, 1857 (the chorus).

A carol is played through once, then the next (hoss-music.js), so unlike the theme tunes these are not loops.
A melody is a flat list of (midi, length in units); None as the pitch is a rest. `unit` is the seconds of one unit (an
eighth note in 6/8, a quarter in 4/4); `chords` are (unit, chord) from the melody's first note. The melody is played
`passes` times; the counter-line (the fiddle on wood, the pad on neon) and, on neon, the drums join on the second.
"""

# Silent Night, D major, 6/8 (units: eighths, a bar is 6). One verse, lilting, about 52 bpm in dotted quarters.
_SILENT = [
    (69, 3), (71, 1), (69, 2), (66, 6),
    (69, 3), (71, 1), (69, 2), (66, 6),
    (76, 4), (76, 2), (73, 6),
    (74, 4), (74, 2), (69, 6),
    (71, 4), (71, 2), (74, 3), (73, 1), (71, 2), (69, 3), (71, 1), (69, 2), (66, 6),
    (71, 4), (71, 2), (74, 3), (73, 1), (71, 2), (69, 3), (71, 1), (69, 2), (66, 6),
    (76, 4), (76, 2), (79, 3), (76, 1), (73, 2), (74, 6), (78, 6),
    (74, 3), (69, 1), (66, 2), (69, 3), (67, 1), (64, 2), (62, 12),
]
_SILENT_CHORDS = [(0, "D"), (24, "A7"), (36, "D"), (48, "G"), (60, "D"), (72, "G"), (84, "D"), (96, "A7"),
                  (108, "D"), (126, "A7"), (132, "D")]

# Deck the Halls (Nos Galan), D major, 4/4 (units: quarters). The verse's four lines, each with its fa-la-la.
_DECK_LINE = [(69, 1.5), (67, 0.5), (66, 1), (64, 1), (62, 1), (64, 1), (66, 1), (62, 1),
              (64, 0.5), (66, 0.5), (67, 0.5), (64, 0.5), (66, 1.5), (64, 0.5), (62, 1), (61, 1), (62, 2)]
_DECK = _DECK_LINE + _DECK_LINE + [
    (64, 1.5), (66, 0.5), (67, 1), (64, 1), (66, 1.5), (67, 0.5), (69, 1), (64, 1),
    (66, 0.5), (68, 0.5), (69, 1), (71, 0.5), (73, 0.5), (74, 1), (73, 1), (71, 1), (69, 2),
    (69, 1.5), (67, 0.5), (66, 1), (64, 1), (62, 1), (64, 1), (66, 1), (62, 1),
    (71, 0.5), (71, 0.5), (71, 0.5), (71, 0.5), (69, 1.5), (67, 0.5), (66, 1), (64, 1), (62, 2),
]
_DECK_LINE_CHORDS = [(0, "D"), (4, "D"), (8, "A7"), (10, "D"), (11.5, "A7"), (12, "D"), (13, "A7"), (14, "D")]
_DECK_CHORDS = (_DECK_LINE_CHORDS + [(16 + u, c) for u, c in _DECK_LINE_CHORDS] + [
    (32, "A7"), (36, "D"), (38, "A"), (40, "E7"), (41, "A"), (44, "A"), (45, "E7"), (46, "A"),
    (48, "D"), (52, "D"), (56, "G"), (58, "D"), (59.5, "A7"), (60, "D"), (61, "A7"), (62, "D")])

# Jingle Bells (the chorus), G major, 4/4 (units: quarters). Relaxed, about 112 bpm.
_JINGLE_HEAD = [(71, 1), (71, 1), (71, 2), (71, 1), (71, 1), (71, 2), (71, 1), (74, 1), (67, 1.5), (69, 0.5), (71, 4),
                (72, 1), (72, 1), (72, 1.5), (72, 0.5), (72, 1), (71, 1), (71, 1), (71, 0.5), (71, 0.5)]
_JINGLE = _JINGLE_HEAD + [(71, 1), (69, 1), (69, 1), (71, 1), (69, 2), (74, 2)] + \
    _JINGLE_HEAD + [(74, 1), (74, 1), (72, 1), (69, 1), (67, 4)]
_JINGLE_CHORDS = [(0, "G"), (16, "C"), (20, "G"), (24, "A7"), (28, "D7"), (32, "G"), (48, "C"), (52, "G"),
                  (56, "D7"), (60, "G")]

# How each style plays a carol: `feel` picks the accompaniment (lilt: 6/8 arpeggios; march: bass on 1 and 3, strums
# on 2 and 4); `drone` the dulcimer's drone strings (wood); `bells` adds sleigh bells.
SILENT_NIGHT = {"title": "silent-night", "melody": _SILENT, "chords": _SILENT_CHORDS, "unit": 0.36, "bar": 6,
                "intro": 12, "passes": 1, "counter_from": 48, "feel": "lilt", "drone": [50, 57], "bells": False}
DECK_THE_HALLS = {"title": "deck-the-halls", "melody": _DECK, "chords": _DECK_CHORDS, "unit": 0.56, "bar": 4,
                  "intro": 4, "passes": 2, "counter_from": 64, "feel": "march", "drone": [50, 57], "bells": False}
JINGLE_BELLS = {"title": "jingle-bells", "melody": _JINGLE, "chords": _JINGLE_CHORDS, "unit": 0.535, "bar": 4,
                "intro": 4, "passes": 2, "counter_from": 64, "feel": "march", "drone": [55, 62], "bells": True}

CAROLS = [SILENT_NIGHT, DECK_THE_HALLS, JINGLE_BELLS]
