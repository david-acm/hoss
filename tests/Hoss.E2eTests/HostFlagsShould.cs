using Hoss.Features.GetFeatures;

namespace Hoss.E2eTests;

/// <summary>
/// The E2E host's flags hold for as long as a test asks (<see cref="HossAppFixture"/>), whichever test switched the same
/// flag before it: the host reads them again every 30 s, and once found a flag off in the middle of a Spanish test.
/// </summary>
[Collection(nameof(E2eCollection))]
[Trait("Category", "E2E")]
public sealed class HostFlagsShould(HossAppFixture app)
{
  [Fact]
  public async Task Hold_through_a_refresh_after_another_test_switched_the_same_flag()
  {
    Func<IDisposable>[] ways = [() => app.WithFlags(HossFeatures.Spanish), () => app.WithFeature(HossFeatures.Spanish)];
    foreach (var before in ways)
    {
      foreach (var now in ways)
      {
        before().Dispose();
        using (now())
          (await app.RefreshFlagsAsync()).IsOn(HossFeatures.Spanish).Should().BeTrue();
        (await app.RefreshFlagsAsync()).IsOn(HossFeatures.Spanish).Should().BeFalse("the test is over");
      }

      before().Dispose();
      using (await app.WithFlagsAsync(HossFeatures.Spanish))
        (await app.RefreshFlagsAsync()).IsOn(HossFeatures.Spanish).Should().BeTrue();
    }
  }
}
