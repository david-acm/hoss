using Hoss.DataRequests;
using Hoss.Domain;
using static Hoss.Domain.HossEvents;
using static Hoss.Tests.Lobby;

namespace Hoss.Tests.DataRequests;

/// <summary>
/// The pure half of removing a name on request (docs/data-requests.md): which event is the person's join, what it is
/// masked to, what a removed name shows as, and which games are still too busy to touch without --force.
/// </summary>
public class RedactionShould
{
  private static readonly DateTimeOffset Now = new(2026, 12, 17, 12, 0, 0, TimeSpan.Zero);

  [Theory]
  [InlineData(0, "Player 1")]
  [InlineData(2, "Player 3")]
  public void Show_a_removed_name_as_the_seat_number_counted_from_one(int seat, string shown) =>
    Redaction.Placeholder(new Seat(seat), ["Ann", "Bob", "Dee"]).Should().Be(shown);

  [Fact]
  public void Show_a_removed_name_as_removed_player_when_someone_at_the_table_has_the_seat_name() =>
    Redaction.Placeholder(new Seat(2), ["Ann", "player 3", "Dee"]).Should().Be("Removed player");

  [Fact]
  public void Find_the_person_by_name_ignoring_case_and_outer_spaces() =>
    Redaction.PersonNamed(Given(FullTable), "  cid ")!.Id.Should().Be(new PlayerId(3));

  [Fact]
  public void Not_find_a_bot_by_its_name()
  {
    var game = Given(Created, Joined(1, "Ann", Team.NorthSouth, 0),
      new V1.BotSeated(new PlayerId(2), "Ada", Team.EastWest, new Seat(1), BotLevel.Easy));

    Redaction.PersonNamed(game, "Ada").Should().BeNull();
  }

  [Fact]
  public void Not_find_a_name_that_is_not_at_the_table() => Redaction.PersonNamed(Given(FullTable), "Eve").Should().BeNull();

  [Fact]
  public void Know_the_persons_join_in_either_version()
  {
    Redaction.IsJoinOf(Joined(3, "Cid", Team.NorthSouth, 2), new PlayerId(3)).Should().BeTrue();
    Redaction.IsJoinOf(JoinedV2(3, "Cid", Team.NorthSouth, 2, "HASH"), new PlayerId(3)).Should().BeTrue();
  }

  [Fact]
  public void Leave_every_other_event_alone()
  {
    Redaction.IsJoinOf(Joined(1, "Ann", Team.NorthSouth, 0), new PlayerId(3)).Should().BeFalse();
    Redaction.IsJoinOf(new V1.BotSeated(new PlayerId(3), "Ada", Team.NorthSouth, new Seat(2), BotLevel.Easy), new PlayerId(3)).Should().BeFalse();
    Redaction.IsJoinOf(Ready(3), new PlayerId(3)).Should().BeFalse();
  }

  [Fact]
  public void Mask_only_the_name_of_a_join()
  {
    Redaction.Mask(Joined(3, "Cid", Team.NorthSouth, 2), "Player 3").Should().Be(Joined(3, "Player 3", Team.NorthSouth, 2));
    Redaction.Mask(JoinedV2(3, "Cid", Team.NorthSouth, 2, "HASH"), "Player 3")
      .Should().Be(JoinedV2(3, "Player 3", Team.NorthSouth, 2, "HASH"));
  }

  [Fact]
  public void Leave_a_join_as_it_is_outside_a_removal()
  {
    Redaction.Mask(Joined(3, "Cid", Team.NorthSouth, 2), placeholder: null).Should().Be(Joined(3, "Cid", Team.NorthSouth, 2));
    Redaction.Mask(JoinedV2(3, "Cid", Team.NorthSouth, 2, "HASH"), placeholder: null)
      .Should().Be(JoinedV2(3, "Cid", Team.NorthSouth, 2, "HASH"));
  }

  [Fact]
  public void Count_a_game_not_finished_and_changed_within_the_hour_as_still_in_play() =>
    Redaction.StillInPlay(Given(FullTable), Now.AddMinutes(-59), Now).Should().BeTrue();

  [Fact]
  public void Let_a_game_quiet_for_an_hour_be_changed() =>
    Redaction.StillInPlay(Given(FullTable), Now.AddHours(-1), Now).Should().BeFalse();

  [Fact]
  public void Let_a_finished_game_be_changed_at_once()
  {
    var finished = Given([.. Table.AnnPlaysAloneSpades, new V1.HandScored(Team.NorthSouth, 12, new GameScore(31, 4)), new V1.GameWon(Team.NorthSouth)]);

    Redaction.StillInPlay(finished, Now, Now).Should().BeFalse();
  }
}
