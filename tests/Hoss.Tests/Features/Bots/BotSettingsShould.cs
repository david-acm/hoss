using Hoss.Domain;
using Hoss.Features.Bots;
using Microsoft.Extensions.Configuration;

namespace Hoss.Tests.Features.Bots;

public class BotSettingsShould
{
  [Fact]
  public void Wait_between_1_1_and_1_5_seconds_before_a_move_by_default()
  {
    var settings = new BotSettings();

    (settings.MoveDelayMin, settings.MoveDelayMax).Should().Be((TimeSpan.FromMilliseconds(1100), TimeSpan.FromMilliseconds(1500)));
  }

  [Fact]
  public void Wait_15_seconds_before_dealing_after_a_scored_hand_by_default() =>
    // Last trick collect (~2.2 s) + 3 s completed-hand felt dwell + 7 s HandSummaryModal.CoolDown + buffer.
    new BotSettings().DealDelay.Should().Be(TimeSpan.FromSeconds(15));

  [Fact]
  public void Wait_for_the_deal_and_a_cool_off_before_the_first_bid_by_default() =>
    // Game.razor holds the bidding for the deal (wood, the slower theme: 23 x 49 ms + 416 ms, about 1.55 s) and a 1 s
    // cool-off (StageTiming.BiddingCoolOff): the bot's thinking starts once the bidding is on screen.
    new BotSettings().FirstBidDelay.Should().Be(TimeSpan.FromMilliseconds(2600));

  [Fact]
  public void Wait_for_what_is_left_of_the_pairing_reveal_before_the_first_bid_of_a_game_by_default() =>
    // The reveal (about 2.24 s on wood) starts as the table opens; a bot dealer deals a move delay (1.1-1.5 s) later.
    new BotSettings().RevealDelay.Should().Be(TimeSpan.FromMilliseconds(1000));

  [Fact]
  public void Give_an_answer_to_a_Hoss_the_3_seconds_on_screen_and_half_a_second_for_the_network_by_default()
  {
    var settings = new BotSettings();

    BidRules.HossAnswerTime.Should().Be(TimeSpan.FromSeconds(3));
    settings.HossAnswerTime.Should().Be(TimeSpan.FromMilliseconds(3500));
    (settings.MoveDelayMax * 2).Should().BeLessThan(settings.HossAnswerTime, "a bot whose wait starts again after the person's answer is still in time");
  }

  [Fact]
  public void Bind_the_first_bid_and_reveal_delays_from_the_bots_section()
  {
    var settings = Bind(("FirstBidDelay", "00:00:00.700"), ("RevealDelay", "00:00:00.400"));

    (settings.FirstBidDelay, settings.RevealDelay).Should().Be((TimeSpan.FromMilliseconds(700), TimeSpan.FromMilliseconds(400)));
  }

  [Fact]
  public void Bind_the_move_range_from_the_bots_section()
  {
    var settings = Bind(("MoveDelayMin", "00:00:00.200"), ("MoveDelayMax", "00:00:00.300"));

    (settings.MoveDelayMin, settings.MoveDelayMax).Should().Be((TimeSpan.FromMilliseconds(200), TimeSpan.FromMilliseconds(300)));
  }

  [Fact]
  public void Treat_the_old_move_delay_as_a_fixed_delay()
  {
    var settings = Bind(("MoveDelay", "00:00:00.150"));

    (settings.MoveDelayMin, settings.MoveDelayMax).Should().Be((TimeSpan.FromMilliseconds(150), TimeSpan.FromMilliseconds(150)));
    settings.MoveDelay.Should().Be(TimeSpan.FromMilliseconds(150));
  }

  [Fact]
  public void Have_no_fixed_move_delay_while_the_range_is_open() =>
    new BotSettings().MoveDelay.Should().BeNull();

  [Fact]
  public void Bind_the_deal_delay_from_the_bots_section() =>
    Bind(("DealDelay", "00:00:02")).DealDelay.Should().Be(TimeSpan.FromSeconds(2));

  private static BotSettings Bind(params (string Key, string Value)[] values)
  {
    var configuration = new ConfigurationBuilder()
      .AddInMemoryCollection(values.Select(v => new KeyValuePair<string, string?>($"{BotSettings.Section}:{v.Key}", v.Value)))
      .Build();
    var settings = new BotSettings();
    configuration.GetSection(BotSettings.Section).Bind(settings);
    return settings;
  }
}
