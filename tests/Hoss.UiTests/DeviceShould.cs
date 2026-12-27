using Hoss.Features.Usage;
using Hoss.Ui;
using Hoss.Ui.Layout;
using Hoss.UiTests.Harness;

namespace Hoss.UiTests;

/// <summary>
/// The device id (docs/telemetry.md#devices): a random id this browser or app makes once, keeps in <c>hoss-device</c>
/// and sends with every call from the start of each visit, so the telemetry can count distinct devices a day. Nothing
/// about the player goes into it.
/// </summary>
public sealed class DeviceShould : UiTest
{
  private static readonly Guid Kept = new("5e1f0a2b-0000-4000-8000-00000000d1ce");

  private void Stored(string value) => JSInterop.Setup<string?>("localStorage.getItem", PlayerMemory.DeviceKey).SetResult(value);

  private IEnumerable<string?> Written() =>
    JSInterop.Invocations["localStorage.setItem"].Where(i => (string?)i.Arguments[0] == PlayerMemory.DeviceKey)
      .Select(i => (string?)i.Arguments[1]);

  [Fact]
  public async Task Send_the_device_id_with_every_call_once_it_is_known()
  {
    VisitClient.UseDevice(Kept);

    await Session.CreateGameAsync();
    await ServerSettings.ReadFeaturesAsync();

    Api.Devices.Should().HaveCount(2).And.OnlyContain(d => d.Device == Kept.ToString());
  }

  [Fact]
  public async Task Send_the_id_this_device_already_keeps()
  {
    Stored(Kept.ToString());

    Render<VisitKeeper>();
    await ServerSettings.ReadFeaturesAsync();

    Api.Devices.Last().Device.Should().Be(Kept.ToString());
    JSInterop.Invocations.Should().NotContain(i => i.Identifier == "localStorage.setItem" && (string?)i.Arguments[0] == PlayerMemory.DeviceKey);
  }

  [Theory]
  [InlineData(null)]
  [InlineData("")]
  [InlineData("not-an-id")]
  public async Task Make_and_keep_a_random_id_when_the_device_has_none(string? stored)
  {
    Stored(stored!);

    var cut = Render<VisitKeeper>();

    cut.WaitForAssertion(() => Written().Should().ContainSingle());
    var made = Device.Parse(Written().Single());
    made.Should().NotBeNull().And.NotBe(VisitClient.VisitId, "the device id is not the visit's");
    await ServerSettings.ReadFeaturesAsync();
    Api.Devices.Last().Device.Should().Be(made.ToString());
  }

  [Fact]
  public void Send_the_visits_usage_events_with_the_device()
  {
    Stored(Kept.ToString());
    JSInterop.Setup<string?>("localStorage.getItem", PlayerMemory.WayInKey).SetResult("bots");

    var cut = Render<VisitKeeper>();

    cut.WaitForAssertion(() => Api.Usage.Should().Equal(("LastWayBots", null)));
    Api.Devices.Single(d => d.PathAndQuery == SendUsage.Route).Device.Should().Be(Kept.ToString());
  }

  [Fact]
  public async Task Send_no_device_id_before_one_is_known()
  {
    await ServerSettings.ReadFeaturesAsync();

    Api.Devices.Should().ContainSingle().Which.Device.Should().BeNull();
  }
}
