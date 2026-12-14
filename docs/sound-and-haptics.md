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
| A trick is taken, nobody shouts a win for your team | `collect`: a soft upward sweep as the trick starts to gather (`landed + Hold`) | none | It marks the gather without judging it: a lost trick is not a "fail". |
| A trick is taken with a shout for your team (your team's "Mine!", their "Rats!", a trump over an ace or king) | `success` in place of the sweep | none | The one success sound. About every other ordinary trick gets a shout, so it stays a treat. |
| Your ace or king trumped by them | `fail` in place of the sweep | none | The one fail sound, for the one trick that genuinely stings. |
| A bid placed (any seat) | `bid`: one quiet wooden tok | none | Bidding is slow and turn-based; a tiny tick marks that it moved on. |
| Hoss called, Double Hoss, a stuck dealer | (only the bid tok) | none | Teases and table drama: the shout says it, a sound would overdo it. |
| Hand scored | `success` (made it, set them, clean sweep, a swing your way) or `fail` (set, they made it, their sweep or swing), as the summary opens (after the last trick has gone, like the shout); then `count`: one light chime as the score lands (`+ Count`) | none | The hand's one big verdict, then a single chime instead of a tick per point. |
| Game over | `success` or `fail`, at once (the game-won screen replaces the table) | `win`: a rising pattern (20, 50, 30, 50, 60 ms) / `loss`: one longer 260 ms buzz | The only long patterns in the game. |
| Your move arrives (bid, trump, swap, give, play, deal) | `turn`: the two-note cue (660 → 880 Hz), quieter than before; 250 ms after the change's other sounds | `turn`: a double knock (35, 60, 35 ms) | Waiting for your input. Not on a scored hand or game over: the summary or the game-won screen is the cue. |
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

The sound goes by the shout's moment and mood, never its words: an emoji shout sounds like any other.
The outcome sound follows the Sound switch, not the Reactions switch: it marks what happened, the shout is its
words. With Reactions off, the same tricks still get their success sound.

## Settings

- **Sound: on by default** (it was off; before that, on).
- **Remembered on this device.** Sound and Vibration are kept in localStorage under `hoss-settings`
  (`{"sound":false,"vibration":true}`, `SettingsMemory`), in the browser and in the iOS app's web view alike.
  `Layout/SettingsKeeper` (in `MainLayout`, so on every page) reads it back on the page's first render, before the
  table can play a cue (a table plays nothing on its first look), and writes it whenever the player flips either
  switch. Nothing stored means the defaults (both on); a key with only one switch keeps the other's default; a value
  that is not ours is ignored. Guided and Reactions stay per visit. Listed on the privacy page and in
  `docs/privacy-inventory.md`; pinned by `SettingsKeeperShould`.
- **Vibration: on by default**, as before. On the web it only acts on a touch screen (`pointer: coarse`) with
  `navigator.vibrate`; in the iOS app it plays UIKit haptics (below).
- Both stay in the game info sheet. Both off: `Game.razor` makes no call at all.
- **Audio unlock:** browsers start Web Audio only after a user gesture. With Sound on, the table tells the module so
  as it opens (`want(true)`; `want(false)` when the player turns Sound off), and the player's first tap or key then
  creates the `AudioContext` inside that gesture, so the first sound after it plays. The module never creates one
  before the page has had a gesture (`navigator.userActivation.hasBeenActive`); a sound before that is skipped
  silently. A context that is suspended, or interrupted on iOS (a call, the app in the background), is resumed on the
  next sound or tap. Nothing in the module throws.

## Silent mode, per platform

| Platform | What silences the sounds | Vibration |
|---|---|---|
| iPhone, Safari 17+ | The ring/silent switch: `hoss-feedback.js` sets `navigator.audioSession.type = 'ambient'` before it makes the `AudioContext`, and ambient audio follows the switch and mixes with the player's music instead of stopping it. | None on the web (Safari has no `navigator.vibrate`). |
| iPhone, Safari before 17 | No Audio Session API: WebKit's default for Web Audio, which usually follows the switch too (not guaranteed). | None. |
| The iOS app (`Hoss.Shell`) | The same switch: the app sets its `AVAudioSession` to `Ambient` with `MixWithOthers` at launch (`Platforms/iOS/AmbientAudio.cs`, logged as `audio session: ambient`, checked by CI's "iOS app renders"), and the page sets the ambient type too. | UIKit haptics, regardless of the switch (iOS's own haptics setting still applies). |
| Android browsers | Nothing to read: there is no web API for the ringer mode, so the sounds play at the media volume (the volume rocker). Silent or vibrate ringer modes don't mute media. | `navigator.vibrate` on a touch screen. |
| Desktop browsers | The system or tab volume. | None. |

We do not guess silent mode (no probing audio output, no heuristics): where the platform gives no switch, the
player's own control is the Sound switch in the game info sheet.
- **Reduced motion:** sounds still play (they are not motion). The deal's cards only fade in then, so the deal is
  **one tap** for the whole deal; a card played still taps once at its arrival time (the fade starts with the same
  delay).

## Timbre per theme

Wood uses a warm triangle wave; neon a soft chip-tune square through a low-pass at under half the level. Card noise
is a little brighter on neon. The theme's name is passed with each call; there are no new tokens.

## Implementation

- `src/Hoss.Ui/Table/TableCues.cs`: the pure mapping (view before, view after, the theme's timings) → tones and
  buzzes, the shout mapping and the 40 ms merge rule. Unit-tested in `tests/Hoss.UiTests/Table/TableCuesShould.cs`.
- `src/Hoss.Ui/Pages/Game.razor`: computes the cue where it computes the motion, and sends it after the render
  (`OnAfterRenderAsync`), so the taps start with the animations they follow.
- `src/Hoss.Ui/wwwroot/hoss-feedback.js`: the synthesis and the patterns; schedules each tone on the audio clock and
  each vibration with a timer, then vibrates through the browser or hands the pattern to the host's relay.
- `src/Hoss.Ui/Haptics.cs`, `src/Hoss.Ui/Layout/HostHaptics.razor`: the host haptics hook and its relay (the iOS app).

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
| `win` | rising pattern (20, 50, 30, 50, 60 ms) | `UINotificationFeedbackGenerator` success |
| `loss` | one 260 ms buzz | `UINotificationFeedbackGenerator` error |

  iOS plays nothing when the phone's system haptics are off, in Low Power Mode, or without a Taptic Engine; nothing
  else needs a permission. An unknown name is logged as a warning and not played. From iOS 17.5 the generators are
  made for the app's view (`GetFeedbackGenerator`, the constructors are obsolete there); before, with the constructors.
- **Proof on a simulator.** A simulator has no haptic engine, so `NativeHaptics` logs every pattern it plays at Debug
  (`haptic: turn (two medium impacts, 95 ms apart)`; a phone logs warnings only). CI's "iOS app renders"
  (`ios-shell.yml`) runs the Release build with `HOSS_RENDER_PROBE=1`: after the landing page renders, `RenderProbe`
  sends a turn cue to `hoss-feedback.js`'s `play` until a pattern is played, and `ios-render-check.sh` fails unless
  `haptic: turn` appears in the app's log.

## Licensing

Every sound is generated at runtime by Hoss's own code in `src/Hoss.Ui/wwwroot/hoss-feedback.js` (Web Audio
oscillators and filtered noise). There are no audio files, no samples or recordings, and no third-party audio assets.
The success and fail motifs are two plain intervals chosen for this game (a rising fifth, a falling major third), not
a tune from any game, jingle or song. The sounds are covered by the repository's own license.
