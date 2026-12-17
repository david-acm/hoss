# App Store listing kit

The text and pictures for Hoss's App Store page, versioned here so a change is reviewed like code. **The owner edits
and uploads them**; nothing in this folder is sent to Apple by CI. The privacy answers (App Privacy) are drafted in
[`docs/ios-release.md`](../docs/ios-release.md#app-privacy-draft-for-the-owner-not-submitted).

## What goes where in App Store Connect

One folder per language: `en-US` (English (U.S.), the primary language) and `es-MX` (Spanish (Mexico); add the
localization under App Information → Localizable Information). Each file is one field, pasted as is (without the
final newline). `bash tests/scripts/store-listing.test.sh` (CI's Build & test) checks every limit, in characters, as
Apple counts them.

| File | App Store Connect field | Where | Limit |
|---|---|---|---|
| `name.txt` | Name | App Information (per language) | 30 |
| `subtitle.txt` | Subtitle | App Information (per language) | 30 |
| `promotional-text.txt` | Promotional Text (can change any time, no new build) | Version page | 170 |
| `description.txt` | Description | Version page | 4000 |
| `keywords.txt` | Keywords (comma-separated, no spaces after commas) | Version page | 100 |
| `support-url.txt` | Support URL | Version page | |
| `marketing-url.txt` | Marketing URL (optional: the web game) | Version page | |
| `privacy-url.txt` | Privacy Policy URL | App Information (per language) | |
| `review-notes.txt` | App Review Information → Notes (English only) | Version page | 4000 |
| [`age-rating.md`](age-rating.md) | Age Rating questionnaire, suggested answers | App Information | |

**Also on those pages** (no file: one word each):
- **Category:** Games, subcategory **Card** (a second subcategory is optional: Family or Board).
- **Copyright:** the year and the operator's name as in `src/Hoss.Ui/Pages/Legal/OwnerDetails.cs`; Apple adds the ©.
- **App Review contact:** the owner's name and phone; email `thehossgame@gmail.com`. **Sign-in required:** No.

### The URLs

They are the production site's current address (the Azure Container Apps host). When the custom domain is live,
change the three `*-url.txt` files of both languages in one PR and update the listing; the URLs are reviewed, so the
new domain must serve `/privacy` and `/support` over HTTPS before submission. The privacy and support pages show draft
placeholders until every owner fact in `OwnerDetails.cs` is filled in.

### What the text claims

Written from the code and from production's feature flags on 2026-12-17 (`GET /api/features`: every flag on). The
description names Hard bots, LEARN TO PLAY and Spanish, which are behind the `HardBot`, `LearnMode` and `Spanish`
flags: if one is switched off in production, take its line out of both descriptions (and the review notes) before
submitting. No prices, no "free", no other apps' names; Euchre, Pinochle and Spades in the keywords are names of
traditional card games, not trademarks. The Christmas look is seasonal and is not a headline.

## Screenshots

`StoreScreenshotsShould` (tests/Hoss.E2eTests, `Category=StoreScreenshots`) plays real games on a local host and
captures six frames: `01-table` (mid-trick against three bots), `02-bidding`, `03-landing`, `04-hand-summary`,
`05-lobby` (the invite), `06-game-won`, in both themes (`-wood`, `-neon`), for each language and the two sizes App
Store Connect requires:

| Folder | Device class in App Store Connect | Pixels |
|---|---|---|
| `test-results/store/<locale>/iphone-6.9/` | iPhone 6.9" Display | 1320 × 2868 (440 × 956 at 3x) |
| `test-results/store/<locale>/ipad-13/` | iPad 13" Display | 2064 × 2752 (1032 × 1376 at 2x) |

Out of season (no Christmas), on the E2E host's fixed deck, with made-up names (Ana, Ben, Cy, Dee and the bots' own),
every feature flag on as in production. Each frame is checked not to scroll. Pick up to ten per device and language;
the order above is a suggestion (the first three show in search results).

**On GitHub:** Actions → **Store screenshots** → Run workflow (any branch). The PNGs are the run's
`store-screenshots-<run id>` artifact (kept 14 days). No secrets.

**Locally** (Docker running; any Chromium or Edge):

```bash
dotnet build tests/Hoss.E2eTests -c Release
HOSS_STORE_SHOTS=1 PLAYWRIGHT_CHROMIUM_EXECUTABLE_PATH=/usr/bin/microsoft-edge \
  dotnet test tests/Hoss.E2eTests --no-build -c Release --filter Category=StoreScreenshots
```

About three minutes. Without `HOSS_STORE_SHOTS=1` the test does nothing, so a full local run of the E2E project and
CI's E2E shards (which list their classes and filter `Category=E2E`) never take it.
