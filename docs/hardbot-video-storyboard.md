# How HardBot Thinks — Short-Video Storyboard (4 clips, 45–60 s each)

**Audience:** no background in probability or game theory. **Style:** curious question, then a plain answer. **Look:** plain boxes and arrows (C4-style flow), and marbles for hidden deals. Every number below matches the code (\`HardBot.cs\`, \`Auction.cs\`, \`Playout.cs\`).

**Shared visual language**
- A marble = one possible way the hidden cards could be dealt.
- Blue marble = a deal that fits the bids. Grey marble = a deal that doesn't.
- A small "play" icon on a marble = the hand played out in the bot's head (a pretend hand).
- Flow boxes: **Inputs → Steps → Output**, left to right; on a phone, top to bottom.

---

## Clip 1 — "How does a card bot guess?" (about 50 s)

**Hook (0–5 s):** Show a hand of 6 cards face up and 18 face-down cards. Voice: *"HardBot can't see 18 of the 24 cards. So how does it decide?"*

**Script beats**
1. (5–15 s) *"It guesses. It deals the hidden cards one possible way, then plays the rest of the hand out in its head. That's a pretend hand."* On screen: one marble drops in, cards fan out, tricks play quickly.
2. (15–25 s) *"In pretend hands, everyone plays by simple rules of thumb, the same ones MediumBot uses."*
3. (25–38 s) *"There are 17,153,136 ways to deal those 18 cards. Trying them all is too slow. So it tries a small random sample, like a poll."* On screen: a huge jar of marbles labeled 17,153,136; a scoop lifts out 60.
4. (38–50 s) *"Then it keeps the choice that did best. It does this in three moments: bidding, the Hoss swap, and playing cards."*

**C4-style flow graphic:**
\`HardBot's view (its cards + what's public)\` → \`Guess hidden deals\` → \`Play pretend hands\` → \`Score each choice\` → \`Pick the best\` → three outputs: \`Bid / trump\`, \`Swap choice\`, \`Card\`.

**Marble animation:** Jar labeled "17,153,136 possible hidden deals" → scoop of 60 marbles → each marble plays out → tally marks → best choice highlighted.

---

## Clip 2 — "Bidding: 60 deals, up to 40 reshuffles" (about 60 s)

**Hook (0–4 s):** *"Someone bid 4. What does that tell HardBot?"*

**Script beats**
1. (4–12 s) *"Bids are clues. A bid of 4 suggests a strong hand. A pass suggests a weaker one."*
2. (12–24 s) *"HardBot deals the hidden cards and checks if each hand matches the clues, within a quarter of a trick. If not, it reshuffles, up to 40 times. It does this 60 times."* Show: grey marble → reshuffle → grey → reshuffle → blue, kept.
3. (24–34 s) *"For each of the 4 suits as trump, it plays 3 pretend hands per deal: team play, going alone, and going alone after asking for partner's best trump. That's 720 pretend hands."*
4. (34–48 s) *"That gives three numbers. Making: how often it makes the bid. Here 50 of 60, 83%. Worth: average points, +3.17 for a bid of 3. AllSix: how often going alone wins all 6, 47%."*
5. (48–60 s) *"Then the rules, in order: Double Hoss at 50% or better; Hoss if it beats the best number bid and +2; stuck dealer bids the lowest; pass if partner holds the bid or the lowest bid averages below 0; dealer bids the lowest; otherwise the highest bid it's 75% sure to make. Here: bid 3. If it wins, it reruns this to pick trump."*

**C4-style flow graphic:**
\`Inputs: 6 cards, dealer, earlier bids, legal bids\` → \`Read bid clues\` → \`60 deals, each reshuffled up to 40×\` → \`720 pretend hands\` → \`Making / Worth / AllSix\` → \`Bid rules\` → \`Output: one bid\` ⇢ (if won) \`Rerun → trump suit\`.

**Marble animation:** Jar of 17M+ → draw one marble: grey (2.1 tricks vs the ~2.95 needed), reshuffle, grey (2.6), reshuffle, blue (3.4), kept. Counter: "tries 3 of 40". Repeat until 60 blue (or closest-fit) marbles sit in a tray. Split tray into 4 suit lanes; each marble gets 3 play icons (720 total).

---

## Clip 3 — "The Hoss swap: 31 choices" (about 50 s)

**Hook (0–4 s):** *"You're going alone. Swap a card with partner, or skip?"*

**Script beats**
1. (4–12 s) *"HardBot lists every choice: skip, or one of 5 asks (best trump, best card, or best of each of the 3 side suits), each paired with one of its 6 cards to discard. That's 31 choices."*
2. (12–20 s) *"It deals 40 random hands. This time it doesn't fit them to the bids."*
3. (20–32 s) *"It assumes partner gives their strongest matching card, partner sits out, and the hand plays out. 31 × 40 = 1,240 pretend hands."*
4. (32–42 s) *"It counts sweeps, all 6 tricks won. Skip: 18. Best trump, cheapest discard: 26. Best card: 22. It picks 26."*
5. (42–50 s) *"Ties go to skip first. And when HardBot is the partner giving a card, it just gives the strongest matching card."*

**C4-style flow graphic:**
\`Inputs: 6 cards, trump\` → \`31 choices\` → \`40 random deals\` → \`1,240 pretend hands (partner gives best match, sits out)\` → \`Count sweeps\` → \`Output: Skip, or ask + discard\`.

**Marble animation:** 40 marbles drop into a tray (no fit check, all one color). The tray is copied into 31 rows, one per choice; each marble flashes a check (sweep) or cross. Row counters tick up; row "best trump" reaches 26 and lights up.

---

## Clip 4 — "Playing a card, and the judgment calls" (about 60 s)

**Hook (0–4 s):** *"Three cards you could play. Which one?"*

**Script beats**
1. (4–10 s) *"If only one card is legal, play it. No thinking needed."*
2. (10–20 s) *"Otherwise it deals 40 hidden hands that match how many cards each player has left, and never gives a player a suit they've shown they're out of."* Show a player who didn't follow hearts getting no hearts.
3. (20–32 s) *"For each deal and each legal card, it plays that card and finishes the hand with MediumBot's rules. It adds up net team points: plus when your team makes its bid or sets the other team, minus when your team is set."*
4. (32–40 s) *"Totals: 9♣ +48, K♣ +36, A♠ +52. Play A♠. Ties go to the cheaper card."*
5. (40–58 s) *"Some numbers are judgment calls, not math: the +2 Hoss bar, the 75% and 0 floors, the 60/40/40 sample counts, assuming partner gives their best card, and ignoring bids during the swap and play. Change them, and the bot plays differently."*

**C4-style flow graphic:**
\`Inputs: cards left, trump, bid, tricks, cards played, voids, legal cards\` → \`1 legal card? play it\` → \`40 deals (counts + voids)\` → \`Try each legal card, play out\` → \`Sum net team points\` → \`Output: best card (tie: cheapest)\`.

**Marble animation:** 40 marbles dealt under a "no hearts for West" rule. Each marble splits into 3 paths, one per legal card, ending in a points chip (+4, −3…). Chips stack into three columns; A♠'s column ends tallest. End card: five "tuning dials" for the judgment calls, with the +2 dial turning and the bid flipping from Hoss to 3.
