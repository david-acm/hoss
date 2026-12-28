# Closing or minimizing the game

A player who closes Hoss, or has it off the screen for more than a few seconds, has **left the game**, exactly as if they had tapped
Leave game (owner, December 27, 2026; [ADR 0004](decisions/0004-leaving-a-game.md)). The table reads "ANA LEFT", someone there can give
the seat to a bot, and Ana finds COME BACK TO YOUR SEAT when she is back, also after a bot has stepped in.

How long is **one setting**, and it changes with no deploy, no restart and no new app.

| Setting | Written as | Unset |
|---|---|---|
| `Hoss:AwaySeconds` | a whole number from **1 to 300** | **10** |

- `0` switches it off: only the Leave game button leaves.
- Anything else (`ten`, `2.5`, `-1`, `301`) counts as 10. It never stops the game, and the log says so (a Warning).
- **Why 10:** reading a message or turning a call down takes less, and so does loading the page again, which looks the same as closing it
  until the page is back. Below 5, a reload on a slow phone can cost the seat. Much above it, the table waits for someone who is gone.

## How the server knows

A phone stops an app within seconds of leaving the screen, so the time runs on the server (`Features/LeaveGame/AwaySeats`), in memory:

- Each seated player's page says when it goes off the screen and when it is back (`hoss-presence.js` → `Components/PagePresence` →
  `GameHub.PageShown`, only with the seat's token).
- A page's connection to the game hub that ends is a page that closed.
- When no page of a seat has been on screen for the whole time, `AwayLeaver` leaves for that player through the Leave game
  button's own rules (`LeaveGameDecider`): the same stored event, and the same push to the table.

## What happens when

| | |
|---|---|
| A glance at a message, a call turned down, the app switcher, the share sheet | Back within 10 seconds: nothing happened. The notification list and the share sheet don't hide the app at all |
| A call taken, a message answered, the phone locked | Left after 10 seconds. One tap has the seat back. Hoss doesn't keep the screen on, so a phone that locks itself while others play counts too |
| Sending the invite link from the lobby | Nothing: a lobby seat is never left. If the game starts while the player is still away, they have 10 seconds from the start |
| The app swiped away, the tab closed | Left after 10 seconds |
| The page loaded again | Nothing, once the new page is up within the 10 seconds |
| Two tabs, or a phone and a laptop | The seat is kept while any of them is on screen |
| Another tab in front, or the browser's window fully covered | Counts as minimized: the browser tells the page the same thing |
| The network drops for a moment | Nothing, as a rule. The app tries to connect again every 2 seconds for the first minute, and at once when it is back on screen or the phone is back online. The seat is safe if it gets through before the server's time below runs out |
| The network is gone for longer | In the app the server gives a silent connection up after 15 to 30 seconds, then the 10 run: some 25 to 40 in all. On the website it is about three minutes: the server keeps a lost page that long, in case it comes back |
| Everyone else is a bot | The same. The bots play on to that seat's move and wait there; nobody else can give the seat away |
| Someone alone in LEARN TO PLAY | The same |
| Leaving the table for the home page without the button | The page asks "Leave the game?" first, as before; after LEAVE the seat now counts as left too, 10 seconds later |
| The server restarts, or a new version goes live | Nobody leaves because of it: a stopping server counts nothing, and the pages still open say so to the new one. Someone who had closed the app just before is not counted any more: their seat stays theirs until they come back |

A phone that changes networks without noticing that its connection died (Wi-Fi to mobile) finds out by the same silence the server does. That can
take longer than the server waits, so in rare cases it costs the seat with the table still on screen; one tap has it back.

What it can't tell apart: a player whose phone has died from one who closed the app, and a page that was closed from one that is being loaded again
(both are given the time). For a few seconds in a deploy a page can already be on the new server while the old one, not yet told to stop, still counts
its old connection. That can cost a seat in the worst case, and one tap has it back.

**App versions:** iPhone 1.0 and 1.0.1 don't say whether they are on screen, so the server never counts them: their players leave with the button
only, as before. At a table with newer players they do see "ANA LEFT" and can give the seat to a bot.

## Setting it in production

It goes into the App Configuration store the app already reads ([feature flags](feature-flags.md#the-store)). You need the App
Configuration Data Owner role on the store, as for a flag. A running app picks a change up within about five minutes; production's settings have no
label (the dev site's have `--label dev`).

```bash
STORE=$(az appconfig list -g rg-hoss-shared --query "[0].name" -o tsv)

# set
az appconfig kv set --name "$STORE" --key Hoss:AwaySeconds --value 20 --auth-mode login --yes

# off: only the Leave game button leaves
az appconfig kv set --name "$STORE" --key Hoss:AwaySeconds --value 0 --auth-mode login --yes

# clear: 10 seconds again
az appconfig kv delete --name "$STORE" --key Hoss:AwaySeconds --auth-mode login --yes
```

Each seat left this way is one log line, `Game 4242: seat 3 was left for its player, away too long` (category
`Hoss.Features.LeaveGame.AwayLeaver`), beside the `PlayerLeft` milestone every leaving has: that is how to count the two apart.
