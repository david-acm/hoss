# ADR 0006: One app copy, no SignalR backplane

**Status:** accepted · 2026-12-13 (owner decision on #97)

## Context
A table's live updates are SignalR pushes from the copy of the app that committed the move, to the clients connected
to that copy's hub (group `game-{id}`). There is no backplane, so a second copy never hears of them. The circuit's own
API and hub calls also go server-to-self through the public URL (`HossUi.cs`, `GameHubClient.cs`) without the
browser's sticky-session cookie, so with two copies they may land on either.

The chaos experiment `ConnectionsShould.Miss_a_move_committed_on_the_other_instance_until_the_players_own_next_read`
(#97) proves it: two hosts on one database, Ann's circuit and hub on A, Bob's move committed on B. B pushes to its own
clients only; Ann sees nothing until her own next read (after her own move, a page load or a hub reconnect).

The Container App runs `maxReplicas: 1` with `activeRevisionsMode: Single`, so two copies only overlap for the seconds
a deploy takes to switch revisions.

## Decision
Keep one app copy: `maxReplicas: 1` (`infra/modules/workload.bicep`), no backplane, and keep the server-to-self calls
(since #477 at the app's own configured address, `Api__Address`, instead of the page's).
Cost: $0.

## Consequences
- During a deploy's revision overlap, a page on the old copy can miss a push committed on the new one. It heals on its
  next read, move or reconnect: the old copy stops, the hub client reconnects to the new one (it never gives up while
  the page is open), rejoins the group and re-reads (#97); a lost circuit reloads to the same seat (`SeatMemory`).
- **The old copy stops 30 to 45 s after the new one starts, and a player watched a bot "think" for that long** (production's
  telemetry, December 23, 2026 to January 1, 2027: at least four games, 27 to 48 s each). So a table that waits for a bot looks
  for itself (`Hoss.Ui/Table/BotWatch`, amended January 1, 2027): 7 s after its last change, 18 s when the bot deals the next
  hand, then later and later up to every 30 s. Until the old copy stops, each run of bot moves shows after such a look.
- The page doesn't start its live connection afresh to get to the new copy sooner. The old copy, not yet told to stop, would
  take the closed connection for a player who left and give up their seat after `Hoss:AwaySeconds` ([away.md](../away.md)).
- In that overlap the two copies run different versions on one database: `DeployOverlapShould` plays games through both
  ([deploy-overlap.md](../deploy-overlap.md)).
- Raising `maxReplicas` above 1 needs one of the rejected options below first; `ConnectionsShould` shows what breaks.
- No periodic re-read while a person is to bid, name trump, swap or play: an open (or forgotten) tab would read SQL forever. So at a table with other
  people, a person's move can still be missed for the length of the overlap.

## Options rejected (prices approximate list prices, to be checked in the Azure calculator)
- **Call the API and the hub in-process** from the circuit instead of through the public URL: no Azure cost, but it
  gives up the UI running from a host that isn't the API server (a MAUI shell), and still needs a backplane for pushes
  between copies.
- **Azure SignalR Service** as the backplane: Free tier (20 connections, 20k messages a day, no SLA) is too small;
  Standard about $49 a month per unit of 1,000 connections; a new package (`Microsoft.Azure.SignalR`).
- **Redis backplane:** Azure Cache for Redis Basic C0 about $16 a month, no SLA; a new package
  (`Microsoft.AspNetCore.SignalR.StackExchangeRedis`).
