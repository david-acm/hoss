using System.Net;
using Hoss.WebTests.Harness.Chaos;
using Xunit.Sdk;

namespace Hoss.WebTests.Chaos;

/// <summary>
/// The seeded run's server-error budget (<see cref="ExploreAudit.ServerErrorsWithin"/>), checked on its own: no host, no
/// database. The first nightly run (seeds 10001-10200) failed 187 seeds here because a run with no server error at all
/// was read as a breach.
/// </summary>
public class ExploreAuditShould
{
  private static ChaosExchange Answer(HttpStatusCode status, string request = "POST /api/games/110042/players/1/bids") => new(request, status);

  [Fact]
  public void Accept_a_run_without_any_server_error() =>
    FluentActions.Invoking(() => ExploreAudit.ServerErrorsWithin([Answer(HttpStatusCode.OK), Answer(HttpStatusCode.BadRequest)], budget: 2))
      .Should().NotThrow();

  [Fact]
  public void Accept_a_run_without_any_answer_and_no_budget() =>
    FluentActions.Invoking(() => ExploreAudit.ServerErrorsWithin([], budget: 0)).Should().NotThrow();

  [Fact]
  public void Accept_database_faults_answered_with_a_503_within_the_budget() =>
    FluentActions.Invoking(() => ExploreAudit.ServerErrorsWithin(
        [Answer(HttpStatusCode.OK), Answer(HttpStatusCode.ServiceUnavailable), Answer(HttpStatusCode.ServiceUnavailable)], budget: 2))
      .Should().NotThrow();

  [Fact]
  public void Reject_a_500_on_a_game_route() =>
    FluentActions.Invoking(() => ExploreAudit.ServerErrorsWithin([Answer(HttpStatusCode.InternalServerError)], budget: 5))
      .Should().Throw<XunitException>().WithMessage("*503*");

  [Fact]
  public void Reject_more_503s_than_the_faults_injected() =>
    FluentActions.Invoking(() => ExploreAudit.ServerErrorsWithin(
        [Answer(HttpStatusCode.ServiceUnavailable), Answer(HttpStatusCode.ServiceUnavailable)], budget: 1))
      .Should().Throw<XunitException>().WithMessage("*injected faults*");

  [Fact]
  public void Leave_out_routes_outside_the_api() =>
    FluentActions.Invoking(() => ExploreAudit.ServerErrorsWithin([Answer(HttpStatusCode.InternalServerError, "GET /health/ready")], budget: 0))
      .Should().NotThrow();
}
