# The first game (`TapAndSee`)

The lesson a new player starts on, at `/learn`: a scripted four-hand game where each step has one thing to tap, and a thing gets
its name right after the player has seen it happen. The owner chose it on Dec 28, 2026 over a lesson that follows the marbles
and one with every card face up.

## What the player sees

1. **One trick**, before anything else: "Can you beat the queen?" The ace glows. "I know how to play" goes to the landing page.
2. **Their name**, after that first win (left out when the device remembers one).
3. **Four hands**: 1 is cards only (trick, trump), 2 is a promise of their own (bid), 3 breaks the other team's (set), 4 is a Hoss
   (bars). After hand 1 a short timeline replays it as marbles.
4. **PLAY A REAL ONE**: an ordinary table of Easy bots with Guided on, to 31. "Not now" goes to the landing page.

The how-to-play page has the long timeline, behind WATCH.

## Rules it keeps

- **One tap per step.** The one control glows: its border pulses three times, then stays lit, with an arrow over it. Everything
  else is grayed. A step that asks for a tap never moves on alone; a step that doesn't stays long enough to read.
- **The words are short**, and say what to tap.
- **Nobody is told off.** The only move on offer is a good one.
- **Reduce Motion**: the glow stands still, and the timeline turns into still pictures with NEXT.
- **Screen readers**: the words are a live region, and the focus moves to each step's control.

## Where it is

| Part | Code |
|---|---|
| The four hands | `src/Hoss.Ui/FirstGame/FirstGameHand.cs` |
| The table at any moment | `FirstGameTable.cs`: the reply the server would send |
| The steps | `FirstGameScript.cs` |
| The timeline | `TimelineScript.cs`, `Components/FirstGame/GameTimeline.razor` |
| The words | `Text/Words.English.FirstGame.cs`, `Text/Words.Spanish.FirstGame.cs` |
| The page | `Pages/Learn.razor` |

The hands are written down, not dealt: nothing goes to the server until PLAY A REAL ONE. The UI still decides no rule of its own:
`tests/Hoss.Tests/FirstGame/FirstGameShould.cs` plays every move through the deciders and compares the table with the server's
view at every moment. To change a hand, change the data and run that test.

## Trying it

`/learn` always starts the lesson from its first card; `/learn?hand=2` (1 to 4) opens it at that hand. To be a new player on the landing page again, use a private window, or
clear the site's data: a device with a remembered name or seat is not new. "I know how to play", SKIP and "Not now" hold for the
visit only.
