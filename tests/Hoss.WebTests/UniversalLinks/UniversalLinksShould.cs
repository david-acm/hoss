using System.Text.Json;
using Hoss.WebTests.Harness;

namespace Hoss.WebTests.UniversalLinks;

public sealed class UniversalLinksShould(AppFixture fixture) : IntegrationTest(fixture)
{
  [Fact]
  public async Task Serve_the_app_association_for_game_invitation_links()
  {
    var result = await Host.Scenario(s =>
    {
      s.Get.Url("/.well-known/apple-app-site-association");
      s.StatusCodeShouldBeOk();
      s.ContentTypeShouldBe("application/json");
    });

    using var document = JsonDocument.Parse(await result.ReadAsTextAsync());
    var detail = document.RootElement
      .GetProperty("applinks")
      .GetProperty("details")
      .EnumerateArray()
      .Single();

    detail.GetProperty("appIDs").EnumerateArray()
      .Select(value => value.GetString())
      .Should().ContainSingle("S742ZD4BF2.com.davidacm.hoss");
    detail.GetProperty("components").EnumerateArray()
      .Single()
      .GetProperty("/")
      .GetString()
      .Should().Be("/games/*");
  }
}
