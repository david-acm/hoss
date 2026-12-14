namespace Hoss.WebTests.AppApi;

/// <summary>
/// <c>contracts/app-api.json</c> is generated, never written by hand: it must be what <see cref="AppApiRecorder"/> records
/// from today's <c>GameSession</c>, like the committed codegen. Refresh it (and, when a build is released, the baseline)
/// with the commands in docs/decisions/0009-app-api-compatibility.md.
/// </summary>
public class AppApiContractShould
{
  /// <summary><c>HOSS_APP_API=write</c> rewrites <c>contracts/app-api.json</c> instead of comparing it.</summary>
  private static bool Writing => Environment.GetEnvironmentVariable("HOSS_APP_API") == "write";

  /// <summary><c>HOSS_APP_API_RELEASE="&lt;build&gt;"</c> records today's contract as the released baseline, named for that build.</summary>
  private static string? Releasing => Environment.GetEnvironmentVariable("HOSS_APP_API_RELEASE") is { Length: > 0 } build ? build : null;

  [Fact]
  public async Task Be_what_the_app_sends_today()
  {
    var recorded = (await AppApiRecorder.RecordAsync()).ToJson();
    if (Writing)
      await File.WriteAllTextAsync(Contracts.Current, recorded);
    if (Releasing is { } build)
      await File.WriteAllTextAsync(Contracts.Released, (AppApiContract.Read(Contracts.Current) with { Release = build }).ToJson());

    File.Exists(Contracts.Current).Should().BeTrue("contracts/app-api.json is committed (HOSS_APP_API=write writes it)");
    (await File.ReadAllTextAsync(Contracts.Current)).Should().Be(recorded,
      "contracts/app-api.json is generated from GameSession: rerun with HOSS_APP_API=write and commit it");
  }

  [Fact]
  public async Task Record_every_api_call_of_the_game_session()
  {
    var recorded = await AppApiRecorder.RecordAsync();

    recorded.Requests.SelectMany(r => r.Calls).Distinct().Should().BeEquivalentTo(AppApiRecorder.ApiCalls(),
      "every GameSession call that talks to the server is driven by AppApiRecorder (composites are listed there)");
  }

  [Fact]
  public async Task Record_the_seat_token_on_every_seat_move()
  {
    var recorded = await AppApiRecorder.RecordAsync();

    recorded.Requests.Where(r => r.Route.Contains("{playerId}")).Should().NotBeEmpty()
      .And.OnlyContain(r => r.Headers.Contains("X-Hoss-Seat"));
  }

  [Fact]
  public void Name_the_released_build_in_the_baseline()
  {
    var released = AppApiContract.Read(Contracts.Released);

    released.Release.Should().NotBeNullOrWhiteSpace();
    released.Requests.Should().NotBeEmpty();
  }
}
