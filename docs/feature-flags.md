# Feature flags

Hoss switches features on and off without a deploy, from one **Azure App Configuration** store. A change reaches a
running site within about five minutes and the iOS app the next time it is opened or brought back to the front.

## The flags

The names and their defaults live in one place, `src/Hoss.Shared/Features/GetFeatures/HossFeatures.cs`; code reads a
flag only through `FeatureFlags.IsOn(HossFeatures.<Name>)`. A flag that is not in the store, or a store that can't be
reached, means the default.

| Flag | Default | When it is off |
|---|---|---|
| `ThemeSounds` | on (shipped) | Every theme plays the neon sound set: the wooden table loses its knocks, bell and dulcimer. |
| `Music` | on (shipped) | The Music switch is hidden from the settings sheet and no music plays (a tune already playing stops). |
| `Christmas` | on (shipped) | No seasonal layer, even from Dec 1 to Jan 6 (taking it down mid-season removes it from open pages). |
| `LearnMode` | off | No LEARN TO PLAY link on the landing page and no coach bubbles, even on a lesson's URL (`?learn=true`). |
| `BidHint` | off | Guided mode shows no "≈ 3 tricks if ♠ is trump" chip by YOUR BID. |
| `TrickHint` | off | Guided mode doesn't say why a trick was won. On, with Guided on: once a trick is taken the line above the hand says why ("9♥ won: trump beats ♠"), until the next trick has two cards or your card must follow a suit, and it stays under the last trick's cards in the sheet and the side panel. Dev pins it on (`FeatureManagement__TrickHint: 'true'` in `infra/env/dev.bicepparam`); a `TrickHint` flag labelled `dev` in the store wins. |
| `QuickReactions` | off | Your own badge is the plain badge (no fan), and nothing a seat says shows. The hub's `React` exists either way; the page never calls it. |
| `Series` | off | No series line on a rematch's lobby or game-won screen; PLAY AGAIN keeps its name. (The game reply carries `Series` either way.) |
| `Records` | off | No Records link on the landing page, no NEW BEST line or feat toast on the game-won screen, and nothing is recorded (`hoss-records` is neither read nor written). On: a record card kept on the device only (`Records/RecordBook`, `RecordMemory`, `Components/RecordsSheet`). |
| `BotVoices` | off | Bots wear the plain robot mark and say the table's words, as before. |
| `SeeTheHands` | off | No SEE THE HANDS link under the hand summary. (The game reply carries `LastDeal` either way.) |
| `HardBot` | off | The bot level sheet and Replace with a bot offer EASY and MEDIUM only. The server still takes `Hard` if asked. |
| `TipJar` | off | No Support Hoss row in Settings, no "Enjoying Hoss? Support it" link on the game-won screen, and no Supporter card back (`hoss-supporter` is neither read nor written). On: optional consumable tips in the iOS app or the web's `https` tip link (`Tips:WebLink`, Hoss's Ko-fi page when unset, none when set empty). The Support Hoss paragraph on the web's `/support` page (#305) is not behind this flag: it shows whenever the web host has a tip link, never in the iOS app. |
| `RatingPrompt` | off | The iOS app never asks for an App Store rating, and nothing about it is kept on the device (`hoss-rating` is neither read nor written). On: after at least 2 games finished on the device, Apple's rating prompt may be asked for on the game-won screen of a won game (once its celebration is over) or while the summary of a hand the player's team made a Hoss bid on is open, at most once in 30 days (#303). The web never asks. |
| `Spanish` | off | Every page is English and Settings has no language row, whatever the device's language or an earlier pick. On: the browser's or device's language (any `es-*` is Spanish) or the player's pick in Settings ([`spanish-glossary.md`](spanish-glossary.md)). Phase 1 translates the landing page, the lobby and the chrome around them; the table is still English. |
| `PushPayload` | off | Every `GameChanged` push makes the table read the game again as its seat, as before. On: the table shows the pushed public view (its own cards kept) when nothing private can have changed, and reads again otherwise: fewer database reads ([ADR 0011](decisions/0011-apply-the-push.md), #405). The load tool follows the target's flag. |
| `RateLimits` | **on** | The rate limits answer 429 with `Retry-After` ([ADR 0012](decisions/0012-rate-limits.md)): production enforces them with nothing set in the store. Off: a request past a limit still goes through, and the first one per limit, client and window is a `Hoss.RateLimits` Warning. Staging and dev pin it off (`FeatureManagement__RateLimits: 'false'` in their `.bicepparam`'s `appSettings`) for load tests; a `RateLimits` flag in the store (no label for prod, `dev` for dev) wins over both, so switching it off there stops prod refusing within about five minutes, no deploy. |
| `FamilyInvite` | off | The game-won screen keeps PLAY AGAIN and HOME only. On (#304): after a game the player sat at with three bots of their own (not a friends table, nor one where a bot stands in for a friend who left), one quiet line under them, "Play with your family" ("Juega con tu familia"), opens a new friends table under the player's name and its lobby, with the six-digit code and INVITE / COPY LINK ready; the usage event `FamilyInviteTapped` is sent once the table is open (not for a tap that could not open one). No new endpoint: the PLAY WITH FRIENDS calls. |
| `TapAndSee` | off | New players get the landing page, LEARN TO PLAY (with `LearnMode`) opens the coached hand, `/learn` goes back to the landing page and the how-to-play page has no timeline. On: a device with no remembered name or seat starts on the first game at `/learn` ([`first-game.md`](first-game.md)), and one who left it early comes back to it, LEARN TO PLAY shows and opens it, the how-to-play page gains WATCH, HOSS looks like the other bids at every table, and the first three hands of the real game after the lesson show the bid hint and light the bid it comes to. Dev pins it on (`FeatureManagement__TapAndSee: 'true'` in `infra/env/dev.bicepparam`); a `TapAndSee` flag labelled `dev` in the store wins. |
| `WaitingMessages` | off | While the server wakes or is slow to answer: the small "Trying to connect..." pill and the plain RECONNECTING card, as before, and a call that waits says nothing. On: the table being set, line by line, with Support Hoss under it when `TipJar` is on too ([waiting.md](waiting.md)). The app goes by the flags it saw last (`hoss-features`), as the server that has them is the one asleep: a device that has never seen it on starts with the pill. |

A new feature adds its name and default to `HossFeatures` and reads it through `FeatureFlags`; nothing else changes.

## The store

- **One store, Free tier**, `appcs-hoss-<suffix>` in the resource group `rg-hoss-shared` (created by either
  environment's deploy, `infra/modules/appconfig.bicep`). Prod and dev share it:
  - **prod reads the flags with no label**,
  - **dev reads the flags with the label `dev`**.
- **No keys:** local auth is off (`disableLocalAuth: true`). The app reads the store with its user-assigned managed
  identity, which the Bicep gives **App Configuration Data Reader** on the store. The app finds the store through the
  setting `AppConfiguration__Endpoint` (and `AppConfiguration__Label` on dev). Public network access stays on: the
  Free tier has no private endpoints.
- Each environment sends the store's audit log to its own Log Analytics workspace.

## Switching a flag

To edit flags you need a data-plane role on the store, because keys are off: give yourself **App Configuration Data
Owner** on it once (portal: the store → Access control (IAM) → Add role assignment; or
`az role assignment create --assignee <your sign-in> --role "App Configuration Data Owner" --scope <store id>`). Role
assignments take up to 15 minutes to apply.

**Portal:** the store → **Operations → Feature manager** → **Create** (or pick the flag), name it exactly as in the
table, set **Label** to `dev` for the dev site or leave it empty for prod, tick **Enable** or clear it, **Apply**.

**CLI:**

```bash
STORE=$(az appconfig list -g rg-hoss-shared --query "[0].name" -o tsv)

# dev
az appconfig feature set     --name "$STORE" --feature HardBot --label dev --auth-mode login --yes
az appconfig feature enable  --name "$STORE" --feature HardBot --label dev --auth-mode login --yes
az appconfig feature disable --name "$STORE" --feature HardBot --label dev --auth-mode login --yes

# prod (no label: leave --label out)
az appconfig feature enable  --name "$STORE" --feature HardBot --auth-mode login --yes

# what is set
az appconfig feature list --name "$STORE" --label dev --auth-mode login -o table
```

`feature set` creates a flag (off); `enable`/`disable` switch it. Deleting a flag
(`az appconfig feature delete ...`) puts it back to its default.

The store also holds plain settings under `Hoss:` (`az appconfig kv set`): the iOS version thresholds
([`ios-release.md`](ios-release.md)), the two table limits ([`table-limits.md`](table-limits.md)), the time to answer a Hoss
([`hoss-answer-time.md`](hoss-answer-time.md)) and how long a player may be away ([`away.md`](away.md)). They arrive the same way.
`Hoss:QuietServer` ([`telemetry.md`](telemetry.md#a-quiet-server)) is read only as the server starts.

## How a change arrives

- **Web (Blazor Server):** `src/Hoss.Web/FeatureFlagsSetup.cs` adds the store to the configuration with
  Microsoft.FeatureManagement (`optional: true`: unreachable or unset means the defaults, and the app starts as usual).
  `FeatureFlagsRefresh` reads every flag before the host serves anything, then every 30 s asks the provider to refresh,
  which goes to the store at most every **5 minutes**. A change raises `FeatureFlags.Changed` and open pages re-render:
  no reload needed.
- **iOS app:** the app has no server code, so it asks `GET /api/features` (`{ "Music": true, ... }`, the names of
  `HossFeatures` only, nothing else) when it starts and each time it comes back to the front
  (`Hoss.Shell/App.xaml.cs` → `FeatureFetch` → `Layout/FeatureFlagsKeeper`). It keeps the last answer on the device
  (localStorage `hoss-features`, listed in the privacy policy) and uses it while offline; with neither, the defaults.
  The endpoint answers from the server's in-memory flags, so app launches never reach the store.
- **Local dev, tests and CI** have no store: set a flag in the `FeatureManagement` configuration section instead,
  e.g. `FeatureManagement__Music=false` as an environment variable, or `"FeatureManagement": { "HardBot": true }` in
  `appsettings.Development.json`. The WebTests host does this (`AppFixture`).

## The Free-tier budget

The Free tier allows **1,000 requests a day per store**; past that the store answers 429 until midnight UTC (the app
then keeps the flags it has and the defaults for any it never read).

- A refresh check costs two requests (the `Hoss:*` settings' page and the flags' page, each compared by ETag), at most
  once per 5 minutes per running app copy: 2 × 24 × 60 / 5 = **576 a day** for an environment that never stops. A changed
  setting costs one more.
- Each start reads the store once more (the `Hoss:*` settings and the flags: about 2 requests).
- Each environment runs one app copy (`maxReplicas: 1`). Prod's is always on, so it uses its 576 every day; dev's stops
  after 5 idle minutes, so its real day is less.
- One environment up all day leaves room for starts and for the owner's edits in the portal or CLI (which count too).
  **Prod and dev both up all day would be 1,152, over the limit**; dev stops after 5 idle minutes, so keep it that way.
- `GET /api/features` never reaches the store, however many apps call it.

## First deploy

The first deploy creates the store and the app's role assignment together. Azure can take up to 15 minutes to apply a
role assignment, so the app may start on the defaults and pick the store up at the next restart. The deploy identity
must be allowed to assign **App Configuration Data Reader**: an identity set up with the least-privilege condition
before the flags may assign AcrPull only. Rerun `infra/scripts/owner-setup.sh` (it widens the condition in place), or
see [`azure-setup-walkthrough.md`](azure-setup-walkthrough.md#step-3-give-the-identity-rights-on-the-new-subscription).
