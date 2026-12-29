using Hoss.Domain;
using Hoss.Features.AskPartnerCard;
using Hoss.Features.DealHand;
using Hoss.Features.GetGame;
using Hoss.Features.PlaceBid;
using Hoss.Features.PlayCard;
using Hoss.Features.SelectTrump;
using Hoss.Ui.FirstGame;
using static Hoss.Tests.Lobby;

namespace Hoss.Tests.FirstGame;

/// <summary>
/// The first game (the TapAndSee lesson) is written down on the device, so this plays every move of it through the game's own
/// deciders: each must be allowed, and the table the lesson draws must be the one the server would send the learner's seat.
/// </summary>
public sealed class FirstGameShould
{
  private const string Name = "Ann";

  private static readonly object[] FourReady =
  [
    Created,
    Joined(1, "Ada", Team.NorthSouth, 0), Joined(2, "Cleo", Team.EastWest, 1), Joined(3, Name, Team.NorthSouth, 2), Joined(4, "Bix", Team.EastWest, 3),
    Ready(1), Ready(2), Ready(3), Ready(4),
  ];

  /// <summary>Every moment of the first game, in order, with the server's game at it.</summary>
  private static IEnumerable<(FirstGameMoment Moment, HossGame Game)> Played()
  {
    var game = Given(FourReady);
    foreach (var hand in FirstGameHand.All)
    {
      var moves = 0;
      game = Move(game, DealHandDecider.Decide(new(new PlayerId(hand.Dealer + 1)), DeckFor(hand), game));
      yield return (new(hand.Number, ++moves), game);
      foreach (var (seat, bid) in hand.Bids)
      {
        game = Move(game, PlaceBidDecider.Decide(new(new PlayerId(seat + 1), bid), game, Table.AnswerTime().Seconds));
        yield return (new(hand.Number, ++moves), game);
      }
      game = Move(game, SelectTrumpDecider.Decide(new(new PlayerId(hand.Bidder + 1), hand.Trump), game));
      if (hand.SittingOut is not null)
        game = Move(game, AskPartnerCardDecider.Decide(new(new PlayerId(hand.Bidder + 1), PartnerCardRequest.Skip, null, null), game));   // the lesson leaves the swap out
      yield return (new(hand.Number, ++moves), game);
      foreach (var trick in hand.Tricks)
        for (var i = 0; i < trick.Cards.Count; i++)
        {
          game = Move(game, PlayCardDecider.Decide(new(new PlayerId(hand.SeatOf(trick.Leader, i) + 1), trick.Cards[i]), game));
          yield return (new(hand.Number, ++moves), game);
        }
    }
  }

  private static HossGame Move(HossGame game, IReadOnlyList<object> events)
  {
    events.Should().NotContain(e => e is IHossError, "every move of the first game follows the rules");
    return HossGame.Fold(game, events);
  }

  /// <summary>The deck that deals each seat its cards of <paramref name="hand"/>: one at a time from the dealer's left.</summary>
  private static IReadOnlyList<Card> DeckFor(FirstGameHand hand) =>
    [.. Enumerable.Range(0, Deck.Size).Select(i => hand.Dealt[(hand.Dealer + 1 + i) % Seat.Count][i / Seat.Count])];

  [Fact]
  public void Follow_the_rules_and_show_what_the_server_would_at_every_moment()
  {
    var moments = 0;
    foreach (var (moment, game) in Played())
    {
      moments++;
      var server = GameView.For(game, new PlayerId(FirstGameTable.Me));
      // After a Hoss everyone else is asked at once; the lesson draws them one at a time, and says nothing of the order.
      var answering = game.Stage == GameStage.Bidding && game.Bids.Any(b => b.Bid == Bid.Hoss);
      FirstGameTable.At(moment, Name).Should().BeEquivalentTo(server, o => o
        .Excluding(g => g.GameId).Excluding(g => g.Version).Excluding(g => g.History).Excluding(g => g.LastDeal)
        .Excluding(g => g.AskedSeats).Excluding(g => g.AnswerSeconds).Excluding(g => g.PartnerAsk).Excluding(g => g.NextPlays)
        .Excluding(g => g.LegalPlays).Excluding(g => g.LegalBids).Excluding(g => g.Players)
        .Excluding((FluentAssertions.Equivalency.IMemberInfo m) => answering && m.Path == nameof(GameResponse.CurrentSeat))
        .WithoutStrictOrderingFor(g => g.Hand), "at {0}", moment);
    }
    moments.Should().Be(1 + 4 + 1 + 24 + 1 + 4 + 1 + 24 + 1 + 4 + 1 + 16 + 1 + 5 + 1 + 18);
  }

  /// <summary>A held moment is the one before the server moves on, with the last bid or card already down.</summary>
  [Fact]
  public void Hold_the_last_bid_and_a_tricks_last_card_on_the_table()
  {
    foreach (var hand in FirstGameHand.All)
    {
      var bids = FirstGameTable.At(new(hand.Number, 1 + hand.Bids.Count, Held: true), Name);
      bids.Should().Match<GameResponse>(g => g.Stage == GameStage.Bidding && g.WinningBid == null && g.CurrentSeat == null && g.LegalBids.Count == 0);
      bids.Bids.Select(b => (b.Seat, b.Bid)).Should().Equal(hand.Bids);

      foreach (var (trick, i) in hand.Tricks.Select((t, i) => (t, i)))
      {
        var moves = FirstGameTable.MovesTo(hand, i + 1);
        var (before, held) = (FirstGameTable.At(new(hand.Number, moves - 1), Name), FirstGameTable.At(new(hand.Number, moves, Held: true), Name));
        held.Should().Match<GameResponse>(g => g.Stage == GameStage.Playing && g.CurrentSeat == null && g.LegalPlays.Count == 0 && g.WinningSeat == trick.Winner);
        held.CurrentTrick!.Plays.Select(p => p.Card).Should().Equal(trick.Cards);
        held.TricksTaken.Should().Be(before.TricksTaken, "it counts once it is gathered");
        held.LastTrick.Should().BeEquivalentTo(before.LastTrick);
      }
    }
  }

  [Fact]
  public void Show_every_seat_its_cards_and_tricks_as_the_server_would()
  {
    foreach (var (moment, game) in Played())
      FirstGameTable.At(moment, Name).Players.Select(p => (p.PlayerId, p.Name, p.Team, p.Seat, p.Cards, p.Tricks)).Should().Equal(
        GameView.For(game, null).Players.Select(p => (p.PlayerId, p.Name, p.Team, p.Seat, p.Cards, p.Tricks)), "at {0}", moment);
  }

  [Fact]
  public void Ask_the_learner_only_for_moves_the_server_allows()
  {
    foreach (var (moment, game) in Played())
    {
      var (lesson, server) = (FirstGameTable.At(moment, Name), GameView.For(game, new PlayerId(FirstGameTable.Me)));
      lesson.LegalPlays.Should().BeSubsetOf(server.LegalPlays, "at {0}", moment);
      lesson.LegalBids.Should().BeSubsetOf(server.LegalBids, "at {0}", moment);
    }
  }
}
