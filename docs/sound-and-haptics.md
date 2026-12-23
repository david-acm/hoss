# Sound and vibration

The owner's request: "engaging yet not overwhelming sounds for the animations and reactions. A single success or
fail sound would do for the reactions. App should also use vibration patterns to communicate dealing, waiting for
input, win or loss. Audio disabled by default." Later: one light vibration tap per card dealt or played, in step
with the animation. Later still: "Sound on by default; when the phone is in silent mode, vibration only."

## What casual card games do (and what we take from it)

- **Short, soft, quiet.** Card sounds are paper and felt: brief filtered noise and low thuds, a few hundred ms at
  most, gentle attack and release, nothing bright or shrill. A game is played for half an hour; anything harsh gets
  muted.
- **Tie sounds to meaning.** The player's own actions and the moments that matter (a trick taken, a hand made or
  lost, the game) get a sound; background events stay subtle or silent. One success and one fail sound, reused, are
  learned quickly; a different jingle per event is noise.
- **Other players' moves are very subtle.** Every card landing gets the same soft flick, quieter than your turn cue.
  Opponents' bids get one quiet tok; nobody else's move vibrates except their cards landing as light taps.
- **Your move has its own cue**, distinct from everything else, because it asks for input.
- **Haptics are light taps, not buzzes.** 10–15 ms taps read as texture; long patterns are kept for the rare big
  moments (win, loss). Taps closer than about 40 ms merge into one, or a deal becomes a buzz.
- **Respect the device.** Sound is on, but it follows the phone's own silence where the platform lets it: on iOS the
  ring/silent switch mutes it (an ambient audio session, below) and the haptics go on, so silent mode is vibration
  only. A page cannot read the silent switch or the ringer mode itself, so nothing here tries to.
- **No catch-up bursts.** A reload or a reconnect that catches up on several changes plays at most the latest moment.

## Event table

All timings are from the moment the change is on screen, using the theme's own motion tokens (`CardMotion`,
`HossMotion.DealStep`/`Deal`/`Count`), the same ones the animations use. They already include the table's motion
pace (`MotionPace.Table`, 1.2): the registry scales the tokens, so the taps stay on the cards.

| Event (what the view change shows) | Sound | Vibration | Why |
|---|---|---|---|
| A new hand dealt (you are seated) | `deal`: a soft paper flick as **each of your six cards lands**: card *i* lands at `(i × 4 + order) × DealStep + Deal` | `deal`: one 12 ms tap per card, with the flick | The deal is felt as a gentle ripple into your hand. Only your own six cards tap (the other 18 fly to other seats; 24 taps 38 ms apart would merge into a buzz). |
| A card lands on the felt (anyone's, bots included) | `card`: a short filtered-noise flick with a low thud | `card`: one 12 ms tap per card | Cards landing together follow TrickArea's stagger (`i × Stagger + Play`); a lead made while a trick is still being gathered waits like the card does (`collect end − Collect / 2`). |
| The right bar lands on the felt (the jack of trump, anyone's) | `slam` in place of `card`: the card's slap over a deep thump (wood: the tabletop's body, its ring and a crack of splinters; neon: a big kick drum dropping away, a noise crash and a falling zap), 3 to 8 dB above a card | `slam`: a heavy thud and a small aftershock (60, 45, 25 ms) | The highest card is slammed down (TrickArea's `data-slam`: lifted big, dropped hard, a squash, an impact ring and bits, the felt jolts), on the same landing time as any card, so it never moves the trick's timing. Which card it is comes from `Trumps.IsRightBar` (`CardMotion.Slams`). |
| A trick is taken, nobody shouts a win for your team | `collect`: a soft upward sweep as the trick starts to gather (`landed + Hold`) | `trickwon` when your team took it; `tricklost` when they took one your team needed (it holds the bid) or trumped your ace or king; else none (the ladder, below) | It marks the gather without judging it: a lost trick is not a "fail". |
| A trick is taken with a shout for your team (your team's "Mine!", their "Rats!", a trump over an ace or king) | `success` in place of the sweep | `trickwon` (every trick your team takes buzzes, shout or not) | The one success sound. About every other ordinary trick gets a shout, so it stays a treat; the haptic does not wait for a shout. |
| Your ace or king trumped by them | `fail` in place of the sweep | `tricklost` | The one fail sound, for the one trick that genuinely stings. |
| A bid placed (any seat) | `bid`: one quiet tok (a wooden block on wood, a blip on neon) | none | Bidding is slow and turn-based; a tiny tick marks that it moved on. |
| Hoss called, Double Hoss | `hoss`: the bid's sound four times, quickening (in place of the tok) | `hoss` / `doublehoss` | Anticipation: the biggest bids roll in. |
| A stuck dealer | (only the bid tok) | none | A tease: the shout says it. |
| Hand scored | `success` (made it, set them) or `fail` (set, they made it) as the summary opens (after the last trick has gone, like the shout); a **big** hand (a Hoss or Double Hoss made or set, the lead swinging) plays `successbig` / `failbig` instead; then `count`: one light ding as the score lands (`+ Count`: a counter bell on wood, a coin on neon) | the hand's rung, as the summary opens: `handwon` / `handlost`, `bigwon` / `biglost`, or `tricklost` when they made their bid; plus `trickwon` at the gather if your team took the last trick | The hand's one big verdict, then a single chime instead of a tick per point. |
| Game over | `fanfare` or `fall`, at once (the game-won screen replaces the table); a spectator hears plain `success` / `fail` | `win` / `loss` (none for a spectator) | The longest patterns in the game. |
| A Hoss or Double Hoss called; the hand's last trick on the line (Thrilling moments, below) | `heartbeat`: a low lub-dub, about a card's level, beating with the muffled music | `heartbeat` (30, 110, 55 ms), in step with each beat | The table holds its breath; the music muffles, never louder. |
| The card that decides the hand lands (it ends a lone hand, or settles a hand on its last trick) | `card` or `slam` as usual | `decisive` (90, 45, 45, 45, 25 ms) in place of its tap | The thrilling moment's one hard hit; the heart stops. |
| That hand's result | a win, as the summary would open: its own success sound; a loss, 0.35 s after the hit (`TableCues.WahwahAfter`): `wahwah` in place of `fail` / `failbig` | a win: `triumph` (three buzzes) with a celebration; a loss: `wahwah` (a buzz with each note, the last long); in place of the hand's rung | The seated viewer's only; a spectator hears and feels the hand as usual. |
| Your move arrives (bid, trump, swap, give, play, deal) | `turn`: a double knock on the tabletop on wood, two notes sliding up (660 → 880 Hz) on neon; 250 ms after the change's other sounds | `turn`: a double knock (35, 60, 35 ms) | Waiting for your input. Not on a scored hand or game over: the summary or the game-won screen is the cue. |
| Your move has waited 15, 30 and 60 s (the idle reminder, below) | none | `nudge` / `nudgeagain` / `nudgelast`: firmer each time (below) | A reminder that grows firmer the longer the table waits. |
| The page opens, reloads, or comes back with a different game or seat | nothing | nothing | Nothing animates then either. |
| A reconnect catches up on several changes | only the latest moment (e.g. the new deal and your turn, never every card and bid missed) | same | One change, one cue. A hand the page never saw dealt is not replayed. |

Shout → sound, from the viewer's side (`TableCues.OutcomeOf`, pinned by `TableCuesShould`):

| Shout | Sound |
|---|---|
| `TrickWon` | success if the winner is on your team, else none |
| `TrickLost` | success if the groaning seat is theirs (you won it), else none |
| `Trumped` | success if your team trumped, fail if they did |
| `TrumpedVictim` | fail if the victim is yours, success if theirs |
| `HandMade` | success for your bidder, fail for theirs |
| `Set`, `CleanSweep`, `BigSwing` (centre) | success when said as a cheer for your side, fail otherwise |
| `GameWon` / `GameLost` | success / fail |
| `HossCalled`, `DoubleHoss`, `StuckDealer` | none |
| `Void` ("I don't have a ♠!") | none: the card landing already taps, and the trick's outcome has its own sound |

The sound goes by the shout's moment and mood, never its words: an emoji shout sounds like any other.
The outcome sound follows the Sound switch, not the Reactions switch: it marks what happened, the shout is its
words. With Reactions off, the same tricks still get their success sound.

## Thrilling moments

Issue 372: the table's most thrilling moments muffle the music and beat a heartbeat, heard and felt together. The
owner's choices after hearing the first version (2026-12-23): no louder music ("Let's not increase volume"); keep the
muffling and pair it with a heartbeat sound and a vibration in step with it. After the second: the heartbeat quickens
toward the last trick, and the result is a flatline if your side lost, a celebration and three buzzes if it won. After
the third: less delay between the heartbeat and the flatline, so the loss's sound comes just after the deciding card's
hit. After the fourth: a sad "wah wah wah" in place of the flatline. `Table/Thrill` reads the table's **mood**
from one view; `TableCues` compares the mood before and after a change and, when it differs, adds a shift to the cue
(`TableCue.Shifts`), which `Game.razor` sends with it (`play(tones, buzzes, theme, shifts)`, each shift carrying the
Sound and Vibration switches). `hoss-feedback.js` passes the mood on at its time to `hoss-music.js` (`onMood`), which
muffles the music, and beats that mood's heartbeat itself (`hearts`).

| Moment | Mood, from → to | Music (`moods` in `hoss-music.js`) | Heartbeat (`hearts`: sound and buzz together) |
|---|---|---|---|
| A Hoss called | the call (at once) → the lone hand's last card | low-pass to 1400 Hz over about half a second | 4 beats, one a second, as the call lands |
| A Double Hoss called | the overcall → its last card | low-pass to 1100 Hz | 6 beats, 0.9 s apart |
| The last trick on the line (below) | the fifth trick gathered away (`CollectEnds`) → the hand's last card | low-pass to 650 Hz | quickening: 1 s apart at first, each gap 8% shorter, down to 0.42 s, until the deciding card (at most 40) |
| The card that decides the hand | lands (its landing time) → `hush` | still 650 Hz | stops; `decisive` buzzes in place of the card's tap |
| Its result: a win as the summary would open (`opens`), a loss 0.35 s after the hit | `hush` → `calm`: at once for a win, after the wah-wah (`TableCues.WahwahLength`, 2 s) for a loss | open again within a few tenths of a second (the breath out) | none; the result's own sound and buzz (above) |

- **On the line** (`Thrill.OnTheLine`): the hand's sixth trick while the bidding side has not made its bid, so winning it
  makes the bid and losing it sets them. A lone hand's sixth trick always is (it ends at its first lost trick); an
  ordinary hand's when the bidders have one trick less than their bid (bid 4, three taken). A last trick played only for
  extra tricks decides nothing and stays calm.
- **The deciding card** (`Thrill.Decides`): the card that ends a lone hand (its sixth trick won, or the trick that sets
  it), and the last card of a last trick on the line. It still sounds like a card (or the slam); only its tap becomes
  the hit. The hand's rung (`handwon`, `bigwon`…) follows as the summary opens, as before.
- **The result** (`TableCues.Thrilled`, seated only): a win keeps its success sound and gets `triumph` and, with
  Reactions on, a big-win celebration over the felt (`Celebrations.For`: a hand `Thrill.Decides` that went your way,
  labelled MADE IT! for your bid, SET 'EM! for theirs; a Hoss keeps its own label); a loss's `fail` or `failbig` becomes
  `wahwah`, four falling notes a semitone apart (B♭3 A3 A♭3 G3) on a muted horn of our own (a sawtooth through a
  resonant low-pass that opens and closes on each note), the last held with a wobble and a droop, over by 2 s, the same
  at both tables, no louder than the `failbig` it
  replaces (`ThemeSoundsShould`); the music ducks under it as under any cue. The `trickwon` buzz of that last trick is
  dropped, so the deciding hit and the result stand alone. A game won or lost on the deciding card goes straight to the
  game-won screen, whose own cues and celebrations are unchanged.
- **Never louder:** the moods only move the music's low-pass; its level, the ducking and the per-tune gains are as
  before. The heartbeat is its own cue (`heartbeat` in both themes' sets: a falling 110 Hz sine with its octave and a
  puff of low noise, then a softer one 140 ms later, about a card's loudness, `ThemeSoundsShould`); the music does not
  duck under it.
- **Switches:** the muffling follows **Music**; the heartbeat's sound follows **Sound** and its buzz **Vibration**, as the
  shift says. With all three off nothing is sent; with Music off the heartbeat still beats. A spectator gets the mood
  and the heartbeat (they are the table's); `decisive` is the seated viewer's only, like the ladder. A hidden page
  neither sounds nor vibrates the heartbeat. The result's sound follows **Sound**, its buzz **Vibration**, and its
  celebration **Reactions** and reduced motion, as every celebration does.
- **No catch-up bursts, no stale mood:** nothing shifts on the first look; a catch-up shifts once, to the latest mood.
  When the table closes `Game.razor` calls `settle("calm")`, which drops any shift still on its way, stops the
  heartbeat and opens the music, so a lone hand left mid-way never keeps it muffled on the landing page.
- **Seasons and themes:** the files do not change, so the carols in season and both theme tunes muffle alike; a theme
  change mid-moment carries the mood on to the other theme's tune.
- **iOS app:** `heartbeat` is a medium impact (0.5) then a heavy one (0.8) 140 ms later; `decisive` a full heavy impact,
  then rigid ones at 135 ms (0.7) and 225 ms (0.4); `wahwah` three medium impacts (0.7) 380 ms apart, then soft ones (0.6) 50 ms apart for 650 ms; `triumph`
  three heavy impacts 160 ms apart.
- Pinned by `ThrillShould` (the moods), `TableCuesShould` (the shifts' times, the hit, the result, a spectator),
  `CelebrationsShould` (a thrilling win celebrates, a loss never), `MusicMoodShould`
  (bUnit: sent with the cue and the switches, settled as the table closes), `tests/Hoss.JsTests/feedback.test.mjs` (the
  shifts on their timers, the heartbeat's beats, switches, hidden page and cap, settle, the patterns), `music.test.mjs`
  (the low-pass per mood, never louder, a later tune starting in the mood) and the E2E `ThemeSoundsShould` (the
  heartbeat's loudness).

## The feedback ladder

The owner's ask: a ladder of reactions by impact, for good and bad outcomes alike (trick < hand < Hoss / Double Hoss
< game). `Table/Impact` reads each change **from your team's side** (bots and people the same: a bot partner's trick
is your team's; a spectator gets the taps only) and gives it one rung and a side; `TableCues` turns the rung into a
pattern (`TableCues.PatternOf`) and, for the big rungs, a sound. Wins **rise** (short taps that get longer), losses
**fall** (long, then shorter, or one dull buzz); a higher rung is a longer **rhythm**, never a louder one, since
`navigator.vibrate` has no amplitude. Sound stays the one success and one fail voice: a higher rung is the same motif,
one note further. One verdict per change: the game outranks its hand, the hand outranks a Hoss bid or a trick, and any
pattern beats a card tap it would merge with.

| Rung | Good for your team | Bad for your team | Web pattern (good / bad, ms) | iOS app (good / bad) | Sound |
|---|---|---|---|---|---|
| Trick | your team takes a trick (every one, shout or not) | they take a trick **your team needed** (it holds the bid), or trump **your** ace or king | `trickwon` 14, 55, 30 / `tricklost` 45 | light, then rigid 70 ms later / soft (0.7) | as before: `success` / `fail` only with a shout, else the sweep |
| Hoss | anyone bids Hoss | (Double Hoss: the dealer overcalls) | `hoss` 18, 70, 18, 55, 18, 45, 18, 40, 60 / `doublehoss`: two more taps, ending 110 | medium (0.5) at 0, 90, 160, 215 ms, then heavy (0.8) / two more, heavy (1.0) | `hoss`: the bid's sound four times, quickening |
| Hand | your team made its bid, or set theirs | your team was set (them making theirs is a `tricklost`: the defenders score nothing) | `handwon` 16, 60, 22, 60, 40 / `handlost` 80, 70, 30 | success / warning notification | `success` / `fail`, then `count` |
| Big | your Hoss or Double Hoss made, theirs set, or the lead swings to you | your Hoss set, theirs made, or the lead swings to them | `bigwon` 16, 50, 22, 50, 34, 90, 110 / `biglost` 130, 80, 60, 80, 30 | success, then heavy (1.0) at 200 ms / error | `successbig` (C5 G5 C6) / `failbig` (G4 E♭4 C4), then `count` |
| Game | your team wins | your team loses | `win` 20, 50, 28, 50, 36, 50, 48, 120, 180 / `loss` 140, 110, 260 | success, heavy 0.6 / 0.8 / 1.0 at 220 / 330 / 440 ms, success at 640 / error, heavy (0.5) at 300 | `fanfare` (C5 E5 G5 C6) / `fall` (G4 E♭4 C4, slower) |

Timing is the sounds' own: a trick at the gather (`landed + Hold`), a hand or big rung as the summary opens (after
the last trick has gone), the game at once. Frequency in a game of 8–10 hands: about 25 trick buzzes, 8 hands, 0–2
Hoss rolls, 0–2 big hands, one game: the strong patterns stay rare. `ImpactShould` pins every rung; `TableCuesShould`
pins the patterns, sounds and times.

## The idle reminder

**After your move has waited 15 s, then 30 s, then 60 s: a tap that is firmer each time, and one breath of the
status banner. Never more than three per move, and no sound.** (Owner's ask: "more emphatic with the vibration each
time that time passes and the player has not played yet".)

| Reminder | Pattern | Web (`navigator.vibrate`, ms on/off) | iOS app (UIKit) |
|---|---|---|---|
| 1st, 15 s | `nudge` | 20, 100, 20 (a tick-tock; 40 ms buzzing) | two light impacts (1.0), 120 ms apart |
| 2nd, 30 s | `nudgeagain` | 40, 80, 40, 80, 40 (three knocks; 120 ms) | three medium impacts (1.0), 120 ms apart |
| 3rd, 60 s | `nudgelast` | 80, 60, 80, 60, 200 (two thuds and a long buzz; 360 ms) | the warning notification, then heavy impacts (1.0) at 260 and 400 ms |

The web has no strength, so a firmer reminder is a longer rhythm with longer taps (`IdleReminder.PatternOf` picks it;
`IdleReminderShould` and the JS test `the idle reminder taps firmer…` pin both). Until this change all three were the
same 10, 120, 10 ms tick-tock (two selection ticks in the app).

- `Components/IdleReminder` runs while the table waits on you (`IdleReminder.MoveOf`: a bid, trump, the swap, a card,
  the deal or NEXT HAND for the dealer), a spectator never. Each move is named by the table it waits on, so a new move
  starts over with its own three. `wwwroot/hoss-reminder.js` keeps the time and calls back `Nudged(n)`.
- **Any tap or key** on the page starts the wait over from 0 (the reminders already given stay given, the rest keep
  their times from the tap). A **hidden page** (`document.hidden`) never ticks: its timers stop, and showing it again
  starts the wait over. In the iOS app the web view's timers stop in the background anyway.
- The taps follow the **Vibration** switch; the banner breathes either way (it is visual): `StatusLine` carries
  `data-nudge="n"` and breathes once per reminder. **Reduced motion:** no breath, a still outline in the sparkle colour
  from the first reminder.
- **No sound**: with Sound on by default, a sound every 15 s would nag everyone else in the room.
- **"Your turn!"** (quick reactions, flag `QuickReactions`): when someone else at the table says it while the table
  waits on you, the next reminder comes at once (`IdleReminder.PokeAsync` → `poke()` in `hoss-reminder.js`), once per
  move however often it is said, and it is one of the three. A quick reaction itself never makes a sound.
- Pinned by `IdleReminderShould` (bUnit: when it runs, what a reminder does to the table) and
  `tests/Hoss.JsTests/reminder.test.mjs` (the module under `node --test` on a fake clock: 15/30/60 s, three at most, a
  tap or a key, a hidden page, a poke).

## Celebrations

**A big win for your team plays one special celebration on the felt; the game won plays one on the won screen.**
`Table/Celebrations.For(before, after, last)` picks it from the same `Impact` (Good, Big or Game) and the hand's seed
(`Reactions.Seed`), so every player at the table sees the same one, and never the one shown last time.

- **Big wins** (your Hoss or Double Hoss made, theirs set, the lead swings to you): Seal slam (`stamp`), Brass burst
  (`burst`), Card fountain (`fountain`, the hand's trump cards), Team fireworks (`fireworks`), Felt shine (`shine`) and
  Crown drop (`crown`), with the label HOSS! / DOUBLE HOSS! / SET 'EM! / SWING!. It plays **first**, on the felt only
  (`Components/Celebration`, clipped to the felt's box), under 2 s (`--hoss-motion-celebrate`: 1.8 s wood, 1.5 s neon);
  the hand summary opens after it, and only on those hands. The hand's shout waits for it too.
- **Game won**: Crown rain (`trophy`), Victory fan (`fan`) and Fireworks finale (`finale`), in the won screen's hero.
- `wwwroot/hoss-celebrate.js` draws them (DOM + CSS transforms, theme colours only). **No flashes** (WCAG 2.3.1): nothing
  lights the whole screen, no bright full-area change. **A tap or key skips it** (a short fade) and the summary opens.
  **Reduced motion:** a still seal with the label, for the same time; the sound and buzz are the ladder's own.
- They follow the **Reactions** switch (off: the summary opens as before); sound and buzz stay on Sound and Vibration.
  First look and catch-up never celebrate (`Impact` is null there).
- Pinned by `CelebrationsShould` (the pick: when, which, never twice) and `CelebrationShould` (bUnit: the felt plays it
  before the summary, a skip, Reactions off, the won screen).

## Settings

- **Sound: on by default** (it was off; before that, on).
- **Music: on by default** (it was off): from the first tap on a device with no stored choice; a player who turned it
  off keeps it off.
- **Remembered on this device.** Sound, Vibration and Music are kept in localStorage under `hoss-settings`
  (`{"sound":false,"vibration":true,"music":true}`, `SettingsMemory`), in the browser and in the iOS app's web view alike.
  `Layout/SettingsKeeper` (in `MainLayout`, so on every page) reads it back on the page's first render, before the
  table can play a cue (a table plays nothing on its first look), and writes it whenever the player flips either
  switch. Nothing stored means the defaults (Sound, Vibration and Music on); a missing field takes its default (a
  value stored before Music existed plays the music); a stored `"music":false` keeps it off; a value that is not ours is
  ignored. Once the stored choice is applied the keeper calls `GameSettings.MarkRecalled()`, and `MusicPlayer` asks
  for nothing before that, so a player who turned Music off never hears it begin. Guided and Reactions stay per visit. Listed on the privacy page and in
  `docs/privacy-inventory.md`; pinned by `SettingsKeeperShould`.
- **Vibration: on by default**, as before. On the web it only acts on a touch screen (`pointer: coarse`) with
  `navigator.vibrate`; in the iOS app it plays UIKit haptics (below).
- Both are switches in the settings sheet (the gear in the top-right corner of every screen, `Layout/CornerBar`), and
  the corner's sound button mutes Sound and Music together in one tap and brings back what was on with the next
  (`GameSettings.Mute`/`Unmute`; it shows muted while nothing is audible). Both off: `Game.razor` makes no call at all.
- **Audio unlock:** browsers start Web Audio only after a user gesture. With Sound on, the table tells the module so
  as it opens (`want(true)`; `want(false)` when the player turns Sound off), and the player's first tap or key then
  creates the `AudioContext` inside that gesture, so the first sound after it plays. The module never creates one
  before the page has had a gesture (`navigator.userActivation.hasBeenActive`); a sound before that is skipped
  silently. A context that is suspended, or interrupted on iOS (a call, the app in the background), is resumed on the
  next sound or tap. Nothing in the module throws.
- **Back from the background (iOS):** WebKit can leave the app's `AudioContext` stuck after the app was in the
  background: interrupted with a resume that never settles, or "running" with its clock stopped. The music then never
  came back until the app was restarted. So when the page is shown again, the context gets 1.5 s to be running with its
  clock moving; if it is not, `hoss-feedback.js` closes it and drops everything made on it (`revive`), and tells
  `hoss-music.js` (`onRenew`), which starts the music over on a new context: at once where the page may start audio
  itself, else from the next tap. A tune that takes over 20 s to fetch and decode is given up, so a stuck decode never
  holds the music back for good. `tests/Hoss.JsTests` breaks the context both ways on a fake page to pin it
  (`feedback.test.mjs`: the replacement; `music.test.mjs`: the music starting over on the new context).

## Music

The owner's decisions (2026-12-14): one quiet tune per theme, pre-rendered from our own melodies, playing everywhere,
behind a switch of its own that is off by default.

| Theme | Tune | Loop |
|---|---|---|
| Wooden table | **"Brass Rail Waltz"**: a slow 3/4 waltz in D. Mountain dulcimer melody over its drone strings, a low guitar bass on 1, autoharp strums on 2 and 3; a fiddle joins with a counter-line for the second eight bars. | 16 bars, 32.75 s |
| Neon | **"Night Shift"**: relaxed chiptune in A minor, 96 bpm. Stepped-triangle bass, a thin pulse arpeggio through a ping-pong echo, a pulse lead with a soft octave layer, a pulse-width pad, kick, noise snare and hats; the lead rests for bars 9 to 12 while a high counter-arpeggio answers. | 16 bars, 40 s |

### Christmas carols

The owner's decision (2026-12-15): in the Christmas season each theme plays three carols instead of its tune, arranged
in its own style, in a random order. In season means what the decorations follow: the `Christmas` feature flag on and
December 1 to January 6 (`SeasonCalendar`), i.e. a `SeasonLook` cascaded by `HossThemeProvider`; out of season, or with
the flag off, the theme's tune as above. Music stays behind the `Music` flag and the player's Music switch.

| Carol | The melody (public domain) | Wooden table (folk) | Neon (arcade) | Length |
|---|---|---|---|---|
| **Silent Night** | Franz Xaver Gruber, 1818 | 6/8 in D, a lullaby: the dulcimer over the autoharp picked string by string, the guitar bass on 1 and 4; the fiddle's counter-line from the second phrase. | 6/8 in D: the pulse lead over a rocking pulse arpeggio and triangle bass, no drums; the pad and a soft hat from the second phrase. | 60 s |
| **Deck the Halls** | *Nos Galan*, traditional Welsh (18th century) | 4/4 in D, 107 bpm: the verse twice, bass on 1 and 3, autoharp strums on 2 and 4; the fiddle joins the second time. | 4/4 in D: the verse twice, octave-bounce bass, an eighth-note arpeggio; the pad, kick, snare and hats the second time. | 78 s |
| **Jingle Bells** | James Lord Pierpont, 1857 (the chorus) | 4/4 in G, a relaxed 112 bpm: the chorus twice as Deck the Halls, with sleigh bells the second time. | 4/4 in G: as Deck the Halls, with noise-register sleigh bells the second time. | 75 s |

- **Only the melodies are borrowed**, and all three are long in the public domain. The notes were written down for
  Hoss from the traditional tunes (`tools/music/carols.py`), not copied from any modern arrangement, recording, MIDI or
  score file; the harmony, accompaniment, counter-lines, intros and endings are our own arrangements, synthesized by
  `tools/music/render.py` with the theme tunes' own instruments (no samples). Instrumental only: no lyrics anywhere.
- **A fuller, more realistic sound than the theme tunes.** The owner heard the first renders as "metallic and
  clinky" (2026-12-15). The notes, arrangements and instruments are unchanged; the instruments themselves were rebuilt
  and checked against real recordings (below).
  - **Wood:**
    - Every string is plucked, not excited with noise (`pluck_shape`): the excitation is the slope of a string pulled
      aside at the pick, as the bridge feels it, so the partials fall off like a real pluck's, plus a little of the
      pick's own noise. Its upper partials ring for seconds, as on the real recordings' spectrograms.
    - The autoharp (`autoharp`) strums from G2 up (`chord(...)["strum"]`), plucked a fifth of the way along. Its
      strings ring through a body (`AUTOHARP_BODY`) that radiates the lowest notes weakly, as a soundboard does, until
      the chord bar damps them (`Ringing`).
    - The mountain dulcimer (`mountain_dulcimer`) has two steel strings 2 cents apart per course, picked near the end
      and ringing about 8 s until the next note stops them; the drones ring on to the next bar. Its high frets are a
      little softer.
    - The playing varies as a player's does: four plucks per string, a harder pluck brighter as well as louder, a
      stopped string dying in 45 to 85 ms, a strum's pace 8 to 13 ms a string. Each pluck carries a short hiss of
      the pick or quill (`pick_noise`), as heard on the real recordings.
    - The guitar bass (`warm_bass`) is thumbed with a round pluck and carries the low end of the mix; a soft room
      blends it all (`folk_room`).
  - **Neon:**
    - The pulses are wider (lead 38%, arpeggio 30%, instead of 25% and 12.5%) with their sharp edges filtered off.
    - The lead is doubled 7 cents sharp, and the triangle bass is filtered and heavier.
    - The noise drums and bells are softer, and the room is larger (`round_off`).
  - **Theme tunes:** the Brass Rail Waltz plays with the carols' wood voices too (the owner's pick after hearing
    both; `render_waltz(warm=False)` still renders its earlier voices). Night Shift is unchanged.
- **How the wood voices were checked:** each instrument was measured the same way as real CC0 recordings from
  Freesound. The recordings were used only for comparison and are not in the repository:
  - an autoharp chord strike, sound 254348 by cmorris035;
  - autoharp glissandos up and down, sounds 413987 and 413988 by scruss;
  - Appalachian dulcimer chords, sound 167517 by jurpobiltema. This was the only CC0 mountain dulcimer recording
    there; the other "dulcimer" results were hammered dulcimers or a home-made instrument.

  The measures, each taken from a clip's onset:
  - the spectral centroid, where the sound's weight sits;
  - the share of energy above 3 kHz and below 300 Hz;
  - the decay over 0.2–2 s, in dB per second, of the whole sound and of its 2–6 kHz band (how long the upper
    partials ring);
  - the pick's hiss: the 4–12 kHz level in the first 25 ms over that at 150–400 ms.

  Ours are the average of four strums with different plucks (a G chord on the autoharp; the dulcimer's drones and
  melody string), through the instrument's body, without the room.

  | Instrument | Centroid | >3 kHz | <300 Hz | Decay | 2–6 kHz decay | Pick hiss |
  |---|---|---|---|---|---|---|
  | Autoharp, real (rod strike; glissandos) | 0.9; 1.2 kHz | 4; 7% | 37; 15% | −6 dB/s | −12 dB/s | +14 dB (rod) |
  | Autoharp, ours first | 2.5–5.7 kHz | 25–60% | 0–1% | −57 to −121 dB/s | | |
  | Autoharp, ours with noise-excited strings | 1.1 kHz | 5% | 23% | −7 dB/s | −15 dB/s | +9 dB |
  | Autoharp, ours now | 1.1 kHz | 6% | 28% | −6 dB/s | −11 dB/s | +6 dB |
  | Dulcimer, real (median of its cleanest, longest-ringing strums) | 2.2 kHz | 21% | 10% | −9 dB/s | −10 dB/s | +6 dB |
  | Dulcimer, ours first | 1.8–3.2 kHz | 19–36% | 2–14% | −23 to −28 dB/s | | |
  | Dulcimer, ours with noise-excited strings | 2.2 kHz | 26% | 6% | −8 dB/s | −17 dB/s | +9 dB |
  | Dulcimer, ours now | 2.2 kHz | 19% | 12% | −9 dB/s | −12 dB/s | +5 dB |

  The folk carols' mix now measures 1.3–1.5 kHz centroid, 11–14% above 3 kHz and 19–33% below 300 Hz (the noise-excited
  strings: 1.8–2.1 kHz, 19–25%, 14–25%): the bass carries the bottom, the strings' fundamentals the middle.

  - **The autoharp's gap:** our old strings were far too bright and thin, and died in about a second where a real one
    rings for ten.
  - **The dulcimer's gap:** our old one's brightness was already in the real range, but it died three times too
    fast. That short "plink" was the clink.
- **Played through, not looped:** each carol has a short intro and an ending that rings out, and its file fades to
  silence over its last 2.5 s. The page asks the module for the theme's playlist (`ThemeMusic.For(theme, season)`:
  `christmas-folk` or `christmas-arcade`); `hoss-music.js` plays a carol through and, as it fades, cross-fades into the
  next (1.5 s), then the next, for as long as Music is on.
- **Random order:** each round plays all three in a shuffled order, then reshuffles; a new round never starts with
  the carol that just ended, so the same carol never plays twice in a row. The module's `seed(n)` makes the shuffle
  repeatable (the tests use it; the game uses `Math.random`).
- **Theme change in season:** both playlists share one round of carols, so switching between the wooden table and neon
  keeps the same carol playing, in the other theme's style (`jingle-bells-folk` becomes `jingle-bells-arcade`), from
  the same playback position; if the other arrangement is shorter, from as near its end as it reaches before it hands
  over (0.5 s before `duration - 2.5 s`). The carols still to come in the round stay the same, so the next carol is one
  not yet played in the round and starts from its beginning. This holds across switching back and forth, Music off and
  on, and the page hidden and shown (#351).
- **Everything else as above:** the same level and loudness (-16 LUFS files), ducking, fade on hide (a carol resumes
  where it was when the page is shown again), the theme cross-fade (the other theme's arrangement of the same carol carries on from the same position, #335, #351), the ambient
  iOS session, best effort throughout. Only the carol playing (and, for a moment, the next) is decoded: about 23 to
  30 MB each, so a carol leaves memory once the next has taken over.
- **Files:** `<carol>-folk` and `<carol>-arcade` (`silent-night`, `deck-the-halls`, `jingle-bells`), Opus 40 kb/s
  and AAC 64 kb/s, 360 to 640 KB each (a little leaner than the loops, being about twice as long). The iOS app bundles
  all 16 files, about 7.8 MB.

- **Files:** `src/Hoss.Ui/wwwroot/music/<tune>.ogg` (Opus 64 kb/s) and `.m4a` (AAC 96 kb/s), 340 to 510 KB each (the
  carols: above),
  in `Hoss.Ui`'s static assets, so the iOS app bundles them. `hoss-music.js` fetches one only once Music is on (Opus
  where the browser says it plays it, else AAC, else the other) and decodes it once. A decoded loop holds about 12 to
  15 MB; only the tunes that may play again soon stay decoded.
- **Seamless loop:** the tune is the same every pass, so `tools/music/render.py` renders three passes and keeps the
  middle one (its start carries the first pass's ringing and reverb). Each file holds that loop plus half a second of
  the same music either side, so the codec's edges and the AAC encoder's priming never reach the loop point; an
  `AudioBufferSourceNode` loops one loop's length inside it. The loop point is where both decoded formats repeat most
  exactly (just before the downbeat, where the plucks have died down), found by the render script and written into
  `hoss-music.js` (`seams`); measured in Edge's own decoder the step there is under 0.01 of full scale, smaller than
  the music's ordinary sample-to-sample movement. The loop lengths are whole samples at 44.1 and 48 kHz.
- **Where:** everywhere: the landing page, the lobby and the table (`Layout/MusicPlayer` is in `MainLayout`). It tells
  the module the theme's tune (`ThemeMusic.For`) with Music on (its carols' playlist in season), `null` with it off;
  with Music off the module is not even loaded. **Music is on by default** (owner's decision, it was off): a device with
  no stored choice plays it from the first tap.
- **Starting:** browsers start audio only after a gesture. A page that has had one (the switch's own tap, a page
  reached by tapping) starts at once; a freshly opened or reloaded page starts on the first tap or key (`pointerdown`,
  `touchend`, `keydown`): before it no `AudioContext` is made and no file is fetched. Fade in 0.05 s, just enough to avoid a click (#335; it was 1.5 s).
- **Level:** one fixed level, no slider: the files are at -16 LUFS and play at a gain of 0.045, about -43 LUFS, the
  level the owner heard in the prototype (8 to 10 dB under the cues). The device volume does the rest. Each tune has
  its own gain over that (`gains` in `hoss-music.js`, #335): the files match at -16 LUFS, but the neon tunes
  (night-shift, the arcade carols) put most of their energy below 400 Hz, which a phone's or laptop's small speaker
  hardly plays, so they were heard well under the wooden ones. The gains match what a small speaker plays of each tune
  (measured through a 4th-order high-pass at 500 Hz) to the wooden waltz: night-shift +5.1 dB, the arcade carols +5.8 to
  +7.6 dB, the folk carols within half a dB.
- **Ducking:** under every cue but the card flicks and the bid tok (`deal`, `card`, `collect`, `bid`), the music drops
  to 0.45 (about -7 dB) for the cue's length and comes back over about half a second. The module hears each cue
  through `hoss-feedback.js`'s `onCue`; with Sound off there are no cues and nothing ducks.
- **Theme change:** the old tune fades out over 1.5 s while the new one comes in over 0.05 s; the new theme's tune
  carries on from the playback position the old one had reached (#335; each tune used to resume where it last stopped,
  so the other theme's tune started from the beginning). The same tune, after Music off and on or the page hidden,
  resumes where it left off.
- **Hidden page:** fades out over 0.6 s when the page is hidden (`visibilitychange`: another tab, the app in the
  background) and back in, where it left off, when it is shown.
- **iPhone:** the music plays through the cues' own `AudioContext` (`hoss-feedback.js` `audioContext()`), made with the
  ambient audio session (below), so the ring/silent switch mutes it and it mixes with the player's own music or podcast
  instead of stopping it; the iOS app's `AVAudioSession` is ambient too. No `<audio>` element, so no lock-screen
  controls.
- **Sound and Music are independent switches:** music without the clicks, or the reverse; both off, nothing plays.
  The corner's sound button is the one control over both: one tap turns both off, the next brings back what was on.
- **Tests:** `MusicPlayerShould` (what the page asks of the module), `SettingsKeeperShould` (remembered, on by
  default, a stored off wins, old values), `SettingsSheetShould` (the switch), `CornerBarShould` and `GameSettingsMuteShould` (the corner mute), `MusicFilesShould` (both formats shipped, sizes, the
  loop length the score was rendered to, each carol 40 to 90 s and played through, the module's playlists equal to
  `ThemeMusic.Carols`), `tests/Hoss.JsTests/music.test.mjs` (the module on a fake page and clock under `node --test`:
  the first-tap rule, the seam loop, formats and failed files, fades while hidden, the fresh start on a stuck context,
  ducks under a cue, in season the carols one after another, shuffled, never one twice in a row), and in a real browser
  `MusicShould` (on by default but nothing made, fetched or played before the first tap, then plays, swaps with the
  theme, plays on the landing page once remembered, through the ambient session, nothing fetched while off; the
  module's `state()` reports what plays, `next()` and `seed(n)` move and fix the shuffle).
- **Regenerating:** `python3 tools/music/render.py` (numpy and scipy in a scratch virtualenv, ffmpeg with libopus; see
  `tools/music/requirements.txt`) rewrites the files and the seams (`--tunes` or `--carols` for one kind only, an
  output folder to try a change without touching the shipped files); the scores are `tools/music/scores.py` and
  `tools/music/carols.py`.
  The output is byte-for-byte the same on every run with the same ffmpeg.
- **Not yet checked on a real device:** the silent switch muting the music, mixing with the player's own audio and the
  app going to the background, on an iPhone; playback on an Android phone.

## Silent mode, per platform

| Platform | What silences the sounds | Vibration |
|---|---|---|
| iPhone, Safari 17+ | The ring/silent switch: `hoss-feedback.js` sets `navigator.audioSession.type = 'ambient'` before it makes the `AudioContext`, and ambient audio follows the switch and mixes with the player's music instead of stopping it. | None on the web (Safari has no `navigator.vibrate`). |
| iPhone, Safari before 17 | No Audio Session API: WebKit's default for Web Audio, which usually follows the switch too (not guaranteed). | None. |
| The iOS app (`Hoss.Shell`) | The same switch: the app sets its `AVAudioSession` to `Ambient` with `MixWithOthers` at launch (`Platforms/iOS/AmbientAudio.cs`, logged as `audio session: ambient`), and the page sets the ambient type too. | UIKit haptics, regardless of the switch (iOS's own haptics setting still applies). |
| Android browsers | Nothing to read: there is no web API for the ringer mode, so the sounds play at the media volume (the volume rocker). Silent or vibrate ringer modes don't mute media. | `navigator.vibrate` on a touch screen. |
| Desktop browsers | The system or tab volume. | None. |

We do not guess silent mode (no probing audio output, no heuristics): where the platform gives no switch, the
player's own control is the sound button in the top-right corner (or the Sound switch in the settings sheet).
- **Reduced motion:** sounds still play (they are not motion). The deal's cards only fade in then, so the deal is
  **one tap** for the whole deal; a card played still taps once at its arrival time (the fade starts with the same
  delay).

## Sounds per theme

Each theme has its own set of the same thirteen cues (`cueSets` in `hoss-feedback.js`), chosen by the theme's name that
`Game.razor` sends with every cue (`Themes.Current.Name`), so a theme changed at the table is heard from the next cue
on. An unknown name plays the wooden table's set. The owner's choices (2026-12-14): keep the card sounds on wood, give
the wooden table wood, brass and plucked strings in place of the beeps, and make neon "more arcade".

Every cue keeps its moment, its timing and its loudness in both themes (the loudest 50 ms of each is within 2 dB of
the beep it replaced; `ThemeSoundsShould` measures it), and the motifs keep their intervals: success rises a fifth,
fail falls a major third, a bigger rung is one note further, the game is four notes up. Only the instrument changes.

| Cue | Wooden table | Neon |
|---|---|---|
| `deal` | a soft paper flick | the flick, a little brighter, with a tiny tick |
| `card` | a paper flick with a low thud | the flick with a soft kick drum |
| `collect` | an upward paper sweep | the sweep with a faint rising zap |
| `bid` | a small wooden block tapped on the table | a blip that jumps the octave |
| `count` | a small brass counter bell | a coin (B5, then a held E6) |
| `turn` | a double knock on the tabletop (like the `turn` vibration) | two notes sliding up (660 → 880 Hz), with an echo |
| `success` | two plucked mountain-dulcimer notes, C5 → G5 | a power-up: C5 → G5 over a rising zap and a triangle bass |
| `fail` | two palm-muted plucks, G4 → E♭4, with a low wooden thunk | G4 → E♭4 on a hollow square, sagging, with a bump |
| `hoss` | the wooden tok four times, quickening and rising a touch | the bid blip four times, quickening and climbing, a drum on the last |
| `successbig` | dulcimer C5 G5 C6, a faint bell on the top note | a 1-up: C5 G5 C6, each with its echo |
| `failbig` | muted plucks G4 E♭4 C4, the thunk on the last | G4 E♭4 C4, the last sinking with a wobble |
| `fanfare` | a quick autoharp strum, then the dulcimer up C5 E5 G5 C6 with a bell | level clear: C5 E5 G5, a held C6 with vibrato over a sparkling arpeggio |
| `fall` | slow muted plucks G4 E♭4, then a low C dying on a thunk | game over: G4 E♭4 C4, slow, the last sinking with a wide wobble |
| `slam` | the right bar slammed down: the card's slap, a deep tabletop thump, its wood ringing and a crack of splinters | the flick over a big kick drum dropping away, the noise channel's crash and a falling zap |
| `heartbeat` | a low lub-dub (issue 372): the same at both tables | the same |
| `wahwah` | a sad wah wah wah wahhh on a muted horn (issue 372): the same at both tables | the same |

How they are made: wood blocks, the knock and the bell are a few decaying sine partials (modal synthesis) with a
little filtered noise; the strings are Karplus-Strong plucks, computed once per pitch into a small buffer and kept,
so a pluck costs what a card flick does; neon is pulse waves (12.5, 25 and 50 % duty), a triangle bass and a noise
"drum", as the old consoles had. Noise and strings come from a seeded generator, so a cue sounds the same every time.
Notes start within 300 ms (the game's fanfare and fall within 750 ms); the plucked strings and the bell ring out a
little longer (at most about 1.5 s for the wooden fanfare), quietly. Neon's cues end within 750 ms.

**For other audio on the page** (the background music): `audioContext(create)` returns the module's one
`AudioContext` (with the ambient session on iOS already set), so everything shares the silent switch and the unlock;
`onCue(callback)` calls back with `{ sound, theme, start, end }` (seconds on that context's clock, `end` from `spans`)
for every cue as it is scheduled, so music can duck under it; it returns the function that stops the calls.

## Implementation

- `src/Hoss.Ui/Table/TableCues.cs`: the pure mapping (view before, view after, the theme's timings) → tones and
  buzzes, the shout mapping and the 40 ms merge rule. Unit-tested in `tests/Hoss.UiTests/Table/TableCuesShould.cs`.
- `src/Hoss.Ui/Pages/Game.razor`: computes the cue where it computes the motion, and sends it after the render
  (`OnAfterRenderAsync`), so the taps start with the animations they follow.
- `src/Hoss.Ui/wwwroot/hoss-feedback.js`: the synthesis (both themes' sets, `cueSets`) and the patterns; schedules each
  tone on the audio clock and each vibration with a timer, then vibrates through the browser or hands the pattern to the
  host's relay. `ThemeSoundsShould` (E2E) renders every cue of both sets offline and checks it sounds, ends, keeps its
  loudness and differs between the themes.
- `src/Hoss.Ui/Haptics.cs`, `src/Hoss.Ui/Layout/HostHaptics.razor`: the host haptics hook and its relay (the iOS app).
- `src/Hoss.Ui/Layout/MusicPlayer.razor`, `src/Hoss.Ui/Theme/ThemeMusic.cs`, `src/Hoss.Ui/wwwroot/hoss-music.js`: the
  music (above); `tools/music/`: its scores and renderer.
- `src/Hoss.Ui/Table/Thrill.cs`: the thrilling moments' moods (above), pure, read by `TableCues`.

## The iOS app

iOS Safari and the app's WKWebView have no `navigator.vibrate`, so the browser path does nothing on an iPhone. The
app (`src/Hoss.Shell`) plays the same patterns with UIKit's haptics instead, at the same moments and behind the same
Vibration switch:

- **One scheduler.** `Game.razor` sends the app exactly the cue it sends the web (`play(tones, buzzes, timbre)`), and
  `hoss-feedback.js` schedules each pattern at its `at` on the same timers, with the same reduced-motion rule. Only the
  last step differs: when a host relay is registered (`useHost`), the module hands it each pattern as it is due instead
  of calling `navigator.vibrate`.
- **The relay.** `AddHossUi(..., haptic)` takes an optional `Func<string, Task>` (`Haptics`), like `openLink`.
  `Layout/HostHaptics` (in `MainLayout`, so it is registered before any table cue) hands itself to `useHost` on its
  first render when the host passed a hook, and its `[JSInvokable] Vibrate(pattern)` calls the hook, only with
  Vibration on. On the web nothing is registered. First load and catch-up stay silent exactly as on the web: no cue
  is sent then. `HostHapticsShould` pins this.
- **The native side.** `Hoss.Shell/Platforms/iOS/NativeHaptics` maps each name:

| Pattern | Web (`navigator.vibrate`) | iOS app |
|---|---|---|
| `deal` | 12 ms tap per card | `UIImpactFeedbackGenerator` light impact per card |
| `card` | 12 ms tap | light impact |
| `turn` | double knock (35, 60, 35 ms) | two medium impacts, 95 ms apart (the knock's tap + pause) |
| `nudge` / `nudgeagain` / `nudgelast` | the idle reminder, firmer each time (above) | two light impacts / three medium / warning notification then two heavy |
| `trickwon` / `tricklost` | 14, 55, 30 / 45 | light then rigid impact 70 ms later / one soft impact (0.7) |
| `hoss` / `doublehoss` | the quickening roll / two more taps | medium impacts (0.5) at 0, 90, 160, 215 ms then heavy (0.8) / two more, heavy (1.0) |
| `handwon` / `handlost` | 16, 60, 22, 60, 40 / 80, 70, 30 | `UINotificationFeedbackGenerator` success / warning |
| `bigwon` / `biglost` | 16, 50, 22, 50, 34, 90, 110 / 130, 80, 60, 80, 30 | success, then a heavy impact (1.0) at 200 ms / error |
| `win` | 20, 50, 28, 50, 36, 50, 48, 120, 180 | success, heavy impacts 0.6 / 0.8 / 1.0 at 220 / 330 / 440 ms, success at 640 ms |
| `loss` | 140, 110, 260 | error, then a heavy impact (0.5) at 300 ms |
| `slam` | 60, 45, 25 | a full heavy impact, then a rigid one (0.6) 65 ms later |
| `heartbeat` | 30, 110, 55 | a heartbeat: medium (0.5), then heavy (0.8) 140 ms later |
| `decisive` | 90, 45, 45, 45, 25 | a full heavy impact, then rigid ones at 135 ms (0.7) and 225 ms (0.4) |
| `wahwah` | 150, 230, 150, 230, 150, 230, 650 | three medium impacts (0.7) 380 ms apart, then soft ones (0.6) 50 ms apart for 650 ms |
| `triumph` | 70, 90, 70, 90, 70 | three heavy impacts, 160 ms apart |

  iOS plays nothing when the phone's system haptics are off, in Low Power Mode, or without a Taptic Engine; nothing
  else needs a permission. An unknown name is logged as a warning and not played. From iOS 17.5 the generators are
  made for the app's view (`GetFeedbackGenerator`, the constructors are obsolete there); before, with the constructors.
- **Proof on a simulator.** A simulator has no haptic engine, so `NativeHaptics` logs every pattern it plays at Debug
  (`haptic: turn (two medium impacts, 95 ms apart)`; a phone logs warnings only). Run the app with
  `HOSS_RENDER_PROBE=1` and, after the landing page renders, `RenderProbe` sends a turn cue to `hoss-feedback.js`'s
  `play` until a pattern is played: `haptic: turn` then shows in the app's log. (CI no longer runs this: the "iOS app
  renders" check was removed, docs/ios-release.md.)

## Licensing

Every sound is generated at runtime by Hoss's own code in `src/Hoss.Ui/wwwroot/hoss-feedback.js` (Web Audio
oscillators, filtered noise, sine partials for the wood and the bell, and plucked strings computed by the code itself):
no samples or recordings, and no third-party audio assets. The music files (`src/Hoss.Ui/wwwroot/music`) are our own
work too: both theme melodies were written for Hoss (no traditional or borrowed tune), the Christmas carols are our
own arrangements of three public-domain melodies (Gruber's *Silent Night*, 1818; the Welsh *Nos Galan*, the tune of
*Deck the Halls*; Pierpont's *Jingle Bells*, 1857), written down from the tunes themselves with nothing taken from any
modern arrangement, recording or score file (see Christmas carols above), and `tools/music/render.py`
synthesizes every note itself (plucked strings and the fiddle by physical modelling, the chiptune voices as plain
waveforms and a noise register), with no samples, loops or presets from anywhere else. Three CC0 recordings from Freesound were
only measured, to check the wood voices against real instruments (see Christmas carols); none is in the repository or
in the music.
The success and fail motifs are two plain intervals chosen for this game (a rising fifth, a falling major third), not
a tune from any game, jingle or song; the bigger rungs only add a note to them (an octave, the root), and the game's
four notes are a plain major arpeggio. The neon coin, power-up, 1-up and game-over are our own short figures in that style, built on the same intervals,
not copies of any game's sounds. The sounds and the music are covered by the repository's own license.
