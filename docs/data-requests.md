# Data requests: removing a name or a feedback note

The privacy page (`/privacy`) tells players they can email to have the names in a game or their feedback removed.
This is how the owner does it. There is no HTTP endpoint for either: both are JasperFx commands of the app
(`src/Hoss.Web/DataRequests`), run inside the production container, and they print game codes, seats and note ids
only, never a name or a note's text (not even the name being removed). Nothing is logged.

Owner decisions behind it: a removed name is **masked** in the stored events (not deleted: the game's events stay, so
the scores, the other players and the series still read the same) and shows as its seat, "Player 3"; a feedback note is
**deleted for good**; games are kept until someone asks (`OwnerDetails.GameDataRetention`).

## What each command does

**`redact-player --game <code> --name <name> [--dry-run] [--force]`** (`Hoss/DataRequests/PlayerRedaction`):

- Finds the person (never a bot) seated under that name in that game, ignoring case and outer spaces.
- Walks the game's rematch chain: back along the stored `RematchStarted` links (`GetGame/RematchChain`) and forward
  along `RematchGameId`. A rematch copies the four names, so every game of the night is covered.
- Masks the person's join event (`PlayerJoined` / `PlayerJoinedV2`, the only events that carry a person's name) in
  each of those games to `Player <seat + 1>`, or `Removed player` when someone at that table already has that name.
  It is one Polecat masking pass (`ApplyEventDataMasking`, archived events included), so it commits all or nothing.
- Rebuilds each game's snapshot from its events (`RebuildSingleStreamAsync<HossGame>`) and checks that the snapshot
  and the events' fold both show the placeholder. An archived stream keeps its snapshot, patched in place.
- Refuses, changing nothing, when a game of the chain is not finished and changed within the last hour (players may
  still be moving). `--force` overrides it; the game plays on with the placeholder.
- `--dry-run` prints which games and seats would change (and whether a game would be refused) and changes nothing.
- Exit code 0 when it removed the name (or the dry run found it), 1 otherwise.

**`remove-feedback --id <guid> [--dry-run]`** (`Hoss/DataRequests/FeedbackRemoval`): tombstones the note's
`feedback-<id>` stream (its events and stream row are deleted, not archived) and deletes its `FeedbackNote` inbox
document, in one commit. The id is the one the feedback inbox (`/feedback-inbox`) shows on each note.

The first run of `redact-player` on a database creates an empty `hoss.pc_doc_ievent` table and prints its DDL:
Polecat's masking pass asks for it. It stays empty and is harmless.

## Running it in production

1. **Find it.** For a name: the game's code and the name, from the email. Check them with
   `curl -s https://<fqdn>/api/games/<code> | jq '.players[] | {seat, name}'` (the public view; it also wakes the app,
   which scales to zero after 10 minutes without traffic, and `exec` needs a running replica). For feedback: find the note
   in the feedback inbox and copy its id.
2. **Open a shell in the container** (the app's own identity and connection string are already there):

   ```bash
   RG=rg-hoss-prod
   az containerapp exec -g $RG -n ca-hoss-web-prod --command sh
   ```

3. **Dry run first**, in that shell:

   ```sh
   cd /app
   dotnet Hoss.Web.dll redact-player --game 123456 --name "Their Name" --dry-run
   dotnet Hoss.Web.dll remove-feedback --id 3f2504e0-4f89-11d3-9a0c-0305e82c3301 --dry-run
   ```

   Read the games and seats it lists. If it says a game is still in play, wait an hour, or ask the person whether the
   game is over and add `--force`.
4. **Run it** without `--dry-run`. It ends with `Done.` (or `deleted.`); a `CHECK FAILED` line names the game whose
   snapshot did not take the placeholder: run the command again (masking an already masked join is harmless), and if it
   still fails, open an issue with the game code only.
5. **Verify** from outside: `curl -s https://<fqdn>/api/games/<code> | jq '.players[] | {seat, name}'` shows the
   placeholder on that seat, for each game code the command listed; the inbox no longer lists the note.
6. **Close the shell** (`exit`). Nothing of the command is kept in the container after a restart.

## Backups and what to tell the person

Azure SQL keeps point-in-time backups for **7 days** (the default; [deploy.md](deploy.md#database-sku-and-replicas)). A
removed name or note is still in those backups until they age out, within 7 days of the removal; nothing restores
them unless the owner restores the database. The logs and Application Insights never carry a name or a note's text
(docs/telemetry.md), so nothing else holds them. Reply to the person that it is done and that backups age out
within 7 days.

**Record only the date and the game code (or the note's id)** of each request handled, never the name or the text.
