using Hoss.Domain;
using Hoss.Features.GetGame;
using static Hoss.Domain.HossEvents;
using static Hoss.Tests.Lobby;
using static Hoss.Tests.Leaving;
using static Hoss.Tests.Table;

namespace Hoss.Tests.Features.GetGame;

/// <summary>
/// The rules' results for the viewer's seat (docs/decisions/0010-server-sends-results.md): the cards they may play and the
/// bids they may make, in their own view only and only on their move; and the seat winning the trick so far, which is
/// public. The app shows these and computes none of them.
/// </summary>
public class GameViewResultsShould
{
  // Trick 2 of SpadesHand: Cid led KH, Dee holds 10C AC QD 10H AH and must follow hearts.
  private static readonly HossGame DeeToFollowHearts = Given([.. PlayingSpades, .. SpadesTricks(1), Played(Cid, "KH")]);

  [Fact]
  public void Give_the_viewer_on_their_move_the_cards_that_follow_the_suit_led()
  {
    GameView.For(DeeToFollowHearts, viewer: Dee).LegalPlays.Should().BeEquivalentTo(Cards("10H AH"));
  }

  [Fact]
  public void Give_every_card_when_the_viewer_cannot_follow()
  {
    // Trick 3: Dee led AC; Ann holds JC (the left bar: a trump, not a club) 9D KD KS, so no club.
    var game = Given([.. PlayingSpades, .. SpadesTricks(2), Played(Dee, "AC")]);

    GameView.For(game, viewer: Ann).LegalPlays.Should().BeEquivalentTo(Cards("JC 9D KD KS"));
  }

  [Fact]
  public void Give_the_leader_every_card_they_hold()
  {
    GameView.For(Given(PlayingSpades), viewer: Cid).LegalPlays.Should().BeEquivalentTo(FirstHands[new Seat(2)]);
  }

  [Fact]
  public void Give_no_plays_to_a_seat_whose_move_it_is_not_to_a_spectator_or_to_the_push()
  {
    GameView.For(DeeToFollowHearts, viewer: Ann).LegalPlays.Should().BeEmpty();
    GameView.For(DeeToFollowHearts, viewer: null).LegalPlays.Should().BeEmpty();
    GameView.For(DeeToFollowHearts, viewer: new PlayerId(99)).LegalPlays.Should().BeEmpty();
  }

  [Fact]
  public void Give_no_plays_to_a_viewer_who_left()
  {
    var game = Given([.. PlayingSpades, .. SpadesTricks(1), Played(Cid, "KH"), Left(Dee, 3)]);

    GameView.For(game, viewer: Dee).LegalPlays.Should().BeEmpty();
  }

  [Fact]
  public void Give_the_seats_still_to_play_the_cards_that_will_follow_the_suit_led()
  {
    GameView.For(DeeToFollowHearts, viewer: Ann).NextPlays.Should().BeEquivalentTo(Cards("JH"));
    GameView.For(DeeToFollowHearts, viewer: Bob).NextPlays.Should().BeEquivalentTo(Cards("QH"));
  }

  [Fact]
  public void Give_a_seat_still_to_play_every_card_when_it_cannot_follow()
  {
    // Trick 4: Ann led JC (the left bar: a spade); Dee holds 10C QD 10H, so no trump, and Bob is to play.
    var game = Given([.. PlayingSpades, .. SpadesTricks(3), Played(Ann, "JC")]);

    GameView.For(game, viewer: Dee).NextPlays.Should().BeEquivalentTo(Cards("10C QD 10H"));
  }

  [Fact]
  public void Give_no_next_plays_before_a_card_is_led_on_the_seats_own_move_or_once_it_has_played()
  {
    GameView.For(Given(PlayingSpades), viewer: Ann).NextPlays.Should().BeEmpty("Cid has not led yet: nothing is ruled out");
    GameView.For(Given([.. PlayingSpades, .. SpadesTricks(1)]), viewer: Ann).NextPlays.Should().BeEmpty("nor between tricks");
    GameView.For(DeeToFollowHearts, viewer: Dee).NextPlays.Should().BeEmpty("it is Dee's move: LegalPlays says it");
    GameView.For(DeeToFollowHearts, viewer: Cid).NextPlays.Should().BeEmpty("Cid has played to this trick");
  }

  [Fact]
  public void Give_no_next_plays_to_anyone_but_the_seat_itself()
  {
    GameView.For(DeeToFollowHearts, viewer: null).NextPlays.Should().BeEmpty("the push and a spectator see nobody's cards");
    GameView.For(DeeToFollowHearts, viewer: new PlayerId(99)).NextPlays.Should().BeEmpty();
    GameView.For(Given([.. PlayingSpades, .. SpadesTricks(1), Played(Cid, "KH"), Left(Ann, 0)]), viewer: Ann).NextPlays.Should().BeEmpty("Ann left");
  }

  [Fact]
  public void Give_next_plays_against_a_lone_player_but_none_to_the_partner_sitting_out()
  {
    var game = Given([.. AnnPlaysAloneSpades, Played(Ann, "JC")]);

    GameView.For(game, viewer: Dee).NextPlays.Should().BeEquivalentTo(Cards("QS"));
    GameView.For(game, viewer: Cid).NextPlays.Should().BeEmpty("Cid sits this hand out");
  }

  [Fact]
  public void Give_the_first_bidder_every_bid_but_double_hoss()
  {
    GameView.For(After(), viewer: Cid).LegalBids.Should().Equal(
      Bid.Pass, Bid.One, Bid.Two, Bid.Three, Bid.Four, Bid.Five, Bid.Six, Bid.Hoss);
  }

  [Fact]
  public void Give_only_the_bids_above_the_high_bid()
  {
    GameView.For(After(Placed(Cid, Bid.Four)), viewer: Dee).LegalBids.Should().Equal(Bid.Pass, Bid.Five, Bid.Six, Bid.Hoss);
  }

  [Fact]
  public void Make_the_dealer_bid_when_everyone_passed()
  {
    var game = After(Placed(Cid, Bid.Pass), Placed(Dee, Bid.Pass), Placed(Ann, Bid.Pass));

    GameView.For(game, viewer: Bob).LegalBids.Should().Equal(Bid.One, Bid.Two, Bid.Three, Bid.Four, Bid.Five, Bid.Six, Bid.Hoss);
  }

  [Fact]
  public void Let_everyone_else_answer_a_hoss_with_a_double_hoss()
  {
    var game = After(Placed(Cid, Bid.Two), Placed(Dee, Bid.Hoss));

    GameView.For(game, viewer: Ann).LegalBids.Should().Equal(Bid.Pass, Bid.DoubleHoss);
    GameView.For(game, viewer: Cid).LegalBids.Should().Equal([Bid.Pass, Bid.DoubleHoss], "Cid already bid Two and is asked again");
    GameView.For(game, viewer: Bob).LegalBids.Should().Equal([Bid.Pass, Bid.DoubleHoss], "the caller's partner may take it over");
    GameView.For(game, viewer: Dee).LegalBids.Should().BeEmpty("Dee called it");
  }

  /// <summary>The released apps offer a bid only to the current seat, so each player asked reads their own seat there.</summary>
  [Fact]
  public void Tell_everyone_asked_about_a_hoss_that_it_is_their_move()
  {
    var game = After(Placed(Cid, Bid.Two), Placed(Dee, Bid.Hoss));

    GameView.For(game, viewer: Ann).CurrentSeat.Should().Be(0);
    GameView.For(game, viewer: Bob).CurrentSeat.Should().Be(1);
    GameView.For(game, viewer: Cid).CurrentSeat.Should().Be(2);
    new[] { Ann, Bob, Cid, Dee }.Select(viewer => GameView.For(game, viewer).AskedSeats).Append(GameView.For(game, viewer: null).AskedSeats)
      .Should().AllSatisfy(asked => asked.Should().Equal(0, 1, 2));

    var answered = GameView.For(After(Placed(Cid, Bid.Two), Placed(Dee, Bid.Hoss), Placed(Ann, Bid.DoubleHoss)), viewer: Ann);
    (answered.CurrentSeat, answered.LegalBids.Count).Should().Be((1, 0), "Ann answered: the table waits for Bob and Cid");
    answered.AskedSeats.Should().Equal(1, 2);
  }

  /// <summary>The table's bar runs as long as the server waits: the time kept with the Hoss, the same in every view and the push.</summary>
  [Fact]
  public void Say_how_long_the_answer_to_this_Hoss_may_take()
  {
    var game = After(Placed(Cid, Bid.Two), Placed(Dee, Bid.Hoss) with { AnswerSeconds = 8 });
    int? For(HossGame state, PlayerId? viewer = null) => GameView.For(state, viewer).AnswerSeconds;

    new[] { For(game), For(game, Ann), For(game, Dee) }.Should().Equal(8, 8, 8);
    For(HossGame.Fold(game, [Placed(Ann, Bid.Pass)])).Should().Be(8, "Bob and Cid are still asked");
    For(After(Placed(Dee, Bid.Hoss))).Should().Be(3, "a Hoss stored before the time was kept with it");
    For(After(Placed(Dee, Bid.Hoss) with { AnswerSeconds = 0 })).Should().BeNull("no limit");
    For(After(Placed(Cid, Bid.Two))).Should().BeNull();
    For(HossGame.Fold(game, Hoss.Features.PlaceBid.PlaceBidDecider.TimeUp(game))).Should().BeNull("the bidding is over");
  }

  [Fact]
  public void Name_the_one_seat_asked_while_bids_go_round_and_none_outside_bidding()
  {
    GameView.For(After(Placed(Cid, Bid.Two)), viewer: null).AskedSeats.Should().Equal(3);
    GameView.For(Given(SelectingTrump), viewer: null).AskedSeats.Should().BeEmpty();
  }

  [Fact]
  public void Give_no_bids_to_a_seat_whose_bid_it_is_not_or_to_the_push()
  {
    GameView.For(After(), viewer: Dee).LegalBids.Should().BeEmpty();
    GameView.For(After(), viewer: null).LegalBids.Should().BeEmpty();
    GameView.For(Given(PlayingSpades), viewer: Cid).LegalBids.Should().BeEmpty();
  }

  [Fact]
  public void Name_the_seat_winning_the_trick_so_far_to_everyone()
  {
    var game = Given([.. PlayingSpades, .. SpadesTricks(1), Played(Cid, "KH"), Played(Dee, "AH")]);

    GameView.For(game, viewer: null).WinningSeat.Should().Be(3);
    GameView.For(game, viewer: Ann).WinningSeat.Should().Be(3);
  }

  [Fact]
  public void Name_the_leader_as_winning_once_the_first_card_is_down()
  {
    GameView.For(DeeToFollowHearts, viewer: null).WinningSeat.Should().Be(2);
  }

  [Fact]
  public void Name_a_trump_as_winning_over_the_suit_led()
  {
    // Trick 4: Ann leads JC (the left bar), Bob plays AS: the left bar beats the ace of trump.
    var game = Given([.. PlayingSpades, .. SpadesTricks(3), Played(Ann, "JC"), Played(Bob, "AS")]);

    GameView.For(game, viewer: null).WinningSeat.Should().Be(0);
  }

  [Fact]
  public void Name_no_winning_seat_before_a_card_is_down_or_outside_play()
  {
    GameView.For(Given(PlayingSpades), viewer: null).WinningSeat.Should().BeNull();
    GameView.For(After(), viewer: null).WinningSeat.Should().BeNull();
    GameView.For(Given([.. PlayingSpades, .. SpadesTricks(1)]), viewer: null).WinningSeat.Should().BeNull();
  }
}
