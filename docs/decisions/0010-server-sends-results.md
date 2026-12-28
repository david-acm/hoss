# ADR 0010: The server sends results; the app owns words and motion

**Status:** accepted · 2026-12-16 (owner's decisions on the architecture review of 61eff67)

## Context
`Hoss.Shared` (`Trumps`, `BidRules`, `HandScore`, `HandStrength`) is compiled into the server **and** the app, so the app
re-computes some rule results itself: which cards may be tapped (`TableView.Playable`), which bids the pad offers
(`TableView.LegalBids`), which card is winning the trick, and the advice (the bid estimate, the coach's suggestion, the
swap's default ask and gift). Today the website and its server deploy together, and every merged UI change reaches
TestFlight within the hour. Once the app is in the App Store that ends: App Review takes days, some players never update,
and [ADR 0009](0009-app-api-compatibility.md) keeps the server serving every released build. Then a rule change makes an
installed old app **lock a card the server would accept** (the player is stuck), and every advice tweak needs an app
release. Of the 108 app PRs so far, 57 were pure presentation and 25 client state: most app change cannot move whatever
we decide, and that is right.

## Decision
**The server sends results; the app owns words and motion.** The rules stay in one place (`Hoss.Shared`, run by the
server's deciders); what they conclude for the viewer's seat is sent in `GameResponse` as additive fields, and the app
shows it. Seat privacy is unchanged: `GameView` stays the only way `HossGame` leaves the server, a seat's results go
only in that seat's own view (the `GET` with its token), never in the push, never to a spectator.

What moves, in phases, each its own PR and each working with old app builds (they ignore new fields and keep their own
computation in their binary):
- **Phase 0:** a read check beside ADR 0009's request check (ADR 0009 is amended below), and a plain English `detail`
  on every rule error's ProblemDetails.
- **Phase 1:** the viewer's `LegalPlays` and `LegalBids`, and the trick's `WinningSeat` (public, so in the push too).
  The app uses them and no longer computes playability, the bid pad's legality or the winning card itself; the legal set
  arrives with the view the player is looking at, so taps stay instant.
  *Added 2026-12-26:* the viewer's `NextPlays`, the cards that will follow once their turn comes in the trick already led,
  so the app grays out the others and offers an early choice while they wait. A field of its own, not `LegalPlays` sent
  sooner: that one still means "you may play these now" to every build and to the load tool.
- **Phase 2:** one call for a bot table, `POST /api/games/with-bots {name, level, team, learn?}`: create, seat, bots,
  ready, all or nothing, answered like `JoinGame` (with the seat token). PLAY WITH BOTS and LEARN TO PLAY use it; the
  old calls keep working for old builds. Its decider runs CreateGame's, JoinGame's, AddBot's and ReadyUp's deciders in
  turn, so the table obeys exactly the rules of the separate calls (the second place, after `Features/Bots`, that may).
- **Phase 3:** advice on request (`advice=true`, sent only in Guided mode or LEARN TO PLAY), for the viewer's own move,
  from the Hard bot's judgment over `BotView` (the viewer's cards and public play only), on a fixed time budget and cached
  per game, version and seat. It carries a **reason code**, never a sentence.
  Built as `GetGame/Advisor` (pure: Hard's move, read off into an `AdviceReason`) and `GetGame/AdviceCache` (one advice
  worked out at a time, seeded by game, version and seat, so a re-read gets the same; a read waits at most 250 ms, then
  takes Medium's advice and Hard's lands in the cache for the next read). Measured on seeded four-Hard games
  (`AdviceCostShould`, nightly), one core of the dev machine: p99 3.5 ms, the dearest (a bid) 15 ms, so the budget is
  a guard, not the common path. It covers the coach's suggestions, Guided mode's PARTNER HAS IT tags and the bid hint;
  the partner's pre-selected gift in the Hoss swap stays the app's (it is the swap's default, not Guided advice).

**What stays in the app:**
- **Layout:** seat-relative positions, every screen, the no-scroll rule.
- **Words:** every line a player reads (status lines, summaries, coach text, shouts, bot lines, error wording, the
  reason codes' sentences), so each language lives in one place (`Hoss.Ui/Text`).
- **Motion and cue timing,** found by comparing two views (`TableMotion`, `CardMotion`, `TableCues`, `Impact`,
  `Celebrations`, `Reactions`), and **sound and haptics** (the iOS haptic relay too).
- **Theme and season** looks.
- **Immediate tap feedback:** the app answers a tap at once from the view it holds; the server judges the move.
- **Retries and reconnect:** 409 retries, version ordering, `AnswerLost`/`Unreachable`, the hub's reconnect.
- **Device memories:** seat, settings, records, what's new, the last bot level (records stay device-only).

**Errors.** A rule error's 400 keeps its title (the rule's name, which the app words itself) and gains `detail`, one
plain English sentence (`Rejection.Detail`, never echoing what a player typed). The app shows its own words for every
title it knows and the detail only for one it does not (a rule added after it was built), instead of "Something went
wrong (400)".

**Deferred:** content endpoints for shouts, bot lines and coach text (`GET /api/content?locale=...`). They need a cache,
an offline fallback, a version and a locale on the server just as Spanish lands in the app, and copy-only changes have
been rare. Revisit after launch and Spanish.

## Why not
- **The server sends wording too:** puts UI concerns on the server and doubles the Spanish work.
- **Keep the split:** an old installed app could block a legal move after a rule change, and advice could not be tuned
  without App Review.
- **Remote UI** (the website in the app's web view, or server-driven screens): contradicts ADR 0007/0008, needs the
  network for every screen, and risks App Review.
- **Prefer the server's result but fall back to the app's own copy:** two sources of truth in the new build, and a stale
  copy would quietly win whenever a field went missing. Old builds keep their copy anyway; new builds use the server's.

## Consequences
- A rule change ships with a server deploy and every installed build plays by it.
- `GameResponse` grows a few seat fields; the push grows by one int (`WinningSeat`). Advice costs CPU per advised read,
  bounded by its budget and cache (phase 3 states the numbers).
- Renaming or removing a field a released build reads would break it silently, so the read check (ADR 0009, amended)
  guards every field the app reads, as the request check guards what it sends.
