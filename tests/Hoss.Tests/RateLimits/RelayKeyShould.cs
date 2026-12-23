using Hoss.Features.RateLimits;

namespace Hoss.Tests.RateLimits;

/// <summary>The web host's key for its own pages' calls: random per process, and only the exact key proves it.</summary>
public class RelayKeyShould
{
  [Fact]
  public void Be_long_and_different_every_time()
  {
    var keys = Enumerable.Range(0, 20).Select(_ => RelayKey.New().Value).ToList();

    keys.Should().OnlyHaveUniqueItems().And.OnlyContain(k => k.Length >= 43, "256 bits in base64url is 43 characters");
  }

  [Fact]
  public void Prove_itself()
  {
    var key = RelayKey.New();

    key.Proves(key.Value).Should().BeTrue();
  }

  [Theory]
  [InlineData(null)]
  [InlineData("")]
  [InlineData("not-the-key")]
  public void Not_prove_anything_else(string? sent) =>
    RelayKey.New().Proves(sent).Should().BeFalse();

  [Fact]
  public void Not_prove_another_processs_key() =>
    RelayKey.New().Proves(RelayKey.New().Value).Should().BeFalse();
}
