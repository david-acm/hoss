# Table limits: "Bot tables are full", "All tables are full"

When more people play than the servers can handle, Hoss can turn away **new** tables for a while instead of slowing down
for everyone. New bot tables wait first, then new tables with friends. A game already in play is never interrupted.
**Off by default everywhere:** without the two settings below nothing is ever turned away.

## The two settings

| Setting | Turns away | When |
|---|---|---|
| `Hoss:TableLimits:Bots` | a new bot table: PLAY WITH BOTS and LEARN TO PLAY | this many tables, of **both** kinds together, are in play |
| `Hoss:TableLimits:Friends` | a new table with friends: PLAY WITH FRIENDS | this many tables, of **both** kinds together, are in play |

Both are whole numbers. Unset, empty or `0` is no limit. With 28 and 35, bot tables stop at 28 tables in play and the last seven places
are kept for friends.

A mistake never stops the game from starting, and the log says what was made of it (one Warning):

| Written | Read as |
|---|---|
| the bot limit above the friends limit (50 / 35) | 35 / 35: bots never outlast friends |
| only the friends limit (- / 35) | 35 / 35, for the same reason (no warning) |
| only the bot limit (28 / -) | 28 / no limit: friends are never turned away (no warning) |
| not a whole number of 0 or more (`ten`, `-1`) | no limit for that one |

**Never turned away:** a move, a join by code, a return to a seat, a stand-in bot, a bot added in a lobby, a rematch. Only
`CreateGame` and `PlayWithBots` ask (`Features/TablesFull`).

## Setting and clearing them in production

They go into the App Configuration store the app already reads ([feature flags](feature-flags.md#the-store)): no deploy, no restart, no
Bicep. You need the App Configuration Data Owner role on the store, as for a flag. A running app picks a change up within about
five minutes; production's settings have no label (the dev site's have `--label dev`).

```bash
STORE=$(az appconfig list -g rg-hoss-shared --query "[0].name" -o tsv)

# set (example: S1). Raising: friends first. Lowering: bots first.
az appconfig kv set --name "$STORE" --key Hoss:TableLimits:Friends --value 35 --auth-mode login --yes
az appconfig kv set --name "$STORE" --key Hoss:TableLimits:Bots    --value 28 --auth-mode login --yes

# what is set
az appconfig kv list --name "$STORE" --key "Hoss:TableLimits:*" --auth-mode login -o table

# clear: no limit again
az appconfig kv delete --name "$STORE" --key Hoss:TableLimits:Bots    --auth-mode login --yes
az appconfig kv delete --name "$STORE" --key Hoss:TableLimits:Friends --auth-mode login --yes
```

The app logs `Table limits in force: 28 for bot tables, 35 with friends` each time they change (category
`Hoss.Tables.TablesRestore`), which is how to check that a change arrived.

`Hoss__TableLimits__Bots` / `Hoss__TableLimits__Friends` as environment variables work too (local dev, staging). In production a
variable set by hand is lost at the next infrastructure deploy; keeping it there would take two app settings in the Bicep. The
store needs neither, and wins over a variable.

**Staging and load tests:** leave them unset, or a run measures the refusals.

## Suggested starting numbers

| Servers | Comfortable, tables at once | `Bots` | `Friends` |
|---|---|---|---|
| Basic (5 DTU) | about 10 | 8 | 10 |
| S0 (10 DTU, prod) | about 25 | 20 | 25 |
| S1 (20 DTU) | about 35 | 28 | 35 |
| S2 with 1 vCPU | about 60 | 48 | 60 |

The friends limit is the comfortable number and the bot limit is about 80% of it, which keeps a fifth of the places for friends. The
basis is thin: one load test per size ([load testing](load-testing.md)), with virtual players that call the API as the iPhone app does.
Web players also keep a page open on the server, so real web traffic may weigh more. Start here, watch the database's DTU and the API's response
times in the [dashboard](telemetry.md#the-dashboard), and move both numbers together. **Change them whenever the servers change.**

## How tables are counted

`Tables/TablesInPlay` counts in memory, from the events each commit just wrote (a Polecat session listener, as the milestone log is), so it adds
no database call. One app copy runs ([ADR 0006](decisions/0006-one-app-copy.md)), so one count is enough.

- **A table counts** from its start until the game is won, its last person leaves, or nothing has changed there for **5 minutes**.
  A quiet table that wakes up counts again and is never turned away.
- **Many starts at the same moment:** checking the limit and taking the place are one step under a lock, before the game is stored. A start that then
  fails to be stored gives its place back after 30 seconds.
- **A restart:** with a limit set, the app reads the games changed in the last 5 minutes once, before it serves anything. Tables are
  counted by game code, so none counts twice. If that read fails or takes over 10 seconds the app starts anyway and each table
  counts again at its next move.

Weak points, all accepted:

- A closed tab holds its place for up to 5 minutes. After a restart, a quiet table can hold it for up to 5 minutes more.
- Rematches, and quiet tables that wake up, can take the count above the limit.
- While a deploy swaps the app, the old and new copies count apart for a moment.
- If the store cannot be reached when the app starts, there is no limit until it can.
- A friends' table filled with bots in its lobby counts against the friends limit. So does a bot table from an app build older
  than `POST /api/games/with-bots`, which starts it as a lobby.
- Tables are counted, not load: people sitting on the landing page or watching a finished game are not in the number.

## What a player sees

A card over the landing page, with the name still typed in and nothing sent again by itself. TRY AGAIN repeats the same start (the bot level
included); OK closes the card. Which card is decided with the count, in the same locked step:

**Only bot tables are full:** a bot table (or LEARN TO PLAY) was turned away while a table with friends would still be let in. PLAY WITH
FRIENDS on the card opens one.

> **Bot tables are full** — You can still play with friends, or try again in a few minutes. (PLAY WITH FRIENDS / OK / TRY AGAIN)
>
> **Las mesas con bots están llenas** — Puedes jugar con amigos o volver a intentarlo en unos minutos. (JUGAR CON AMIGOS / OK / REINTENTAR)

**All tables are full:** a table with friends was turned away, or a bot table with no room for friends either.

> **All tables are full** — Please try again in a few minutes. You can still join a friend's table with a code. (OK / TRY AGAIN)
>
> **Todas las mesas están llenas** — Vuelve a intentarlo en unos minutos. Con un código todavía puedes unirte a una mesa. (OK / REINTENTAR)

The server answers **400** `BotTablesFull` or `TablesFull` with `Retry-After: 60` and a plain English detail. It is a 400 on purpose: an app build
that does not know the title shows the detail of a 400 only ("Something went wrong (429)" otherwise), and no build sends a 400 again
by itself. Older builds therefore show the detail in their usual error strip, in English: "Bot tables are full right now. You can still play with
friends, or try again in a few minutes." or "All tables are full right now. Please try again in a few minutes."

## Seeing it happen

One Information line per table turned away, category `Hoss.Features.TablesFull`, with `Kind` (`Bots` or `Friends`), `FriendsLetIn`
(true: only bot tables were full), `BotLimit` and `FriendLimit`, and nothing about the player:

```text
traces
| where customDimensions.CategoryName == "Hoss.Features.TablesFull"
| summarize TurnedAway = sum(itemCount) by Kind = tostring(customDimensions.Kind), FriendsLetIn = tostring(customDimensions.FriendsLetIn), bin(timestamp, 10m)
```
