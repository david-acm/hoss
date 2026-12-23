using Hoss.Domain;
using Hoss.Features;
using Hoss.Features.GetFeatures;
using Hoss.Features.Usage;
using Hoss.Telemetry;
using Hoss.WebTests.Harness;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Polecat;
using Polecat.Linq;

namespace Hoss.WebTests.Slices;

/// <summary>
/// <c>POST /api/usage</c>: a usage event from the fixed list, logged as one structured line (docs/telemetry.md) and
/// never stored. No seat token, no game.
/// </summary>
public class UsageShould(AppFixture fixture) : IntegrationTest(fixture)
{
  [Fact]
  public async Task Log_the_event_with_its_visit_and_store_nothing()
  {
    var visit = Guid.NewGuid();

    await Host.Scenario(s =>
    {
      s.Post.Json(new SendUsage(visit, UsageEvent.LearnStarted)).ToUrl(SendUsage.Route);
      s.StatusCodeShouldBe(204);
    });

    Logs.For<UsageLog>().Should().ContainSingle().Which.Properties.Should()
      .Contain("Usage", "LearnStarted").And.Contain("VisitId", visit);
    await using var session = Host.Services.GetRequiredService<IDocumentStore>().QuerySession();
    (await session.Events.QueryAllRawEvents().CountAsync()).Should().Be(0, "usage is logged, never stored");
  }

  [Fact]
  public async Task Log_the_flag_a_visit_saw()
  {
    var visit = Guid.NewGuid();

    await Host.Scenario(s =>
    {
      s.Post.Json(new SendUsage(visit, UsageEvent.FlagOff, HossFeatures.Records)).ToUrl(SendUsage.Route);
      s.StatusCodeShouldBe(204);
    });

    Logs.For<UsageLog>().Should().ContainSingle().Which.Properties.Should()
      .Contain("Usage", "FlagOff").And.Contain("Flag", HossFeatures.Records).And.Contain("VisitId", visit);
  }

  [Fact]
  public async Task Answer_400_and_log_nothing_for_a_flag_that_does_not_exist()
  {
    var result = await Host.Scenario(s =>
    {
      s.Post.Json(new SendUsage(Guid.NewGuid(), UsageEvent.FlagOn, "Ann Example")).ToUrl(SendUsage.Route);
      s.StatusCodeShouldBe(400);
      s.ContentTypeShouldBe("application/problem+json");
    });

    (await result.ReadAsJsonAsync<ProblemDetails>())!.Title.Should().Be(ProblemTitles.UnknownUsageEvent);
    Logs.For<UsageLog>().Should().BeEmpty();
  }

  [Fact]
  public async Task Answer_400_for_a_name_that_is_not_on_the_list() =>
    await ShouldRefuseTheBody("""{"visitId":"0b7e5c1d-0000-4000-8000-0000000000aa","event":"SomethingElse"}""", "Invalid JSON format");

  /// <summary>
  /// #347: a body Wolverine can't read is a 400, as it was before Wolverine 7.2 made it a 422 by default. The released app
  /// shows a 400's <c>detail</c> (<c>GameSession</c>), and every endpoint shares this setting.
  /// </summary>
  [Fact]
  public async Task Answer_400_for_a_body_that_is_not_json() =>
    await ShouldRefuseTheBody("not json", "Invalid JSON format");

  /// <summary>#347: a JSON <c>null</c> body is refused with the same status (Wolverine's <c>RejectNullRequestBodies</c>).</summary>
  [Fact]
  public async Task Answer_400_for_a_null_body() =>
    await ShouldRefuseTheBody("null", "Request body is required");

  private async Task ShouldRefuseTheBody(string body, string title)
  {
    var result = await Host.Scenario(s =>
    {
      s.Post.Text(body).ToUrl(SendUsage.Route);
      s.WithRequestHeader("Content-Type", "application/json");
      s.StatusCodeShouldBe(400);
      s.ContentTypeShouldBe("application/problem+json");
    });

    var problem = (await result.ReadAsJsonAsync<ProblemDetails>())!;
    problem.Status.Should().Be(400);
    problem.Title.Should().Be(title);
    Logs.For<UsageLog>().Should().BeEmpty();
  }

  [Fact]
  public async Task Answer_429_once_a_visit_has_sent_its_share()
  {
    var visit = Guid.NewGuid();
    for (var i = 0; i < UsageThrottle.PerVisit; i++)
      await Host.Scenario(s =>
      {
        s.Post.Json(new SendUsage(visit, UsageEvent.CoachBars)).ToUrl(SendUsage.Route);
        s.StatusCodeShouldBe(204);
      });

    var result = await Host.Scenario(s =>
    {
      s.Post.Json(new SendUsage(visit, UsageEvent.CoachBars)).ToUrl(SendUsage.Route);
      s.StatusCodeShouldBe(429);
    });

    (await result.ReadAsJsonAsync<ProblemDetails>())!.Title.Should().Be(ProblemTitles.TooManyUsageEvents);
    Logs.For<UsageLog>().Should().HaveCount(UsageThrottle.PerVisit);
  }

  [Fact]
  public async Task Need_no_seat_token() =>
    await Host.Scenario(s =>
    {
      s.WithRequestHeader(SeatToken.Header, "whatever");
      s.Post.Json(new SendUsage(Guid.NewGuid(), UsageEvent.LearnFinished)).ToUrl(SendUsage.Route);
      s.StatusCodeShouldBe(204);
    });
}
