# How Would You Build HardBot? — Short-Video Storyboard (4 clips)

**Audience:** no background in probability or game theory. **Approach:** each clip asks "How would you build a hard bot?", starts with the simplest idea, shows its problem, asks how to fix it, and adds the next piece until the phase is done, then recaps. **Companion guide:** [How Would You Build HardBot?](hardbot-socratic-guide.md). **Game rules:** [docs/rules.md](rules.md).

Every number below matches the code (`HardBot.cs`, `Auction.cs`, `Playout.cs`, `Guess.cs`).

**Shared visual language (plain English)**
- **Flow graphic:** simple labelled boxes joined by arrows, read left to right (top to bottom on a phone). Each box is one step, and each arrow shows what passes to the next step.
- **Marble = one possible way the hidden cards could be dealt.** Blue marble = a deal that fits the bids. Grey marble = a deal that doesn't.
- A small "play" icon on a marble = the hand played out in the bot's head (a pretend hand).
- **Settings dials** = the judgment calls, numbers a designer picked that could be set differently.

---

## Clip 1 — "How would you build a hard bot?" (about 55 s)

**Hook (0–5 s):** Show a hand of 6 cards face up and 18 face-down cards. Voice: *"How would you build a hard bot? Start with the simplest idea."*

**Script beats**
1. (5–13 s) *"Simplest: judge your own 6 cards, like MediumBot, the middle-strength bot that plays by rules of thumb."*
2. (13–20 s) *"Problem: the other 18 cards are hidden, and they decide a lot. How can the bot account for cards it can't see?"*
3. (20–30 s) *"It guesses. It deals the hidden cards one possible way, then plays the rest of the hand out in its head. That's a pretend hand, played with MediumBot's rules."*
4. (30–40 s) *"Problem: one guess can be lucky. And there are 17,153,136 ways to deal those 18 cards. How many should it try?"* On screen: counter "18 hidden cards → 17,153,136 possible deals".
5. (40–50 s) *"A random sample, like a poll: 60 deals for bidding. Good enough, and still fast. Then it keeps the choice that did best."*
6. (50–55 s) **Recap:** *"Own cards aren't enough, so guess, play pretend hands, sample. Next: bidding."*

**Flow graphic:** `Your 6 cards` → `Hidden cards unknown` → `Guess hidden deals` → `Play pretend hands` → `Score each choice` → `Pick the best`.

**Marble animation:** Jar labeled "17,153,136 possible hidden deals" → scoop of 60 marbles → each marble plays out → tally marks → best choice highlighted.

---

## Clip 2 — "How would you build a hard bot that bids?" (about 60 s, plus a separate rules segment of about 35 s)

**Hook (0–4 s):** *"How would you build a hard bot that bids? Someone just bid 4. What does that tell us?"*

**Script beats**
1. (4–11 s) *"Simplest sample: deal the hidden cards at random. Problem: it can give a player who bid 5 a weak hand. How can the sample respect the bids?"*
2. (11–19 s) *"Read the bids as clues. A bid of 4 suggests a strong hand: 4 minus a partner share of about 0.8 is about 3.2 tricks of its own. A pass suggests a weaker one. Problem: clues alone don't change the random deals. How do we make the deals match them?"* On screen: "4 − 0.8 ≈ 3.2 tricks".
3. (19–31 s) *"Deal, and check each hand matches the clues within a quarter of a trick. If not, reshuffle, up to 40 times. Do this 60 times. Problem: we still don't know which suit should be trump, or if going alone pays better. How can one set of deals answer that?"* On screen: "60 deals · up to 40 reshuffles each".
4. (31–42 s) *"Try every suit. For each of the 4 suits as trump, play 3 pretend hands per deal: team play, going alone, and going alone after asking for partner's best trump. 720 pretend hands. Problem: that's a pile of results. How do we boil them down?"* On screen: "60 × 4 × 3 = 720".
5. (42–54 s) *"Imagine that, in 60 pretend hands, the team won 3 or more tricks 50 times, and going alone swept all 6 in 28. From those results, you can calculate three numbers. Making: how often it makes the bid, 83%. Worth: average points, +3.17 for a bid of 3. AllSix: how often going alone wins all 6, 46.7%. As a result, bid 3 looks solid. Problem: knowing how bids do isn't the same as choosing one. How should it choose?"* On screen: two result strips, "Team won ≥ 3 tricks: 50 of 60" and "Lone sweeps: 28 of 60", then three cards: "Making 50/60 = 83%", "Worth of 3 = +3.17", "AllSix 28/60 = 46.7%".
6. (54–60 s) **Recap:** *"Clues, fitted deals, pretend hands, three numbers. Now the bid rules."*

**Rules segment (about 35 s, can be its own short clip):** show the 7 rules one at a time, about 4–5 s each, in order: *"1. Double Hoss, if it's legal: bid it if AllSix is 50% or more, where it breaks even; below 50%, Pass. 2. Hoss if it beats the best number bid and +2. 3. Stuck dealer bids the lowest. 4. Pass if partner holds the bid, or no 1–6 bids are left. 5. Pass if the lowest bid averages below 0. 6. Dealer bids the lowest. 7. Otherwise the highest bid it's 75% sure to make."* (Extend the segment to about 40 s if needed.) End: *"Here: bid 3. If it wins, it reruns this to pick trump."*

**Flow graphic:**
`Inputs: 6 cards, dealer, earlier bids, legal bids` → `Read bid clues` → `60 deals, each reshuffled up to 40×` → `720 pretend hands` → `Making / Worth / AllSix` → `Bid rules` → `Output: one bid` ⇢ (if won) `Rerun → trump suit`.

**Marble animation:** Jar of 17M+ → draw one marble: grey (2.1 tricks vs the ~2.95 needed), reshuffle, grey (2.6), reshuffle, blue (3.4), kept. Counter: "tries 3 of 40". Repeat until 60 fitted (or closest-fit) marbles sit in a tray. Split tray into 4 suit lanes; each marble gets 3 play icons (720 total).

---

## Clip 3 — "How would you build a hard bot for the Hoss swap?" (about 55 s)

**Hook (0–4 s):** *"You're going alone. Swap a card with partner, or skip?"*

**Script beats**
1. (4–11 s) *"How would you build the Hoss swap? Simplest: always ask for partner's best trump. Problem: sometimes skipping, another ask, or another discard is better. How can we compare all the choices fairly?"*
2. (11–20 s) *"List every choice: skip, or one of 5 asks (best trump, best card, or best of each of the 3 side suits, the suits that aren't trump), each with one of 6 discards. 31 choices. Problem: a list doesn't say which is best, and that depends on hidden cards. How can we test each choice?"* On screen: "1 skip + 5 × 6 = 31".
3. (20–28 s) *"Deal 40 random hands. This time, no fitting to the bids. Problem: the deals alone say nothing yet. How do we test each choice on them?"*
4. (28–38 s) *"Try every choice on every deal. Assume partner gives their strongest matching card, partner sits out, and the hand plays out. 31 × 40 = 1,240 pretend hands. Problem: each hand ends with a result. What should count as success?"* On screen: "31 × 40 = 1,240".
5. (38–48 s) *"Count sweeps, all 6 tricks won. Skip: 18. Best trump, cheapest discard: 26. Best card: 22. Pick 26. Ties go to skip first."* On screen: bar chart of sweeps per choice (Skip 18, best trump 26, best card 22), with 26 highlighted.
6. (48–55 s) **Recap:** *"List, test, count, pick. And when HardBot gives a card as partner, it gives the strongest matching card."*

**Flow graphic:**
`Inputs: 6 cards, trump` → `31 choices` → `40 random deals` → `1,240 pretend hands (partner gives best match, sits out)` → `Count sweeps` → `Output: Skip, or ask + discard`.

**Marble animation:** 40 marbles drop into a tray (no fit check, all one color). The tray is copied into 31 rows, one per choice; each marble flashes a check (sweep) or cross. Row counters tick up; row "best trump" reaches 26 and lights up.

---

## Clip 4 — "How would you build a hard bot that plays cards?" (about 60 s)

**Hook (0–4 s):** *"Three cards you could play. Which one?"*

**Script beats**
1. (4–10 s) *"How would you build a card-playing bot? Simplest: follow rules of thumb. Problem: they pick a card from fixed rules and never compare the legal cards by playing each one out. How can we judge each card for this situation?"*
2. (10–20 s) *"If only one card is legal, just play it. Otherwise, where are the unseen cards? Deal 180 hidden hands that match how many cards each player has left, and try not to give a player a suit they've shown they're out of. Problem: deals alone don't pick a card. How do we compare the cards?"* Show a player who didn't follow hearts getting no hearts.
3. (20–32 s) *"For each deal and each legal card, play that card and finish the hand with MediumBot's rules. Problem: tricks won aren't points. How should a hand be scored? Use net team points: your team's points from the hand minus the other team's. A made bid or a set opponent is plus; your team being set is minus. A Hoss is ±12, a Double Hoss ±24."* On screen: scoring card — number bid made: +tricks taken, set: −bid; Hoss ±12; Double Hoss ±24.
4. (32–40 s) *"Totals: 9♣ +216, K♣ +162, A♠ +234. Play the highest, A♠. Ties go to the cheaper card."* On screen: three bars labelled 9♣ +216, K♣ +162, A♠ +234.
5. (40–50 s) **Recap:** *"Deal what fits what's known, try each card, add up points, play the best."*
6. (50–60 s) *"Some numbers are judgment calls, not math: the +2 Hoss bar, the 75% and 0 floors, the 60/40/180 sample counts, assuming partner gives their best card, and ignoring bids during the swap and play. Change them, and the bot plays differently."* On screen: the five settings dials light up one by one as each is named.

**Flow graphic:**
`Inputs: cards left, trump, bid, tricks, cards played, voids, legal cards` → `1 legal card? play it` → `180 deals (counts + voids)` → `Try each legal card, play out` → `Sum net team points` → `Output: best card (tie: cheapest)`.

**Marble animation:** 180 marbles dealt under a "no hearts for West" rule. Each marble splits into 3 paths, one per legal card, ending in a points chip (+4, −3…). Chips stack into three columns; A♠'s column ends tallest. End card: five settings dials for the judgment calls, with the +2 dial turning and the bid changing from Hoss to 3.
