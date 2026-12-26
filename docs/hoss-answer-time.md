# The time to answer a Hoss

After a Hoss, everyone else at the table has a few seconds to call Double Hoss ([rules](rules.md), decision 5); then no answer is a
pass. How many seconds is **one setting**, and it changes with no deploy, no restart and no new app.

| Setting | Written as | Unset |
|---|---|---|
| `Hoss:HossAnswerSeconds` | a whole number from **1 to 30** | **3** |

- `0` is no limit: the table waits for every answer, as it does on any other turn, a player who left included.
- Anything else (`ten`, `2.5`, `-1`, `31`) counts as 3. It never stops the game, and the log says so (one Warning).

## What follows it

- **The bar** under the PASS and DOUBLE HOSS buttons runs that long. The server sends the number with the game
  (`GameResponse.AnswerSeconds`), so the website and every iPhone version that has the bar follow a change by themselves.
- **The server** passes for whoever has not answered, half a second after the bar is empty (`HossAnswerTime.Network`: the time for
  the Hoss to reach a phone and the answer to come back).
- **The bots** answer 1.1 to 1.5 s after the Hoss, up to three of them within 2.7 s. Below 3 seconds they hurry in proportion, so they
  still answer inside it; above it they are no slower, so more time makes it easier for a person to be last.
- **A Hoss keeps the time it was called with** (`BidPlaced.AnswerSeconds` in its event). A change is for the next Hoss, so the
  bar and the server never disagree about one that is waiting.
- **A LEARN TO PLAY table** shows no bar: the learner has up to a minute, or the setting if that ends later.
- **iPhone 1.0 and 1.0.1** have no bar and ignore the number. The server's limit holds there all the same: the buttons go away when it is up.

A page opened (or reloaded) while a Hoss waits starts its bar full, though the time runs from the Hoss. At 3 seconds nobody sees
it; at 30 the buttons can go away with some bar left.

## Setting and clearing it in production

It goes into the App Configuration store the app already reads ([feature flags](feature-flags.md#the-store)). You need the App
Configuration Data Owner role on the store, as for a flag. A running app picks a change up within about five minutes;
production's settings have no label (the dev site's have `--label dev`).

```bash
STORE=$(az appconfig list -g rg-hoss-shared --query "[0].name" -o tsv)

# set
az appconfig kv set --name "$STORE" --key Hoss:HossAnswerSeconds --value 5 --auth-mode login --yes

# what is set
az appconfig kv list --name "$STORE" --key "Hoss:HossAnswerSeconds" --auth-mode login -o table

# clear: 3 seconds again
az appconfig kv delete --name "$STORE" --key Hoss:HossAnswerSeconds --auth-mode login --yes
```

The app logs `Time to answer a Hoss in force: 5 seconds` each time it changes (category
`Hoss.Features.PlaceBid.HossAnswerTime`), which is how to check that a change arrived.

`Hoss__HossAnswerSeconds` as an environment variable works too (local dev, staging); the store wins over it.

The rules in the app say "a few seconds", so no text has to change with it.
