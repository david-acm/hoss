# Two versions at once: the seconds of a deploy

In a deploy the new version starts while the old one still answers players, so for some seconds **both move the same games**
in one database ([ADR 0006](decisions/0006-one-app-copy.md)). The new one begins at once: it plays every bot turn that is
due. The old one stops last and leaves its queue to the new one. A rollback is the same the other way round.

`DeployOverlapShould` (`tests/Hoss.WebTests/Chaos`) runs the version a pull request replaces beside the pull request's own,
on every pull request:

| Test | What it does |
|---|---|
| `Keep_a_table_whole_while_both_versions_move_it` | Four people sit down on the previous version, on tables it made itself. The new version starts in the middle of the first hand and brings the tables up to its own. Then each request goes to one version or the other, until each version has made every kind of move on a table the other had just moved. After each move the saved game must be what its events make it, and a page of the other version must be at that move. Before each bid and card, both must allow the same ones: a changed rule shows there. |
| `Go_on_when_one_version_takes_over_from_the_other` | A bot waits to deal on one version when the other starts, which must deal at once, and only one of the two deals. The next time the first one stops, and the other must deal from the message left in the queue. Once as a deploy, once as a rollback. |
| `Queue_only_what_the_previous_version_can_handle` | Every message a server may leave in the queue must have the name and the fields, of the same type, that the previous version looks for. |
| `Store_only_what_the_previous_version_can_read` | Every event in the recorded games ([Samples](../tests/Hoss.Tests/Replay/Samples/README.md)) must be one the previous version can read. New kinds of event are caught here, since the first test only makes moves both versions know. |

## When it fails

A game would break, or go on wrong, for people playing during the deploy. Why a stored name matters to the old version:

- **It decides each move from all the game's events.** An event it has no class for is left out with no error, so it decides as
  if that never happened, or can't move the game at all.
- **It puts the move onto the saved game**, which the pages and the bots read. A field it does not know is gone once it saves.
- **A queued message under a name it does not know** is never handled, so a bot stops playing.
- **It works on the tables as the new version leaves them.** The new one changes them as it starts, with the old one's games in them.
  A change the store can't make to tables that exist (one more column in a saved game's key) stops the new version from starting at all.

First ask whether the name has to change. Renaming the C# property and keeping the stored name
(`[JsonPropertyName("trickLeader")]`) is safe in one deploy.

### A stored name that has to change, or a new event: two deploys

1. **Read it.** The first pull request reads both the old and the new name and still stores the old one. A new event gets its
   class and its `Apply` and nothing stores it yet: list it in `NotStoredYet` (`SampleCoverageShould`).
2. **Wait until that version is live** (the pull request's comment says *Production*). A deploy can skip a version when merges come
   close together, so the merge alone is not enough.
3. **Store it.** The second pull request stores the new name, takes it out of `NotStoredYet` and records today's games. The
   code that reads the old name stays: stored games have it.

A saved field that has to go takes three: stop reading it, then stop saving it (`[JsonIgnore]`), then remove it.

A queued message is the same as an event: first handle both, then send the new one.

### A change the owner accepts

A new rule can't be the same in both versions, and a break of a few seconds may be worth it. That is the owner's decision. Add the
pull request's branch, the test and the reason to `tests/Hoss.WebTests/Chaos/deploy-overlap-accepted.txt`: that test is then skipped
for that branch only. A setting or a feature flag that is switched on after the deploy avoids the break instead.

## What it does not cover

- **A saved field only the new version has.** The old version drops it when it saves, whatever the change does. The new one must cope
  with it missing until the next hand or game sets it. The test fails only when a later move goes wrong for it.
- **An open page of the old version talking to the new server.** It reloads when its server stops. The iOS app's requests are checked
  against its released version ([ADR 0009](decisions/0009-app-api-compatibility.md)).
- **The time people have to answer a Hoss.** It is off on both servers, so the test's bids don't race it.
- **Both servers saving one table in the same instant.** The store refuses the second save whatever the version; `ConcurrencyStormShould` covers that.
- **Versions further apart than one merge.** The previous version here is `main` before the merge.

## Run it

```bash
export HOSS_PREVIOUS_SERVER="$(bash tests/scripts/previous-server.sh /tmp/hoss-previous | tail -n 1)"   # origin/main's, in its own folder
dotnet test tests/Hoss.WebTests --filter FullyQualifiedName~DeployOverlapShould                          # needs Docker
```
