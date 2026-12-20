using Hoss.Domain;
using Hoss.Features.GetGame;
using Hoss.Ui.Text;
using Hoss.Ui.Theme;

namespace Hoss.Ui.Table;

/// <summary>
/// The table's reactions to what just happened, found by comparing the view before with the view after (no
/// server events). Words are chosen semi-randomly but deterministically per (game, hand, trick, seat, moment), so
/// tests can pin them and every viewer hears the same word from the same seat.
/// </summary>
public static class Reactions
{
  /// <summary>The key for the centre in <c>lastSaid</c>.</summary>
  public const int CentreKey = -1;

  /// <summary>
  /// What the table says about the change from <paramref name="before"/> to <paramref name="after"/>: at most one
  /// reaction per seat, and when there is a centre burst, only that. <paramref name="lastSaid"/> holds the last word
  /// each seat said (key <see cref="CentreKey"/> for the centre), so nobody says the same word twice in a row. In
  /// <paramref name="season"/> the moments' word lists carry the season's shouts too (<see cref="ChristmasWords"/>); the
  /// words are the <paramref name="language"/>'s own lists for the same moments (<see cref="SpanishShouts"/>).
  /// </summary>
  public static IReadOnlyList<Reaction> Detect(TableView? before, TableView after, IReadOnlyDictionary<int, string>? lastSaid = null,
    Season season = Season.None, Language language = Language.English)
  {
    if (before is null || ReferenceEquals(before.Game, after.Game) || before.Game.GameId != after.Game.GameId)
      return [];

    var said = new List<Reaction>();
    var say = (ReactionKind kind, int? seat, WordList words, int moment) =>
    {
      var seed = Seed(after.Game.GameId, after.Game.HandNumber, moment, seat ?? CentreKey, kind);
      var last = lastSaid is not null && lastSaid.TryGetValue(seat ?? CentreKey, out var word) ? word : null;
      var list = words.In(season, language);
      said.Add(new Reaction(kind, seat, list.Mood, Pick(list, seed, last)));
    };

    Bids(before.Game, after.Game, say);
    Hand(before, after, say);
    GameOver(before, after, say);
    if (said.Count == 0 || !Scored(before, after))
    {
      Trick(before.Game, after.Game, say);   // a scored hand outshouts its last trick
      Voids(before.Game, after.Game, say, language);
    }

    // A centre burst hushes the seats; otherwise each seat keeps its biggest moment.
    var centre = said.Where(r => r.Centre).MaxBy(r => r.Priority);
    return centre is not null
      ? [centre]
      : [.. said.GroupBy(r => r.Seat).Select(g => Loudest(g, after.Game))];
  }

  /// <summary>
  /// A seat's biggest moment. A trump with none of the suit led that also takes an ace or king says either (the owner):
  /// the trumped cheer or "I don't have a ♠!", about half and half, the same on every screen.
  /// </summary>
  private static Reaction Loudest(IEnumerable<Reaction> seat, GameResponse game)
  {
    var said = seat.ToList();
    if (said.FirstOrDefault(r => r.Kind == ReactionKind.Void) is { } none && said.FirstOrDefault(r => r.Kind == ReactionKind.Trumped) is { } trumped)
      return Seed(game.GameId, game.HandNumber, VoidMoment, none.Seat ?? CentreKey, ReactionKind.Void) % 2 == 0 ? none : trumped;

    return said.MaxBy(r => r.Priority)!;
  }

  /// <summary>A stable hash of the moment (FNV-1a): the same on every machine and every run.</summary>
  public static uint Seed(int game, int hand, int trick, int seat, ReactionKind kind)
  {
    var hash = 2166136261u;
    Span<byte> bytes = stackalloc byte[4];
    foreach (var value in (ReadOnlySpan<int>)[game, hand, trick, seat, (int)kind])
    {
      System.Buffers.Binary.BinaryPrimitives.WriteInt32LittleEndian(bytes, value);
      foreach (var b in bytes)
        hash = (hash ^ b) * 16777619u;
    }

    return hash;
  }

  /// <summary>The word for <paramref name="seed"/>, never <paramref name="last"/> when the list has another.</summary>
  public static Shout Pick(WordList list, uint seed, string? last = null)
  {
    var shouts = list.Shouts;
    var index = (int)(seed % (uint)shouts.Count);
    return shouts[index].Text == last && shouts.Count > 1 ? shouts[(index + 1) % shouts.Count] : shouts[index];
  }

  // Moments that aren't tricks get their own slot in the seed.
  private const int BidMoment = 100;
  private const int HandMoment = 200;
  private const int GameMoment = 300;
  private const int VoidMoment = 500;   // + the card (BotVoices takes 400)

  /// <summary>New bids: an opponent answers a Hoss, the table bursts at a Double Hoss, a stuck dealer grumbles.</summary>
  private static void Bids(GameResponse before, GameResponse after, Action<ReactionKind, int?, WordList, int> say)
  {
    var from = before.HandNumber == after.HandNumber ? before.Bids.Count : 0;
    for (var i = from; i < after.Bids.Count; i++)
    {
      var bid = after.Bids[i];
      if (bid.Bid == Bid.Hoss)
        say(ReactionKind.HossCalled, (bid.Seat + 1) % Seat.Count, HossWords.Opponent, BidMoment + i);   // seats alternate teams
      else if (bid.Bid == Bid.DoubleHoss)
        say(ReactionKind.DoubleHoss, null, DoubleHossWords.Table, BidMoment + i);

      if (bid.Seat == after.Dealer && bid.Bid != Bid.Pass && i == Seat.Count - 1 && after.Bids.Take(i).All(b => b.Bid == Bid.Pass))
        say(ReactionKind.StuckDealer, bid.Seat, StuckDealerWords.Dealer, BidMoment + i);
    }
  }

  /// <summary>
  /// A trick just taken. A trump (or bar) over an ace or king of the suit asked is always worth a word, from
  /// both sides; an ordinary trick gets one about every other time, from the winner or the opponent who came
  /// closest.
  /// </summary>
  private static void Trick(GameResponse before, GameResponse after, Action<ReactionKind, int?, WordList, int> say)
  {
    if (after.LastTrick is not { WonBy: { } winner, Plays.Count: > 0 } trick || SameTrick(before, after)
        || (after.Trump ?? after.LastHand?.Trump) is not { } trump)
      return;

    var number = after.Stage == GameStage.Playing ? after.TricksTaken.NorthSouth + after.TricksTaken.EastWest : TableView.TricksPerHand;
    var led = Trumps.EffectiveSuit(trick.Plays[0].Card, trump);
    var won = trick.Plays.First(p => p.Seat == winner).Card;
    var opponents = trick.Plays.Where(p => new Seat(p.Seat).Team != new Seat(winner).Team).ToList();

    var victim = Trumps.IsTrump(won, trump) && led != trump
      ? opponents.Where(p => Trumps.EffectiveSuit(p.Card, trump) == led && p.Card.Rank is Rank.Ace or Rank.King)
          .MaxBy(p => p.Card.Rank)
      : null;
    if (victim is not null)
    {
      say(ReactionKind.Trumped, winner, TrumpedWords.Winner, number);
      say(ReactionKind.TrumpedVictim, victim.Seat, TrumpedWords.Victim, number);
      return;
    }

    var coin = Seed(after.GameId, after.HandNumber, number, CentreKey, ReactionKind.TrickWon);
    if (coin % 2 != 0)
      return;

    var closest = opponents.MaxBy(p => Trumps.Strength(p.Card, trump, led));
    if ((coin >> 1) % 2 == 0 || closest is null)
      say(ReactionKind.TrickWon, winner, TrickWords.Winner, number);
    else
      say(ReactionKind.TrickLost, closest.Seat, TrickWords.Loser, number);
  }

  /// <summary>
  /// Each card new on the table since <paramref name="before"/> that is a trump on a suit led that isn't: its seat has
  /// none of that suit (rule: follow the led card's effective suit if you can), and says so. A card is played once a
  /// hand, so a play already on the table before (in the trick or the last one taken) is never said again.
  /// </summary>
  private static void Voids(GameResponse before, GameResponse after, Action<ReactionKind, int?, WordList, int> say, Language language)
  {
    if ((after.Trump ?? after.LastHand?.Trump) is not { } trump)
      return;

    var seen = before.HandNumber == after.HandNumber
      ? new HashSet<PlayView>([.. before.LastTrick?.Plays ?? [], .. before.CurrentTrick?.Plays ?? []])
      : [];
    var suitsLed = new[] { after.LastTrick, after.CurrentTrick }.OfType<TrickView>()
      .Where(t => t.Plays.Count > 0 && Trumps.EffectiveSuit(t.Plays[0].Card, trump) != trump);
    foreach (var trick in suitsLed)
    {
      var led = Trumps.EffectiveSuit(trick.Plays[0].Card, trump);
      foreach (var play in trick.Plays.Skip(1).Where(p => !seen.Contains(p) && Trumps.IsTrump(p.Card, trump)))
        say(ReactionKind.Void, play.Seat, VoidWords.For(led, language), VoidMoment + 10 * (int)play.Card.Suit + (int)play.Card.Rank);
    }
  }

  private static bool SameTrick(GameResponse before, GameResponse after) =>
    before.HandNumber == after.HandNumber && before.LastTrick is { } was && after.LastTrick is { } now
    && was.Leader == now.Leader && was.WonBy == now.WonBy && was.Plays.SequenceEqual(now.Plays);

  /// <summary>A hand just scored: set, a lone clean sweep, a turnaround in the lead, or the bidder made it.</summary>
  private static void Hand(TableView before, TableView after, Action<ReactionKind, int?, WordList, int> say)
  {
    if (!Scored(before, after))
      return;

    var hand = after.Game.LastHand!;
    var ours = hand.BiddingTeam == after.Us;
    if (hand.Points < 0)
      say(ReactionKind.Set, null, ours ? SetWords.Ours : SetWords.Theirs, HandMoment);
    else if (hand.LoneSeat is not null)
      say(ReactionKind.CleanSweep, null, ours ? CleanSweepWords.Ours : CleanSweepWords.Theirs, HandMoment);
    else
      say(ReactionKind.HandMade, hand.WinningBid.Seat, HandMadeWords.Bidder, HandMoment);

    var lead = Math.Sign(before.ScoreUs - before.ScoreThem);
    var now = Math.Sign(after.ScoreUs - after.ScoreThem);
    if (lead != 0 && now != 0 && lead != now)
      say(ReactionKind.BigSwing, null, now > 0 ? SwingWords.Ours : SwingWords.Theirs, HandMoment);
  }

  private static bool Scored(TableView before, TableView after) =>
    after.Game.LastHand is { } hand && hand.HandNumber != before.Game.LastHand?.HandNumber;

  /// <summary>The game just ended: the viewer's team won or lost.</summary>
  private static void GameOver(TableView before, TableView after, Action<ReactionKind, int?, WordList, int> say)
  {
    if (after.Stage != GameStage.Finished || before.Stage == GameStage.Finished || after.Game.Winner is not { } winner)
      return;

    if (winner == after.Us)
      say(ReactionKind.GameWon, null, GameOverWords.Won, GameMoment);
    else
      say(ReactionKind.GameLost, null, GameOverWords.Lost, GameMoment);
  }
}
