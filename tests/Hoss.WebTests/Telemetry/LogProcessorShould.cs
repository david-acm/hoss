using Hoss.Telemetry;
using Hoss.Web;
using OpenTelemetry.Logs;

namespace Hoss.WebTests.Telemetry;

/// <summary>
/// Milestone lines and usage events become Application Insights customEvents named <c>Hoss.&lt;Name&gt;</c>, carrying the
/// visit id where one is known (docs/telemetry.md). The name is what the dashboard and the saved queries match, so a
/// rename must be deliberate: farkle's prefix moved in a product rename with no test to notice.
/// </summary>
public class LogProcessorShould
{
  private const string Milestones = "Hoss.Telemetry.GameMilestones";
  private const string Usage = "Hoss.Telemetry.UsageLog";

  [Fact]
  public void Name_a_milestone_line_after_its_milestone()
  {
    var record = RecordOf(Milestones, ("Milestone", "GameCreated"), ("GameId", 123456));

    Process(record);

    Attribute(record, "microsoft.custom_event.name").Should().Be("Hoss.GameCreated");
  }

  [Fact]
  public void Name_a_usage_line_after_its_event()
  {
    var visit = Guid.NewGuid();
    var record = RecordOf(Usage, ("Usage", "LearnSkipped"), ("VisitId", visit));

    Process(record);

    Attribute(record, "microsoft.custom_event.name").Should().Be("Hoss.LearnSkipped");
    Attribute(record, "session.id").Should().Be(visit.ToString(), "the visit is App Insights' session");
  }

  [Fact]
  public void Stamp_the_visit_of_the_request_that_wrote_the_line()
  {
    var visit = Guid.NewGuid();
    var record = RecordOf(Milestones, ("Milestone", "HandDealt"), ("GameId", 123456));

    using (VisitScope.Begin(visit))
      Process(record);

    Attribute(record, "VisitId").Should().Be(visit.ToString());
    Attribute(record, "session.id").Should().Be(visit.ToString());
  }

  [Fact]
  public void Leave_a_line_written_in_no_visit_without_one()
  {
    var record = RecordOf(Milestones, ("Milestone", "HandDealt"), ("GameId", 123456));

    Process(record);

    Attribute(record, "VisitId").Should().BeNull("a bot's move belongs to no visit");
    Attribute(record, "session.id").Should().BeNull();
  }

  [Fact]
  public void Keep_the_visit_a_line_already_names()
  {
    var named = Guid.NewGuid();
    var record = RecordOf(Milestones, ("Milestone", "FeedbackSubmitted"), ("VisitId", named));

    using (VisitScope.Begin(Guid.NewGuid()))
      Process(record);

    Attribute(record, "session.id").Should().Be(named.ToString());
  }

  [Fact]
  public void Leave_other_lines_alone()
  {
    var record = RecordOf("Hoss.Features.Rejection", ("RuleBroken", "NotYourTurn"));

    using (VisitScope.Begin(Guid.NewGuid()))
      Process(record);

    record.Attributes.Should().HaveCount(1);
  }

  [Fact]
  public void Not_rename_a_line_already_named()
  {
    var record = RecordOf(Milestones, ("Milestone", "GameWon"), ("microsoft.custom_event.name", "Already.Set"));

    Process(record);

    Attribute(record, "microsoft.custom_event.name").Should().Be("Already.Set");
  }

  private static void Process(LogRecord record) => new HossLogProcessor().OnEnd(record);

  private static object? Attribute(LogRecord record, string key) =>
    record.Attributes?.FirstOrDefault(a => a.Key == key).Value;

  /// <summary>
  /// <see cref="LogRecord"/> has no public constructor and the in-memory exporter is a package this project does not
  /// reference, so it is created uninitialised (as farkle does); the processor reads only the category and attributes.
  /// </summary>
  private static LogRecord RecordOf(string category, params (string Key, object? Value)[] attributes)
  {
    var record = (LogRecord)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(LogRecord));
    record.CategoryName = category;
    record.Attributes = [.. attributes.Select(a => new KeyValuePair<string, object?>(a.Key, a.Value))];
    return record;
  }
}
