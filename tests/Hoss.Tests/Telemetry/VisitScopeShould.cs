using Hoss.Features.Usage;
using Hoss.Telemetry;

namespace Hoss.Tests.Telemetry;

/// <summary>The visit a request runs in, and the header value it comes from.</summary>
public class VisitScopeShould
{
  private static readonly Guid First = new("0b7e5c1d-0000-4000-8000-000000000001");
  private static readonly Guid Second = new("0b7e5c1d-0000-4000-8000-000000000002");

  [Fact]
  public void Hold_the_visit_until_it_ends_then_restore_the_one_before()
  {
    using (VisitScope.Begin(First))
    {
      using (VisitScope.Begin(Second))
        VisitScope.Current.Should().Be(Second);

      VisitScope.Current.Should().Be(First);
    }

    VisitScope.Current.Should().BeNull();
  }

  [Fact]
  public async Task Flow_with_the_async_work_of_the_request()
  {
    using var scope = VisitScope.Begin(First);

    var seen = await Task.Run(() => VisitScope.Current);

    seen.Should().Be(First);
  }

  [Fact]
  public void Hold_the_device_with_the_visit_then_restore_the_ones_before()
  {
    using (VisitScope.Begin(First, Second))
    {
      VisitScope.Current.Should().Be(First);
      VisitScope.CurrentDevice.Should().Be(Second);

      using (VisitScope.Begin(Second))
        VisitScope.CurrentDevice.Should().BeNull("a visit begun without a device has none");

      VisitScope.CurrentDevice.Should().Be(Second);
    }

    VisitScope.CurrentDevice.Should().BeNull();
  }

  [Theory]
  [InlineData("0b7e5c1d-0000-4000-8000-000000000001", true)]
  [InlineData(null, false)]
  [InlineData("", false)]
  [InlineData("Ann's phone", false)]
  [InlineData("00000000-0000-0000-0000-000000000000", false)]
  public void Read_only_a_real_device_id_from_the_header(string? value, bool real) =>
    Device.Parse(value).Should().Be(real ? First : null);

  [Theory]
  [InlineData("0b7e5c1d-0000-4000-8000-000000000001", true)]
  [InlineData(null, false)]
  [InlineData("", false)]
  [InlineData("not-a-visit", false)]
  [InlineData("00000000-0000-0000-0000-000000000000", false)]
  public void Read_only_a_real_visit_from_the_header(string? value, bool real) =>
    Visit.Parse(value).Should().Be(real ? First : null);
}
