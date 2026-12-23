using Hoss.Telemetry;
using OpenTelemetry;
using OpenTelemetry.Logs;

namespace Hoss.Web;

/// <summary>
/// Turns Hoss's milestone lines (<see cref="GameMilestones"/>) and usage events (<see cref="UsageLog"/>) into Application
/// Insights customEvents named <c>Hoss.&lt;Milestone&gt;</c> / <c>Hoss.&lt;Usage&gt;</c> (the Azure Monitor exporter makes a
/// log with <c>microsoft.custom_event.name</c> a customEvent), and stamps them with their visit: the line's own
/// <c>VisitId</c>, else the visit of the request that wrote it (<see cref="VisitScope"/>), as both <c>VisitId</c> and
/// <c>microsoft.session.id</c> (App Insights' <c>session_Id</c>), and with the request's device as <c>enduser.pseudo.id</c>
/// (App Insights' <c>user_Id</c>). Other lines pass untouched. The core keeps writing plain
/// <c>ILogger</c> lines; this mapping lives in the host, as in farkle's <c>DomainEventLogProcessor</c> (docs/telemetry.md).
/// </summary>
public sealed class HossLogProcessor : BaseProcessor<LogRecord>
{
  public const string CustomEventName = "microsoft.custom_event.name";

  private static readonly string Milestones = typeof(GameMilestones).FullName!;
  private static readonly string Usage = typeof(UsageLog).FullName!;

  public override void OnEnd(LogRecord data)
  {
    var nameKey = data.CategoryName == Milestones ? "Milestone" : data.CategoryName == Usage ? "Usage" : null;
    if (nameKey is null || data.Attributes is not { } attributes)
      return;

    string? name = null;
    object? visit = null;
    var named = false;
    foreach (var (key, value) in attributes)
    {
      if (key == nameKey)
        name = value?.ToString();
      else if (key == "VisitId")
        visit = value;
      else if (key == CustomEventName)
        named = true;
    }

    var stamped = new List<KeyValuePair<string, object?>>(attributes);
    if (!named && name is not null)
      stamped.Add(new(CustomEventName, $"Hoss.{name}"));
    if (visit is null && VisitScope.Current is { } current)
    {
      visit = current;
      stamped.RemoveAll(a => a.Key == "VisitId");
      stamped.Add(new("VisitId", current.ToString()));
    }

    if (visit is not null)
      stamped.Add(new(Tags.SessionId, visit.ToString()));
    if (VisitScope.CurrentDevice is { } device)
      stamped.Add(new(Tags.UserId, device.ToString()));
    data.Attributes = stamped;
  }
}
