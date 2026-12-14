using Hoss.WebTests.Harness;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Xunit.Abstractions;

namespace Hoss.WebTests.AppApi;

/// <summary>
/// The App API compatibility check on the real host's route table (docs/decisions/0009-app-api-compatibility.md): the
/// released app build's requests against today's server. While <c>contracts/app-live</c> says off it only reports; CI's
/// "App API compatibility" step publishes the report (<c>APP_API_REPORT</c>).
/// </summary>
[Collection(nameof(IntegrationCollection))]
public class AppApiCheckShould(AppFixture fixture, ITestOutputHelper output)
{
  private ServerApi Server => ServerApi.From(fixture.Host.Services.GetRequiredService<EndpointDataSource>());

  [Fact]
  public void Keep_every_request_of_the_released_app_working_once_the_app_is_live()
  {
    var released = AppApiContract.Read(Contracts.Released);
    var verdict = AppApiCompatibility.Judge(AppApiCompatibility.Check(released, Server),
      AppApiSwitchFile.Parse(File.ReadAllText(Contracts.Switch)), released.Release ?? "no build named");

    output.WriteLine(verdict.Report);
    if (Environment.GetEnvironmentVariable("APP_API_REPORT") is { Length: > 0 } report)
      File.WriteAllText(report, verdict.Report);
    verdict.Fails.Should().BeFalse(verdict.Report);
  }

  [Fact]
  public void Serve_every_request_the_app_sends_today()
  {
    // The website and the app are built from the same Hoss.Ui: today's requests always work, switch or not.
    AppApiCompatibility.Check(AppApiContract.Read(Contracts.Current), Server).Should().BeEmpty();
  }

  [Fact]
  public void Read_the_seat_guards_header_as_required_on_seat_moves()
  {
    // So a header check is never vacuous: SeatGuard's and DealHand's own Before turn a request away without the token.
    var server = Server;

    server.Routes.Single(r => r.Method == "POST" && r.Route.EndsWith("/players/{playerId:int}/bots")).Headers
      .Should().ContainSingle().Which.Should().Be(new ServerParam("X-Hoss-Seat", Required: true));
    server.Routes.Single(r => r.Method == "POST" && r.Route.EndsWith("/hands")).Headers
      .Should().ContainSingle().Which.Should().Be(new ServerParam("X-Hoss-Seat", Required: true));
    server.Routes.Single(r => r.Method == "GET" && r.Route == "/api/games/{gameId:int}").Headers
      .Should().ContainSingle().Which.Should().Be(new ServerParam("X-Hoss-Seat", Required: false));
  }
}
