# Hoss: per-theme sound effects and background music (proposal)

Exploration only. Nothing here is in the app. Prototype code is on branch `claude/hoss-theme-audio`
(`prototypes/theme-audio/`); no PR.

**Listen first:**
- On a phone: the private listening page https://claude.ai/artifact/9Zf57MbTeYRsJ7j97tYJew (recordings at the top, live buttons below).
- Listening page: `demo.html` (open it in a browser; every button plays live, synthesized in the page).
- Renders for a phone, in `renders/`:
  - `reel-today-all-cues.mp3`, `reel-wood-all-cues.mp3`, `reel-neon-all-cues.mp3`: the 13 cues in a row, about 1 s
    apart, in the order of the table below. `reel-wood-alternatives.mp3`: the 4 alternatives.
  - `cues/<today|wood|neon>/<cue>.mp3` (and `.wav`): each cue alone.
  - `music-woodWaltz-loop`, `music-woodAir-loop`, `music-neonNight-loop`, `music-neonLounge-loop` (`.mp3`, `.m4a`,
    `.ogg`, `.wav`): one full loop of each tune, cut so it repeats without a gap (set the player to repeat).
  - `scene-<tune>-with-<theme>-cues.mp3`: 28 s of a table moment, music and cues together, with ducking.

## 1. What plays today (hoss-feedback.js)

Today both themes play the same 13 cues; the only difference is the timbre (wood = triangle wave, neon = a filtered
square wave at under half the level; neon card noise is a little brighter).

| Cue | When it plays | What it is today | Kind | Proposal |
|---|---|---|---|---|
| `deal` | each of your six dealt cards lands | filtered noise flick | card | keep on both |
| `card` | any card lands on the felt | noise flick + low 150 Hz thud | card | keep on both |
| `collect` | a trick is gathered, no shout for you | upward noise sweep | card | keep on both |
| `bid` | any bid placed | one 520 Hz tone + faint overtone | beep | wood: new; neon: keep |
| `count` | the score lands after a hand | two-sine chime (E6 + B6) | beep | wood: new; neon: keep |
| `turn` | your move arrives | two notes up (660 → 880 Hz) | beep | wood: new; neon: keep |
| `success` | a shout for your team, a hand made | C5 → G5 | beep | wood: new; neon: keep |
| `fail` | your ace/king trumped, a hand lost | G4 → E♭4, sagging | beep | wood: new; neon: keep |
| `hoss` | Hoss / Double Hoss called | the bid tone four times, quickening | beep | wood: new; neon: keep |
| `successbig` | a big hand for you | C5 G5 C6 | beep | wood: new; neon: keep |
| `failbig` | a big hand against you | G4 E♭4 C4 | beep | wood: new; neon: keep |
| `fanfare` | game won | C5 E5 G5 C6 + shimmer | beep | wood: new; neon: keep |
| `fall` | game lost | G4 E♭4 C4, slow | beep | wood: new; neon: keep |

So: 3 card sounds stay everywhere (the ones the owner likes); 10 beeps leave the wooden table and stay as they are on
neon, where the square-wave "chip" timbre already fits the arcade look.

## 2. The new wooden-table cues (all synthesized, no files)

Same moments, same timings, same loudness as today (measured: each new cue is within about 2 dB of the beep it
replaces). The motifs keep their intervals (success still rises a fifth, fail still falls a major third, a bigger
rung is one note further, the game is four notes up), so what players learned still holds; only the instrument
changes.

| Cue | Wood (proposed) | How it is made |
|---|---|---|
| `bid` | a wooden "tok": a small block tapped on the table | modal synthesis (3 decaying partials) + a short click |
| `count` | a small brass counter bell, one soft ding | 5 inharmonic sine partials, quick tail |
| `turn` | knock-knock on the tabletop (matches the double-knock vibration) | low body thump + short wooden ring + knock noise, twice |
| `success` | two plucked dulcimer notes, C5 → G5 | Karplus-Strong plucked string |
| `fail` | two muted (palm-damped) plucks, G4 → E♭4, with a soft wooden thunk | Karplus-Strong, dark and short |
| `hoss` | the wooden tok four times, quickening and rising a touch | as `bid` |
| `successbig` | plucks C5 G5 C6, a faint bell on the top note | |
| `failbig` | muted plucks G4 E♭4 C4, thunk on the last | |
| `fanfare` | a quick autoharp-style strum, then a dulcimer run C5 E5 G5 C6 with a bell | |
| `fall` | slow muted plucks G4 E♭4, then a low C dying out on a thunk | |

Alternatives on the listening page (section 2): `turn` as a counter bell or as a dulcimer pair, `count` as a chip
clink (two coins), `bid` as a knuckle knock.

Plucked strings are computed once per pitch into a small buffer and cached (about 20 buffers, a few hundred KB of
memory), so a pluck costs the same as today's noise flick. Tuning was checked to within 1 cent.

## 3. Background music: the options

The prototype has two tunes per theme. All four melodies are our own, written for this; nothing is borrowed.

| Tune | Feel | Loop |
|---|---|---|
| **Wood A, "Brass Rail Waltz"** | slow 3/4 waltz in D: mountain dulcimer melody, low guitar-like bass, autoharp strums on 2 and 3; a second voice joins every other pass | 16 bars, 32.7 s |
| **Wood B, "Porch Light Air"** | slow 4/4 air in G (Mixolydian, the Appalachian flattened 7th): pump-organ chords, dulcimer melody over its drone strings | 8 bars, 29.1 s |
| **Neon A, "Night Shift"** | relaxed chiptune in A minor, 96 bpm: triangle bass, thin pulse arpeggio with echo, pulse lead, soft kick and hats; the lead rests for 4 bars mid-loop | 16 bars, 40 s |
| **Neon B, "Arcade Lounge"** | calmer chiptune, 76 bpm, major-7th chords: slow triangle bass, square arpeggio through a long echo, gliding lead, quiet shaker, no kick | 16 bars, 50.5 s |

All four are levelled to the same loudness (about -44 LUFS in the renders, roughly 8 to 10 dB under the cues), so
they sit under talk.

### How to ship it: three ways compared

| | (a) Synthesized live (Web Audio, like the cues) | (b) Pre-rendered by us, shipped as files | (c) Public-domain tunes |
|---|---|---|---|
| Licence | ours, no question | ours (we render our own synthesis) | the **melody** is free if old enough; any **recording** is not. Only our own rendering is safe. Watch for "traditional-sounding" tunes that are not old: *Ashokan Farewell* (1982) is under copyright. Safe examples: *Soldier's Joy*, *Simple Gifts* (1848), *Shenandoah*, the Pennsylvania Dutch *Schnitzelbank*. |
| Size | 0 (about 20 KB of JS) | per loop: 250 to 470 KB Opus 64k, 360 to 620 KB AAC 96k, 580 KB to 1 MB MP3 (measured) | same as (a) or (b) |
| Seamless loop | yes by construction (bar after bar) | yes if decoded into Web Audio and looped (`AudioBufferSourceNode.loop`); the file must be cut from a second pass (done in the renders). An `<audio loop>` element leaves a gap on some browsers. | — |
| CPU / battery | measured, offline in Edge on this machine: 0.8 to 1.5 % of one desktop core while playing; expect a few % of one phone core. Must be scheduled a bar or two ahead (scheduling a whole loop at once got many times slower). | near zero to play; decoding a 40 s stereo loop takes about 15 MB of memory (mono 24 kHz: about 2 MB) | — |
| Variety | can vary every pass (a second voice joins, small timing and loudness shifts), never sounds stuck | a fixed loop; heard every 30 to 50 s | — |
| iOS | same audio context as the cues, so the ambient session and silent switch already apply | same if played through the same Web Audio context; an `<audio>` element may show lock-screen controls and act differently with the switch | — |
| Quality ceiling | good for plucks and chiptune (chiptune is synthesis anyway); fiddle and accordion are hard to make convincing live | higher: we could render richer instruments offline (more voices, reverb) at no runtime cost | — |
| Privacy page / tests | nothing new (still "no audio files, nothing fetched") | the inventory and privacy page say "no audio files" today: they would change (files from our own origin, not a third party) | — |

## 4. Recommendation

1. **Cues:** ship the wood set above as the wooden table's sounds; move today's beeps to neon only (neon is unchanged).
   Card sounds stay on both.
2. **Music: option (a), synthesized live**, same module style as `hoss-feedback.js`, in a new
   `wwwroot/hoss-music.js`. It keeps "no audio files, nothing downloaded", costs nothing in size, shares the cues'
   audio context (so the iPhone silent switch and ambient mixing already apply), and can duck under cues exactly. Keep
   (b) as the fallback if the owner wants a richer sound later (fiddle, reverb): the same code can render the files.
3. **Tunes:** Wood A (the waltz) and Neon B (the lounge) as defaults, as the calmest of each pair; or let the owner
   pick after listening. Either way one tune per theme for v1.
4. **Where:** at the table only (`/games/{id}/play`), including the hand summary; not on the landing page, lobby or
   legal pages. Fade in over 2 s after the table's first look; fade out over 1.5 s when the game is won or lost (the
   fanfare or fall is the moment) and when the player leaves the table.
5. **Ducking:** music drops to about 45 % (about -7 dB) under `turn`, `success`, `fail`, the big rungs, `hoss`,
   `fanfare` and `fall`, and comes back over about half a second; card flicks and bids do not duck.
6. **Hidden page:** fade out when the page is hidden (`visibilitychange`), resume when it comes back. A hidden browser
   tab would otherwise keep playing; in the iOS app WebKit suspends anyway.
7. **Theme change at the table:** cross-fade to the other theme's tune over 1.5 s; the next cue uses the new set.

## 5. Settings

- A new **Music** switch in the game info sheet, under Sound: "Music: a quiet tune for the table, one per theme".
- **Default: off.** Sound is already on by default; music plays all game long, Android has no silent switch a web page
  can read, and it plays over the player's own music or podcast on iOS (the ambient session mixes rather than
  stops). A player who turns it on has it remembered.
- **Independent of Sound** (one can have music without the clicks, or the reverse). Both off: nothing plays.
- **No volume slider in v1:** one fixed level about 8 to 10 dB under the cues; the device volume does the rest. Add
  Quiet / Normal later if asked.
- **Remembered** in the existing `hoss-settings` key as a third field: `{"sound":true,"vibration":true,"music":false}`.
  No new key; `SettingsMemory.Stored` gains `bool? Music`, missing means the default (old stored values keep working).
- **Autoplay:** music, like the cues, can only start after a tap. With Music on, it starts on the player's first tap or
  key at the table (the existing unlock), so a reloaded table starts quietly on the next tap.
- **Privacy:** the field changes what `hoss-settings` holds, so the build PR updates `Privacy.razor` (the
  `hoss-settings` item: "whether you turned Sound, Music and Vibration on or off") and `docs/privacy-inventory.md`
  (the `{"sound":bool,"vibration":bool}` row). Nothing is sent anywhere; no new key; no third party. With option (b),
  the inventory's "no audio files, nothing fetched" line would also change.

## 6. Open questions for the owner (recommended answer after each)

1. Which wooden-table `turn` cue: the double knock, a counter bell, or two dulcimer notes? Recommended: the double knock (it matches the double-knock vibration and is clearly "you").
2. Which `count` sound: the brass counter bell or the coin clink? Recommended: the counter bell.
3. Which wood tune: the Waltz (A) or the Porch Air (B)? Recommended: the Waltz.
4. Which neon tune: Night Shift (A, with a soft beat) or Arcade Lounge (B, calmer, no kick)? Recommended: Arcade Lounge.
5. Music on or off by default? Recommended: off, remembered once turned on.
6. Music at the table only, or also on the landing page and lobby? Recommended: table only for v1.
7. A volume control for music, or a single fixed level? Recommended: a single level for v1.
8. Should Music follow the Sound switch (Sound off silences everything) or be its own switch? Recommended: its own switch.
9. Synthesized live (no files) or pre-rendered files for richer instruments? Recommended: synthesized live.
10. Keep neon's sounds exactly as today (only gaining music)? Recommended: yes.
11. Later, a public-domain tune (for example *Soldier's Joy* or *Schnitzelbank*) arranged by us, as a second wood tune? Recommended: not in v1; maybe a rotation later.

## 7. Build plan (if approved)

Two PRs, red/green commits each.

**PR 1, per-theme cues (no settings change, no privacy change).**
- `src/Hoss.Ui/wwwroot/hoss-feedback.js`: `sounds` becomes one set per theme: `wood` (cards + the new wood/brass/string
  voices: `woodTok`, `knock`, `bell`, a cached Karplus-Strong `pluck`) and `neon` (today's cues with the square timbre).
  `play(tones, buzzes, timbre)` keeps its signature; an unknown theme falls back to wood. The pluck noise uses a seeded
  generator so the sound is the same every time.
- `TableCues.cs` and the `Sound` enum unchanged (the cue names stay; only how they sound changes); update the enum's
  doc comments (`Bid`: "a wooden tok on wood, a tone on neon").
- `docs/sound-and-haptics.md`: "Timbre per theme" becomes "Sounds per theme" with the table above; "Licensing" adds
  the plucked-string and bell synthesis (still ours, no samples).
- Tests: a module test in `Hoss.E2eTests` (Playwright, like the idle-reminder module test) that loads
  `hoss-feedback.js`, renders each cue for each theme in an `OfflineAudioContext` and checks: it is not silent, has no
  NaN, stays under a peak and length budget (the 750 ms rule for the game cues, plus the tail), and the wood set's
  `bid`/`turn`/`success` differ from neon's. Existing `TableCuesShould` stays green unchanged.

**PR 2, background music.**
- New `src/Hoss.Ui/wwwroot/hoss-music.js`: the tune data and a bar-ahead scheduler (1.5 s look-ahead, 250 ms timer),
  `start(theme)`, `stop()`, `duck(atMs, holdMs)`, fade on `visibilitychange`; shares the `AudioContext` with
  `hoss-feedback.js` (move the context, master gain and unlock into a small shared `hoss-audio.js`, imported by both).
  The music bus: level, duck gain, high-pass, then the same master and low-pass as the cues.
- `GameSettings.Music` (default false) + `SetMusic`; `SettingsMemory.Stored` gains `Music`; `SettingsKeeper` reads and
  writes it; `GameInfoSheet` gets the switch (`data-testid="switch-music"`).
- `Game.razor`: starts the theme's tune after the first look with Music on, stops on Finished and on dispose,
  cross-fades on a theme change; `play` passes which tones duck (or `hoss-feedback.js` decides from the cue name).
- Tests: `GameSettings`/`SettingsKeeperShould` (the new field, old values without it, the default), a bUnit test for
  the switch and for the calls `Game.razor` makes (start on Music on, stop on Finished, nothing with Music off), a
  Playwright module test for the scheduler (bars scheduled ahead, seamless across the loop, stops on hidden, duck),
  and the Privacy tests (`PrivacyInventoryShould`, `PrivacyShould`) after updating `Privacy.razor` and
  `docs/privacy-inventory.md`.
- Docs: a "Music" section in `docs/sound-and-haptics.md` (when, levels, ducking, iOS, autoplay, licensing: our own
  melodies, synthesized at runtime).
- Check on a real iPhone (silent switch mutes music; music mixes with the player's own audio; backgrounding the app
  stops it) and on an Android phone, before release.
