# Games as earlier versions stored them

Each folder holds made-up games written down by one version of Hoss: every event exactly as the store keeps it, and the
snapshot after it. `ReplayShould` reads them with today's code and expects the same state after every event;
`Hoss.WebTests/Replay/OldGamesShould` puts them in a real database and plays on. **Never edit or delete a sample**: a real
game may look like it. The players, seat tokens and feedback are invented, and nothing comes from production.

| Folder | Commit | What that version stored differently |
|---|---|---|
| `2026-12-12` | 7881c7d | as `2026-12-13`, and the lone player discards in a separate move, after the partner's card; no bots, no leaving |
| `2026-12-13` | bf85a1f | the player after the dealer leads the first trick; a set hand is played out; joins without a seat token |
| `2026-12-15` | af5c8ca | the snapshot does not keep the deal (`dealt`, `lastDeal`); feedback without a visit |
| `app-store-1.0` | 7d9668b | the server when App Store 1.0 went live: only the dealer answers a Hoss. The last server before that changed (64e9ccf) writes the same files, byte for byte |
| `2026-12-26` | c96f572 | everyone answers a Hoss, and the Hoss keeps its time to answer |
| `app-store-1.0.2` | 96948e5 | the server when App Store 1.0.2 went live. Stored as `2026-12-26` |

In a file, each event has the save (move) it was stored in, its type, its data and the snapshot fields it changed (`null`:
no longer there).

## Record today's version

At an App Store release, and in any pull request that adds a stored event, a stored field or a name to a stored enum
(`SampleCoverageShould` fails until a sample has it), from a clean commit:

```bash
HOSS_RECORD_GAMES=app-store-1.0.3 HOSS_RECORD_COMMIT=$(git rev-parse --short HEAD) dotnet test tests/Hoss.Tests --filter FullyQualifiedName~RecordSamplesShould
```

It takes about 15 seconds and writes `Samples/app-store-1.0.3`. Commit the folder and add a row above.

The folders before `2026-12-26` are older than the recorder. They were recorded by copying `tests/Hoss.Tests/Replay/*.cs`
onto that commit and fitting `SampleMoves.cs` to its deciders.

## When a test fails

The change would lose or alter stored games. Keep the old shape readable (a V2 event beside V1, a fold of both) rather
than changing the sample. A rule change that should also change how an old game reads is the owner's decision, and goes in
`KnownDifferences.cs` with its reason.

**Leave the event classes, their namespace and `HossGame` where they are in a refactor**: the store finds them by name. If
an event class must move or be renamed, register an upcast from its alias (`opts.Events.Upcast<TEvent>("trick_won", ...)` in
`CritterStack.cs`), which the store asks first, and make `HossStore.TypeOf` ask it too.
