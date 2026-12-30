# Device checklist for a release candidate

Run this on real devices for every build that goes to the App Store (or to external testers) (#224). The Linux tests,
the iOS compile and TestFlight processing can't see what this checks: the app launching on a phone, a real network, a
real phone's background life, VoiceOver, haptics and the system's own alerts.

Copy the list into the release's issue or PR, tick each box, and note the device, iOS version and build number
(`CFBundleVersion`, shown in TestFlight) at the top. A failed step is an issue of its own, linked from the release.

**Devices:** at least one iPhone on the newest iOS and one on the oldest iOS the app supports (15), and one iPad.
**Build:** the TestFlight build of the candidate, installed fresh (delete the app first) for the first step.

| | |
|---|---|
| Build | |
| Devices / iOS | |
| Tester, date | |

## 1. Cold launch

- [ ] **Do:** delete the app, install the candidate from TestFlight, open it.
  **Expect:** the splash (the plaque on the wooden ground), then the landing page within a few seconds; no blank white or
  blank wooden screen, no error banner at the bottom. The status bar text is light and the page fills the screen behind
  the notch / Dynamic Island and the home indicator, with nothing cut off.
- [ ] **Do:** turn the iPhone sideways on the landing page, the lobby and the table.
  **Expect:** nothing turns: an iPhone stays upright (the app is portrait only on iPhone).

## 2. PLAY WITH BOTS to a scored hand

- [ ] **Do:** PLAY WITH BOTS, pick MEDIUM, play until the first hand is scored.
  **Expect:** the deal animates, YOUR BID / NAME TRUMP / PICK A CARD TO PLAY banners show on your moves, the bots move
  in about a second, the hand summary opens after the last trick and NEXT HAND / CONTINUE deals the next hand.
- [ ] **Do:** drag a card to another place in your hand, also as your turn comes and with a second finger down; drag one up
  over the felt and let go; then tap RESET.
  **Expect:** the card follows the finger from the first move and the others make room; no card is ever played or chosen by
  a drag, nothing scrolls or selects, a tap still plays; RESET brings the automatic order back and goes away.

## 3. Invite and the share sheet

- [ ] **Do:** PLAY WITH FRIENDS, then INVITE in the lobby.
  **Expect:** the iOS share sheet opens with the game's link (`/games/{id}`); sending it by Messages works.
- [ ] **Do:** COPY LINK, paste it in Notes.
  **Expect:** the same link.
- [ ] **Do:** start a FaceTime call, return to Hoss with the call still on, then INVITE a friend and play a hand.
  **Expect:** "Want to talk? Start a call first, then invite." under the buttons until the table is full; both of you hear
  each other during the hand, and nobody is shown as left.

## 4. Join by code

- [ ] **Do:** on a second device (or the web), GOT A CODE? and type the first device's game code.
  **Expect:** it joins on the sixth digit and opens that lobby; both devices see the seat taken without a refresh.
- [ ] **Do:** type a code that doesn't exist.
  **Expect:** a clear message, no crash.

## 5. Coming back after 30+ minutes in the background (#211)

- [ ] **Do:** in a game in play, go to the Home Screen, open a few heavy apps (camera, a game, Safari with many tabs),
  wait at least 30 minutes, come back to Hoss.
  **Expect:** the table, or the page reloading itself once and coming back to the same seat; never a blank wooden table
  with an error banner ([ios-release.md](ios-release.md#coming-back-after-a-long-pause)).
- [ ] **Do:** the same in the lobby.
  **Expect:** the lobby, with the seats as they are now.

## 6. Airplane mode and no network

- [ ] **Do:** at the table, turn on Airplane Mode, then make a move.
  **Expect:** "Can't reach the table right now. Check your connection." (or "The connection dropped before the answer
  came…"); the table stays on screen, nothing crashes.
- [ ] **Do:** turn Airplane Mode off.
  **Expect:** the table catches up on its own within about 30 s (the move shows whether it was applied), no reload needed.
- [ ] **Do:** open the app cold with Airplane Mode on, then GOT A CODE? / PLAY WITH BOTS.
  **Expect:** "Can't reach the game server. Try again." or the same connection message; turning the network back on and
  trying again works.

## 7. IPv6 / NAT64

App Review tests on an IPv6-only network, so the app must work there.

- [ ] **Do:** on a Mac, hold **Option** and open **System Settings → General → Sharing**, click the ⓘ next to **Internet
  Sharing**, turn on **Create NAT64 Network**, share the Mac's Ethernet (or a second interface) over Wi-Fi, and turn
  Internet Sharing on. Join that Wi-Fi from the iPhone (it gets only an IPv6 address). Then play steps 2 and 4.
  **Expect:** everything works as on a normal network: the API calls and the live updates (SignalR) both get through.

## 8. VoiceOver

- [ ] **Do:** turn on VoiceOver (Settings → Accessibility → VoiceOver), swipe through the landing page.
  **Expect:** every tile and link is read with a name (PLAY WITH BOTS, PLAY WITH FRIENDS, GOT A CODE?, Sound,
  Settings, Feedback, What's new, privacy, support); double-tap opens each.
- [ ] **Do:** the lobby with VoiceOver.
  **Expect:** the seats, the teams, INVITE, + ADD BOT, a bot's level (a button) and I'M READY are read and work.
- [ ] **Do:** the table with VoiceOver: bid, name trump, play a card.
  **Expect:** the status line, the bid pad, the trump choice and your cards (rank and suit) are read and can be played.
- [ ] **Do:** at the table with VoiceOver, after your cards: "Arrange your cards", double-tap, then swipe up or down on a
  card's slider.
  **Expect:** the card moves one place a swipe, and its new place ("place 3 of 6") is read.

## 9. A Spanish-language device

- [ ] **Do:** set the iPhone's language to Español (Settings → General → Language & Region), open the app.
  **Expect:** the App Store page and the Home Screen name read "Hoss"; with the `Spanish` flag on, the game is in Spanish
  ([spanish-glossary.md](spanish-glossary.md)); with it off, English, and nothing broken either way. The app's own
  system prompts and alerts are in Spanish.

## 10. iPad

- [ ] **Do:** on an iPad, play a hand held upright, then turn it sideways.
  **Expect:** both orientations work: upright the phone table scaled up, sideways the desktop layout; nothing scrolls.
- [ ] **Do:** open Hoss in Split View and Slide Over next to another app (⋯ at the top of the window), resize the split.
  **Expect:** the app follows each size without a blank screen or a cut-off table.

## 11. Haptics

- [ ] **Do:** with **Settings → Sounds & Haptics → System Haptics** on and Vibration on in the game's Settings, play
  a trick.
  **Expect:** a light tap per card landing and a stronger pattern when a trick is won or lost
  ([sound-and-haptics.md](sound-and-haptics.md#the-ios-app)).
- [ ] **Do:** turn System Haptics off, play a trick.
  **Expect:** no haptics (iOS's setting wins), nothing else changes.
- [ ] **Do:** flip the ring/silent switch (or the Action button's silent mode).
  **Expect:** the sounds and music stop, the haptics go on.

## 12. The Christmas icon alert

- [ ] **Do:** in season (Dec 1 to Jan 6) with the `Christmas` flag on, open the app.
  **Expect:** iOS shows its one alert "You have changed the icon for Hoss"; the Home Screen shows the Christmas icon.
  Reopening the app does not show the alert again.
- [ ] **Do:** out of season (or with the flag off), open the app.
  **Expect:** the primary icon comes back, with the alert once.

## 13. Closing and minimizing (with a second player, in the web version too)

- [ ] **Do:** in a game, swipe up to the Home Screen and come back within 5 seconds; pull down the notifications and close them; open the
  share sheet in a lobby and close it.
  **Expect:** nothing changed at the other player's table.
- [ ] **Do:** stay on the Home Screen for 15 seconds. Then again, locking the phone instead. Then swipe the app away, from the table and
  from the Home Screen.
  **Expect:** each time the other player sees LEFT on your seat about 10 seconds after you went (a minute at most); back at
  the table you have your seat and its cards again with no tap. If the other player gave it to a bot meanwhile, COME BACK TO YOUR SEAT returns it.
- [ ] **Do:** set Auto-Lock to 30 seconds (Settings → Display & Brightness) and wait 2 minutes at the table without touching the phone. Then leave
  the game and wait on the home page.
  **Expect:** the screen stays on at the table, and locks by itself on the home page.
- [ ] **Do:** in a lobby, send the invite from Messages and take 30 seconds over it.
  **Expect:** your seat is still yours, and still ready if it was.

## 14. Reduced motion

- [ ] **Do:** turn on **Settings → Accessibility → Motion → Reduce Motion**, play a hand.
  **Expect:** cards fade in place of sliding, no celebrations bouncing, the snow (in season) still; the game is fully
  playable.

## 15. Optional tips (with `TipJar` on)

- [ ] **Do:** with a Sandbox tester signed in, open **Settings → Support Hoss** and complete one tip of each size (Coffee, Pizza, Feast).
  **Expect:** localized prices from the store (never hard-coded), the thank-you message appears, face-down cards show the Supporter card back, and buying the same tip size a second time works (consumable).
- [ ] **Do:** tap a tip, then cancel the Apple payment sheet.
  **Expect:** no error or cancellation text is shown, and the tip buttons work again.
- [ ] **Do:** trigger Ask to Buy (pending/deferred) on a sandbox account.
  **Expect:** the sheet stays usable (resolves cleanly as cancelled without hanging); approving the purchase later finishes cleanly at next launch without falsely showing a thank-you on a later tip.
- [ ] **Do:** turn on Airplane Mode and open **Settings → Support Hoss**.
  **Expect:** the unavailable message appears, no crash.

## 16. iOS app version update prompts (#363)

> The server ignores a threshold above the newest App Store version (`AppVersionCeiling.Released`, #414,
> [docs/ios-release.md](ios-release.md#update-prompts-363)), so a build that is already that version can't be prompted
> by production. Run this section with a local build pointed at the [dev site](deploy.md#the-dev-environment)
> (`-p:HossApiAddress=https://…`, [docs/ios-release.md](ios-release.md)), with dev deployed from a branch that raises
> `Released` above the installed version and the thresholds set under the `dev` label; unset both keys afterwards.

- [ ] **Do:** set `Hoss:IosVersion:Recommended` above the installed `CFBundleShortVersionString` (with `Mandatory` unset or at/below installed) in Azure App Configuration and launch or resume the app.
  **Expect:** a dismissible **UPDATE AVAILABLE** modal appears; tapping **UPDATE NOW** opens the Hoss App Store listing (`id6846854536`); tapping **NOT NOW** (or ✕) dismisses it and resuming the app does not prompt again for the same version.
- [ ] **Do:** set `Hoss:IosVersion:Mandatory` above the installed version and resume the app.
  **Expect:** a non-dismissible **UPDATE REQUIRED** modal blocks play (no close or dismiss button) and tapping **UPDATE HOSS** opens the App Store listing.
- [ ] **Do:** switch the device to Spanish (with the `Spanish` flag on) and verify both prompts show Spanish copy.
- [ ] **Do:** turn on Airplane Mode and launch the app.
  **Expect:** the version check fails open with no update modal blocking play.

## 16. The App Store rating prompt (with `RatingPrompt` on)

- [ ] **Do:** with the `RatingPrompt` flag on, install the candidate fresh and play PLAY WITH BOTS games to their end until the second game is won.
  **Expect:** on the game-won screen of a won game, once its celebration is over (or while the hand summary of a hand your team made a Hoss bid on is open, after 2 finished games), Apple's "Enjoying Hoss?" stars prompt may appear; it never appears mid-hand, after a loss, or during the first game.
- [ ] **Do:** play another won game within 30 days.
  **Expect:** no second prompt.
- [ ] **Do:** with the flag off, play the same.
  **Expect:** no prompt. On playhoss.app in a browser, no prompt either way.

## Sign-off

- [ ] Every box above ticked, or its failure filed as an issue and judged not to block the release.
