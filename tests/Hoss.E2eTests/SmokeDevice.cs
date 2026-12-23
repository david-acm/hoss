namespace Hoss.E2eTests;

/// <summary>
/// The one device id every browser of the smoke path holds (localStorage <c>hoss-device</c>, which the page sends as
/// <c>X-Hoss-Device</c>), so the live smoke run after each prod deploy is told apart from players: the launch scorecard
/// leaves its visits out (docs/telemetry/launch-scorecard.kql, issue 310; tests/scripts/telemetry-queries.test.sh keeps the
/// two the same). Against a local host it changes nothing: telemetry is off there.
/// </summary>
public static class SmokeDevice
{
  public const string Id = "e2e5e0ce-0000-4000-8000-000000000000";

  /// <summary>Every page of <paramref name="context"/> finds this device id stored before the app reads it.</summary>
  public static Task HoldAsync(IBrowserContext context) =>
    context.AddInitScriptAsync($"localStorage.setItem('hoss-device', '{Id}');");
}
