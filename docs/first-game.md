# The first game (`TapAndSee`)

The lesson a new player starts on, at `/learn`: a scripted four-hand game where each step has one thing to tap, and a thing gets
its name right after the player has seen it happen. The owner chose it on Dec 28, 2026 over a lesson that follows the marbles
and one with every card face up.

## What the player sees

1. **One trick**, before anything else: can you beat the Q♦? The ace glows. "I know how to play" goes to the landing page.
2. **Their name**, after that first win (left out when the device remembers one).
3. **Four hands**: 1 is cards only (trick, trump), 2 is a promise of their own (bid), 3 breaks the other team's (set), 4 is a Hoss
   (bars). Each opens with its title over the felt while the cards are dealt ("Make a promise"), and ends on its score with one
   line to remember ("The highest bid picks trump."). Hand 1's recap is a short timeline that replays it as marbles.
4. **The summary**: the six words of the lesson, each with what it means.
5. **PLAY A REAL ONE**: an ordinary table of Easy bots with Guided on, to 31. "Not now" goes to the landing page.

The how-to-play page has the long timeline, behind WATCH.

Both timelines name the hand's phases over the board (DEAL, BID, TRUMP, PLAY, POINTS) and light the one the marbles are in. While the
words wait, a tap on a winning card says why it won ("9♥ won: trump beats ♠"); a second tap, or NEXT, brings the words back.
In a real game Guided mode says the same about the trick just taken, with the `TrickHint` flag on ([feature-flags.md](feature-flags.md)).

## Rules it keeps

- **One tap per step.** The one control glows gold: its border pulses three times, then stays lit, with an arrow over it.
  Everything else is grayed.
- **The player sets the pace.** Words never move on alone: with nothing else to tap there is NEXT, which comes a moment after the
  words so a double tap skips none. A won trick, and the last bid, stay on the table until then. Only cards, bids and marbles
  move by themselves. The timeline keeps the same rule.
- **An arrow means look, the finger means tap** (the owner's pick of Dec 29, 2026). Every line names one thing: that gets a white
  glowing ring, the rest of the screen darkens, and an arrow grows to it from the underlined words, round any cards in its way
  (two, one on each end, when it means the whole hand).
  On a step with something to tap the finger goes to that, and another card that the words name gets an arrow.
- **A label is never covered.** The ring opens where a card's or a seat's label stands (WON, HIGH BID, a bar's R or L, a seat's
  bid), and what is pointed at keeps its own label in the light.
- **The words say why, and what follows.** A line that comes of the one before it says so ("because", "so", "but", "then"), so the
  hand reads as one story and not as a list.
- **The words wear the colour of what they mean**: red suits red, our team and theirs in their colours, a card by its name and
  sign on a small card ("Ace of ♦"), a suit's sign beside its name. A black suit's name keeps the panel's light ink, where black can't be read.
- **Titles and recaps cost no tap.** A title goes by itself with the deal; a recap stands on the score card that was there already.
- **The words are short**, three rows on a small phone at most.
- **Nobody is told off.** The only move on offer is a good one.
- **Reduce Motion**: the glow stands still, the arrow and the finger are there at once, and the timeline turns into still pictures.
- **Screen readers**: the words are a live region, a small card is read by its name, and the focus moves to each step's control.
  The arrows, the finger and the rings are hidden from them.

## Where it is

| Part | Code |
|---|---|
| The four hands | `src/Hoss.Ui/FirstGame/FirstGameHand.cs` |
| The table at any moment | `FirstGameTable.cs`: the reply the server would send |
| The steps, and what each line points at | `FirstGameScript.cs` |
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

`/learn` always starts the lesson from its first card; `/learn?hand=2` (1 to 4) opens it at that hand. To be a new player on the landing page again, use a private window, or
clear the site's data: a device with a remembered name or seat is not new. "I know how to play", SKIP and "Not now" hold for the
visit only.
