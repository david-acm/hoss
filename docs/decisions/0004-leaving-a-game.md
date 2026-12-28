# ADR 0004: Leaving a game, stand-in bots and coming back

**Status:** accepted · 2026-12-12

## Context
The owner asked for "a way to abandon a game and have the host replace [the player] with a bot", and decided:
- **Who replaces:** "Any player still seated". Whoever is still at the table sees "Replace with a bot" on the
  empty seat; the first tap wins; there is no host role.
- **The empty seat:** "Pause until replaced". Play stops when it is the empty seat's turn; the table shows
  "<name> left · waiting for a bot" until someone taps Replace (Easy or Medium).
- **Coming back:** "Even after replaced". The player who left can come back to their seat even after a bot took
  it; the bot steps out and they get the seat (with its current cards) back.

The owner approved the events and endpoints this needs. Rule decision 13 in [rules.md](../rules.md) records the
play side.

## Decisions

**Three V1 events, three slices.**
- `PlayerLeft(PlayerId, Seat)` from `LeaveGame`, `POST /api/games/{id}/players/{playerId}/leave`.
- `BotTookSeat(Seat, Name, Level, By)` from `ReplaceWithBot`,
  `POST /api/games/{id}/players/{playerId}/replace-with-bot` `{seat, level}` (the route's player is the person
  who taps). The type name differs from `BotSeated`, so the Polecat aliases do not collide. (Since 2026-12-28 the lobby
  stores it too, when a seated bot's level is changed: ADR 0003.)
- `PlayerReturned(PlayerId, Seat)` from `ReturnToSeat`, `POST /api/games/{id}/players/{playerId}/return`.

**The seat keeps its player id.** `SeatedPlayer` gains `Left` and `StandIn` (the bot's name). A stand-in bot
sets `Bot` to its level on the *same* `SeatedPlayer`, so it plays under the seat's id.
- Every past bid, the winning bid and every card stay attributed to the seat, and the deciders that look a
  player up by id (bidding won, playing alone) keep working whoever holds the seat now.
- The existing bot driver needs no change: `BotTurn.Due` fires for a seat with `Bot` set, so it plays a
  stand-in like any bot (through the slices' deciders, seeing only its own seat), and never for a seat that
  waits (`Left` with no `Bot`). That is the pause.
- A returning player clears `Left`, `Bot` and `StandIn`. The cards are whatever the seat holds by then.
- `GameView` shows the stand-in's name and level (`PlayerView.Name`, `Bot`) and `PlayerView.Left`; a player who
  left gets no cards in their view until they come back.

**Rules (each refusal is an `IHossError`, a 400).**
- Leave: a seated person (`NotAPerson` for a bot, `PlayerLeftTheGame` when already gone), only while the game is
  in play (`GameNotInPlay` in the lobby or once won). The lobby keeps its behaviour: there is still no leaving a
  lobby seat (its back link only goes home).
- Replace: a seated person who has not left; only a seat that waits (`SeatNotLeft` otherwise, including one a
  bot already took, which makes the first tap win); a known level; in play. The bot's name is one nobody else
  at the table shows (`BotNames.StandInFor`), preferably not the leaver's.
- Return: only a player who left (`PlayerNotLeft`), whether the seat waited or a bot holds it; in play.
- A seat that waits makes no move: deal, bid, trump, the swap, the partner's card and playing a card refuse its
  id (`PlayerLeftTheGame`, via `Domain/Seating`). A stand-in's moves use the same id and are allowed.
- A player who left cannot start a rematch. A rematch seats a stand-in as that bot, and a seat that still waited
  as its player.

## Consequences
- With no person left at the table the game simply stays paused; nothing times out.
- There is no authentication (as before): a request carrying the id of a seat a bot holds acts for that seat.
  The UI never sends one: the player who left sees the table without a hand and COME BACK TO YOUR SEAT.
- UI: the table's own round "Leave game" button, beside the ⓘ in the top bar (only for a seated player in a game in
  play), asks first (STAY / LEAVE in a centred dialog; it used to be a row in the info sheet); the seat badge shows LEFT; people at the table get
  "Replace with a bot" (Easy / Medium) under it; the status line reads "<NAME> LEFT · WAITING FOR A BOT" at the
  paused move. Reopening the game URL (or the home page's way back to a game) shows COME BACK TO YOUR SEAT.
