using Hoss.Domain;

namespace Hoss.Ui.Text;

/// <summary>
/// The table and play (phase 2 of the Spanish version): the status line and its second line, the bids, naming trump,
/// the Hoss swap, the tricks, the score, the side panel and the info sheet, the hand summary, SEE THE HANDS, the game-won
/// screen, the seats and the cards as a screen reader names them. <see cref="Table.TableView"/> and the pure classes
/// built on it (<see cref="Table.HandSummary"/>, <see cref="Table.HistoryTable"/>, <see cref="Table.DealReview"/>) take
/// them as a value; components take the cascaded <see cref="Words"/>.
/// A template that may speak of the viewer takes a <c>you</c> flag next to the name, so each language conjugates for
/// itself ("You won with A♣" / "Ganaste con A♣"); the name is then the viewer's own word for "you" and may be ignored.
/// </summary>
public sealed record TableWords
{
  /// <summary>The viewer as a name in the table's lines and lists: "You".</summary>
  public required string You { get; init; }

  /// <summary>The bottom seat on its winning-bid tag, before the tag: "YOU" (then "bid 4").</summary>
  public required string YouOnBidTag { get; init; }

  /// <summary>A seat nobody sits in yet: "Seat 2".</summary>
  public required Func<int, string> Seat { get; init; }

  /// <summary>Between the two names of a team: " &amp; ".</summary>
  public required string And { get; init; }

  public required Func<Suit, string> SuitName { get; init; }

  /// <summary>A bid in a sentence or a list: "pass", "3", "Hoss", "Double Hoss".</summary>
  public required Func<Bid, string> Bid { get; init; }

  /// <summary>A bid as its card on the felt reads: "PASS", "3", "HOSS", "DOUBLE HOSS".</summary>
  public required Func<Bid, string> BidCard { get; init; }

  // The status line: on your move what to do, otherwise whom the table waits for.

  public required string WaitingForPlayers { get; init; }
  public required string WeWonTheGame { get; init; }
  public required string TheyWonTheGame { get; init; }

  /// <summary>The viewer left and a bot plays their seat: "YOU LEFT · ADA PLAYS YOUR SEAT" (the bot's name in capitals).</summary>
  public required Func<string, string> YouLeftBotPlays { get; init; }

  public required string YouLeft { get; init; }

  /// <summary>"DEE LEFT · WAITING FOR A BOT" (the name in capitals).</summary>
  public required Func<string, string> SeatLeft { get; init; }

  public required string YourBid { get; init; }

  /// <summary>The viewer's own dashed spot on the felt while they bid (a narrow card: two short lines at most).</summary>
  public required string YourBidSpot { get; init; }

  /// <summary>Our team where room is short: the trick line ("TRICKS ◆ US 0 · ● THEM 1") and the hand-by-hand table's column.</summary>
  public required string UsShort { get; init; }

  /// <summary>Their team where room is short.</summary>
  public required string ThemShort { get; init; }
  public required string NameTrump { get; init; }
  public required string PickToGiveUp { get; init; }

  /// <summary>"GIVE A CARD TO ANA" (the name in capitals).</summary>
  public required Func<string, string> GiveACardTo { get; init; }

  public required string PickToPlay { get; init; }

  /// <summary>The dealer's banner before the first hand.</summary>
  public required string Deal { get; init; }

  /// <summary>The dealer's banner after a scored hand, and the hand summary's button.</summary>
  public required string NextHand { get; init; }

  public required string YouSitOut { get; init; }

  /// <summary>"Waiting for Dee to bid": the seat the table waits on, for the stage at hand.</summary>
  public required Func<string, GameStage, string> WaitingFor { get; init; }

  /// <summary>"Waiting for Dee and Ben to bid": the two still to answer a Hoss.</summary>
  public required Func<string, string, string> WaitingForBoth { get; init; }

  /// <summary>The Hoss caller waits for the other three to answer it.</summary>
  public required string WaitingForEveryone { get; init; }

  /// <summary>The other team's Hoss or Double Hoss stands so far.</summary>
  public required string OvercallOrPass { get; init; }

  /// <summary>Your partner's Hoss or Double Hoss stands so far: a Double Hoss takes it over from them.</summary>
  public required string TakeOverOrPass { get; init; }

  /// <summary>"3 seconds to answer": the bar that runs out while a Hoss is answered, read aloud.</summary>
  public required Func<int, string> TimeToAnswer { get; init; }

  /// <summary>"Beat 3".</summary>
  public required Func<int, string> Beat { get; init; }

  public required string EveryonePassed { get; init; }
  public required string TeamWinning { get; init; }

  /// <summary>"Dee is winning with A♠" (name, card).</summary>
  public required Func<string, string, string> Winning { get; init; }

  /// <summary>"Follow ♠" (the suit's symbol).</summary>
  public required Func<string, string> Follow { get; init; }

  /// <summary>What the bidders need: (our team, tricks, all of them): "NEED 4", "THEY NEED 3", "NEED ALL 6".</summary>
  public required Func<bool, int, bool, string> Need { get; init; }

  /// <summary>
  /// What the bidders still need, under the trick race (our team, tricks still to take, tricks still to be played):
  /// "WE NEED 2 MORE", "THEY NEED THE LAST 2", "WE NEED ALL 6".
  /// </summary>
  public required Func<bool, int, int, string> StillNeed { get; init; }

  /// <summary>A lone player's target (name, you): "You play alone and need all 6." / "Ana plays alone and needs all 6."</summary>
  public required Func<string, bool, string> AloneNeeds { get; init; }

  /// <summary>A team's target (first name, second name, tricks): "You and Cy need 4 tricks."</summary>
  public required Func<string, string, int, string> PairNeeds { get; init; }

  // The bids on the felt.

  /// <summary>After the next bidder's name on their empty spot: " BIDS NEXT".</summary>
  public required string BidsNext { get; init; }

  public required string HighBid { get; init; }

  /// <summary>The small caption under a bid card's number.</summary>
  public required string BidCaption { get; init; }

  /// <summary>A bid card read out (name, bid, the high one): "Ben bid 3, the high bid".</summary>
  public required Func<string, string, bool, string> BidCardLabel { get; init; }

  /// <summary>A pass read out: "Cy passed".</summary>
  public required Func<string, string> PassedLabel { get; init; }

  /// <summary>The bid winner's small tag on their badge: "bid 4", "bid Hoss".</summary>
  public required Func<string, string> BidTag { get; init; }

  /// <summary>The trump beside the winning bid's tag, read out: "Spades trump".</summary>
  public required Func<Suit, string> TrumpOf { get; init; }

  // The bid pad.

  public required string BidPadLabel { get; init; }
  public required string Pass { get; init; }
  public required string DoubleHossButton { get; init; }

  /// <summary>A bid button read out: "Pass", "Bid 3", "Hoss: play alone, 12".</summary>
  public required Func<Bid, string> BidButtonLabel { get; init; }

  // Naming trump.

  /// <summary>The bid winner's line while naming trump: "YOU WON THE BID AT 4" (the bid in capitals).</summary>
  public required Func<string, string> YouWonTheBid { get; init; }

  /// <summary>Everyone else's line: "BEN · BID 2", "CY · HOSS" (name and bid in capitals; Hoss bids stand alone).</summary>
  public required Func<string, string, bool, string> WonTheBid { get; init; }

  public required string TrumpSuitGroup { get; init; }

  /// <summary>A suit button read out (suit, pressed): "Trump spades, selected".</summary>
  public required Func<Suit, bool, string> TrumpSuitLabel { get; init; }

  public required string Confirm { get; init; }

  // The Hoss swap.

  /// <summary>The lone player's question: "SWAP WITH CY?" (the partner in capitals).</summary>
  public required Func<string, string> SwapWith { get; init; }

  public required string SwapGroup { get; init; }
  public required string AskBest { get; init; }

  /// <summary>One of the other asks read out: "Ask for best spades".</summary>
  public required Func<Suit, string> AskBestLabel { get; init; }

  /// <summary>"BEST CARD · CY CHOOSES" (the partner in capitals).</summary>
  public required Func<string, string> BestCardChooses { get; init; }

  /// <summary>The default ask, before the suit's chip: "ASK CY FOR THE BEST".</summary>
  public required Func<string, string> AskForTheBest { get; init; }

  /// <summary>"ASK CY FOR THE BEST CARD".</summary>
  public required Func<string, string> AskForTheBestCard { get; init; }

  public required string AskOther { get; init; }
  public required string NoThanks { get; init; }

  /// <summary>The partner's heading: "ANA ASKS FOR".</summary>
  public required Func<string, string> AsksFor { get; init; }

  public required string YourBest { get; init; }
  public required string YourBestCard { get; init; }

  /// <summary>The waiting heading (name in capitals, you, Double Hoss): "ANA PLAYS ALONE", "YOU PLAY DOUBLE HOSS".</summary>
  public required Func<string, bool, bool, string> PlaysAlone { get; init; }

  /// <summary>Where the swap stands (partner, you are the partner): "Deciding on a swap with Cy".</summary>
  public required Func<string, bool, string> SwapDeciding { get; init; }

  /// <summary>(partner, you are the partner, suit symbol): "Asked Cy for the best ♠".</summary>
  public required Func<string, bool, string, string> SwapAskedBest { get; init; }

  /// <summary>(partner, you are the partner): "Asked Cy for the best card".</summary>
  public required Func<string, bool, string> SwapAskedBestCard { get; init; }

  /// <summary>The tag on the partner's suggested card: "BEST ♠".</summary>
  public required Func<string, string> BestTag { get; init; }

  public required string BestCardTag { get; init; }

  /// <summary>The lone player's card from the partner: "FROM CY".</summary>
  public required Func<string, string> FromTag { get; init; }

  public required string GiveUpTag { get; init; }

  /// <summary>The banner once the lone player chose to skip the swap.</summary>
  public required string NoSwapStatus { get; init; }

  public required string NoSwapButton { get; init; }

  /// <summary>The swap's button (what is asked, the card given up): "ASK FOR BEST ♠ &amp; GIVE UP K♠".</summary>
  public required Func<string, string, string> AskAndGiveUp { get; init; }

  /// <summary>The card in the swap's button before one is picked: "A CARD".</summary>
  public required string ACard { get; init; }

  public required string Swap { get; init; }

  /// <summary>The partner's button (card, lone player in capitals): "GIVE K♠ TO ANA".</summary>
  public required Func<string, string, string> Give { get; init; }

  // The play.

  public required string Won { get; init; }
  public required string WinningTag { get; init; }

  /// <summary>The empty spot for your card in the trick, read out.</summary>
  public required string YourSpot { get; init; }

  /// <summary>The empty spot's two lines: "YOUR" / "CARD".</summary>
  public required string YourCardTop { get; init; }

  public required string YourCardBottom { get; init; }

  /// <summary>After the name of the player who led the trick: " · LED".</summary>
  public required string Led { get; init; }

  public required string LastTrick { get; init; }

  /// <summary>Who took the last trick (name, you, card): "Ben won with A♣".</summary>
  public required Func<string, bool, string, string> TookWith { get; init; }

  // Why a card won its trick (Table/WhyItWon): (the card, the suit or the other card), "9♥", "♠".
  public required Func<string, string, string> WonAsHighest { get; init; }
  public required Func<string, string, string> WonAlone { get; init; }
  public required Func<string, string, string> WonAsTrump { get; init; }
  public required Func<string, string> WonAsHighestTrump { get; init; }
  public required Func<string, string> WonAsRightBar { get; init; }
  public required Func<string, string, string> WonAsLeftBar { get; init; }

  public required string NoneYet { get; init; }

  /// <summary>The PLAY button, with the selected card after it when there is one: "PLAY K♠".</summary>
  public required string Play { get; init; }

  public required string Last { get; init; }
  public required string ReviewLastTrick { get; init; }
  public required string ComeBack { get; init; }

  /// <summary>The dealer's button.</summary>
  public required string DealButton { get; init; }

  public required string YourDeal { get; init; }
  public required string ReadyToDeal { get; init; }
  public required string ComesNext { get; init; }

  /// <summary>Guided mode's note on a card that would take the trick from your partner (the first word on its own line).</summary>
  public required string PartnerHasIt { get; init; }

  /// <summary>Guided mode's bid hint (tricks, suit symbol): "≈ 3 tricks if ♠ is trump".</summary>
  public required Func<int, string, string> BidHint { get; init; }

  /// <summary>Why PASS is lit (the partner's name): "Ada has the bid, so pass".</summary>
  public required Func<string, string> PartnerHasTheBid { get; init; }

  /// <summary>Why PASS is lit (who went Hoss): "Cleo went Hoss, so pass".</summary>
  public required Func<string, string> TheyWentHoss { get; init; }

  /// <summary>Why a low bid is lit (the bid): "3 is enough to win the bid".</summary>
  public required Func<string, string> EnoughToWinTheBid { get; init; }

  // The score, the side panel and the info sheet.

  public required string Us { get; init; }
  public required string Them { get; init; }

  /// <summary>"GAME SCORE · FIRST TO 31".</summary>
  public required Func<int, string> ScoreCaption { get; init; }

  /// <summary>The side panel's heading and its smaller part: "GAME SCORE", "· FIRST TO 31".</summary>
  public required string GameScore { get; init; }

  public required Func<int, string> FirstTo { get; init; }

  /// <summary>The top bar's reminder of what wins the game, on a phone: "FIRST TO 31".</summary>
  public required Func<int, string> WinsAt { get; init; }

  /// <summary>The score read out (us, them, target).</summary>
  public required Func<int, int, int, string> ScoreLabel { get; init; }

  public required string LeaveGame { get; init; }
  public required string GameInfo { get; init; }
  public required string CloseGameInfo { get; init; }
  public required string GameInfoTitle { get; init; }
  public required string Hand { get; init; }
  public required string Dealer { get; init; }
  public required string Trump { get; init; }
  public required string Trick { get; init; }

  /// <summary>"3 of 6".</summary>
  public required Func<int, int, string> Of { get; init; }

  public required string ThisHand { get; init; }
  public required string Bids { get; init; }

  /// <summary>After the high bid in the sheet's list: " (high)".</summary>
  public required string High { get; init; }

  public required string Tricks { get; init; }

  /// <summary>What drops into the race for the bid when a trick is taken: "+1 TRICK".</summary>
  public required string PlusOneTrick { get; init; }

  /// <summary>The tricks line read out (us, them): "Tricks this hand: us 1, them 2".</summary>
  public required Func<int, int, string> TricksLabel { get; init; }

  public required string HowHossWorks { get; init; }

  // The seats.

  public required string LeftTag { get; init; }
  public required string OutTag { get; init; }
  public required string SitsOut { get; init; }

  /// <summary>A seat read out (name, our team, bot level or none, turn, out, left).</summary>
  public required Func<string, bool, string, bool, bool, bool, string> SeatLabel { get; init; }

  /// <summary>Your badge as the reactions' button, read out: "Ana: say something to the table".</summary>
  public required Func<string, string> SaySomething { get; init; }

  /// <summary>A seat's face-down cards read out (name, count): "Ben holds 5 cards".</summary>
  public required Func<string, int, string> Holds { get; init; }

  public required string YourPartner { get; init; }

  public required string ReplaceWithABot { get; init; }

  /// <summary>"Replace Dee with a bot".</summary>
  public required Func<string, string> ReplaceLabel { get; init; }

  /// <summary>The levels' group: "Bot for Dee's seat".</summary>
  public required Func<string, string> BotForSeat { get; init; }

  /// <summary>The trump mark read out: "Hearts is trump".</summary>
  public required Func<Suit, string> SuitIsTrump { get; init; }

  /// <summary>The viewer's hand read out.</summary>
  public required string YourHand { get; init; }

  /// <summary>The pill that puts an arranged hand back in the automatic order, and the same read out ("RESET").</summary>
  public required string ResetOrder { get; init; }

  public required string ResetOrderLabel { get; init; }

  /// <summary>Read out once the hand is back in the automatic order.</summary>
  public required string OrderIsReset { get; init; }

  /// <summary>Arranging the hand without dragging (keyboard, screen reader): the button that opens it.</summary>
  public required string ArrangeCards { get; init; }

  /// <summary>(place, count): a card's place in the hand, read out as it moves: "place 2 of 6".</summary>
  public required Func<int, int, string> PlaceInHand { get; init; }

  /// <summary>The quick-reaction fan read out.</summary>
  public required string SayToTable { get; init; }

  /// <summary>One level's button read out (the bot, as Bots.Bot words it; the name): "Easy bot for Ana's seat".</summary>
  public required Func<string, string, string> LevelForSeat { get; init; }

  // The cards, as a screen reader names them.

  public required Func<Rank, string> Rank { get; init; }

  /// <summary>"King of spades" (the rank's name, the suit).</summary>
  public required Func<string, Suit, string> CardName { get; init; }

  /// <summary>"King of ♠" (the rank's name, the suit's sign): a card in the first game's words.</summary>
  public required Func<string, string, string> CardNameWithSign { get; init; }

  public required string RightBar { get; init; }
  public required string LeftBar { get; init; }

  /// <summary>The bar badges on a card: "R", "L".</summary>
  public required string RightBarMark { get; init; }

  public required string LeftBarMark { get; init; }

  /// <summary>A card's state read out after its name: ", trump", ", selected", …</summary>
  public required string IsTrump { get; init; }

  public required string Selected { get; init; }
  public required string ToGiveUp { get; init; }
  public required string NotPlayableNow { get; init; }
  public required string NotPlayable { get; init; }
  public required string Playable { get; init; }

  /// <summary>Before your turn: a card you may choose for it, and the one you chose (never "playable": it isn't your turn).</summary>
  public required string Choosable { get; init; }
  public required string ChosenEarly { get; init; }

  /// <summary>Over the card chosen early when it is tapped as your turn starts: that tap wasn't taken, the next one plays it.</summary>
  public required string TapAgain { get; init; }

  /// <summary>(card, "Follow ♠"): read out in Guided mode when the suit led puts the card you chose early back.</summary>
  public required Func<string, string, string> ChoicePutBack { get; init; }

  // The hand summary.

  /// <summary>(ours, made): "WE MADE IT!", "SET!", "THEY MADE IT", "THEY'RE SET!".</summary>
  public required Func<bool, bool, string> Headline { get; init; }

  /// <summary>"HAND 3".</summary>
  public required Func<int, string> HandNumber { get; init; }

  /// <summary>
  /// The hand's line (bidder, you, bid, a Hoss, trump symbol or "", tricks taken, tricks played): "You bid 4 ♦ · took 5",
  /// "Cy bid 3 · took 1 of 4", "Your Hoss ♠ · took all 6", "Ben's Hoss · took 1 of 2".
  /// </summary>
  public required Func<string, bool, string, bool, string, int, int, string> HandLine { get; init; }

  public required string Continue { get; init; }

  /// <summary>During the cool-down, for those who wait: "Ana can deal in a moment".</summary>
  public required Func<string, string> CanDealSoon { get; init; }

  public required string ReadIt { get; init; }
  public required string SeeTheHands { get; init; }

  /// <summary>The summary read out (headline, points): "Hand result: WE MADE IT! +5".</summary>
  public required Func<string, string, string> HandResult { get; init; }

  // SEE THE HANDS.

  /// <summary>"HAND 3 AS DEALT".</summary>
  public required Func<int, string> AsDealt { get; init; }

  public required string DealerTag { get; init; }

  /// <summary>The winning bid's tag (the bid, a Hoss): "BID 4", "HOSS".</summary>
  public required Func<string, bool, string> BidRowTag { get; init; }

  public required string SatOut { get; init; }

  /// <summary>(lone player, you): "Ana played alone, no swap".</summary>
  public required Func<string, bool, string> NoSwapPlayed { get; init; }

  /// <summary>
  /// The swap as it went (lone player, you are them, partner, you are the partner, what was asked, the card given or ""):
  /// "Ana asked Cy for the best ♦ · got K♦".
  /// </summary>
  public required Func<string, bool, string, bool, string, string, string> SwapReview { get; init; }

  /// <summary>What was asked: "the best ♦" (the symbol).</summary>
  public required Func<string, string> TheBest { get; init; }

  public required string TheBestCard { get; init; }
  public required string Back { get; init; }

  // The game-won screen and the hand-by-hand table.

  /// <summary>"GAME OVER · HAND 7".</summary>
  public required Func<int, string> GameOver { get; init; }

  public required string WeWin { get; init; }
  public required string TheyWin { get; init; }
  public required string To { get; init; }

  /// <summary>The final score read out (us, them).</summary>
  public required Func<int, int, string> FinalScore { get; init; }

  public required string NewBest { get; init; }
  public required string NewFeat { get; init; }
  public required string JoinRematch { get; init; }
  public required string PlayAgain { get; init; }

  /// <summary>PLAY AGAIN in a series: "PLAY GAME 4".</summary>
  public required Func<int, string> PlayGame { get; init; }

  public required string Home { get; init; }

  /// <summary>The game-won screen's quiet line after a game with bots (issue 304): a new friends table and its invite.</summary>
  public required string PlayWithFamily { get; init; }

  /// <summary>Tonight's series (game, our wins, theirs): "GAME 3 · US 2 – THEM 0".</summary>
  public required Func<int, int, int, string> Series { get; init; }

  public required string HandByHand { get; init; }
  public required string Contract { get; init; }

  /// <summary>The hands left out before the recent ones: "1 earlier hand", "4 earlier hands".</summary>
  public required Func<int, string> EarlierHands { get; init; }

  /// <summary>A hand's contract (ours, bid, a Hoss, tricks taken): "We bid 4, took 5", "Their Hoss, 6 of 6".</summary>
  public required Func<bool, string, bool, int, string> ContractLine { get; init; }

  /// <summary>The phone held sideways.</summary>
  public required string TurnUpright { get; init; }

  public required string KeepsGoing { get; init; }

  /// <summary>The status line while a new hand's cards are still landing, before the bidding opens ("Dealing the cards…").</summary>
  public required string DealingCards { get; init; }

  /// <summary>Pairing reveal heading ("Teams").</summary>
  public required string PairingTitle { get; init; }

  /// <summary>Between the two teams in the pairing reveal ("vs.").</summary>
  public required string PairingVs { get; init; }

  /// <summary>Screen-reader announcement for the pairing reveal ("Teams: Ana &amp; Cy vs. Ben &amp; Dee").</summary>
  public required Func<string, string, string, string, string> PairingAnnouncement { get; init; }
}
