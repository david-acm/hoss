using Hoss.Load;

namespace Hoss.Tests.Load;

public class TargetGuardShould
{
  [Theory]
  [InlineData("https://ca-hoss-web-prod.proudriver-b3ea80e9.centralus.azurecontainerapps.io")]
  [InlineData("https://CA-HOSS-WEB-PROD.proudriver-b3ea80e9.centralus.azurecontainerapps.io/")]
  [InlineData("https://playhoss.app")]
  [InlineData("https://www.playhoss.app/games")]
  [InlineData("https://playhoss.app.")]
  [InlineData("https://api.playhoss.app")]
  [InlineData("https://ca-hoss-web-prod2.example.net")]
  [InlineData("https://something-prod.westeurope.azurecontainerapps.io")]
  [InlineData("http://ca-hoss-web-prod.proudriver-b3ea80e9.centralus.azurecontainerapps.io")]
  public void Refuse_production(string target) =>
    TargetGuard.Refusal(target).Should().Contain("production");

  [Theory]
  [InlineData("https://ca-hoss-web-staging.example.centralus.azurecontainerapps.io")]
  [InlineData("https://ca-hoss-web-dev.example.centralus.azurecontainerapps.io")]
  [InlineData("http://localhost:5080")]
  [InlineData("http://127.0.0.1:5080/")]
  [InlineData("https://localhost:5001")]
  public void Allow_staging_dev_and_a_local_host(string target) =>
    TargetGuard.Refusal(target).Should().BeNull();

  [Theory]
  [InlineData("http://ca-hoss-web-staging.example.centralus.azurecontainerapps.io")]
  [InlineData("ftp://localhost")]
  [InlineData("localhost:5080")]
  [InlineData("")]
  [InlineData(null)]
  public void Refuse_plain_http_off_loopback_and_anything_not_an_address(string? target) =>
    TargetGuard.Refusal(target).Should().NotBeNull();

  [Fact]
  public void Exit_with_two() => TargetGuard.RefusedExitCode.Should().Be(2);
}
