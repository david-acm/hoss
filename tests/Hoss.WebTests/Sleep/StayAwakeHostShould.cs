using Hoss.Web;
using Hoss.WebTests.Harness;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Hoss.WebTests.Sleep;

/// <summary>The real host runs <see cref="StayAwake"/>: without it a quiet table goes to sleep, and nothing else would say so.</summary>
public class StayAwakeHostShould(AppFixture fixture) : IntegrationTest(fixture)
{
  [Fact]
  public void Run_with_the_server() => Host.Services.GetServices<IHostedService>().OfType<StayAwake>().Should().ContainSingle();
}
