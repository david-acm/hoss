# The first game (`TapAndSee`)

The lesson a new player starts on, at `/learn`: five short missions along a road, cut from four scripted hands, where each step has one tap, three of them the player's own choice, and a thing gets
its name right after the player has seen it happen. The owner chose it on Dec 28, 2026 over a lesson that follows the marbles
and one with every card face up. On Jan 1, 2027 he found it too long at 62 taps, so it became five missions of 31 in all.

## What the player sees

1. **One trick**, before anything else: which card beats the Q♦? The ace and the king both glow, and either wins. "I know how to
   play" goes to the landing page.
2. **Their name**, after that first win (left out when the device remembers one).
3. **The mission path**: five stops along a road, the next one glowing, the later ones locked, a real game at the end. Mission 1 has
   begun already, on the first screen. The path comes only after the first trick and the name.
4. **The missions**, a few taps each: win a trick (6), the boss suit (6), make a promise (8), break theirs (5), go Hoss (6). A mission
   ends once its point is made, not with its hand, and shows no score of the hands before it.
5. **A reward** after each: what was just learned, once more and larger than life. The first one holds the card the learner won with,
   and so does its sign on the road, which keeps the first one when the mission is played again with the other. Then the marker with
   the player's first letter walks on.
6. **The end of the road**: the six words of the lesson with what each means, and PLAY A REAL ONE: an ordinary table of Easy bots with
   Guided on, to 31. That card says that a card and a trump suit take a second tap there (PLAY, CONFIRM). In its first three hands (`?first=true`) the bid hint shows on the player's bid ("≈ 3 tricks
   if ♠ is trump") and the suggested bid is lit; every other bid stays open. Where the estimate would argue against the lit bid the
   hint says why instead ("Ada has the bid, so pass"). It needs this flag and Guided, not `BidHint`. With
   this flag on, HOSS looks like the other bids at every table: the lesson teaches that gold is the thing to tap. "Not now" goes to
   the landing page.

## Two roads

Each look of the table has its own (`MissionLook`): with the wooden one a country road at dusk that ends at a barn, with neon a boulevard at
night that ends at a casino. Both follow the same line, so the page's buttons lie over either.

| Mission | Wooden table | Neon |
|---|---|---|
| 1 Win a trick | four cards fly together and are tied with your team's ribbon | they land inside a sign of running bulbs, and chips pile up |
| 2 The boss suit | the 9♥ hops on the K♠, tips it over and is crowned | the same, in front of a neon heart that comes on |
| 3 Make a promise | three tricks light up and your flag climbs its pole | a slot machine stops on three tricks and the flag on top lights up |
| 4 Break theirs | your ace snaps the pole of their flag | your ace knocks out their sign, which goes dark and hangs by a corner |
| 5 Go Hoss | six winners fan out, the red jacks rise, the sign slams down | the sign comes down and lights letter by letter, under fireworks |

The pictures are drawn by `wwwroot/hoss-missions.js` from pure functions of the time, so `missions.test.mjs` reads every one of them. Cards,
teams and letters take the theme's tokens; a landscape's colours are its own, as a texture's are. What the table is made of is drawn as the table
is: the cards on its card stock, the barn and the sign of SET in its walnut, the signs as its logo, and a reward lies on its felt (neon's on its
grid, `var(--hoss-table)`). Grass, leaves, the dirt road, sand and asphalt have tiles of their own (`tools/textures/render.py`; all tiles together
stay under 150 KB). A reward's textures are put on the page once, and only what moves is drawn again. A neon sign dims at most twice in a second
(WCAG 2.3.1). Every sign is made up: no real place is drawn.

## The saved place

`LessonMemory` keeps where the learner is on the device (`hoss-lesson`, [privacy-inventory.md](privacy-inventory.md)): the missions done, the
card that opened the lesson, and in the mission under way the step that waits with the steps before it, so a visit cut short goes on at the
same tap and BACK still works.

- Missions are kept by name (`FirstGameMission.Name`), so adding, moving or removing one later doesn't misread old progress.
- Each save reads the saved place first. With the lesson open in two tabs, the missions done never go down.
- A saved step goes with its mission's shape (`FirstGameMission.Shape`): after an edit to the script that mission starts over.
- A finished mission may be played again at any time. That moves nothing, and doesn't touch the mission left open.
- A new player who closes the page early comes back to the path at the next visit, until they have finished, left it with its cross or "I
  know how to play", or taken a seat in a real game (`SeatMemory`). Then the landing page's link says how far they are ("2 of 5 missions done, KEEP LEARNING"). That link opens the lesson at once, even with a game waiting: the lesson takes nobody's seat. PLAY A REAL ONE, at its end, is what asks "You're still in game N" first.

The how-to-play page has a timeline of a whole game as marbles, behind WATCH. The lesson has none (the owner's pick of Jan 1, 2027;
until then a short one replayed hand 2).

The timeline names the hand's phases over the board (DEAL, BID, TRUMP, PLAY, POINTS) and lights the one the marbles are in. While the
words wait, a tap on a winning card says why it won ("9♥ won: trump beats ♠"); a second tap, or NEXT, brings the words back.
In a real game Guided mode says the same about the trick just taken, with the `TrickHint` flag on ([feature-flags.md](feature-flags.md)).

## Where the player chooses

| Where | Open | What each answer leads to |
|---|---|---|
| The first card | A♦, K♦ | Both win. The other one is played in mission 2, on the same trick, with the same end. |
| The first bid (mission 3) | every bid the rules allow | Why 3 is a good one, in words for each answer; 3 is what goes on the table. |
| Mission 4, its first trick | A♦, Q♦ on Cleo's K♦ | The ace wins. The queen is seen to lose, then TAKE IT BACK brings it to the hand and the ace is played. |

All that is open glows and no finger points. Each answer has its own steps (`FirstGameStep.Choices`), then the hand goes on as
written. `FirstGameShould` plays every way through the deciders and checks that all the server allows is open.

## Going back

BACK stands in the corner under the words. It goes to the thing the player tapped before, one at a time, as far as the mission's first
words.

- The table is drawn as it was then: nothing flies back. From there the lesson goes on as usual.
- After a choice, BACK from its answer is the choice itself, with everything open again, so another bid or card can be tried.
- While cards still move it takes back the tap that set them off, so a tap too soon costs nothing.
- A double tap goes one step back. TAKE IT BACK is a way back itself, so BACK isn't beside it.

The cross at the top goes to the path; the mission waits there at the same tap.

## Rules it keeps

- **One tap per step**, on the one thing that glows, or on any of them where the player chooses. A single control glows gold: its border pulses three times, then stays lit, with an arrow over it.
  Everything else is grayed.
- **The player sets the pace.** Words never move on alone: with nothing else to tap there is NEXT, which comes a moment after the
  words so a double tap skips none. A won trick, and the last bid, stay on the table until then. Only cards, bids and marbles
  move by themselves. The how-to-play page's timeline keeps the same rule.
- **An arrow means look, the finger means tap** (the owner's pick of Dec 29, 2026). Every line names one thing: that gets a white
  glowing ring, the rest of the screen darkens, and an arrow grows to it from the underlined words, round any cards in its way.
  On a step with something to tap the finger goes to that, and another card that the words name gets an arrow.
- **A label is never covered.** The ring opens where a card's or a seat's label stands (WON, HIGH BID, a bar's R or L, a seat's
  bid), and what is pointed at keeps its own label in the light.
- **The words say why, and what follows.** A line that comes of the one before it says so ("because", "so", "but", "then"), so the
  hand reads as one story and not as a list.
- **The words wear the colour of what they mean**: red suits red, our team and theirs in their colours, a card by its name and
  sign on a small card ("Ace of ♦"), a suit's sign beside its name. A black suit's name keeps the panel's light ink, where black can't be read.
- **Titles cost no tap.** A mission's name goes by itself with its deal.
- **The words are short**, three rows on a small phone at most.
- **Nobody is told off.** A weaker answer is a fair try: its line says what is safer and why, and a card can be taken back.
- **Cards are dealt once.** Only the title's step plays the deal; later steps may draw the cards anew.
- **Reduce Motion**: the glow stands still, the arrow and the finger are there at once, the timeline turns into still pictures, the
  marker is at its next stop at once, and a mission's reward is its last picture (its sound and vibration still play).
- **Screen readers**: the words are a live region, a small card is read by its name, and the focus moves to each step's control.
  The arrows, the finger and the rings are hidden from them.

## Where it is

| Part | Code |
|---|---|
| The four hands | `src/Hoss.Ui/FirstGame/FirstGameHand.cs` |
| The table at any moment | `FirstGameTable.cs`: the reply the server would send |
| The missions, their steps, and what each line points at | `FirstGameScript.cs` |
| The path and the rewards | `Components/FirstGame/MissionPath.razor`, `MissionReward.razor`, `wwwroot/hoss-missions.js` (`-country`, `-vegas`, `-art`) |
| The place on the device | `LessonMemory.cs` |
| The arrows, the finger and the rings | `wwwroot/hoss-first-game.js` (`point`), `Components/FirstGame/PointingHand.razor` |
| The marks in the words (`{9C=}`, `{u:Ada}`, `[TRICK]`) | `Text/LessonText.cs`, `Components/FirstGame/LessonWords.razor` |
| The timeline | `TimelineScript.cs`, `Components/FirstGame/GameTimeline.razor` |
| Why a card won | `Table/WhyItWon.cs`, for the timeline and Guided mode's hint |
| The words | `Text/Words.English.FirstGame.cs`, `Text/Words.Spanish.FirstGame.cs` |
| The page | `Pages/Learn.razor` |

The hands are written down, not dealt: nothing goes to the server until PLAY A REAL ONE. The UI still decides no rule of its own:
`tests/Hoss.Tests/FirstGame/FirstGameShould.cs` plays every move through the deciders and compares the table with the server's
view at every moment. To change a hand, change the data and run that test.

## Trying it

`/learn` opens where this device left the lesson: the first screen, or the path. `/learn?mission=2` (1 to 5) opens that mission at the table and keeps
nothing unless it is the next one. To start over, remove `hoss-lesson` from the site's data. To be a new player on the landing page again, use a private window, or
clear the site's data: a device with a remembered name or seat is not new. "I know how to play" on the first screen, and "Not now", hold for the
visit only.
