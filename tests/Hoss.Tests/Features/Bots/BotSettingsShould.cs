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
