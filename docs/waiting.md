# While the server wakes

When the server starts, a player waits about 20 seconds. Production's is always on ([deploy.md](deploy.md#always-on)), so there
that is a deploy or a restart; a server that scales to zero, as dev's does, also starts for the first player after a quiet
time. The owner asked for friendly words in that wait, each with its own little
animation, and a word on what keeps Hoss fast (December 29, 2026).

**Behind the `WaitingMessages` flag, off until the owner turns it on** ([feature-flags.md](feature-flags.md)). Off, a player
sees what they did before: "Trying to connect..." and the plain RECONNECTING card.

## What a player sees

| Where | What shows |
|---|---|
| The iPhone app | The app's own screens are on the phone, so they open at once. After 2.5 seconds without an answer the **waiting card** comes in at the bottom of the landing page or the lobby (in the corner on a wide screen), over none of the ways in, the code field included. It goes the moment the server answers |
| At the table, in the app | The line alone, in the small pill the connection notices use |
| A website page that was open already | The RECONNECTING card tells the same lines, then the page loads again |
| **The first visit to the website** | **A blank tab until the server answers.** The page itself comes from the server that is still starting, so none of our words can be there yet |

It is told for any answer that takes longer than 2.5 seconds, not only a server waking: the page can't tell them apart.
A device with no network still reads "You're offline", and never that a table is being set.

## The lines

Three seconds each, in this order; the last one stays. The first three are the owner's. The Spanish ones have not been
seen by the owner yet.

| Scene | English | Spanish |
|---|---|---|
| The felt lands, four seats and the deck | We're setting up the table... | Estamos poniendo la mesa... |
| Two halves of a deck fall together | Shuffling the cards... | Barajando las cartas... |
| A bot asleep opens its eyes | Waking the bots... | Despertando a los bots... |
| A shine runs over the right bar | Polishing the jacks... | Sacándoles brillo a las jotas... |
| A chair is pulled out, with a heart | Saving you a good seat... | Guardándote un buen asiento... |
| A bot thinks through the four suits | Reminding the bots to follow suit... | Recordándoles a los bots que sigan el palo... |
| A score counts up to 31 | Practicing counting to 31... | Practicando cómo contar hasta 31... |
| A crown drops onto an ace | Someone feels a Hoss coming... | Alguien siente que viene un Hoss... |
| The deck deals to four sides | Still dealing with it. Thanks for waiting! | Seguimos en eso. ¡Gracias por esperar! |

The words are in `Text/Words.*.cs` (`WaitingWords`), the scenes in `Components/WaitingArt`: the theme's own cards, felt and
colours, at the theme's pace. With reduced motion they stand still. A screen reader hears "Getting Hoss ready. One moment."
once, not a new line every three seconds, and then the support line where there is one.

## Support Hoss

Under the lines: "This wait's on us. Your support helps keep Hoss fast.", and the Support Hoss button.

- **Never say that a tip shortens this wait.** It doesn't, and the line opens by saying so.
- In the app the button opens Apple's in-app tips; the website's cards lead to Ko-fi, and never on a page the app opened
  (issue 305).
- Not with the `TipJar` flag off, not without a way to tip, and in the app's card not to a player who has tipped, not
  at the table, and not on a phone too short for it. The website's reconnect card can't ask the server who has tipped or
  which page is a table, so it shows the link on every page.

## Where it lives

- `ConnectionStatus` says when the server is slow: its own check as the page opens, and every call of the page's
  (`WaitingCalls`).
- `Layout/ConnectionBanner` shows `Components/WaitingCard`. It lets taps through to the page, all but the button.
- `Layout/ReconnectModal` carries every line in both languages from the first HTML; `wwwroot/hoss-waiting.js` shows them one
  by one, because the page is cut off from the server that would render them. It tells them while a try is on its way, whichever
  try that is; without that script the card keeps its plain words and still reconnects.
