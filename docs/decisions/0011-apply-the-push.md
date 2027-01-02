# ADR 0011: Apply a push's view when it is safe, behind a flag

**Status:** proposed · 2026-12-22 (#405; draft PR #407, for the owner's review). Amends the "the page ignores the payload
and re-reads" rule of the realtime design (CLAUDE.md, Realtime).

## Context
Every `GameChanged` push makes every open page read the whole game again as its seat (`GET /api/games/{id}?playerId=N`).
In the load tests on staging (#99) that read was about 83% of all calls, and the database's limit is its query CPU. The
push already carries the table's public view; the page ignored it for two reasons: a group push has no viewer, so it
carries nobody's cards (PR #21), and pushes can arrive out of order (#94).

Measured on the experiment branch (#405): about 60% fewer re-reads from pushes, the chaos suite and 220 seeded explore
runs ending in identical states both ways. The load tests showed about 15% more throughput on S2 and no change on S1.

## Decision
`GameSession.OnPushAsync` answers a push. With `GameSession.ApplyPushes` off it re-reads, as before. The table page sets
`ApplyPushes` from the **`PushPayload`** flag, **off by default**; the lobby page always re-reads. On, the page applies
the pushed public view, keeping its own `Hand` and `ReceivedCard` and clearing its own results (`LegalPlays`,
`LegalBids`, `Advice`), only when nothing private can have changed (`PushedView`):
- same game, `Version` newer than the view shown (#94's guard; a push no newer is skipped);
- same `HandNumber`, this seat's card count and `PartnerAsk` unchanged, and not this seat's turn;
- no trick has just been led that this seat has yet to play to (only its own read carries `NextPlays`, which then holds for
  that trick): one read a trick more, 2026-12-26;
- the seat is seated and has not left;
- not in the lobby (the push carries the rematch `Series` only once the game is finished, below);
- not the lone player or their partner until the view shown has the first trick of a lone hand won (the partner's card
  changes the lone hand without changing its count, so a view from before that trick may be from before the swap): the
  view shown, not the push, since 2026-12-28;
- no read error is showing (only a read that gets through clears it).

Anything else re-reads, as do the seat's own commands and a reconnect's catch-up (#97). The push carries every public
field the read has: `GameChangedHandler` adds `Series` for a finished game, as `GetGame` does
(`GameChangedShould` pins push equals read). It reads no series for a lobby push: the lobby always re-reads, and the
rematch chain's query has no index.

## Consequences
- Turning the flag on cuts database reads; turning it off brings back the old behaviour at once, with no deploy.
- A field `GetGame` adds outside the stored game must be added to the push too, or the page must re-read where it shows.
- The load tool (`tools/Hoss.Load`) follows the target's flag (`GET /api/features`), so a load run measures what the
  target's players would do.
- No timed re-read is added, except at a table that has waited too long for a bot (ADR 0006).
