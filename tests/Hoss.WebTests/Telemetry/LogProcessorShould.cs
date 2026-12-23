using Hoss.Domain;
using Hoss.Features.Usage;
using Hoss.Telemetry;
using Hoss.Web;
using Microsoft.Extensions.Logging;
using OpenTelemetry;
using OpenTelemetry.Logs;
using static Hoss.Domain.HossEvents;

namespace Hoss.WebTests.Telemetry;

/// <summary>
/// Milestone lines and usage events become Application Insights customEvents named <c>Hoss.&lt;Name&gt;</c>, carrying the
/// visit id where one is known (docs/telemetry.md). The name is what the dashboard and the saved queries match, so a
/// rename must be deliberate: farkle's prefix moved in a product rename with no test to notice. The lines go through a
/// real OpenTelemetry logger with the processor, as in production, and are read back after it.
/// </summary>
public sealed class LogProcessorShould : IDisposable
{
  private readonly Captured _captured = new();
  private readonly ILoggerFactory _logging;

  public LogProcessorShould() =>
    _logging = LoggerFactory.Create(logging => logging.AddOpenTelemetry(o => o.AddProcessor(new HossLogProcessor()).AddProcessor(_captured)));

  private GameMilestones Milestones => new(_logging.CreateLogger<GameMilestones>());

  [Fact]
  public void Name_a_milestone_line_after_its_milestone()
  {
    Milestones.Log("hoss-123456", new V1.GameCreated(new GameId(123456)));

    Attribute("microsoft.custom_event.name").Should().Be("Hoss.GameCreated");
  }

  [Fact]
  public void Name_a_usage_line_after_its_event_with_its_visit_as_the_session()
  {
    var visit = Guid.NewGuid();

    UsageLog.Write(_logging.CreateLogger<UsageLog>(), new SendUsage(visit, UsageEvent.LearnSkipped));

    Attribute("microsoft.custom_event.name").Should().Be("Hoss.LearnSkipped");
    Attribute("microsoft.session.id").Should().Be(visit.ToString(), "the visit is App Insights' session");
  }

  [Fact]
  public void Stamp_the_visit_of_the_request_that_wrote_the_line()
  {
    var visit = Guid.NewGuid();

    using (VisitScope.Begin(visit))
      Milestones.Log("hoss-123456", new V1.PlayerLeft(new PlayerId(2), new Seat(1)));

    Attribute("VisitId").Should().Be(visit.ToString());
    Attribute("microsoft.session.id").Should().Be(visit.ToString());
  }

  [Fact]
  public void Stamp_the_device_of_the_request_that_wrote_the_line_as_its_user()
  {
    var device = Guid.NewGuid();

    using (VisitScope.Begin(Guid.NewGuid(), device))
      Milestones.Log("hoss-123456", new V1.PlayerLeft(new PlayerId(2), new Seat(1)));

    Attribute("enduser.pseudo.id").Should().Be(device.ToString(), "Application Insights reads it as user_Id");
  }

  [Fact]
  public void Leave_a_line_written_with_no_device_without_a_user()
  {
    using (VisitScope.Begin(Guid.NewGuid()))
      Milestones.Log("hoss-123456", new V1.PlayerLeft(new PlayerId(2), new Seat(1)));

    Attribute("enduser.pseudo.id").Should().BeNull();
  }

  [Fact]
  public void Leave_a_line_written_in_no_visit_without_one()
  {
    Milestones.Log("hoss-123456", new V1.GameWon(Team.EastWest));

    Attribute("VisitId").Should().BeNull("a bot's move belongs to no visit");
    Attribute("microsoft.session.id").Should().BeNull();
  }

  [Fact]
  public void Keep_the_visit_a_line_already_names()
  {
    var named = Guid.NewGuid();
    var id = Guid.NewGuid();

    using (VisitScope.Begin(Guid.NewGuid()))
      Milestones.Log(FeedbackEvents.StreamKeyFor(id),
        new FeedbackEvents.V2.FeedbackSubmittedV2(id, "Hi", FeedbackCategory.Idea, "/", null, null, null, null, null, named));

    Attribute("microsoft.session.id").Should().Be(named.ToString());
    Attribute("microsoft.custom_event.name").Should().Be("Hoss.FeedbackSubmitted");
  }

  [Fact]
  public void Leave_other_lines_alone()
  {
    using (VisitScope.Begin(Guid.NewGuid()))
      _logging.CreateLogger("Hoss.Features.Rejection").LogInformation("Rejected {RuleBroken}", "NotYourTurn");

    Attribute("microsoft.custom_event.name").Should().BeNull();
    Attribute("VisitId").Should().BeNull();
  }

  private object? Attribute(string key) =>
    _captured.Lines.Should().ContainSingle().Subject.FirstOrDefault(a => a.Key == key).Value;

  public void Dispose() => _logging.Dispose();

  /// <summary>Keeps a copy of each line's attributes as the exporter would see them (records are pooled and reused).</summary>
  private sealed class Captured : BaseProcessor<LogRecord>
  {
    public List<List<KeyValuePair<string, object?>>> Lines { get; } = [];

    public override void OnEnd(LogRecord data) => Lines.Add([.. data.Attributes ?? []]);
  }
}
