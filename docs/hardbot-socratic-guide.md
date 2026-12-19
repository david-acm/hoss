# How HardBot Thinks — A Plain-English Guide

HardBot is the strongest computer player in Hoss. It can't see the other players' cards, so it **guesses where they might be, plays the hand out in its head many times, and picks the choice that did best.** This guide walks through that in plain words, one question at a time.

*The worked examples use made-up but realistic tallies so the arithmetic is easy to follow. Every rule and number comes from the code (\`HardBot.cs\`, \`Auction.cs\`, \`Playout.cs\`).*

---

## 1. The words, explained from scratch

**What is a "pretend hand" (playout)?**
HardBot imagines one possible way the hidden cards could be spread out, then plays the rest of the hand to the end in its head. In these pretend hands, every player follows **MediumBot's simple rules of thumb**: draw trumps when your side has the bid, play a card nobody can beat, don't beat your partner's winning card, win as cheaply as you can, otherwise throw your cheapest card.

**What is the "chance of making it" (\`Making\`)?**
Play 60 pretend hands. Count how many times your team won **at least as many tricks as it bid**. Divide by 60.
*Example:* your team took at least 3 tricks in 50 of 60 pretend hands. \`Making\` for a bid of 3 = 50 ÷ 60 = **83%**.

**What are "average points" (\`Worth\`, also called expected value)?**
Score each pretend hand the way the game does, then average the scores.
- Bid **made** → your team scores the **tricks it took** (extra tricks count), whatever it bid.
- Bid **set** (not made) → your team scores **minus the bid**.

*Example, bid of 3, over 60 pretend hands:*

| Tricks won | Pretend hands | Points each |
| --- | --- | --- |
| 0–2 (set) | 10 | −3 |
| 3 | 10 | +3 |
| 4 | 18 | +4 |
| 5 | 14 | +5 |
| 6 | 8 | +6 |

Made points: 3×10 + 4×18 + 5×14 + 6×8 = 30 + 72 + 70 + 48 = 220. Set points: 10 × −3 = −30. Total 190. **\`Worth\` of 3 = 190 ÷ 60 = +3.17.**

**What are "sweep odds" (\`AllSix\`)?**
A **Hoss** or **Double Hoss** means going alone (your partner sits out) and needing **all 6 tricks**. \`AllSix\` is the share of pretend hands where that happens. HardBot checks two versions: going alone without swapping, and going alone after asking partner for their best trump. It keeps whichever sweeps more often.
*Example:* no swap swept 20 of 60, asking for best trump swept 28 of 60. \`AllSix\` = 28 ÷ 60 = **47%**.

**What does "fitting deals to the bids" mean?**
Before any card is played, 18 cards are hidden in the other three hands. What people bid hints at how strong their hands are: a bid suggests a strong hand, a pass suggests a weaker one. So HardBot deals the hidden cards at random, checks whether each hand roughly matches what that player claimed, and **reshuffles up to 40 times** until it fits. "Roughly" means within **a quarter of a trick (0.25)**. If none of the 40 fits, it keeps the closest one. Some bids say nothing and are ignored: a dealer forced to bid, a pass behind your partner's bid, your own bids.

**What is being "out of a suit" (void)?**
You must follow the suit that was led if you can. If a player **doesn't** follow it, everyone saw they have none of it left. HardBot remembers that, and in later pretend hands it never deals that player cards of that suit.

**Why is 60 deals enough when there are 17,153,136 possible hidden deals?**
The 18 hidden cards can be split into three hands of 6 in 17,153,136 ways. Trying them all would be far too slow. But like a poll that asks 60 random people instead of the whole country, a random sample gives a good rough answer. More samples would be a little more accurate but slower, and the game has to stay quick.

---

## 2. The big picture: three phases

| Phase | When | Inputs | Output |
| --- | --- | --- | --- |
| **1. Bidding & naming trump** | Your turn to bid; after winning the bid | Your 6 cards, who is dealer, earlier bids and passes, legal bids | One legal bid (\`Pass\`, \`1\`–\`6\`, \`Hoss\`, \`Double Hoss\`); later, the trump suit |
| **2. Hoss swap** | Only after winning a Hoss / Double Hoss | Your 6 cards, the trump suit | \`Skip\`, or a request to partner plus one card to discard |
| **3. Card play** | Every time it's your turn to play a card | Your remaining cards, trump, winning bid, tricks won, cards played, known voids, legal cards | One legal card |

Every phase follows the same loop: **guess hidden deals → play pretend hands → score each choice → pick the best.**

---

## 3. Phase 1 — Bidding and naming trump

**Inputs:** HardBot's 6 cards, who is dealer, the earlier bids and passes, and the legal bids.

### Step 1. Read the bids as clues
**Q: What do earlier bids tell HardBot?**
They hint at how strong each other player's hand is. A number bid means "I think my side can take about this many tricks." A pass means "I don't think I can beat the current bid." A Hoss means "my hand can hardly lose a trick."

**Example:** You bid second. The player before you bid **4**, and nobody's partner has spoken yet. HardBot reads that as: this player expects their hand, plus a partner's share of about 0.8 tricks, to reach 4 — so their own hand is worth about **3.2 tricks**. With the 0.25 slack, a guessed hand for them fits if it is worth at least about **2.95 tricks**.

### Step 2. Deal 60 hidden hands that fit the clues
**Q: How does HardBot pick its 60 deals?**
For each of the 60 deals, it deals the 18 hidden cards at random and checks the fit. If the deal doesn't fit, it reshuffles, **up to 40 tries**. It keeps the first deal that fits, or the closest one if none fit.

**Example:**

| Try | Guessed strength of the player who bid 4 | Fits (needs ≥ about 2.95)? |
| --- | --- | --- |
| 1 | 2.1 tricks | No — reshuffle |
| 2 | 2.6 tricks | No — reshuffle |
| 3 | 3.4 tricks | Yes — keep this deal |

If no earlier bid says anything (for example, you're first to bid), every deal fits and no reshuffling is needed.

### Step 3. Play 720 pretend hands
**Q: What does HardBot try on each deal?**
For **each of the 4 suits as trump**, it plays **3 pretend hands** per deal:
1. Normal team play with your partner (count your team's tricks).
2. Going alone, no swap (did you win all 6?).
3. Going alone, asking partner for their best trump and discarding your cheapest card (did you win all 6?).

**Example:** 60 deals × 4 suits × 3 pretend hands = **720 pretend hands**. In the pretend bidding hands, HardBot leads the first trick.

### Step 4. Turn the results into three numbers
**Q: How does HardBot summarize 60 pretend hands?**
With \`Making\`, \`Worth\` and \`AllSix\` (see section 1), for each suit and each bid.

**Example — one strong suit, tricks your team won in 60 pretend hands:**

| Tricks won | 0 | 1 | 2 | 3 | 4 | 5 | 6 |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Pretend hands | 1 | 3 | 6 | 10 | 18 | 14 | 8 |

| Bid | \`Making\` | \`Worth\` |
| --- | --- | --- |
| 3 | 50/60 = 83% | +3.17 |
| 4 | 40/60 = 67% | +1.83 |
| 5 | 22/60 = 37% | −1.20 |
| 6 | 8/60 = 13% | −4.40 |

Lone sweeps: 28/60 → \`AllSix\` = 47% → Hoss average points = 12 × (2 × 0.47 − 1) = **−0.8**. (Hoss pays +12 for a sweep and −12 otherwise.)

### Step 5. Pick the bid
HardBot checks these rules **in order** and stops at the first one that applies:

| Order | Question | Answer |
| --- | --- | --- |
| 1 | Is **Double Hoss** legal (you're the dealer and the other team bid Hoss)? | \`AllSix\` ≥ 50% → **Double Hoss**; otherwise take the first legal choice (Pass). |
| 2 | Is **Hoss** legal, and do its average points beat **both** the best 1–6 bid's \`Worth\` **and +2**? | Yes → **Hoss**. |
| 3 | Are you the dealer stuck with the bid (everyone else passed)? | Bid the **lowest legal bid**. |
| 4 | Does your **partner** hold the high bid, or are no 1–6 bids left? | **Pass**. |
| 5 | Is even the **lowest legal bid**'s \`Worth\` below **0**? | **Pass**. |
| 6 | Are you the **dealer**? | Bid the **lowest legal bid** (it wins the auction anyway). |
| 7 | Otherwise | Bid the **highest** bid with \`Making\` ≥ **75%**; if none reach 75%, bid the lowest legal bid. |

**Worked examples:**
- **Solid hand above.** Legal: Pass, 3–6, Hoss. Not dealer. Hoss −0.8 doesn't beat +2. Partner doesn't hold the bid. Lowest bid (3) is worth +3.17 ≥ 0. \`Making\` ≥ 75%: only 3 (83%). → **Bid 3.**
- **Lone-friendly hand.** Tricks won in 60: 2, 6, 12, 16, 14, 7, 3 (for 0–6 tricks). Best 1–6 \`Worth\` among legal bids 3–6 is +1.62 (bid 3). \`AllSix\` = 36/60 = 60% → Hoss average = 12 × (1.2 − 1) = **+2.4**, which beats both +1.62 and +2. → **Bid Hoss.**
- **Weak hand.** Tricks won in 60: 44, 10, 4, 2, 0, 0, 0. Lowest legal bid 1 is made only 16/60 = 26.7% of the time, \`Worth\` = **−0.33** < 0. → **Pass.**
- **Stuck dealer.** Everyone passed; you must bid. → **Bid 1.**

### Step 6. Name trump if you win
**Q: How does HardBot choose trump?**
It reruns steps 1–4 with the bids as they now stand. For a **1–6** bid it picks the suit with the highest \`Worth\` for that bid. For **Hoss / Double Hoss** it picks the suit with the highest \`AllSix\`.

**Example:** You won a bid of 3. \`Worth\` of 3: ♠ 3.17, ♥ 2.40, ♦ 1.90, ♣ 2.10 → **♠**. If you had won a Hoss: \`AllSix\` ♠ 47%, ♥ 55%, ♦ 40%, ♣ 48% → **♥**.

**Outputs:** one legal bid (\`Pass\`, \`1\`–\`6\`, \`Hoss\`, or \`Double Hoss\`), and, if it won the auction, the trump suit.

---

## 4. Phase 2 — The Hoss swap (only when going alone)

**Inputs:** HardBot's 6 cards and the chosen trump suit.

### Step 1. List the 31 choices
**Q: What can the lone player do?**
Skip the swap, or ask partner for one card and discard one of its own. There are 5 kinds of ask: **best trump**, **best card overall**, and **best of each of the 3 side suits**. Each ask can be paired with any of the 6 cards to discard.
**Example:** 1 skip + 5 asks × 6 discards = **31 choices**.

### Step 2. Deal 40 random hidden hands
**Q: Are these deals fitted to the bids?**
No. The swap uses 40 plain random deals of the 18 hidden cards.

### Step 3. Test every choice on every deal
**Q: What happens in each pretend hand?**
HardBot assumes partner hands over their **strongest card of the requested suit** (or their strongest card overall if they have none of it), partner sits out, HardBot leads, and all 6 tricks are played with MediumBot's rules.
**Example:** 31 choices × 40 deals = **1,240 pretend hands**. Suppose partner is asked for best hearts and holds ♥9, ♥J, ♥A → partner gives **♥A**.

### Step 4. Count the sweeps and pick
**Q: Which choice wins?**
The one that swept all 6 tricks in the most of the 40 deals. Ties go to the earlier choice in this order: **Skip**, then **best trump**, **best card**, then the side suits.

| Choice | Sweeps out of 40 |
| --- | --- |
| Skip | 18 |
| Ask best trump, discard cheapest card | **26** |
| Ask best card, discard cheapest card | 22 |
| Ask best of a side suit (best) | 15 |

→ **Ask for best trump and discard the cheapest card** (26/40 = 65%). If Skip and best trump had both swept 24, HardBot would **Skip**.

### Step 5. When HardBot is the partner giving a card
**Q: Does it simulate then?**
No. It uses MediumBot's rule: give the **strongest card of the requested suit**, or the strongest card overall if it has none. That's exactly what the lone player's pretend hands assume.

**Outputs:** \`Skip\`, or a partner card request plus one card to discard.

---

## 5. Phase 3 — Card play (every trick)

**Inputs:** HardBot's remaining cards, trump suit, the winning bid, tricks won so far, cards already played, suits each player has shown they're out of (voids), and the legal cards this turn.

### Step 1. Only one legal card?
**Q: Why think at all?**
If only one card is legal, HardBot plays it right away.
**Example:** Hearts are led and you hold only one heart → play it.

### Step 2. Deal 40 hidden hands
**Q: What must these deals respect?**
Each player's **remaining card count**, the **cards already played**, and **known voids**.
**Example:** West didn't follow hearts earlier, so none of the 40 deals gives West a heart.

### Step 3. Try each legal card
**Q: How does it compare cards?**
For each deal, it plays each legal card (up to 6) next, then finishes the hand with MediumBot's rules for every player. With 3 legal cards: 40 × 3 = **120 pretend hands**.

### Step 4. Score in net team points
**Q: What is "net team points"?**
Your team's points minus the other team's for that hand. Only the bidding team scores, so:
- Your team bid 3 and took 4 tricks → **+4**. Your team bid 3 and took 2 → **−3**.
- Opponents bid 3 and took 4 → **−4** for you. Opponents bid 3 and got set → **+3** for you.

Sum each card's points over the 40 deals.
**Example:** 9♣ → +48, K♣ → +36, A♠ → **+52**.

### Step 5. Play the best card
**Q: Which card?**
The highest total. Ties go to the **cheapest** card.
**Example:** A♠ has +52 → **play A♠**. If 9♣ and K♣ both totaled +40, HardBot would play the cheaper **9♣**.

**Outputs:** one legal card to play.

---

## 6. Judgment calls — choices a designer made, not laws of math

| Judgment call | What it is | Why it's set this way | What could be different |
| --- | --- | --- | --- |
| **+2 Hoss threshold** | Hoss must average more than +2 points, which means sweeping more than about **58.3%** of the time. | A 52% Hoss breaks even on average, but people who watch the bot lose Hoss hands again and again feel it plays badly. | A bolder bot could go Hoss more often and might be more fun. |
| **75% \`Making\` bar and 0-point \`Worth\` floor** | Bid higher only when at least 75% sure to make it; pass when even the lowest bid averages below 0. | Keeps HardBot from getting set too often. The earlier, bolder settings (60% and −0.5) won slightly more games against MediumBot but got set on about 25% of its bids instead of about 17%. | Lower bars bid more boldly; higher bars play safer. |
| **Sample counts 60 / 40 / 40 and 40 fit tries** | 60 deals for bidding, 40 for the swap, 40 for card play; up to 40 reshuffles to fit the bids. | Balances accuracy against speed so the bot stays fast on a small server. | More samples: steadier choices, slower play. |
| **Assuming partner honors the swap request** | Pretend hands assume partner gives their best matching card. | That's what the bots do, and it keeps the test simple. | Under the rules a human partner may give any card, so a real swap can turn out worse. |
| **Ignoring bid history in the swap and card play** | Only bidding fits deals to the bids; swap and play deals only respect card counts and voids. | Keeps sampling simple and fast. | Using the bid clues could narrow the hidden deals further. |
