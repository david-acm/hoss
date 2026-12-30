# Hoss: in-game UX research and owner decisions

Refs #12. The first part records what the owner decided after reviewing the mockups. Those decisions win
wherever they differ from the research notes below. One example: the notes recommend Neon as the default
theme, but the owner chose the wooden table as the default and Neon as the second theme
([ADR 0002](decisions/0002-ui-themes.md)).

## Owner decisions

- **Teams.** Teams read "US" / "THEM", with your own team first. The game screens never say NS/EW. Show
  partner names where they fit.
- **Top bar (phone).**
  - "FIRST TO 31" (the score itself is on the felt, below), plus a round 44 px ⓘ button
    (aria-label "Game info") and, left of it in the same pill, a round exit button (aria-label "Leave game", only for a
    seated player in a game in play) that asks STAY / LEAVE in a centred dialog before the seat is given up.
  - The button pulls down a **game info sheet** with: the score with partners, hand number, dealer, trump,
    the bids in order and who needs how many tricks, tricks per team, the last trick, "How Hoss works" and "What's
    new". Only the game: the switches are the settings sheet's, leaving is the top bar's own button.
  - While the sheet is open the button is a filled accent circle labelled "Close game info".
- **Settings, sound and feedback: the top-right corner of every screen (owner's request, Dec 2026: "separate the info
  and settings; the settings and sound buttons on the landing and lobby too").** One pill of three round 44 px buttons,
  fixed top-right, in the same place on the landing page, the lobby and the table (`Layout/CornerBar`):
  - **Sound** (aria-label "Sound", `aria-pressed`): one tap silences everything, the game's sounds and the music
    (owner's decision on #198); the next tap brings back what was on before: Sound on, and Music on again only if it
    was on. It shows muted (a cross, in the muted colour) whenever nothing can be heard: Sound off and no music playing
    (the Music switch off, or Music not shipped behind its flag); otherwise the speaker shows waves. It sets the same
    Sound and Music switches the settings sheet shows (remembered on the device; what was on before a mute is kept
    only for the visit, so after a reload the tap turns the sounds on). Vibration is not sound and keeps its own switch.
  - **Settings** (the gear): pulls down the **settings sheet** over the page: Sound, Vibration, Music, Guided,
    Reactions and the theme. On a phone it takes the width, on a wide screen it drops under the corner.
  - **Send feedback**, last (`Layout/FeedbackButton`, its small dialog).
  - On the table the Leave game / ⓘ pill sits just left of it on the same line; the lobby's header and the landing
    page's sign keep clear of it (on a tall phone the landing page starts below the bar and its sign is a little
    smaller; on a short one a small sign sits in the strip beside the bar).
- **Christmas ("Deck the Table", behind the `Christmas` flag, Dec 1 to Jan 6, both themes).** The owner picked
  direction B: a twinkling garland along the felt's top edge (never over the partner's badge), Santa hats on the seat
  badges, gift-wrapped card backs, a MERRY CHRISTMAS ribbon on the win, a few Christmas shouts ("Ho ho Hoss!", "Bah,
  humbug!") and a small sparkle when a trick is won; plus direction A's light snow inside the felt (about nine flakes on
  a phone, opacity at most 0.7, behind the cards and the trump mark, nothing *on* the trump watermark), with text that
  has no ground of its own given a soft one so no flake drifts behind it. Christian Christmas, small and reverent, never
  animated playfully and never over game information: a small still cross above the win's ribbon, one standing under
  the wise men's star on the landing page (never on the logo) and one in the felt's top-right corner, across from the
  corner ornament, the nativity in outline in
  the hand summary's top-right corner, and the three wise men as a faded, slowly drifting procession behind the landing
  page under their star, on empty ground only (owner, Dec 16: never behind text), in two passes taken in turn (owner,
  Dec 16): one just below the logo (their feet in the gap between the sign and the line under it, the bodies behind
  the sign's lower edge; measured from the logo element by `hoss-wise-men.js`), then, once they leave on the right,
  one lower down: above the foot's links on a desktop, under them at the screen's edge on a phone, ending under the
  star and cross. Where there is no gap under the logo (a short phone, whose small sign sits beside the corner bar)
  both passes keep to the lower one; where the page's column leaves no ground down there (the way back's strip at
  1280×800, a phone with Records on) both walk the upper one, a phone's star and cross rising with them (owner, Dec
  16); with no ground anywhere (a short phone with a game to go back to) they are not shown at all. Still with reduced motion: standing on the upper pass's ground, left of the sign where they
  fit, else on the lower one. Carved line on wood, a thin glowing outline on neon.
- **Seats.**
  - Three minimal badges, each a team marker plus a name.
  - The seat whose turn it is gets an accent ring.
  - A seat that sits out is dimmed and dashed, and reads "OUT".
- **On the table.**
  - Trump (owner decision, design option C; it replaced the two "Hearts is trump" / "Spades were asked" pills):
    - the trump suit as a watermark on the felt, pressed in on wood and a faint outline on neon, sized to the open
      felt between the trick spots so it stays recognisable under a full trick. None while bidding or naming trump;
      revealed once when trump is named, shown through the Hoss swap and play, and under the hand summary until the
      next deal (`Components/TrumpMark`, `TableView.TrumpShown`);
    - a gold band along the foot of every trump card, both bars included, in your hand, the trick and the last trick
      (the card's label says "trump"); while the bid winner picks a suit it previews on the cards that would be trump;
    - the suit beside the winning bid ("bid 4 ♦") and in the summary line ("Cy bid 2 ♦ · took 6"), and with its glyph
      in the desktop side panel.
    - The suit asked needs no label: the led card's "LED", the follow hint and the dimmed cards say it.
  - **The score, along the felt's foot (owner's pick, Dec 26, 2026, from the mockups of four trick displays and four total
    displays; it replaced the two lines in the top bar and "TRICKS ● US 0 · ○ THEM 1 · NEED 4").** `Components/ScoreStrip`,
    in the same place at every stage:
    - each team's total in its corner, ours on the left, theirs on the right, the team ahead with a lit rim;
    - between them the hand as one bar of its six tricks (`Components/TrickRace`), from the bid being won until the next
      deal: ours fill from our end (a dot), theirs from the other (a ring over stripes), and the bid is a line with a flag.
      One line serves both teams, since six tricks are shared: the bidders make it by filling up to it, the defenders set
      them by crossing it. The flag flies over the side that has to fill, "HOSS" at the very end;
    - under the bar what is still needed, counting down: "WE NEED 2 MORE", "THEY NEED THE LAST 2", "WE MADE IT!", "SET!";
    - a taken trick fills its cell as the cards reach the winner's seat, the hand's last trick included. Its "+1 TRICK", in
      the team's colour, pops up in the middle of the trick and drops into that cell (owner, Dec 26, 2026; it used to float
      over the winner's name).
    - On a short felt (an iPhone SE) the words go and the flag stays; on a very short one, on an iPad held sideways (all but
      the 13-inch) and on a small laptop the number sits on the line, and the side panel has the words.
    - A bid that fails is slashed through on its flag, so it doesn't rest on a colour close to theirs.
- **Unplayable cards.**
  - *Standard* (the default): the card stays in place with a light dim and a dashed edge. Tapping it shows
    a small inline hint ("Follow ♠") and plays nothing.
  - *Guided* (a switch in the sheet): the card is faded, lowered and locked.
- **Playing a card.** Tap a card to select it, then confirm with the main button ("PLAY K♠"). Tapping the
  selected card again also plays it.
- **Choosing a card before your turn** (owner, 2026-12-26: "gray out the ilegal cards as soon as the card is played";
  "allow players to preselect the card before their turn, they still can only play at their turn though"). As soon as a
  trick is led, the cards that won't follow are grayed out for everyone still to play to it, as they look on your turn.
  While someone else is to play, a tap chooses a card (it rises, and PLAY names it but stays off) and a second tap lets it
  go. A choice never plays itself: on your turn PLAY or a tap on the card plays it. Before a trick is led, and once you
  have played to it, nothing is ruled out, so any card can be chosen; one the lead then rules out goes back down for good,
  with the "Follow ♠" hint on it (a lock in Guided mode, and a line for screen readers).
  - *Implementation choices (not owner decisions):* a tap on the chosen card in the first half second of your turn was most
    likely meant for the moment before (to let the card go), so it neither plays the card nor undoes the choice: the card
    says "Tap again" and the next tap plays it (PLAY has no such wait); nothing of a choice is sent
    to the game's server commands, the hub or the other players; the partner sitting out a Hoss chooses nothing.
- **Arranging your cards** (owner, 2026-12-27, #498, from two mockup videos: "build the drag straight away one"). A card in
  your hand lifts as soon as the finger or mouse has moved a little, and the others make room. A drag never plays or chooses
  a card; a tap works as before. RESET, a small pill at the right of the status line, shows only while your order differs
  from the automatic one. Your order stays when trump is named (RESET then gives the trump-first order), goes with the next
  deal, and is lost when the page reloads: nothing is stored or sent.
  - *Implementation choices (not owner decisions):* a finger moves 10 px before the card lifts, a mouse 5; the card received
    in a Hoss swap joins at the right end of an arranged hand (an untouched hand sorts it in, as before); where the
    status line is short of room RESET is its icon alone; keyboard and screen readers get a button, "Arrange your cards", and a slider for each card,
    out of sight otherwise.
- **Hoss swap is one move.**
  - The ask defaults to the best trump ("ASK CY FOR THE BEST ♠"), so the lone player normally only taps the
    card to give up. One button confirms both: "ASK FOR BEST ♠ & GIVE UP 9♦". A quiet "Ask for something
    else" link still offers the best of another suit or the best card (rule 8); "No thanks · play my 6"
    stays on the felt.
  - The partner may give any card. The best match is pre-selected and tagged "BEST ♠".
  - The card received is tagged "FROM CY".
- **Hand summary.**
  - An expressive modal first: "WE MADE IT! +5" / "SET! −4" / the other team's result.
  - Then one short line ("You bid 4 · took 5"), the game score with this hand's change, and a single
    "NEXT HAND" button.
  - A 7 s cool-down so everyone can read it: a thin bar runs down under the button, the dealer's NEXT HAND is disabled
    until it has, and the players who wait read "Dee can deal in a moment" (CONTINUE still closes their own summary at
    once). Bots deal after it (`Bots:DealDelay`, 15 s from the scored hand).
  - It closes by itself on every screen when the next hand is dealt (a quick fade), so a player still reading it sees
    the deal instead of coming back to bidding already under way. The table's own DEAL is off until the summary opens
    (#515), so a quick tap can't deal it away. A summary the deal still overtakes before it opened (an older app's
    dealer, a slow connection) never opens.
  - With reduced motion: no burst, no shake, no count-up; it still fades out on the deal.
- **Wording.** No teaching or explainer sentences on game screens; the rules live only in the sheet's "How
  Hoss works". Short state lines are fine ("Everyone passed. You must bid."). Two exceptions, both owner decisions of
  2026-12-15 and each behind its flag: the LEARN TO PLAY lesson's coach bubbles (only on a lesson table), and Guided
  mode's bid hint chip ("≈ 3 tricks if ♠ is trump", an estimate, never a command).
- **Sound.** No sound icon in the status line; sound is a switch in the sheet.
- **Motion pace.** The table's motion runs at **1.2** times the durations the themes are designed with, in both
  themes (`MotionPace.Table`). One pace scales the card flight, the trick's hold and collect, the deal, the scenes,
  the pops and the score count-up together, so the CSS and every C# timing (the card queue, the summary's wait, the
  sound and vibration taps) stay in step. Tap feedback, the reduced-motion fades, the ambient loops, the shouts'
  pop and the easings keep their designed lengths. Under reduced motion only the waits grow (a taken trick is
  still held 1.2 times as long before it fades): reading time, not movement. A wood card flight is 504 ms, about
  the 100–500 ms of UI motion.
- **Shouts.**
  - A shout holds **1.8 s** (it was 1.2 s), then fades in 0.35 s as before.
  - A long shout by a seat wraps to two balanced lines inside its bubble; nothing runs out of a bubble at any seat,
    theme or supported size.
  - **Emoji.** About one shout in seven is an emoji alone (😎, 🙈, 🎉…) and one in four has one after its words
    ("Told you so! 😏", including the owner's own words). The rest stay words. Only Unicode 6–11 single code
    points with emoji presentation of their own, none culturally loaded (no 👍, 👌, 🙏, 💀), and groans laugh at
    yourself, never at the other side. An emoji alone is read out as words in the shout's spirit ("Carol: Too
    cool!"), never by its Unicode name; an emoji after words is not read out. The emoji are drawn in the system's
    colour-emoji face. A shout's sound depends on its moment, not on its words.
  - **We set them** (owner, 2026-12-16: "We got 'em!", "we showed how it's done"): when your team sets the bidders,
    the centre burst cheers as a team ("We got 'em!", "We showed 'em how!", "Not on our watch!"…), picked per hand.
    The summary's headline still says THEY'RE SET!.
  - **"I don't have a ♥!"** (owner, 2026-12-16): a seat that trumps a suit led it has none of says so by its seat, the
    suit led drawn as its glyph in the body face. Not on a trump lead; once per such card; people and bots alike (a
    bot says it in these words, not its own voice). When that trump also takes an ace or king as the trick's last
    card, its seat says either this or the trumped cheer, about half and half (owner, same day; the victim still
    groans).
- **Hard constraints.**
  - No scrolling at 390×844, 1280×800 or 1920×1080.
  - Targets of at least 44 px.
  - AA contrast.
  - An aria-live status line.
- **Typography.**
  - Wood: **Alfa Slab One** for the logo, headings, score numbers and main buttons (caps, letterspaced), and
    **Zilla Slab** 500/600/700 for everything else, including card ranks.
  - Neon: Press Start 2P / VT323 / Inter.
  - Fonts are self-hosted.

- **Ways in (landing and lobby).**
  - The landing page asks for a name, then offers exactly two tiles: **PLAY WITH FRIENDS** ("New table ·
    invite by code") and **PLAY WITH BOTS** ("Deal now · Easy or Medium"). Under them, always there, **GOT A CODE?**
    (owner, landing 1 of 5): a six-digit field that joins as the sixth digit is typed (the game is looked up first;
    a wrong code says so under the field and the page stays), so a code join is two taps. A name this device last played
    under (`hoss-name`, owner, landing 2 of 5) is greeted in the name field's place: one short line picked once a
    page (`Greeter`: some for the part of the day, never gendered; `Words.Landing.Greetings`), the name in full and a
    small pencil. Tapping it (it is the field's label: "Change name") opens the field, prefilled and focused in the tap
    itself, so a phone's keyboard opens; a new name is remembered when the field is left. A first visit shows the plain field.
    As soon as a name is submitted (Done or Enter, a tap elsewhere, or a way in, which never waits for it) it becomes the
    welcome (owner, December 28, 2026: "slides into the line", picked from three mockups, and "increase the font a bit"):
    the box fades and the name slides from where it was typed into its place in the line. A new player reads "Pull up a chair, Dee."
    (`Greetings.Welcome`; the other lines speak to someone who has played before); a changed name keeps the page's line. No slide
    when the name did not change, a quick fade with reduced motion; a known name wiped by mistake comes back; nothing typed, or
    a name the game refuses, keeps the field. A new player's name is still remembered only once they take a seat.
  - Typing on a phone (owner's review): while GOT A CODE? has the focus the page keeps only the sign and the field (with
    its error) at the top, so the on-screen keyboard never hides them; while the name field has it, only the page's foot
    steps aside (the name sits high enough, and LEARN TO PLAY stays in reach). Everything comes back as the field lets go. Focus state plus the phone layout (width under
    1024px or a touch screen), so it works the same in iOS Safari, the iOS app and Android; a desktop is unchanged.
  - The tiles are never disabled: a tap without a name focuses the field and says "Your name first".
  - While a game is going, the way back is a slim strip (about 70px) under the logo and its tagline: the game's
    code, where the hand is and the score, RESUME (the only filled button; the tiles are outlined) and a quiet ✕ that
    forgets it. The logo keeps its full size at the top; the fan, the name and the two tiles keep their places.
  - With a game going, PLAY WITH FRIENDS, PLAY WITH BOTS (before the level), a code typed in GOT A CODE? and LEARN TO PLAY first ask
    "You're still in game N": RESUME goes back to the table, START NEW carries on with what was tapped (its new seat
    then replaces the remembered one). The Leave game question's look (`Components/Ask`); Escape or a tap outside
    closes it and nothing changes.
  - PLAY WITH BOTS asks the level after the tap: a bottom sheet on a phone, a centred dialog on a desktop,
    EASY and MEDIUM with one line each; one tap deals; ✕, back, Escape or a tap outside cancels. The level
    picked last is highlighted and tagged LAST TIME but still asked (`hoss-bot-level`); the first time,
    MEDIUM is highlighted.
  - PLAY WITH FRIENDS opens the table with the host already seated on US, then the lobby.
  - Lobby: INVITE (the system share sheet with the table's link; hidden where the browser has none, the
    host's share sheet in the iOS app) and COPY LINK under the code. While a seat is free, a seated player reads
    "Want to talk? Start a call first, then invite." below them (owner, 2026-12-29: no chat in Hoss, and SharePlay waits,
    since a call and the link already work on any phone). One "+ ADD BOT" per team's free seat,
    shown only to a seated player, opens the same level sheet. A bot's level is a button there (the level in the accent
    colour with a small caret; the whole seat takes the tap): the sheet again, CHANGE LEVEL, with the level it has tagged NOW
    (owner, 2026-12-28).

- **Feedback ladder** (2026-12-14; [`docs/sound-and-haptics.md`](sound-and-haptics.md#the-feedback-ladder)).
  - Reactions by impact, from your team's side: trick, Hoss called, hand, big, game. Wins rise, losses fall; web
    vibration patterns and native haptics in the iOS app; one success and one fail voice, a note further per rung.
  - A trick buzz on **every** trick your team takes, and a softer single buzz for a trick that hurts you (your team
    holds the bid, or your ace or king trumped). The lead swinging to you counts as big.
  - Idle reminder: 15, 30 and 60 s into your move's wait, at most three per move; a tick-tock and one breath of the
    status banner, **no sound**; any tap or your next move resets it; it pauses while the page is hidden; reduced
    motion is a still outline.
  - Switches: sound follows Sound, vibration follows Vibration. Silent on first look and on catch-up, as before.
  - Celebrations ([`docs/sound-and-haptics.md`](sound-and-haptics.md#celebrations)): all nine kept. Big wins: Seal
    slam, Brass burst, Card fountain, Team fireworks, Felt shine, Crown drop, on the felt first (under 2 s, a tap skips
    it), then the hand summary, only on those hands. Game won: Crown rain, Victory fan, Fireworks finale, on the won
    screen. Random, never the same twice in a row; no screen flashes; reduced motion is a still seal. They follow
    Reactions.

- **What's new** (2026-12-14): customer-friendly release notes inside the app, the same on the web and in the iOS app.
  - Source: one `release-notes/<YYYY-MM-DD>-<slug>.md` per user-facing change (front matter `id`, `title`,
    `audience: players | testers`; one or two plain sentences). Only `players` notes are shown, newest first; they are
    built into `Hoss.Ui`, so reading them needs no server and works offline in the app.
  - Where: a quiet "What's new" link at the landing page's foot (beside Privacy and Support), a folded "What's new" row
    in the game info sheet (under How Hoss works), and once, on the landing page, a "New since you last played" card in
    the fan's place, naming the newest note ("· and 2 more"). Never mid-game, and not while the way back to a game is shown
    (one card at a time). The whole line opens the notes; ✕ dismisses. Either way the card does not come back until
    a newer note ships.
  - The notes open in a sheet (a bottom sheet on a phone, a centred dialog on a wide screen) that scrolls inside itself:
    each note's day, a NEW tag for the ones this device had not seen, its title and words.
  - Remembered per device in one localStorage value, `hoss-whats-new` (the newest day's note ids). A device that
    can't keep it never gets the card (it could not be dismissed for good); the link and the row still work.
  - Short phones (≤ 600px tall): the card takes the tagline's place too and its line keeps one row.

### Status after the table foundation (#12)

- **Built:**
  - The table shell, as a set of components: score bar + ⓘ, seat badges, pills, trick area, tricks line,
    status line, hand and the info sheet.
  - Trick play.
  - The DEAL button.
  - Both themes.
- **Placeholders:** bidding, naming trump, the Hoss swap and the hand summary. Each is its own follow-up.
- **The Sound switch** is stored, but no sound plays yet. *(Since the turn cues: a short tone when your move
  arrives, with Sound on; a phone also gives a short vibration, with its own Vibration switch.)*
- **Desktop** uses the same single column, scaled up. The mockups' desktop side panel and opponent fans
  come later.

---

Scope: a 4-player, 2-team trick-taking game (24 cards, 9–A; 6 cards each; bids Pass / 1–6 / Hoss / Double Hoss; right and left bar; partner card exchange when playing alone; first to 31). Blazor + MudBlazor web now, MAUI later. The hard constraint, carried over from HotDice: **every game screen fits the viewport with no scrolling at 390×844, 1280×800 and 1920×1080.**

Source quality: the platform guidance (W3C, Apple, Google, NN/g, Xbox, Game Accessibility Guidelines) is primary. The card-game evidence is thinner. I found no formal published UX study of online trick-taking games, so those rules draw on product pages, player bug reports (BGA, MTG Arena) and rules sites. They are marked as such.

---

## Research: 1. Card-game UX best practices

### 1.1 Table layout

| Rule | Why | Source |
|---|---|---|
| You sit at the bottom with your hand face-up. Your partner sits across the top, and opponents sit left and right, with their hands face-down. | This matches the physical table and every major app, so players need no learning. | Trickster describes "local player's hand face-up, all others face-down", filling the whole screen: https://trickstercards.com |
| The trick area is in the centre. Each played card lands on the side nearest the person who played it. | You can see who played what without reading a label. | Physical convention. No formal study found. |
| Each seat shows a **seat badge**: name, team colour plus a team glyph, bid or "sitting out", tricks taken this hand, and a turn ring. | People need to read the game state at a glance. | NN/g heuristic #1, visibility of system status: https://www.nngroup.com/articles/visibility-system-status/ |
| **Portrait phone:** collapse the opponents to compact badges at the left and right edges of a top bar. Do not draw their face-down fans. Give the vertical space to the trick area and to your hand. | On a 390 px-wide screen there is no room for side fans. Face-down hands carry no information beyond the card count, so show "×4" instead. | Derived from the no-scroll constraint. |
| Put actions (Confirm, bid buttons) at the bottom, in the thumb zone, but **never right against the edge of the hand**. | Thumbs reach the bottom of the screen easily. MTG Arena players report misplays when "Pass" overlaps the end of the hand. | Hoober's grip research: https://www.uxmatters.com/mt/archives/2013/02/how-do-users-really-hold-mobile-devices.php ; https://www.smashingmagazine.com/2016/09/the-thumb-zone-designing-for-mobile-users/ ; Arena report: https://feedback.wizards.com/forums/918667-mtg-arena-bugs-product-suggestions/suggestions/51117580-pass-turn-button-placement-for-mobile-tablet |

### 1.2 Hand, card size, input, misplay prevention

- **Six cards fit in one row on a phone, so you need no fan overlap.** 390 px minus 16 px padding leaves 374 px. Six cards at about 56 px wide with 6 px gaps take 6×56 + 5×6 = 366 px. At a 1:1.4 ratio each card is about 56×78 px. That is above Apple's 44 pt minimum ([Apple tips](https://developer.apple.com/design/tips/)), Material's 48 dp minimum ([Google](https://support.google.com/accessibility/android/answer/7101858)) and WCAG 2.5.8's 24 px floor ([W3C](https://www.w3.org/WAI/WCAG22/Understanding/target-size-minimum)). On desktop, use a gentle decorative fan, because the screen has room.
- **Use tap-to-select, then confirm, as the default on touch screens.** Allow drag as an alternative, but never require it. Players on BGA and MTG Arena repeatedly ask for a confirm step after accidental single-tap plays, and drag gestures slide onto the neighbouring card ([BGA #58850](https://en.boardgamearena.com/bug?id=58850), [BGA #59112](https://en.boardgamearena.com/bug?id=59112), [Arena](https://feedback.wizards.com/forums/918667-mtg-arena-bugs-product-suggestions/suggestions/45850666-glitch-when-playing-cards)). These are player reports, not research.
  - Implementation: the first tap raises the card (a translateY of about 25%, plus a glow). A second tap on the same card, or the **Play** button, commits it. Tapping elsewhere deselects. The settings page offers "one-tap play" for experienced players.
  - On desktop, a double-click or a select-then-Enter keeps the same model, so one state machine serves both.
  - HotDice already uses tap-to-select for its dice tray (#196) and avoids HTML5 drag-and-drop for the MAUI WebView. Hoss should reuse that decision.
- **There is no undo after commit in real-time multiplayer.** That is why the confirm step matters: it is the undo.

### 1.3 Legal-move highlighting
- **Dim unplayable cards to about 40% opacity plus desaturation, and make them non-interactive (`aria-disabled`).** Must-follow-suit is the most common novice mistake, and the server rejects the move anyway (validation-as-events). Dimming means the 400 response never happens in normal play.
- **Never use colour alone for this.** Combine opacity with a lowered position, or a small lock glyph in "high-visibility" mode. [Game Accessibility Guidelines](https://gameaccessibilityguidelines.com/ensure-no-essential-information-is-conveyed-by-a-fixed-colour-alone/); [Xbox XAG 103](https://devdocs.xbox.com/gaming/accessibility/xbox-accessibility-guidelines/103).
- Hoss gotcha: **the left bar belongs to the trump suit**. Once trump is set, re-sort the hand so the left bar sits inside the trump group, and give both bars a small "R" or "L" bar badge. A novice cannot be expected to know that the J♦ is a heart when hearts are trump. The 4-colour deck makes this worse, because colour no longer marks "same colour" (see 3.5).

### 1.4 Turn indicators and timers
- **Show one turn signal at a time, on three channels:** an animated ring on the active seat badge, a status line ("Waiting for **Bob**…" / "**Your turn**: play a card"), and a sound or haptic cue when it becomes *your* turn. NN/g heuristic #1 (link above).
- **Timers are optional, and generous when used.** BGA's clock has an initial time plus extra time per move, with speed profiles. Its bug tracker shows how much friction an aggressive timeout creates (players getting expelled) ([BGA game clock](https://en.doc.boardgamearena.com/Game_clock), [BGA #70341](https://boardgamearena.com/bug?id=70341)). For friends' tables, default to no timer. For public tables, use a visible ring that turns amber at 10 s, and when it expires make an automatic *legal* play rather than ejecting the player.
- WCAG 2.2.1 (Timing Adjustable) means a timer should be adjustable or able to be switched off.

### 1.5 Bidding, trump, trick, score

| Element | Rule | Why |
|---|---|---|
| Bidding | Show a single row or grid of large buttons: **Pass, 1–6, Hoss, Double Hoss**. Bids lower than the current high bid are disabled, not hidden. Each seat badge shows its bid as a speech bubble. | Hidden buttons make the layout jump. Disabled buttons teach the rule. |
| Trump indicator | Keep the trump suit visible all hand: a large suit glyph plus its name ("♥ HEARTS"), in a corner chip that also shows the contract ("Team A: 4" / "HOSS"). | The euchre-helper apps exist mainly to give a "prominent display" of trump. https://apps.apple.com/au/app/whats-trump/id6478186047 |
| Trick area | Cards arrive from the player's direction (about 150–200 ms). When the trick is complete, hold it for about 600 ms, highlight the winning card, then sweep the cards to the winner's seat (about 250 ms) and increment their trick pips. | NN/g: most UI animation should be 100–500 ms, and longer only for big moves. https://www.nngroup.com/articles/animation-duration/ |
| Last trick | A "last trick" button or tap on the trick pile shows the previous four cards with the winner marked, until dismissed. | Online play has no memory aid like a physical table. This is standard in mature apps, but I found no source that documents it. |
| Score | A persistent compact score bar shows `Team A 18 · Team B 24 / 31` plus the current contract. A full breakdown appears on the hand-summary screen. | Status visibility. |

### 1.6 Teams and sitting out
- **Use team colour plus a glyph plus position.** For example, Team A is a cyan diamond-shaped badge and Team B is a magenta round one. Partner is always across the table. Never rely on hue alone (GAG link above). **Owner decision (Dec 2026):** a filled dot for your team and a hollow ring for theirs; the first diamond read as the ♦ suit.
- **Sitting out** (the partner of a player going Hoss): grey the seat badge, add a "SITTING OUT" ribbon, collapse the hand to a single face-down stub, and skip that seat in the trick area so the trick shows 3 cards. Online euchre conventions show the partner's cards face-down while they abstain ([BGA Euchre](https://en.boardgamearena.com/gamepanel?game=euchre); [rules](https://sites.google.com/view/euchrehelper/rules)). The sitting-out player should still see the table as a spectator, and should be able to see their own hand dimmed.

### 1.7 Real-time feedback, onboarding, sound, motion, accessibility
- **Who we're waiting on** should always be named in the status line. **Reconnects:** show a non-blocking banner ("Reconnecting…" → "Back"), a dimmed or "away" badge on a dropped player's seat for everyone else, and a re-sync from the snapshot on resume. HotDice already does this with `RestoreGameState` and the client lifecycle. NN/g says to explain state changes that happen outside the user's own action (link above).
- **Onboarding:** add a one-screen "How Hoss works" sheet, and an inline "why is this dimmed?" tooltip on a long press of a dimmed card ("Must follow ♠"). Also offer a bidding hint ("Hoss = you play alone and must take all 6").
- **Sound and haptics:** use short cues for your turn, card played, trick won (pitched up when *your team* wins) and Hoss. Every cue needs a mute control, and sound is never the only channel. The GDC Europe 2012 talk "Juice It or Lose It" (Jonasson & Purho; summarised at https://gamedeveloper.com/design/squeezing-more-juice-out-of-your-game-design-, GDC Vault link not verified) and analyses of Balatro (https://blakecrosley.com/guides/design/balatro) argue that feedback *is* the game feel. Hoss should be juicy on wins and quiet on routine plays.
- **Animation timing:** keep animations at about 100–300 ms, and make **any tap skip or fast-forward the current animation**. Under `prefers-reduced-motion: reduce`, replace movement with cross-fades and drop screen shake and CRT flicker ([W3C C39](https://www.w3.org/WAI/WCAG22/Techniques/css/C39); [MDN](https://developer.mozilla.org/en-US/docs/Web/CSS/Media_Queries/Using_media_queries_for_accessibility)). Also add an in-app toggle, because the OS setting is not enough (WCAG 2.3.3 "Gx" technique).
- **Contrast:** text needs 4.5:1, or 3:1 if large. UI components, focus rings and suit glyphs on cards need 3:1 ([WCAG 1.4.3](https://www.w3.org/WAI/WCAG22/Understanding/contrast-minimum.html), [1.4.11](https://www.w3.org/WAI/WCAG22/Understanding/non-text-contrast)).
- **Colour-blind suits:** offer a 4-colour deck option. The classic Caro deck is black ♠, red ♥, green ♣, blue ♦ ([Wikipedia](https://en.wikipedia.org/wiki/Four-color_deck)). Red and green can collide for red-green CVD (about 8% of men), so the suit glyph shape must always stay large on every card.
- **Screen readers:** each card is a button with an accessible name ("Jack of diamonds, left bar, playable"). Trick results and turn changes go through an `aria-live="polite"` region. Xbox XAG 106 asks for narration of real-time updates ([XAG 106](https://devdocs.xbox.com/gaming/accessibility/xbox-accessibility-guidelines/106)). In MAUI the WebView exposes the same ARIA.

### 1.8 Mobile vs desktop

| | Phone (390×844 portrait) | Desktop (1280×800, 1920×1080) |
|---|---|---|
| Opponents | Compact badges in the top bar | Full seats with face-down fans |
| Hand | One row of 6, about 56×78 px | Fanned, about 90–120 px wide, with a hover lift |
| Input | Tap → confirm, haptic tick | Click → confirm, or double-click; keyboard 1–6 + Enter |
| Chrome | No app bar; menu is a top-corner icon | App bar allowed |
| Effects | Scanlines off by default (battery, legibility) | Scanlines optional |

---

## Research: 2. Hoss screens (no-scroll wireframes)

Common frame: use `100dvh` (not `100vh`, which breaks with mobile browser bars), a single flex column with `overflow: hidden`, and size everything with `clamp()`. The three areas are top bar / table / hand + action bar.

| Screen | Phone 390×844 | Desktop 1280×800 / 1920×1080 |
|---|---|---|
| **Lobby** | Title. A big game code with Copy/Share. Then a 2×2 seat grid drawn as a mini-table (you bottom, partner top), where empty seats say "Waiting…" and can be tapped to take. Team labels. **Start** is enabled when 4 are seated. | The same mini-table centred at about 50% width, the rules summary in a side panel, and the invite link. |
| **Deal / bid** | Top bar with score and dealer chip. Badges show each seat's bid bubble. The centre says "Bidding — Carol to bid". At the bottom is your 6-card hand, *above* a 3×3 bid grid (Pass / 1–6 / Hoss / Double Hoss). The bid grid takes over the action area, so nothing scrolls. | The bid grid floats as a panel over the centre of the table. The hand stays visible below. |
| **Trump select** (winning bidder only; others see "Alice is choosing trump") | Four big suit buttons (♠♥♦♣, 2×2, each ≥64 px) in the centre, with the hand still visible to inform the choice. | The same, as a centred panel. |
| **Hoss exchange** | The bidder sees "Partner will pass you a card". The partner sees their hand with "Choose 1 card to give", then select → **Give**. The receiver selects a discard → **Discard**. All other players see a waiting status. | The same, with an arrow animation between the two seats. |
| **Play** | Top: score, trump chip and contract. Left and right: opponent badges with trick pips. Top centre: partner badge. Centre: the 4-card (or 3-card) trick cross. Bottom: the hand with dimmed illegal cards, and a Play button plus a "Last trick" icon. | Full seats, a larger trick, and the last trick shown permanently in a corner. |
| **Hand summary** | A modal over a dimmed table: contract, made or set, tricks per team, points awarded, and the new totals with a count-up animation. **Next hand** is auto-advanced after 5 s, with a ring. | A centred panel. |
| **Game over** | "TEAM A WINS" in the display font, final score, a per-hand table (max 6–8 rows, then "…") and **Rematch / Lobby**. | The same, plus confetti or a pixel burst (off under reduced motion). |

Height budget for the phone Play screen (844 px): top bar 56 + opponents/partner row 72 + trick area about 330 + status line 32 + hand 96 + action bar 64 + safe-area padding about 40 = **690**, which leaves about 150 px of slack for the iOS notch and home indicator. At 1280×800 the binding constraint is height, so cap card height at about 18vh.

---

## Research: 3. Arcade visual style

All contrast ratios below were computed with the WCAG 2.x relative-luminance formula, (L1+0.05)/(L2+0.05), with a script (`contrast.py` in the scratchpad). "bg" means the background, "surf" the surface, and "card" the card face.

### 3.1 Direction A: Neon synthwave CRT (**recommended default**)
Dark indigo night, electric yellow, hot pink and cyan glow. This is the palette HotDice already ships: `#0A0A1A` / `#FFE600` / `#FF2D6B` in `src/HotDice.Ui/Layout/HotDiceTheme.cs`, with Press Start 2P headings.

| Token | Hex | vs bg | vs surface |
|---|---|---|---|
| background | `#0A0A1A` | | |
| surface | `#16163A` | | |
| primary (yellow) | `#FFE600` | 15.47 | 13.70 |
| secondary (hot pink) | `#FF2D6B` | 5.45 | 4.83 |
| accent (cyan) | `#00E5FF` | 12.74 | 11.28 |
| success | `#39FF88` | 14.78 | 13.09 |
| warning | `#FFA62B` | 10.03 | 8.88 |
| error | `#FF5C7A` | 6.59 | 5.84 |
| text | `#E8E8FF` | 16.26 | 14.40 |
| muted text | `#9A9AC8` | 7.31 | 6.47 |
| team A (cyan) | `#00E5FF` | 12.74 | 11.28 |
| team B (magenta) | `#FF5EC8` | 7.18 | 6.35 |
| card face | `#F4F1FF` | 17.62 | |
| on-primary text | `#0A0A1A` on `#FFE600` | 15.47 | |

Suits on the card face `#F4F1FF`. In the 2-colour deck, black ♠♣ is `#14142B` (16.20) and red ♥♦ is `#D0103A` (4.94). In the 4-colour deck, ♠ is `#14142B` (16.20), ♥ `#D0103A` (4.94), ♦ `#0062C4` (5.32) and ♣ `#00804A` (4.51, borderline) → **fix ♣ to `#00753F` (5.22)**.

### 3.2 Direction B: 8-bit PICO-8
Uses only the fixed 16-colour PICO-8 palette ([Lospec/PICO-8 references](https://nerdyteachers.com/PICO-8/Guide/Colors), [PICO-8 wiki](https://pico-8.fandom.com/wiki/Palette)), with chunky pixel borders. Charming, but its saturated red fails on light surfaces.

| Token | Hex | vs bg | vs surface |
|---|---|---|---|
| background | `#000000` | | |
| surface | `#1D2B53` | | |
| primary | `#FFEC27` | 17.28 | 11.35 |
| secondary | `#FF77A8` | 8.46 | 5.55 |
| accent | `#29ADFF` | 8.52 | 5.59 |
| success | `#00E436` | 12.15 | 7.98 |
| warning | `#FFA300` | 10.49 | 6.89 |
| error | `#FF004D` | 5.36 | **3.52 ✗** → text `#FF6680` (7.46 / 4.90). Keep `#FF004D` for fills with black text (5.36). |
| text | `#FFF1E8` | 19.00 | 12.48 |
| muted text | `#C2C3C7` | 11.92 | 7.83 |
| team A (blue) | `#29ADFF` | 8.52 | 5.59 |
| team B (orange) | `#FFA300` | 10.49 | 6.89 |

Suits on the card face `#FFF1E8`. In the 2-colour deck, black `#000000` scores 19.00, but red `#FF004D` scores **3.55**: that passes 3:1 for the glyph but fails 4.5:1 for the rank text → use dark-purple `#7E2553` (8.35) for the red suits. In the 4-colour deck: ♠ `#000000` (19.00), ♥ `#7E2553` (8.35), ♦ `#1D2B53` (12.48), and ♣ `#008751` (**4.14 ✗**) → `#00703F` (5.61, off-palette). Because the "red" suits become purple, B feels less like playing cards.

### 3.3 Direction C: 80s cabinet, bold primaries
Black cabinet, marquee yellow, red and blue, in the style of Pac-Man and Galaga side-art.

| Token | Hex | vs bg `#111111` | vs surface `#1F1F26` |
|---|---|---|---|
| primary (marquee yellow) | `#FFD100` | 12.92 | 11.21 |
| secondary (red) | `#E4002B` | **3.90 ✗** | **3.38 ✗** → `#FF3B4E` (5.38 / 4.67) |
| accent (blue) | `#0057B8` | **2.75 ✗** | **2.38 ✗** → `#3D8BFF` (5.70 / 4.94). Keep `#0057B8` as a fill under white text. |
| success | `#00A651` | 5.91 | 5.13 |
| warning | `#FF8C00` | 8.10 | 7.02 |
| error | `#FF4040` | 5.45 | 4.73 |
| text | `#FFFFFF` | 18.88 | 16.38 |
| muted text | `#B4B4BE` | 9.18 | 7.96 |
| team A (blue) | `#3D8BFF` | 5.70 | 4.94 |
| team B (red) | `#FF3B30` | 5.32 | 4.62 |

Suits on a white card. In the 2-colour deck, ♠♣ `#111111` scores 18.88 and ♥♦ `#E4002B` scores 4.85. In the 4-colour deck: ♠ 18.88, ♥ `#E4002B` 4.85, ♦ `#0057B8` 6.87, ♣ `#00843D` 4.81. Team A blue against team B red is weak for protanopes, so it needs glyphs.

### 3.4 Recommendation: **Direction A (Neon synthwave CRT)**
- It makes **one family with HotDice**: the same background, yellow and pink, and the same Press Start 2P headings. The theme code and the contrast tests already exist in the sibling repo.
- It has the best contrast headroom of the three. Every text token is ≥4.8:1 on both background and surface, with no off-palette fixes except the ♣ tweak.
- The team colours (cyan and magenta) differ in hue *and* lightness. They stay apart under the common CVDs, though glyphs are still required.
- The glow reads as "arcade" even with scanlines off, which matters on phones.

### 3.5 Suit colours and the left bar
The euchre-style "same-colour jack" relationship relies on red/black. With a 4-colour deck that cue disappears. So **always badge the bars and sort them into the trump group** (see 1.3), and keep the 4-colour deck an opt-in setting. For a CVD-tuned 4-colour option, Okabe–Ito-derived hues are robust ([Okabe–Ito reference](https://siegal.bio.nyu.edu/color-palette/); [R Journal](https://journal.r-project.org/articles/RJ-2023-071/)). On white, their raw values do not all reach 4.5:1: vermillion `#D55E00` scores 3.87 and bluish-green `#009E73` 3.42. Use darkened versions: ♥ `#B34A00` (5.39), ♦ `#0072B2` (5.19), ♣ `#007A5A` (5.34), ♠ black.

### 3.6 Fonts (all SIL OFL 1.1, self-hostable via Fontsource or npm, or by downloading the files)
- **Press Start 2P** is for headings and the score only. It is Namco-inspired, all-caps-ish, and hard to read at small sizes, so keep it ≥14 px. OFL 1.1 with Reserved Font Name. https://fonts.google.com/specimen/Press+Start+2P/about ; https://fontsource.org/fonts/press-start-2p/about
- **VT323** is a terminal font for status lines, timers and the bid bubbles. It reads well at 20 px and up. OFL 1.1. https://fontsource.org/fonts/vt323/about
- For body and UI text, use a readable sans such as **Inter** or **Atkinson Hyperlegible** (Atkinson was designed for low vision). Both are OFL on Google Fonts, but I did not verify this in this session, so check the licence file when you add it.
- Card ranks are a special case: use the body font, bold, not the pixel font. "9" and "Q" in Press Start 2P are hard to tell apart at 14 px.
- Self-hosting matters, because the sibling repo's privacy policy lists fonts and CDNs as third-party data flows.

### 3.7 Effects (all behind tokens and toggles)
- **Glow:** `box-shadow: 0 0 6px var(--glow), 0 0 18px var(--glow)` on the active seat, the selected card and the primary buttons. Use it only for state, not decoration, so it stays meaningful.
- **Scanlines:** a `repeating-linear-gradient` overlay at 3–6% opacity, `pointer-events: none`. Off by default on phones, and always off under reduced motion or reduced transparency. Never animate flicker (WCAG 2.3.1 flash threshold).
- **Pixel borders:** use `border-image` or a stepped `box-shadow` for 2–4 px chunky corners on panels and cards. Use `image-rendering: pixelated` for any sprite art.
- **Juice:** a trick-win sweep, a score count-up, and a brief screen shake (≤150 ms) on Hoss made or set. Shake is off under reduced motion.

---

## Research: 4. Theming architecture

**Principle:** components consume **semantic tokens only**. A theme is a token set. One C# `HossThemeTokens` record feeds both the MudBlazor `MudTheme` palette and a `:root` block of CSS custom properties. Custom game parts (cards, table, glow) read `--hoss-*`. Mud components read `--mud-palette-*`, which MudBlazor emits from the palette.

| Semantic token | CSS var | MudBlazor palette property |
|---|---|---|
| bg | `--hoss-bg` | `Background` |
| surface | `--hoss-surface` | `Surface`, `DrawerBackground` |
| surface-raised | `--hoss-surface-2` | `AppbarBackground` |
| primary / on-primary | `--hoss-primary`, `--hoss-on-primary` | `Primary`, `PrimaryContrastText` |
| secondary / on-secondary | `--hoss-secondary`, `--hoss-on-secondary` | `Secondary`, `SecondaryContrastText` |
| accent | `--hoss-accent` | `Tertiary` (or `Info`) |
| success / warning / error | `--hoss-success` … | `Success`, `Warning`, `Error` |
| text / text-muted / text-disabled | `--hoss-text` … | `TextPrimary`, `TextSecondary`, `TextDisabled` |
| divider | `--hoss-divider` | `Divider`, `TableLines` |
| action / action-disabled(-bg) | `--hoss-action…` | `ActionDefault`, `ActionDisabled`, `ActionDisabledBackground` |
| team-a / team-b | `--hoss-team-a`, `--hoss-team-b` | (game-only) |
| table-felt | `--hoss-table` | (game-only) |
| card-face / card-back / card-border | `--hoss-card-*` | (game-only) |
| suit-spade/heart/diamond/club | `--hoss-suit-*` (swapped by the 2/4-colour setting) | (game-only) |
| glow / scanline-opacity | `--hoss-glow`, `--hoss-scanline` | (game-only) |
| font-display / font-body / font-mono | `--hoss-font-*` | `Typography.*.FontFamily` |
| motion-fast / motion-base | `--hoss-dur-fast: 120ms`, `--hoss-dur: 220ms` (0 ms under reduced motion) | (game-only) |

Notes:
- The MudBlazor property names above match what HotDice uses today (`HotDiceTheme.cs`). I could not reach the MudBlazor docs site from this session (mudblazor.com is not on the network allowlist). Verify `Tertiary` and the `--mud-palette-*` names against the version in use.
- HotDice puts its dark colours in `PaletteLight`. For Hoss, set **both** `PaletteLight` and `PaletteDark` (or force `IsDarkMode`) from the same tokens, so an OS dark/light switch never repaints the game.
- Copy HotDice's lesson: also override `ActionDisabled*` / `ActionDefault` / `TextDisabled`, or MudBlazor's light defaults vanish on a dark background (HotDice #146).
- Keep a **contrast unit test** per theme. It iterates the token pairs (text/muted/team/suits against bg/surface/card) and asserts ≥4.5 (≥3 for glyph-only). HotDice already asserts its palette in tests, and that is what makes "a new theme is just a new token set" safe.
- The suit tokens swap independently of the theme, as an accessibility *setting* (2-colour / 4-colour / 4-colour CVD), so every theme × deck combination must pass the test.

### Second theme: "Classic Felt" (proves the token model)

| Token | Hex | vs bg `#0B3D2E` | vs surface `#14513F` |
|---|---|---|---|
| primary (gold) | `#E3B505` | 6.32 | 4.77 |
| on-primary | `#0B3D2E` on gold | 6.32 | |
| secondary (rose) | `#F28C8C` | 5.17 | **3.91 ✗** → `#F5A3A3` (6.19 / 4.67) |
| accent (sky) | `#8FD3FF` | 7.51 | 5.67 |
| success | `#7FE0A0` | 7.59 | 5.74 |
| warning | `#FFB347` | 6.85 | 5.17 |
| error | `#FF8A80` | 5.34 | **4.04 ✗** → `#FFA197` (6.27 / 4.74) |
| text | `#F5F1E6` | 10.81 | 8.17 |
| muted | `#C9D6CC` | 8.12 | 6.13 |
| team A (sky) | `#8FD3FF` | 7.51 | 5.67 |
| team B (apricot) | `#FFB870` | 7.17 | 5.42 |
| card face | `#FFFFFF` | 12.20 | |

Suits on white: in the 2-colour deck, ♠♣ `#111111` scores 18.88 and ♥♦ `#C8102E` 5.88. In the 4-colour deck, ♦ `#1F5FBF` scores 6.09 and ♣ `#1B7F3A` 5.07. Fonts: a serif or plain sans, with no glow (`--hoss-glow: transparent`) and no scanlines (`--hoss-scanline: 0`). Only token values change; no component changes. That is the proof the token model works.

---

## Research: Gaps
- I found no rigorous published study of trick-taking-game UI. The card-specific rules lean on product pages and player bug reports.
- Not verified: the exact MudBlazor palette API (site not reachable here), whether apps show the last trick (no source found), and the Inter/Atkinson licences (from memory).
