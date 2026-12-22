using Hoss.Load;

namespace Hoss.Tests.Load;

public class LoadOptionsShould
{
  private static readonly string[] Required = ["--target", "https://staging.example.net", "--run-id", "r1", "--out", "out"];

  private static LoadOptions Parsed(params string[] args)
  {
    var (options, error) = LoadOptions.Parse(args);
    error.Should().BeNull();
    return options!;
  }

  private static string Refused(params string[] args)
  {
    var (options, error) = LoadOptions.Parse(args);
    options.Should().BeNull();
    return error!;
  }

  [Fact]
  public void Read_every_option()
  {
    var options = Parsed([.. Required, "--scenario", "s2", "--tables", "3", "--duration", "00:10:00", "--ramp-per-minute", "4",
      "--bot-share", "0.25", "--think", "0.5"]);

    options.Should().Be(new LoadOptions(new Uri("https://staging.example.net"), LoadScenario.S2, "r1", 3, TimeSpan.FromMinutes(10), 4, 0.25, 0.5, "out"));
  }

  [Theory]
  [InlineData("S1", 5, 5, 0, 0.5)]
  [InlineData("S2", 2, 30, 5, 0.5)]
  [InlineData("S6", 5, 20, 10, 1.0)]
  public void Default_what_is_not_given_by_scenario(string scenario, int tables, int minutes, int ramp, double botShare)
  {
    var options = Parsed([.. Required, "--scenario", scenario]);

    options.Should().Be(new LoadOptions(new Uri("https://staging.example.net"), Enum.Parse<LoadScenario>(scenario), "r1", tables,
      TimeSpan.FromMinutes(minutes), ramp, botShare, 1.0, "out"));
  }

  [Theory]
  [InlineData("90s", 90)]
  [InlineData("5m", 300)]
  [InlineData("1h", 3600)]
  [InlineData("00:02:30", 150)]
  public void Read_a_duration_as_a_time_span_or_with_a_unit(string text, int seconds) =>
    Parsed([.. Required, "--scenario", "S1", "--duration", text]).Duration.Should().Be(TimeSpan.FromSeconds(seconds));

  [Theory]
  [InlineData("--target")]
  [InlineData("--scenario")]
  [InlineData("--run-id")]
  [InlineData("--out")]
  public void Require_the_target_scenario_run_id_and_out(string missing)
  {
    var args = new List<string>([.. Required, "--scenario", "S1"]);
    var at = args.IndexOf(missing);
    args.RemoveRange(at, 2);

    Refused([.. args]).Should().Be($"{missing} is required.");
  }

  [Theory]
  [InlineData("--scenario", "S3")]
  [InlineData("--scenario", "7")]
  [InlineData("--tables", "0")]
  [InlineData("--tables", "-1")]
  [InlineData("--tables", "two")]
  [InlineData("--duration", "0s")]
  [InlineData("--duration", "soon")]
  [InlineData("--ramp-per-minute", "-2")]
  [InlineData("--bot-share", "1.5")]
  [InlineData("--bot-share", "-0.1")]
  [InlineData("--think", "-1")]
  public void Refuse_a_bad_value(string option, string value)
  {
    var args = new List<string>(Required);
    if (option != "--scenario")
      args.AddRange(["--scenario", "S1"]);
    args.AddRange([option, value]);

    Refused([.. args]).Should().StartWith(option);
  }

  [Theory]
  [InlineData("has space")]
  [InlineData("under_score")]
  [InlineData("12345678901234567")]
  public void Refuse_a_run_id_that_would_not_fit_a_player_name(string runId)
  {
    Refused("--target", "https://staging.example.net", "--scenario", "S1", "--run-id", runId, "--out", "out").Should().StartWith("--run-id");
    ("load-" + "1234567890123456" + "-999999").Length.Should().BeLessThanOrEqualTo(Hoss.Domain.PlayerName.MaxLength);
  }

  [Fact]
  public void Refuse_an_unknown_option_or_one_without_a_value()
  {
    Refused([.. Required, "--scenario", "S1", "--allow-production", "true"]).Should().Be("Unknown option '--allow-production'.");
    Refused([.. Required, "--scenario"]).Should().Be("--scenario needs a value.");
    Refused([.. Required, "--scenario", "--tables", "2"]).Should().Be("--scenario needs a value.");
  }
}
