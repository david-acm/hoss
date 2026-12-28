# Hoss in Spanish: glossary and house style

The words every Spanish line of Hoss uses. The owner settled them; later phases follow this page rather than picking new
terms. The rules of the game stay as written in [`rules.md`](rules.md): this page is wording only.

## The owner's decisions

- **Spanish:** neutral Latin American (es-419), **tú** for the player, **ustedes** for a group.
- **How the language is chosen:** the browser's or device's language on the first visit (any `es-*` is Spanish, anything
  else English), plus an **English / Español** row in Settings. The pick is remembered on the device only once the
  player makes it, as a `language` field of `hoss-settings` (see [`privacy-inventory.md`](privacy-inventory.md)).
- **Rollout:** behind the `Spanish` feature flag ([`feature-flags.md`](feature-flags.md)), off by default. Off: every page
  is English, Settings has no language row, and the device's language is ignored.
- **The logo line "BID BIG. GO HOSS." stays English**, in every language (it is part of the sign).
- **The legal pages:** a Spanish summary, with the English policy governing (phase 4).
- **What's new:** optional Spanish notes, falling back to the English ones (phase 3).
- **Static cards** (reconnect): rendered outside the page's words, so they carry each line in both languages (`lang="en"` / `lang="es"`) and the CSS shows the page's.
- **Shouts:** new Spanish lines in the same moods, not literal translations; owner-approved, like the English lists (phase 2, its own PR).
  They live in `Table/ReactionWords.Spanish.cs` (`SpanishShouts`: one list per moment, keyed by the English list that
  names it, plus the season's, the bots' and the quick reactions'), held to the English rules (`SpanishShoutsShould`:
  4-8 a list, 18 characters, the approved emoji, family-friendly) and to their bubbles on every phone
  (`ReactionsShould.KeepEverySpanishShoutInsideItsBubble`, E2E: a one-word line needs a space to wrap at). Bah, humbug is
  **¡Pamplinas!**, Ho ho Hoss is **¡Jo jo Hoss!**; "I don't have a ♠!" is **¡No tengo ♠!**.

## Game terms

| English | Spanish | Notes |
|---|---|---|
| Hoss (the game, the bid) | **Hoss** | A name: never translated, never inflected ("ir de Hoss"). |
| bid (noun) / to bid | **apuesta** / **apostar** | "TU APUESTA", "Supera 4". |
| high bid | apuesta más alta; the felt's tag **MAYOR** | "MÁS ALTA" touched the next bid card on a 375-wide phone. |
| Double Hoss | **Doble Hoss** | On the pad: DOBLE HOSS ±24. |
| pass | **paso** | On the bid pad: PASO. In a sentence: pasar ("Todos pasaron"). |
| trump | **trump** | Kept in English: "elige el trump", "♠ es trump". |
| right bar / left bar | **bar derecho / bar izquierdo** | "bar" kept in English. The corner mark on a card: **D** / **I** (English R / L). |
| trick | **mano** | "Ganaste la mano", "manos" for tricks taken. |
| hand (a deal of six tricks: "Hand 1", the hand's score) | **ronda** | "Ronda 3", NEXT HAND → **SIGUIENTE RONDA**. |
| hand (the cards you hold) | **tus cartas** | Never "mano", which is a trick. |
| RESET (your cards, to the automatic order) | **ORDENAR** | Read out: "Ordenar tus cartas automáticamente". Not yet seen by the owner. |
| deal / dealer | repartir / quien reparte | "REPARTE", "Ronda 3 · repartiendo". |
| follow suit / suit led | seguir el palo / el palo que salió | |
| swap (the Hoss swap) | cambio | "cambio de Hoss". |
| partner | **pareja** | Avoids compañero/compañera. |
| team / us / them | equipo / **NOSOTROS** / **ELLOS** | Where room is short (the felt's trick line, the hand-by-hand columns): **NOS** / **ELLOS**. |
| need N (tricks the bidders need) | **META N** / SU META N / META LAS 6 | "MANOS ◆ NOS 0 · ● ELLOS 1 · META 4". |
| WE / THEY NEED N MORE (under the trick race) | **NOS / LES FALTAN N** | "NOS FALTA LA ÚLTIMA", "LES FALTAN LAS 2 ÚLTIMAS", "NOS FALTAN LAS 6". Not yet seen by the owner. |
| your move: pick a card to play / to give up | **JUEGA UNA CARTA** / **DEJA UNA CARTA** | "ELIGE UNA CARTA PARA …" squeezed the name beside the banner. |
| your own bid spot / X bids next | **TE TOCA** / **X SIGUE** | The dashed spot is narrow: APUESTA overflowed it. |
| game score · first to 31 | **MARCADOR · A 31** | |
| contract (hand-by-hand) | **Apuesta 4, 5 manos** / Hoss, 6 de 6 | The row's marker says whose. |
| card ranks (read out) | Nueve, Diez, Jota, Reina, Rey, As | Card faces keep A K Q J. |
| game (one game to 31) | partida | "PARTIDA 1234", "Sigues en la partida 1234". |
| lobby | sala | |
| table (the place you play) | mesa | "ÚNETE A UNA MESA". |
| seat | asiento | "Asiento libre". |
| ready (lobby) | confirmar | Ready → "Confirmado", not ready → "Por confirmar", I'm ready → "¡A jugar!": no adjective, so no gender. |
| bot levels Easy / Medium / Hard | Fácil / Medio / Difícil | A bot seat read out: "Bot fácil". |
| Learn to play / Guided | Aprende a jugar / Guiado | |
| resume / start new (the way back, its question) | continuar / nueva | "Continuar" on the strip; "CONTINUAR" / "NUEVA" in "Sigues en la partida N" (the owner's pick: CONTINUAR, not SEGUIR; EMPEZAR OTRA touched its button's edges on a phone, so NUEVA). |
| first to 31 | a 31; alone in the top bar **GANA QUIEN LLEGUE A 31** | Tagline: "4 JUGADORES · 2 EQUIPOS · A 31" ("HASTA 31" wrapped on neon at 390 wide). |
| Settings / Sound / Vibration / Music / Reactions / Theme / Language | Ajustes / Sonido / Vibración / Música / Reacciones / Tema / Idioma | |
| feedback | comentarios | "ENVIAR COMENTARIOS". |
| suits | picas, corazones, diamantes, tréboles | Phase 2. Card faces keep A K Q J. |

## House style

- **Never assume a player's gender.** Names give no gender, so reword instead of using an adjective about the player
  ("Confirmado", "¿Primera vez?", not "¿Nuevo?" / "Listo/a"). A bot is "el bot", so "listo" for a bot is fine.
- **Fit the slot, not the CSS.** Spanish runs 20-30% longer. When a line wraps or a screen would scroll, shorten the words
  ("¿Tienes código? ÚNETE A UNA MESA", "A 31"); a slot that still overflows gets a smaller display step through the
  existing `max(var(--hoss-display-min), …)` pattern, never a scroll. Where the words can't shrink (the glossary's
  NOSOTROS / ELLOS), the slot may lay out differently under `:lang(es)` (the way back's score takes its own row), so
  English stays as it was. Every screen is checked in Spanish at 390×844,
  1280×800 and 1920×1080 (and 375×553 for the landing page and the lobby), in both themes (`SpanishShould`, and `SpanishTableShould` for every table stage at those sizes plus an upright iPad mini, E2E).
- **Capitals as in English.** A label the English writes in capitals is in capitals in Spanish too, accents kept
  ("¿QUÉ PASÓ?", "DIFÍCIL"); `ToUpperInvariant` keeps them.
- **Opening marks:** ¿…? and ¡…! always.
- **Names stay as typed** (players') or as they are (the bots: Ada, Bix, Cleo, Dot).
- **Each language in its own words** where a player picks one: the Settings row says "English" and "Español", each with
  its own `lang`.

## Where the words live

`src/Hoss.Ui/Text/`: one `Words` record ([`Words.cs`](../src/Hoss.Ui/Text/Words.cs)) and an instance per language
(`Words.English.cs`, `Words.Spanish.cs`). Every member is `required`, so a language that leaves a line out does not
compile, and `Text/WordsShould` fails on an empty line or an English line pasted into Spanish. `Layout/LanguageProvider`
cascades the page's words; a component takes `[CascadingParameter] public Words W { get; set; } = Words.English;`, and a
pure class takes the words as a value. A new line goes into both languages in the same change.

| Phase | What is in Spanish |
|---|---|
| 1 | The plumbing, the flag and the Settings row; the landing page (with the strip back to a game and its question), the lobby, the corner bar, Settings, the feedback dialog, the bot level sheet, the invite links, leaving a game, the legal links' labels. |
| 2 | The table: status line, bids, trump, the swap, tricks, scores, the hand summary, SEE THE HANDS, the game-won screen, the side panel and the info sheet, replacing a seat, the sideways-phone card, the reconnect card, errors and "server busy"; the coach (LEARN TO PLAY), Guided mode's tags and the bid hint. The rules summary (How Hoss works) came early, with the public guide (`/como-jugar`), which is in Spanish whatever the flag says. Then (its own PR) the shouts: the moments', the season's, the bots' lines and the quick reactions. |
| 3 | What's new, the records' names, the error card shown after the page stops (HOSS NEEDS A MOMENT). |
| 4 | The legal pages (a Spanish summary, the English policy governing), the iOS app's languages, the App Store listing. |
