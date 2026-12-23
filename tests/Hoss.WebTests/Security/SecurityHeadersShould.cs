using Hoss.Web;
using Hoss.WebTests.Harness;
using Microsoft.AspNetCore.Http;

namespace Hoss.WebTests.Security;

/// <summary>
/// The browser security headers (#295): every response says what the page may load, that no other site may frame it,
/// not to sniff, how much of the address to pass on, which device features the game never uses, and outside
/// Development that the site is HTTPS only. The E2E test SecurityPolicyShould checks the policy blocks nothing the game loads.
/// </summary>
public sealed class SecurityHeadersShould(AppFixture fixture) : IntegrationTest(fixture)
{
  private async Task<IHeaderDictionary> HeadersOf(string path)
  {
    var result = await Host.Scenario(s =>
    {
      s.Get.Url(path);
      s.StatusCodeShouldBeOk();
    });
    return result.Context.Response.Headers;
  }

  private static string Policy(IReadOnlyList<(string Name, string Value)> headers) =>
    headers.Should().ContainSingle(h => h.Name == "Content-Security-Policy").Which.Value;

  [Fact]
  public async Task Send_them_with_a_page()
  {
    var headers = await HeadersOf("/");

    headers["X-Content-Type-Options"].ToString().Should().Be("nosniff");
    headers["X-Frame-Options"].ToString().Should().Be("DENY");
    headers["Referrer-Policy"].ToString().Should().Be("strict-origin-when-cross-origin");
    headers["Permissions-Policy"].ToString().Should().Be("camera=(), microphone=(), geolocation=(), payment=(), usb=()");
    var policy = headers["Content-Security-Policy"].ToString();
    policy.Should().Contain("default-src 'self'")
      .And.Contain("script-src 'self';")
      .And.Contain("object-src 'none'")
      .And.Contain("base-uri 'self'")
      .And.Contain("frame-ancestors 'none'");
  }

  [Fact]
  public async Task Send_them_with_the_api_and_the_health_probe_too()
  {
    (await HeadersOf("/health/live"))["X-Content-Type-Options"].ToString().Should().Be("nosniff");
    (await HeadersOf("/api/features"))["X-Frame-Options"].ToString().Should().Be("DENY");
  }

  [Fact]
  public void Let_the_page_open_its_live_connection_to_its_own_host()
  {
    Policy(SecurityHeaders.For(development: false, "playhoss.app")).Should().Contain("connect-src 'self' wss://playhoss.app;");
  }

  [Theory]
  [InlineData("evil.example; script-src *")]
  [InlineData("evil.example 'unsafe-inline'")]
  [InlineData("")]
  [InlineData(null)]
  public void Name_no_host_that_is_not_a_plain_host_name(string? host)
  {
    Policy(SecurityHeaders.For(development: false, host)).Should().Contain("connect-src 'self';");
  }

  [Fact]
  public void Let_development_reach_the_local_hot_reload()
  {
    Policy(SecurityHeaders.For(development: true, "localhost:5080"))
      .Should().Contain("connect-src 'self' wss://localhost:5080 ws://localhost:* wss://localhost:*;");
  }

  [Fact]
  public void Ask_for_https_only_outside_development()
  {
    SecurityHeaders.For(development: false, "playhoss.app")
      .Should().ContainSingle(h => h.Name == "Strict-Transport-Security").Which.Value.Should().Be("max-age=31536000");
    SecurityHeaders.For(development: true, "localhost:5080").Should().NotContain(h => h.Name == "Strict-Transport-Security");
  }
}
