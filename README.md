<p align="center">
  <img src="assets/logo/marker-wood.png" alt="Hoss: Bid big. Go Hoss." width="360">
</p>

<p align="center">
  <b>A four-player, two-team trick-taking card game. Bid big. Go Hoss.</b>
</p>

<p align="center">
  <a href="https://github.com/david-acm/hoss/actions/workflows/ci.yml"><img src="https://github.com/david-acm/hoss/actions/workflows/ci.yml/badge.svg?branch=main" alt="CI"></a>
  <a href="https://github.com/david-acm/hoss/actions/workflows/security.yml"><img src="https://github.com/david-acm/hoss/actions/workflows/security.yml/badge.svg?branch=main" alt="Security"></a>
  <a href="https://github.com/david-acm/hoss/actions/workflows/deploy.yml"><img src="https://github.com/david-acm/hoss/actions/workflows/deploy.yml/badge.svg?branch=main" alt="Deploy"></a>
</p>

<h3 align="center">
  <a href="https://ca-hoss-web-prod.proudriver-b3ea80e9.centralus.azurecontainerapps.io">▶ Play now in your browser</a>
</h3>

<p align="center">
  No sign-up. Grab three friends, or tap <b>PLAY WITH BOTS</b> and you're dealt in.<br>
  An iPhone app is in TestFlight beta.
</p>

---

## A look at the table

<table>
  <tr>
    <td align="center" valign="top"><img src="docs/screenshots/readme/phone-landing-wood.png" width="220" alt="The landing page: PLAY WITH FRIENDS and PLAY WITH BOTS"><br><sub>Pick friends or bots</sub></td>
    <td align="center" valign="top"><img src="docs/screenshots/readme/phone-bidding-wood.png" width="220" alt="Bidding: each bid laid on the felt like a card, the high bid crowned"><br><sub>Bids land on the felt like cards</sub></td>
    <td align="center" valign="top"><img src="docs/screenshots/readme/phone-trick-wood.png" width="220" alt="Trick play: spades trump watermark on the felt, partner's card crowned WINNING"><br><sub>Trump pressed into the felt</sub></td>
  </tr>
  <tr>
    <td align="center" valign="top"><img src="docs/screenshots/readme/phone-swap-neon.png" width="220" alt="The Hoss swap in the neon theme: ask your partner for their best spade and give up a card"><br><sub>Going Hoss: the swap (neon)</sub></td>
    <td align="center" valign="top"><img src="docs/screenshots/readme/phone-hand-summary-wood.png" width="220" alt="Hand summary: WE MADE IT! +4"><br><sub>WE MADE IT! +4</sub></td>
    <td align="center" valign="top"><img src="docs/screenshots/readme/phone-game-won-neon.png" width="220" alt="Game won in the neon theme, with the hand-by-hand table"><br><sub>First to 31 takes it</sub></td>
  </tr>
</table>

On a laptop or a big screen the whole table opens up, with the score, the bids and the last trick beside it:

<p align="center">
  <img src="docs/screenshots/readme/desktop-trick-wood.png" width="49%" alt="Desktop table, wooden theme">
  <img src="docs/screenshots/readme/desktop-trick-neon.png" width="49%" alt="Desktop table, neon theme">
</p>

## How to play in a minute

- **24 cards.** A, K, Q, J, 10 and 9 of each suit. Six cards each, no kitty.
- **Two teams of two**, partners sitting across from each other: **us** against **them**.
- **Bid how many of the six tricks your team will take**: 1 to 6, or pass. Each bid must beat the last, and
  the dealer bids last. If the other three pass, the dealer is stuck and must bid at least 1.
- **Go Hoss** (12) and you promise to take **all six tricks alone** while your partner sits out. Everyone
  else, your partner included, is then asked at once, even if they have already bid or passed: anyone can top
  it with a **Double Hoss** (24), and if several do, the last to call it gets it. They have a few seconds.
- **Name trump.** The bid winner picks a suit and leads the first trick. The Jack of trump is the **right bar**,
  the highest card. The Jack of the same colour is the **left bar**, second highest, and it counts as trump.
- **The swap.** Going Hoss, you may ask your partner for their best card (or best of a suit) and give up one of
  yours in the same move. Your partner can hand over whatever they like.
- **Follow suit** if you can. Highest trump wins, otherwise highest card of the suit led. The winner leads next.
- **Scoring.** Make your bid and score every trick you took; miss it and lose the bid. A Hoss is +12 or −12,
  a Double Hoss +24 or −24. Only the bidding team scores. **First team to 31 wins.**

The full rules, with every edge case, live in [docs/rules.md](docs/rules.md).

## What you'll notice at the table

- 🤖 **Bots, Easy or Medium.** Play alone against bots, or fill the empty seats in a lobby.
- 🔗 **Play with friends.** Create a table and send the invite link; everyone picks a team.
- 💺 **Your seat waits for you.** Close the tab and **RESUME** on the home page takes you back. Leave mid-game and the
  others can hand your seat to a bot until you return.
- 🎨 **Two themes.** A polished-brass wooden table, or neon.
- 🔊 **Sound and vibration.** Soft card sounds and taps (native haptics in the iPhone app), each with its own switch.
- 🎆 **Celebrations.** Make your Hoss, set theirs or take the lead and the table celebrates; winning the game
  gets a finale of its own.
- 🆕 **What's new.** The app tells you what changed since you last played.
- 📱 **Fits your screen.** No scrolling on a phone, a laptop or a big monitor.

## How it's built

Hoss is a .NET 10 app on the **Critter Stack**: every game is an **event stream** in SQL Server
([Polecat](https://github.com/JasperFx/polecat)), and every move is a **vertical slice** on
[Wolverine 7](https://wolverinefx.net/).

- **Pure deciders.** Each move is `Decide(command, game) → events`: no database, clock or randomness inside, so
  every rule is unit-tested in isolation.
- **Validation as events.** Breaking a rule returns an error event (a 400 with the rule's name); nothing is thrown
  and nothing is stored.
- **One snapshot.** `HossGame` is both the aggregate and the read model, folded inline as events are appended.
- **Realtime through the outbox.** A move that commits cascades a `GameChanged` message; Wolverine delivers it
  through the transactional outbox to SignalR, so other players only hear about moves that were really saved.
- **Bots play by the human rules.** They run their moves through the same deciders, from what one seat can see.
- **One UI, two hosts.** The Blazor + MudBlazor UI is a Razor class library shared by the website and the
  iOS app (a .NET MAUI Blazor Hybrid shell).

```mermaid
sequenceDiagram
    participant A as Your browser
    participant E as Wolverine endpoint
    participant D as Decider (pure)
    participant P as Polecat (SQL Server)
    participant H as SignalR hub
    participant B as Other players
    A->>E: POST /api/games/{id}/players/{seat}/cards
    E->>P: load the game's events
    E->>D: Decide(PlayCard, game)
    D-->>E: CardPlayed, TrickWon, ...
    E->>P: append events + GameChanged (one transaction)
    E-->>A: 200 with the move's result
    P-->>H: outbox delivers GameChanged after commit
    H-->>B: "GameChanged" push
    B->>E: GET /api/games/{id} (re-read their own cards)
```

**Tested at every layer:** decider unit tests, Alba integration tests on a real SQL Server (Testcontainers),
bUnit component tests, Playwright end-to-end runs at three screen sizes, and **chaos experiments** that kill the
host, pause the database and drop pushes mid-game, plus a nightly seeded run where people and bots play whole games through random faults. A 3½-minute walkthrough with voice-over: [How Hoss does chaos testing](docs/media/chaos-testing.mp4).

**Shipping:** one required `CI result` check guards `main`; production rolls only once CI is green on the merged
commit, then smoke tests check the live site. Each merged UI change also builds, signs and uploads a new iOS build
to TestFlight, with its release notes as the testers' "What to Test".

Design decisions are written down as ADRs in [docs/decisions/](docs/decisions/).

## Run it locally

You need the .NET 10 SDK and Docker.

```bash
docker compose up -d                              # local SQL Server 2025
dotnet run --project src/Hoss.Web                 # http://localhost:5080: the UI + API
```

Tests:

```bash
dotnet test tests/Hoss.Tests                      # fast, no Docker
dotnet test tests/Hoss.UiTests                    # bUnit, fast
dotnet test tests/Hoss.WebTests                   # needs Docker (Testcontainers)
PLAYWRIGHT_CHROMIUM_EXECUTABLE_PATH=/usr/bin/microsoft-edge dotnet test tests/Hoss.E2eTests   # Docker + a browser
```

## Contributing

[CLAUDE.md](CLAUDE.md) is the working guide for humans and agents alike: slice anatomy, testing layers and
standards. The short version:

- **Rules come from [docs/rules.md](docs/rules.md).** If a rule is unclear, ask; don't invent one.
- **TDD, red then green:** the first commit is failing tests only, the next makes them pass.
- **Warnings are errors**, and the stored events are never changed (add a `V2` instead).
- **A change players will notice adds a note** in [release-notes/](release-notes/) (see
  [docs/release-notes.md](docs/release-notes.md)); it shows up in the app's What's new.
- **A change to what Hoss collects** updates the privacy policy in the same PR
  ([docs/privacy-inventory.md](docs/privacy-inventory.md)).

Questions about playing? See the in-app [support](https://ca-hoss-web-prod.proudriver-b3ea80e9.centralus.azurecontainerapps.io/support)
and [privacy](https://ca-hoss-web-prod.proudriver-b3ea80e9.centralus.azurecontainerapps.io/privacy) pages.
