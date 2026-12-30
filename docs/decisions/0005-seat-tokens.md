# ADR 0005: Seat tokens

**Status:** accepted · 2026-12-13

## Context
Anyone who knew a 6-digit game code could read any seat's hand (`GET /api/games/{id}?playerId=N`) and move for any
seat: every seat command took `playerId` from the route (or, for the deal, the body), and nothing proved the caller
sat there. Player ids are small and sequential. The owner approved fixing this without logins, including the API
contract change and a new stored event.

## Decisions

**A secret per seat.** The person who takes a seat gets a seat token: 128 cryptographically random bits, base64url
(`Domain/SeatToken.New`). The endpoint draws it (deciders stay pure and receive its hash) and returns it once, as
`JoinGameResponse.SeatToken`.

**Only the hash is stored.** `HossEvents.V2.PlayerJoinedV2(PlayerId, Name, Team, Seat, SeatTokenHash)` replaces
`V1.PlayerJoined` for new joins; `HossGame` folds both (V1 gives a seat with no hash). The type name differs, so
Polecat's alias (`player_joined_v2`) does not collide with V1's. SHA-256 costs one line and means the event stream
and the snapshot never hold a usable token. `SeatedPlayer.SeatTokenHash` is never shown: `GameView` stays the only
way a game leaves the server.

**Every seat move needs it, in the `X-Hoss-Seat` header.** `Features/SeatGuard` is Wolverine middleware, added in
`Program.cs` to every chain whose route has `{playerId}` (ready, bids, trump, partner-card, given-card, cards,
rematch, leave, replace-with-bot, return, bots, bot-level). It runs after `[WriteAggregate]` loads the game and answers a missing or
wrong token with a 403 ProblemDetails titled `SeatTokenRequired`, before the decider runs, so nothing is appended.
`DealHand` names its seat in the body, so it has its own `Before` calling the same check. An unknown player passes
through to the decider's 400 (`PlayerNotInGame`) and a missing game to the 404: there is no seat to protect.
A move that takes a body has it read before the check, so a body that can't be read is a 400 with or without the token
(it was a 403 without one until the moves took their request as one record). It gives nothing away about the seat, and
nothing is loaded or appended.

**The read never 403s.** `GET /api/games/{id}?playerId=N` shows seat N's cards only with its token; otherwise it
returns the public view (card counts), as it does with no `playerId`.

**Who is open without a token (`SeatToken.Proves`).**
- A seat with a hash needs the matching token (compared in constant time), also while a stand-in bot plays it
  (the person who left uses it to come back).
- A seat taken before this change has no hash and stays open, so games in progress at the deploy keep working.
  It never gains a token: only a join issues one, and nobody could be handed a new one safely.
- A bot's own seat (`BotSeated`) has no hash and is closed: nobody moves for a bot over HTTP. `BotTurnHandler`
  calls the deciders directly, so bots are unaffected. `AddBot` is a seat move too
  (`/players/{playerId}/bots`): only a seated person, with their token, adds a bot.

**A rematch keeps each person's token.** The new game seats each person with the same hash (`RematchDecider.NewGame`),
so the token their browser already holds opens the new seat; there is no safe way to hand the other three a fresh
one. A seat that had no token in the finished game has none in the rematch.

**Coming back keeps the token.** `ReturnToSeat` is itself a guarded move, so only the token holder can take the seat
back; issuing a new token there would need another stored event and adds no protection.

**UI.** `GameSession` puts the token on each of its own requests in one place, `SendAsSeatAsync`; the visit's other
calls (usage events, feedback, settings) never carry it. It comes from the join response, or from `SeatMemory` when a
page loads. `SeatMemory` (localStorage `hoss-seat`) stores the token with the
seat, so RESUME, reloads, PLAY WITH BOTS, the lobby join and the rematch all keep it. A seat remembered before this
change has no token and still opens a token-free seat.

## Consequences
- A player who switches browser or clears storage can watch their game but no longer play their seat; for a game
  in play the table can give the seat to a bot (ADR 0004).
- The token travels in a header over TLS; it is not in the URL, so it does not land in logs or browser history.
- The deploy smoke script (`infra/scripts/smoke-api.sh`), the Alba harness (`Harness/SeatKeys`) and the E2E tests
  (`SeatBook`) send each seat's token.
