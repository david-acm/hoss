using Hoss.Ui;
using Hoss.WebTests.Harness;
using Microsoft.Extensions.DependencyInjection;

namespace Hoss.WebTests.ApiAddressing;

/// <summary>The real host gives its pages the <c>Api:Address</c> setting (issue 477).</summary>
public sealed class PagesApiAddressShould(AppFixture fixture) : IntegrationTest(fixture)
{
  [Fact]
  public void Come_from_the_hosts_setting() =>
    Host.Services.GetRequiredService<ApiAddress>().Base.Should().Be(new Uri("http://localhost/"));
}
