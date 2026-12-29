# Hoss rules

**This file is the source of truth for the game rules.** Code implements what is written here; when a
rule changes, change this file in the same PR. Sections 1–8 describe the game as encoded in the legacy
code (`david-acm/thehossgame`, branch `feature/3-game-aggregating-round`) with its bugs fixed; where
the owner's decisions (the last section) differ from the legacy behaviour, the decision wins.

**Implemented so far:** the deck, trump/bar ordering, trick winner and follow-suit (`src/Hoss/Domain/`),
the lobby (create, join, ready up), the deal and bidding including Hoss / Double Hoss (who goes alone
and who sits out is recorded), naming trump, playing tricks (follow suit, the winner leads, three-card
tricks while a partner sits out; the bid winner leads, and a set hand ends at once), the Hoss partner card exchange (rules 7, 8), scoring each hand and
the game end at 31 — a whole game can be played — and a rematch.

## 1. Deck
- 4 suits: Clubs ♣, Diamonds ♦, Hearts ♥, Spades ♠. Black pair ♣/♠, red pair ♦/♥.
- 6 ranks, natural order high to low: A, K, Q, J, 10, 9.
- 24 cards, one of each. Short form: rank code + suit letter — `JS`, `10H`, `9C`.

## 2. Players, teams and seats
- Exactly 4 players in 2 teams of 2: **NorthSouth** and **EastWest**.
- Each player chooses their team when they join. A team holds at most 2 players.
- Seats 0–3 clockwise, teams alternating: NorthSouth sits in 0 and 2, EastWest in 1 and 3. A joining
  player takes the lowest free seat of their team.
- Player names are unique within a game (case-insensitive) and not blank.
- *Implementation choice (not an owner decision):* creating a game opens an empty lobby; the creator
  joins like everyone else. (Legacy auto-joined the creator to NorthSouth.)

## 3. Starting
- A player may ready up any time while seated; readying up twice is rejected.
- The game starts once 4 players are seated and all 4 are ready. Readying up after the start is
  rejected (legacy re-dealt — a bug).

## 4. Deal
- Shuffle and deal all 24 cards one at a time round-robin starting left of the dealer: 6 cards each,
  no kitty. Every hand dealt is recorded, so replay is deterministic.
- Only the dealer deals. *Implementation choice (not an owner decision):* seat 1 deals the first hand.
- The deal moves one seat clockwise each hand (decision 10).

## 5. Bidding
- Bid values: Pass, 1–6, Hoss (12), Double Hoss (24).
- Bidding starts with the player after the dealer and goes clockwise once round the table; the dealer
  bids last (decision 10), unless someone calls Hoss first (below).
- A bid is Pass or strictly higher than every earlier bid.
- If the first three pass, the dealer may not pass and must bid at least 1 (decision 4).
- **Hoss** (going alone): see decisions 1, 6, 7 and 8. A Hoss ends the round of bids, except that
  each of the other three players may still answer it with a Double Hoss (decision 5).
  - All three, the caller's partner included, are asked at the same time, whoever deals and whether or not they
    have already bid or passed, with Pass or Double Hoss as the only choices (any other bid is not higher than
    the Hoss). They answer in any order. Bidding ends when all have answered: with no Double Hoss the Hoss
    stands, and if several call Double Hoss the last one gets it.
  - They have 3 seconds, unless the owner sets another time ([`hoss-answer-time.md`](hoss-answer-time.md)), and whoever has not answered by then passes (decision 5).
  - *Implementation choices (not owner decisions):* an answer is shown to the table as it is made, like any
    bid, so those still to answer see it; each player answers once and can't change it. "Last" is
    the order in which the server takes the answers. The time runs once, from the Hoss, for all three;
    an answer does not start it again. The server allows half a second more, for the Hoss to reach a
    phone and the answer to come back. The seat of a player who left passes the same way (decision 13). At
    a LEARN TO PLAY table the learner has up to a minute.
  - The Hoss or Double Hoss winner goes alone; their partner sits out the hand.
- The highest bid wins. Bids strictly increase, so the only tie is between Double Hosses: the last one wins.

## 6. Trump
- The bid winner names trump; any suit.
- **Right bar** = Jack of trump: the highest card.
- **Left bar** = Jack of the other suit of the same colour (♣↔♠, ♦↔♥): the second highest, and it
  **is a trump** — its effective suit is trump, never its printed suit.
- Then the other trumps: A, K, Q, 10, 9.
- Any trump beats any non-trump; among non-trumps, a card of the led suit beats the others, and rank
  decides within the led suit. Off-suit cards cannot win a trick.

### Partner card exchange (Hoss and Double Hoss)
- After a lone player (Hoss or Double Hoss) names trump, and before the first lead, they answer the
  exchange once: **skip** (play the six dealt cards), or ask for **"your best card"** or
  **"your best ♥/♦/♠/♣"** (decisions 5, 7, 8).
- **The exchange is one move** (decision 7): asking for a card, the lone player picks the card to get rid
  of in the same move, before receiving the new one — so the discard can never be the received card.
  Asking without a discard, discarding a card not held, or discarding with a skip is rejected.
- The partner who sits out then gives one card. **The ask is only a request:** the partner gives any
  card they hold, whatever was asked (decision 8). The lone player is back to six and play opens with
  the lone player leading (decision 11). A skip opens play at once, the lone player leading.
- *Owner decision (Dec 22, 2026):* the lone player may discard any card they were dealt.
- *Assumptions (not owner decisions):* the discard is face down and never shown to anyone; the request is said out loud (everyone sees it), but the given
  card is known only to the lone player and their partner.
- *Implementation choice:* after a hand is scored, its last trick and its result (bid, trump, lone
  player, points, tricks per team) stay on the table until the next deal.
- *Owner decision (SEE THE HANDS):* once a hand is scored, everyone may see every seat's cards as they were dealt and
  the swap (what was asked and the card given), until the next deal. The discard is still never shown, and nothing of
  a hand in play is.

## 7. Tricks
- The bid winner leads the first trick (decision 11). After a Hoss or Double Hoss that is the lone player,
  once the partner exchange is done.
- Follow the led card's **effective** suit if you can; otherwise play anything. The left bar follows a
  trump lead and does not follow its printed suit (legacy got this wrong).
- A trick has one card per active player (3 when a player sits out for a Hoss). The highest card by the
  ordering above wins; the winner leads the next trick.
- A hand is 6 tricks, except that it ends at once when the bidding team is set: as soon as the defenders
  have taken more than 6 − bid tricks, the bid can no longer be made (decision 12). A hand played alone
  (Hoss or Double Hoss) needs all six, so it ends at the first trick the defenders take. A team that has
  made its bid plays on to the sixth trick: extra tricks count (decision 3).

## 8. Scoring and game end
- Only the bidding team scores in a hand; defenders score 0 (decision 2).
- Made bid: score the tricks taken. Set: score −bid (decision 3). A set ends the hand at once: the
  remaining cards are not played, and the deal moves on as after any scored hand (or the game ends at 31)
  (decision 12).
- Hoss: +12 for all 6 tricks, otherwise −12; Double Hoss ±24 the same way (decisions 1, 5).
- A Hoss or Double Hoss is set the moment the defenders take a trick: −12 / −24 at once, the remaining
  cards are not played, and the deal moves on as after any scored hand (or the game ends, as above). A lone
  player who keeps winning plays all six tricks for +12 / +24 (decision 12: the general rule above, since a
  lone hand needs all six).
- Points go to the team that earned them; totals may go negative (legacy credited NorthSouth and
  crashed when EastWest bid — bugs).
- The first team to 31 or more wins (decision 9).
- *Implementation choice (not a rule change):* after the game, any seated player may start a rematch: a new
  game with the same four players in the same seats and teams, back in the lobby. Everyone readies up again,
  the score starts at 0 and seat 1 deals first as in section 4.

## Rule decisions (owner, 2026-12-12)

These replace the "Open rule decisions" list. Legacy behaviour differs where noted.

1. **Hoss scoring:** +12 if the hosser takes all 6 tricks, otherwise −12. (Legacy: always +12.)
2. **Defenders score 0.** Only the bidding team's score changes in a hand.
3. **Made bid scores the tricks taken** (bid 3, take 4 → +4). A set bid scores −bid.
4. **All pass → "stick the dealer":** the dealer bids last and may not pass if the three before passed; must bid at least 1. (Legacy: first bidder "won" with a Pass.)
5. **Double Hoss (24) is kept, as an overcall (changed 2026-12-25):** anyone but the player who called Hoss, not just the dealer, and only **after that Hoss** ("Any opponent", then "Partner should also be able to double hoss"). A player who already bid or passed may still answer it, and a dealer's Hoss can be answered too. "Everyone is asked at the same time but only the last one to opt in the double hoss gets it": the other three are asked together, and when several call Double Hoss the last one gets it. When the caller's partner gets it, they go alone and the caller sits out. "Let's add a 3 second timeout on doublehossing": a player who has not answered 3 seconds after the Hoss passes. "Make it one setting": the 3 seconds are the default of a setting ([`hoss-answer-time.md`](hoss-answer-time.md)). The overcalled Hoss is cancelled; unless its own team got the Double Hoss, that team defends and scores 0. The player who gets the Double Hoss plays alone; taking one card from their partner is **optional** (partner sits out either way). +24 for all 6 tricks, otherwise −24. This replaces the earlier decision (2026-12-12) that only the dealer could overcall; games stored before the change replay as they were played.
6. **Overcalling a Hoss:** only via rule 5 (another player's Double Hoss). Otherwise nobody bids after a Hoss.
7. **Regular Hoss:** taking a card from the partner is **optional** (if taken, the hosser discards one); the partner sits out either way. (Legacy: always takes one.) *Clarified:* "The card exchange happens in the same move. The hoss caller needs to select a card to get rid of before accepting the new card."
8. **Partner's card (updated):** the hosser asks for either **"your best ♥/♦/♠/♣"** (a named suit) or **"your best card"**.
   - *Updated:* "The player giving the card can choose any card." The ask is a request, recorded and visible to everyone; it is not enforced. The partner gives any card they hold.
9. **Game end:** first team to 31 or more wins. A tie can't happen because only the bidding team scores. Scores may go negative; no losing floor.
10. **Rotation:** the deal moves one seat clockwise each hand; the player after the dealer bids first, so the dealer bids last. (Since 2026-12-25 a Hoss stops that round, and the other three answer it: decision 5.)
11. **First lead (changed 2026-12-13):** "bid winner starts the first play." The bid winner leads the first trick. After a Hoss or Double Hoss the lone player is the bid winner, so they lead once the partner exchange is answered (a skip, or the partner's card given). This replaces the earlier decision (2026-12-12) that the player after the dealer led whoever won the bid, with the next active seat leading when that player sat out; games stored before the change replay as they were played.
12. **A set hand ends at once (generalised 2026-12-13):** "If a team has been set the round should end there is no point in keeping playing." As soon as the bidding team can no longer make its bid — the defenders have taken more than 6 − bid tricks — the hand ends: the bidding team scores −bid (decision 3), the remaining cards are not played, and the deal moves one seat as after any scored hand (or the game ends if a total reaches 31, as in decision 9). A team that has made its bid plays on to the sixth trick, since extra tricks count (decision 3). The earlier decision for lone hands is now the special case of this rule: "Losing any trick when hossing should end up in an immediate set." A Hoss or Double Hoss needs all six, so the first trick the defenders take sets it (−12 / −24 at once); a lone player who keeps winning still plays all six tricks for +12 / +24. *Confirmed:* a Double Hoss works the same way (immediate −24 at the first lost trick).
13. **Leaving a game (owner, approved with the feature):** a player may leave a game in play. Their seat keeps its cards and **play pauses** when it is that seat's move (except its answer to a Hoss, which has a time limit: decision 5), until someone still at the table gives the seat to a bot ("Replace with a bot", Easy or Medium; any person still seated may, the first tap wins, there is no host) or the player comes back. The bot then plays that seat's cards by the same rules as any bot. The player who left may **come back even after a bot took the seat**: the bot steps out and they get the seat with its current cards. If nobody is left at the table to replace the seat, the game just stays paused. **Closing the app, or minimizing it for more than a few seconds, is leaving too** (owner, December 27, 2026; 10 seconds unless [set otherwise](away.md)); back in the game they have the seat again by themselves, unless a bot has it. Mechanics: [ADR 0004](decisions/0004-leaving-a-game.md).
