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
- In that overlap the two copies run different versions on one database: `DeployOverlapShould` plays games through both
  ([deploy-overlap.md](../deploy-overlap.md)).
- Raising `maxReplicas` above 1 needs one of the rejected options below first; `ConnectionsShould` shows what breaks.
- No periodic re-read: an open (or forgotten) tab would read SQL forever and keep the serverless database from pausing.

## Options rejected (prices approximate list prices, to be checked in the Azure calculator)
- **Call the API and the hub in-process** from the circuit instead of through the public URL: no Azure cost, but it
  gives up the UI running from a host that isn't the API server (a MAUI shell), and still needs a backplane for pushes
  between copies.
- **Azure SignalR Service** as the backplane: Free tier (20 connections, 20k messages a day, no SLA) is too small;
  Standard about $49 a month per unit of 1,000 connections; a new package (`Microsoft.Azure.SignalR`).
- **Redis backplane:** Azure Cache for Redis Basic C0 about $16 a month, no SLA; a new package
  (`Microsoft.AspNetCore.SignalR.StackExchangeRedis`).
