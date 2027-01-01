# How Would You Build HardBot? — A Plain-English Guide

HardBot is the strongest computer player in Hoss. This guide builds it up from scratch, one question at a time. Each section asks **"How would you build a hard bot?"**, starts with the simplest idea, shows where that idea falls short, and adds the next piece until the phase is complete. Then it recaps and moves on.

New to the game? Read the [Hoss rules](rules.md) first. For the short-video version of this guide, see the [video storyboard](hardbot-video-storyboard.md).

*The worked examples use made-up but realistic tallies so the arithmetic is easy to follow. Every rule and number comes from the code (`HardBot.cs`, `Auction.cs`, `Playout.cs`, `Guess.cs`).*

A few basics used throughout:
- **Trick:** one round of cards, one from each player still in the hand. The best card wins it. A hand has 6 tricks.
- **Trump:** the suit the bid winner names. Trump cards beat other suits.
- **Side suits:** the three suits that are not trump.
- **Hoss / Double Hoss:** bids where you play alone (your partner sits out) and must win **all 6** tricks. Hoss is worth ±12 points, Double Hoss ±24.
- **MediumBot:** the middle-strength computer player. It plays by simple rules of thumb, and HardBot borrows those rules when it plays hands out in its head.

---

## The big picture: three phases

| Phase | When | Inputs | Output |
| --- | --- | --- | --- |
| **1. Bidding & naming trump** | Your turn to bid; after winning the bid | Your 6 cards, who is dealer, earlier bids and passes, legal bids | One legal bid (`Pass`, `1`–`6`, `Hoss`, `Double Hoss`); later, the trump suit |
| **2. Hoss swap** | Only after winning a Hoss / Double Hoss | Your 6 cards, the trump suit | `Skip`, or a request to partner plus one card to discard |
| **3. Card play** | Every time it's your turn to play a card | Your remaining cards, trump, winning bid, tricks won, cards played, suits players have shown they're out of, legal cards | One legal card |

---

## Phase 1 — How would you build a hard bot that bids?

**Inputs:** HardBot's 6 cards, who is dealer, the earlier bids and passes, and the legal bids.

### Build step 1. Start simple: judge your own cards
**Simplest idea:** look at your 6 cards, estimate how many tricks they should win, and bid that. This is roughly what MediumBot does.

**What's the problem?** Your cards are only 6 of the 24. The other 18 are hidden in three hands, and they decide a lot. A hand that looks strong can lose if the hidden cards sit badly.

**How could we take the hidden cards into account without seeing them?**

### Build step 2. Play pretend hands
**Idea:** imagine one possible way the 18 hidden cards could be dealt, then **play the rest of the hand out to the end in your head**. Call this a **pretend hand** (the code calls it a playout). In pretend hands, every player follows MediumBot's simple rules of thumb: draw trumps when your side has the bid, play a card nobody can beat, don't beat your partner's winning card, win as cheaply as you can, otherwise throw your cheapest card.

**What's the problem?** One imagined deal could be lucky or unlucky. And the number of possible deals is huge:

| Hidden cards | Split into | Possible deals |
| --- | --- | --- |
| 18 | 3 hands of 6 | **17,153,136** |

Trying them all is far too slow.

**How many pretend deals are enough?**

### Build step 3. Use a sample
**Idea:** try a random **sample** of deals, like a poll that asks 60 random people instead of the whole country. HardBot uses **60 deals** for bidding. A sample gives a good rough answer and keeps the game quick. More deals would be a little more accurate but slower.

**What's the problem?** A purely random deal can give a player who bid 5 a very weak hand, or give a player who passed a very strong one. Those deals don't match what the table has told us.

**How can the sample respect what players said when they bid?**

### Build step 4. Read the bids as clues
**Fix:** bids hint at **hand strength**, meaning about how many tricks a hand should win. HardBot measures this with the same estimate MediumBot uses.
- A number bid means "I think my side can take about this many tricks."
- A pass means "I don't think I can beat the current bid."
- A Hoss means "my hand can hardly lose a trick."

A number bid is about the whole team, so HardBot subtracts a **partner share**: the tricks the bidder expects from their partner. 

| The bidder's partner… | Partner share subtracted |
| --- | --- |
| hasn't spoken yet | 0.8 |
| passed | 0.5 |
| bid | 1.0 |

Some bids say nothing, so HardBot ignores them:
- a bid by a dealer who was forced to bid (everyone else passed),
- a pass made after **that passing player's own partner** already holds the high bid (nobody outbids their partner, so the pass says nothing),
- a pass made when no number bid is left (the high bid is already 6 or more),
- HardBot's own bids.

**Example:** You bid second. The player before you bid **4**, and their partner hasn't spoken yet.

| Their bid (about the team) | − Partner share | = Their own hand, about |
| --- | --- | --- |
| 4 | 0.8 | **3.2 tricks** |

**What's the problem?** Clues on their own don't change anything. The 60 sampled deals are still random.

**How do we make the sampled deals respect these clues?**

### Build step 5. Fit the deals to the clues
**Fix:** for each of the 60 deals, deal the hidden cards at random and check whether each hand roughly matches what that player claimed.

```mermaid
flowchart TD
  A["Deal the hidden cards at random"] --> B{"Does every hand match<br/>its bid clue, within<br/>a quarter of a trick (0.25)?"}
  B -- "Yes" --> K["Keep this deal"]
  B -- "No, and fewer than 40 tries" --> A
  B -- "No, and 40 tries used" --> C["Keep the closest fit"]
```

"Roughly" allows a quarter of a trick because people bid by feel. If no earlier bid says anything (for example, you're first to bid), every deal fits and no reshuffling is needed.

**Example:**

| Try | Guessed strength of the player who bid 4 | Fits? (needs ≥ about 2.95, which is 3.2 − 0.25) |
| --- | --- | --- |
| 1 | 2.1 tricks | No — reshuffle |
| 2 | 2.6 tricks | No — reshuffle |
| 3 | 3.4 tricks | Yes — keep this deal |

**What's the problem?** We now have 60 believable deals, but we still don't know which suit should be trump, or whether going alone would pay better than a normal bid.

**How can one set of deals answer all of those questions?**

### Build step 6. Try every suit as trump, including going alone
**Fix:** you don't know yet which suit will be trump, so test all 4. For **each suit as trump**, play **3 pretend hands** per deal:
1. Normal team play with your partner (count your team's tricks).
2. Going alone, no swap (did you win all 6?).
3. Going alone, asking partner for their best trump and discarding your cheapest card (did you win all 6?).

**Example:** count the pretend hands.

```mermaid
flowchart LR
  A["60 fitted deals"] --> B["× 4 suits as trump"]
  B --> C["× 3 pretend hands per deal:<br/>team play, alone no swap,<br/>alone asking best trump"]
  C --> D["= 720 pretend hands"]
```

In the pretend bidding hands, HardBot leads the first trick.

**What's the problem?** 720 pretend hands is a pile of results. Nobody can pick a bid by reading them one by one.

**How can we boil them down into a few numbers that compare bids?**

### Build step 7. Turn the results into three numbers
**Fix:** summarize each suit's results with three numbers.

**Chance of making it (`Making`):** out of 60 pretend hands, the share where your team won at least as many tricks as it bid.

**Average points (`Worth`):** score each pretend hand as the game does, then average. This kind of average over possible outcomes is sometimes called *expected value*. A made bid scores the **tricks taken** (extra tricks count). A set bid scores **minus the bid**.

**Sweep odds (`AllSix`):** the share of pretend hands where going alone wins all 6 tricks. HardBot keeps whichever of the two lone versions (no swap, or asking for best trump) sweeps more often.

**Worked example — one strong suit.**

**Imagine that...** HardBot has played out its 60 fitted deals with this suit as trump. Here is what happened, in both kinds of pretend hand.

*Team play (you and your partner together), tricks your team won:*

| Tricks won | Pretend hands | |
| --- | --- | --- |
| 0 | 1 | █ |
| 1 | 3 | ███ |
| 2 | 6 | ██████ |
| 3 | 10 | ██████████ |
| 4 | 18 | ██████████████████ |
| 5 | 14 | ██████████████ |
| 6 | 8 | ████████ |

*Going alone, pretend hands that swept all 6 tricks:*

| Lone version | Sweeps out of 60 | |
| --- | --- | --- |
| No swap | 20 | ████████████████████ |
| Asking partner for best trump | **28** | ████████████████████████████ |

**From those results, you can calculate...** three summary numbers for each bid. These are calculated from the results above; they are not new simulation results.

*Chance of making it (`Making`) and average points (`Worth`):*

| Bid | Made it (won at least the bid) | `Making` | Points from made hands | Points from set hands | `Worth` (total ÷ 60) |
| --- | --- | --- | --- | --- | --- |
| 3 | 10 + 18 + 14 + 8 = 50 | 50/60 = **83%** | 3×10 + 4×18 + 5×14 + 6×8 = +220 | 10 × −3 = −30 | 190 ÷ 60 = **+3.17** |
| 4 | 18 + 14 + 8 = 40 | 40/60 = **67%** | 4×18 + 5×14 + 6×8 = +190 | 20 × −4 = −80 | 110 ÷ 60 = **+1.83** |
| 5 | 14 + 8 = 22 | 22/60 = **37%** | 5×14 + 6×8 = +118 | 38 × −5 = −190 | −72 ÷ 60 = **−1.20** |
| 6 | 8 | 8/60 = **13%** | 6×8 = +48 | 52 × −6 = −312 | −264 ÷ 60 = **−4.40** |

*Sweep odds (`AllSix`) and Hoss average points:*

| Calculation | Result |
| --- | --- |
| `AllSix` = best lone version ÷ 60 = 28/60 | **46.7%** |
| Hoss average = 12 × (2 × 28/60 − 1) | **−0.8** |

**As a result...** for this suit:

| Bid | What the numbers say |
| --- | --- |
| 3 | Solid: made 83% of the time, averages **+3.17** points |
| 4 | Made 67% of the time, averages +1.83 points |
| 5 or 6 | Lose points on average |
| Hoss | Going alone sweeps less than half the time, averages **−0.8** points |


**What's the problem?** We now know how each bid is likely to do, but not which bid to choose. The highest average isn't always the smartest choice.

**How should HardBot turn these numbers into one legal bid?**

### Build step 8. Pick the bid
**Simplest idea:** bid whatever has the highest `Worth`.

**What's the problem?** That can bid too boldly. A risky bid may win slightly more games but get set noticeably more often, and a bot that goes Hoss and loses again and again looks like it plays badly. So HardBot adds a few safety rules, checked **in order**, stopping at the first that applies:

| Order | Question | Answer |
| --- | --- | --- |
| 1 | Is **Double Hoss** legal (the other team bid Hoss)? | `AllSix` ≥ 50% → **Double Hoss**; otherwise Pass. At 50% a Double Hoss breaks even (+24 half the time, −24 half the time). |
| 2 | Is **Hoss** legal, and do its average points beat **both** the best 1–6 bid's `Worth` **and +2**? | Yes → **Hoss**. |
| 3 | Are you the dealer stuck with the bid (everyone else passed)? | Bid the **lowest legal bid**. |
| 4 | Does your **partner** hold the high bid, or are no 1–6 bids left? | **Pass**. |
| 5 | Is even the **lowest legal bid**'s `Worth` below **0**? | **Pass**. |
| 6 | Are you the **dealer**? | Bid the **lowest legal bid** (it wins the auction anyway). |
| 7 | Otherwise | Bid the **highest** bid with `Making` ≥ **75%**; if none reach 75%, bid the lowest legal bid. |

**Worked examples.** Each one walks through the rules in order.

**Solid hand** (the example from step 7). Not dealer. Legal bids: Pass, 3–6, Hoss.

| Check (in order) | Numbers | Result |
| --- | --- | --- |
| Hoss better than both the best number bid and +2? | Hoss −0.8 vs best +3.17 and +2 | No |
| Partner holds the high bid? | No | Continue |
| Lowest bid (3) worth at least 0? | +3.17 | Yes, keep going |
| Highest bid made at least 75% of the time? | Bid 3: 83% ✓ · Bid 4: 67% ✗ | **Bid 3** |

**Lone-friendly hand.** Legal bids: Pass, 3–6, Hoss.

*Imagine that...* the team-play results in 60 pretend hands were:

| Tricks won | 0 | 1 | 2 | 3 | 4 | 5 | 6 |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Pretend hands | 2 | 6 | 12 | 16 | 14 | 7 | 3 |

*...and going alone swept all 6 tricks in 36 of the 60 deals.*

*From those results, you can calculate...*

| Item | Calculation | Result |
| --- | --- | --- |
| Best number bid's `Worth` (bids 3–6) | bid 3 | **+1.62** |
| `AllSix` | 36/60 | **60%** |
| Hoss average points | 12 × (2 × 36/60 − 1) | **+2.4** |

*As a result...* +2.4 beats both +1.62 and +2, so HardBot bids **Hoss**.

**Weak hand.**

*Imagine that...* the team-play results in 60 pretend hands were:

| Tricks won | 0 | 1 | 2 | 3 | 4 | 5 | 6 |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Pretend hands | 44 | 10 | 4 | 2 | 0 | 0 | 0 |

*From those results, you can calculate...*

| Item | Calculation | Result |
| --- | --- | --- |
| `Making` for the lowest bid, 1 | 16/60 | 26.7% |
| `Worth` of the lowest bid, 1 | (24 − 44) ÷ 60 | **−0.33** |

*As a result...* even the lowest bid averages below 0, so HardBot **passes**.

**Stuck dealer.** Everyone else passed, so you must bid. → **Bid 1.**

### Build step 9. Name trump if you win
**What's the problem?** The bid is chosen, but if HardBot wins it, it must still name trump, and the other players may have bid since.

**Fix:** rerun the sampling and pretend hands with the bids as they now stand. For a **1–6** bid pick the suit with the highest `Worth` for that bid. For **Hoss / Double Hoss** pick the suit with the highest `AllSix`.

**Example:**

| Suit | `Worth` of 3 (if you won a bid of 3) | `AllSix` (if you won a Hoss) |
| --- | --- | --- |
| ♠ | **3.17** ✓ | 46.7% |
| ♥ | 2.40 | **55%** ✓ |
| ♦ | 1.90 | 40% |
| ♣ | 2.10 | 48% |

So a bid of 3 names **♠**, and a Hoss names **♥**.

**Outputs:** one legal bid (`Pass`, `1`–`6`, `Hoss`, or `Double Hoss`), and, if it won the auction, the trump suit.

**Recap — Phase 1:** Start by judging your own cards → the hidden cards matter → play pretend hands → one deal isn't enough, so sample 60 → random deals ignore the bids, so read the bids as clues and fit each deal to them (up to 40 reshuffles) → try all 4 suits and both lone options (720 pretend hands) → summarize with `Making`, `Worth`, `AllSix` → apply the bid rules → rerun to name trump.

---

## Phase 2 — How would you build a hard bot for the Hoss swap?

**Inputs:** HardBot's 6 cards and the chosen trump suit.

### Build step 1. Start simple: always ask for partner's best trump
**Simplest idea:** always ask partner for their best trump and throw away your weakest card.

**What's the problem?** Sometimes your hand is already strong enough, and a swap can hand you a card that doesn't help while costing you one that does. And sometimes another ask, or a different discard, works better.

**How can we compare all the choices fairly?**

### Build step 2. List every choice
**Fix:** compare every legal choice. The lone player can skip the swap, or ask for one card and discard one of its own. There are 5 kinds of ask: **best trump**, **best card overall**, and **best of each of the 3 side suits**. Each ask pairs with any of your 6 cards.
**Example:**

```mermaid
flowchart LR
  A["Skip<br/>1 choice"] --> C["31 choices"]
  B["5 asks × 6 discards<br/>= 30 choices"] --> C
```

**What's the problem?** A list alone doesn't say which choice is best, and the answer depends on cards HardBot can't see: partner's hand and the opponents' hands.

**How can we test each choice against the hidden cards?**

### Build step 3. Test every choice on the same deals
**Fix:** deal **40 random hidden hands**. They are not fitted to the bids; that keeps this step simple and fast. Then try all 31 choices on each deal. HardBot assumes partner hands over their **strongest card of the requested suit** (or strongest card overall if they have none of it). Partner then sits out, HardBot leads, and all 6 tricks play out with MediumBot's rules.
**Example:**

| Choices | Deals | Pretend hands |
| --- | --- | --- |
| 31 | × 40 | **1,240** |

If partner is asked for best hearts and holds ♥9, ♥J, ♥A, partner gives **♥A**.

**What's the problem?** Each pretend hand ends with a result, but we still need one measure to compare the 31 choices.

**What should count as success for a choice?**

### Build step 4. Count the sweeps and pick
**Fix:** a Hoss wins only by taking all 6, so count **sweeps**. Pick the choice that swept in the most of the 40 deals. Ties go to the earlier choice in this order: **Skip**, then **best trump**, **best card**, then the side suits.

| Choice | Sweeps out of 40 | |
| --- | --- | --- |
| Skip | 18 | ██████████████████ |
| Ask best trump, discard cheapest card | **26** ✓ | ██████████████████████████ |
| Ask best card, discard cheapest card | 22 | ██████████████████████ |
| Ask best of a side suit (best) | 15 | ███████████████ |

→ **Ask for best trump and discard the cheapest card**, which swept 26 of 40 (65%).

*Tie example:* if Skip and best trump had both swept 24, HardBot would **Skip**, because Skip comes first in the tie order.

**What's the problem?** So far HardBot is the lone player. Sometimes it is the partner who must give a card.

**Should it simulate then too?**

### Build step 5. When HardBot is the partner giving a card
**Fix:** no. It doesn't simulate. It uses MediumBot's rule: give the **strongest card of the requested suit**, or the strongest card overall if it has none. That's exactly what the lone player's pretend hands assume.

**Outputs:** `Skip`, or a partner card request plus one card to discard.

**Recap — Phase 2:** Always asking for best trump is too rigid → list all 31 choices → test each on the same 40 random deals, assuming partner gives their best match (1,240 pretend hands) → pick the most sweeps, with a fixed tie order → as the giver, hand over the strongest matching card.

---

## Phase 3 — How would you build a hard bot that plays cards?

**Inputs:** HardBot's remaining cards, trump suit, the winning bid, tricks won so far, cards already played, suits each player has shown they're out of (voids), and the legal cards this turn.

### Build step 1. Start simple: follow rules of thumb
**Simplest idea:** play like MediumBot: win cheaply, don't beat your partner, throw low.

**What's the problem?** MediumBot does notice some details: it leads trumps when its side has the bid, and it doesn't beat a partner who is winning the trick. But it picks its card from fixed rules and never compares the legal cards by playing each one out to see how the hand ends.

**How can we judge each possible card for this exact situation?**

### Build step 2. Skip the thinking when there's no choice
**Fix, part one:** if only one card is legal, play it at once. There is nothing to compare.
**Example:** Hearts are led and you hold only one heart → play it.

**What's the problem?** Usually several cards are legal, and which one is best depends on where the unseen cards are.

**How can we guess where the unseen cards are, using what play has shown?**

### Build step 3. Deal 180 hidden hands that match what's known
**Fix:** deal 180 hidden hands of the unseen cards that match each player's **remaining card count** and the **cards already played**. Also use **voids**: you must follow the suit led if you can, so a player who didn't follow it has none of it left. HardBot tries to keep that suit away from that player, retrying up to 19 times. If none of those tries works, the last try ignores voids.
**Example:** West didn't follow hearts earlier, so the deals try not to give West a heart.

**What's the problem?** Guessed deals alone don't tell us which card to play.

**How can we compare the legal cards on these deals?**

### Build step 4. Try each legal card
**Fix:** for each deal, play each legal card (up to 6) next, then finish the hand with MediumBot's rules for every player. 

| Deals | Legal cards | Pretend hands |
| --- | --- | --- |
| 180 | × 3 | **540** |

**What's the problem?** Each pretend hand ends with tricks won, but what matters is points, and points depend on who bid and whether the bid was made.

**How should a pretend hand be scored?**

### Build step 5. Score in net team points
**Fix:** use **net team points**. **Net team points** means your team's points from the hand minus the other team's. Only the bidding team scores, so the sign depends on whose bid it was:

| Winning bid | What happened | Points for the bidding team | Net points for your team if **you** bid | Net points for your team if **opponents** bid |
| --- | --- | --- | --- | --- |
| 3 | Made, took 4 tricks | +4 | **+4** | **−4** |
| 3 | Set, took 2 tricks | −3 | **−3** | **+3** |
| Hoss | Swept all 6 | +12 | **+12** | **−12** |
| Hoss | Lost a trick | −12 | **−12** | **+12** |
| Double Hoss | Swept / lost a trick | ±24 | **±24** | **∓24** |

Sum each card's points over the 180 deals.

**Example:**

| Legal card | Total net team points over 180 deals | |
| --- | --- | --- |
| 9♣ | +216 | ████████████████████████ |
| K♣ | +162 | ██████████████████ |
| A♠ | **+234** ✓ | ██████████████████████████ |

**What's the problem?** We have a total for each card, but two cards can tie.

**Which card should HardBot play?**

### Build step 6. Play the best card
**Fix:** play the highest total. Ties go to the **cheapest** card.
**Example:** A♠ has the highest total, +234 → **play A♠**.

*Tie example:* if 9♣ and K♣ both totaled +180, HardBot would play the cheaper **9♣**.

**Outputs:** one legal card to play.

**Recap — Phase 3:** Rules of thumb miss this hand's details → if only one card is legal, play it → otherwise deal 180 hidden hands that match card counts, played cards and voids → try each legal card and play the hand out → add up net team points → play the best total, cheapest on a tie.

---

## Judgment calls — choices a designer made, not laws of math

| Judgment call | What it is | Why it's set this way | What could be different |
| --- | --- | --- | --- |
| **+2 Hoss threshold** | Hoss must average more than +2 points, which means sweeping more than about **58.3%** of the time. | A Hoss breaks even at **50%**. The extra margin means fewer Hoss bids, so people watching see the bot lose Hoss hands less often and don't feel it plays badly. | A bolder bot could go Hoss more often and might be more fun. |
| **The 75% `Making` bar and 0-point `Worth` floor** | Bid higher only when at least 75% sure to make it; pass when even the lowest bid averages below 0. | Keeps HardBot from getting set too often. The earlier, bolder settings (60% and −0.5) won slightly more games against MediumBot but got set on about 25% of its bids instead of about 17%. | Lower bars bid more boldly; higher bars play safer. |
| **Sample counts 60 / 40 / 180 and 40 fit tries** | 60 deals for bidding, 40 for the swap, 180 for card play; up to 40 reshuffles to fit the bids. | Balances accuracy against speed so the bot stays fast on a small server. In tests, more deals won more games for card play only. | More samples: steadier choices, slower play. |
| **Assuming partner honors the swap request** | Pretend hands assume partner gives their best matching card. | That's what the bots do, and it keeps the test simple. | Under the rules a human partner may give any card, so a real swap can turn out worse. |
| **Ignoring bid history in the swap and card play** | Only bidding fits deals to the bids; swap and play deals only respect card counts and voids. | Keeps sampling simple and fast. | Using the bid clues could narrow the hidden deals further. |
