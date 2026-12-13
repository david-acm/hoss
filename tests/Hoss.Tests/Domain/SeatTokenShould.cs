using Hoss.Domain;
using static Hoss.Domain.HossEvents;
using static Hoss.Tests.Leaving;
using static Hoss.Tests.Lobby;
using static Hoss.Tests.Table;

namespace Hoss.Tests.Domain;

/// <summary>The seat token (docs/decisions/0005-seat-tokens.md): who may act for, and see the cards of, a seat.</summary>
public class SeatTokenShould
{
  private const string Token = "a-secret-seat-token";

  private static SeatedPlayer Seated(params object[] after) =>
    Given([Created, JoinedV2(1, "Ann", Team.NorthSouth, 0, SeatToken.Hash(Token)), .. after]).Player(new PlayerId(1))!;

  [Fact]
  public void Be_128_random_bits_in_base64url()
  {
    var token = SeatToken.New();

    token.Should().MatchRegex("^[A-Za-z0-9_-]{22}$");
    SeatToken.New().Should().NotBe(token);
  }

  [Fact]
  public void Hash_the_same_token_the_same_way_and_never_to_the_token_itself()
  {
    SeatToken.Hash(Token).Should().Be(SeatToken.Hash(Token)).And.NotContain(Token);
    SeatToken.Hash("another").Should().NotBe(SeatToken.Hash(Token));
  }

  [Fact]
  public void Fold_a_join_with_a_token_into_a_seat_that_keeps_its_hash() =>
    Seated().SeatTokenHash.Should().Be(SeatToken.Hash(Token));

  [Fact]
  public void Fold_a_join_stored_before_seat_tokens_into_a_seat_without_one() =>
    Given(Created, Joined(1, "Ann", Team.NorthSouth, 0)).Player(new PlayerId(1))!.SeatTokenHash.Should().BeNull();

  [Fact]
  public void Open_the_seat_to_its_token() => SeatToken.Proves(Seated(), Token).Should().BeTrue();

  [Theory]
  [InlineData(null)]
  [InlineData("")]
  [InlineData("a-guessed-token")]
  public void Keep_the_seat_closed_to_a_missing_or_wrong_token(string? token) => SeatToken.Proves(Seated(), token).Should().BeFalse();

  [Fact]
  public void Keep_the_seat_open_to_its_token_after_the_player_left_and_a_bot_took_it() =>
    SeatToken.Proves(Seated(new V1.PlayerReady(new PlayerId(1))) with { Left = true, Bot = BotLevel.Easy }, Token).Should().BeTrue();

  [Fact]
  public void Leave_a_seat_taken_before_seat_tokens_open_so_games_in_progress_keep_working() =>
    SeatToken.Proves(Given(Created, Joined(1, "Ann", Team.NorthSouth, 0)).Player(new PlayerId(1))!, token: null).Should().BeTrue();

  [Fact]
  public void Keep_a_seat_taken_before_seat_tokens_open_while_a_stand_in_bot_plays_it() =>
    SeatToken.Proves(Given([.. Bidding, Left(Cid, 2), StandIn(2, "Ada", Ann)]).Player(Cid)!, token: null).Should().BeTrue();

  [Fact]
  public void Close_a_bots_own_seat_to_every_caller() =>
    SeatToken.Proves(Given(Created, new V1.BotSeated(new PlayerId(1), "Ada", Team.NorthSouth, new Seat(0), BotLevel.Easy)).Player(new PlayerId(1))!, null)
      .Should().BeFalse();
}
