namespace Hoss.Ui;

/// <summary>
/// Who lets the page read the device's tilt (the season's snow, Components/Season/Snowfall). On the web the browser asks
/// the player itself, from a tap on the page's ground (wwwroot/hoss-snow.js). A host whose web view answers that question
/// for the page (the iOS app: no prompt, the tilt never leaves the device) passes <c>ask</c>: the snow calls it as it
/// starts, and the host asks for the page, which then reads the tilt with no tap and no prompt.
/// </summary>
public sealed class MotionAccess(Func<Task>? ask = null)
{
  /// <summary>The host answers the question; the page never needs a tap to ask.</summary>
  public bool Native => ask is not null;

  /// <summary>Has the host ask for the page; nothing on the web.</summary>
  public Task AskAsync() => ask is null ? Task.CompletedTask : ask();
}
