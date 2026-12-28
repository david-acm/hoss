using System.Text.Json.Nodes;

namespace Hoss.Tests.Replay;

public class DifferencesShould
{
  private static readonly JsonNode Dealt = JsonNode.Parse("""{"stage":"Playing","trump":"Hearts","players":[{"name":"Ann","standIn":"Ada"}]}""")!;

  private static readonly IReadOnlySet<string> Kept = Differences.Fields(Dealt).ToHashSet();

  [Theory]
  [InlineData("""{"stage":"Playing","players":[{"name":"Ann"}]}""", """{"stage":"Playing","trump":"Hearts","players":[{"name":"Ann"}]}""", "trump: recorded nothing, today \"Hearts\"")]
  [InlineData("""{"players":[{"name":"Ann"}]}""", """{"players":[{"name":"Ann","standIn":"Ada"}]}""", "players[0].standIn: recorded nothing, today \"Ada\"")]
  [InlineData("""{"trump":"Hearts"}""", """{"stage":"Playing"}""", "trump: recorded \"Hearts\", today nothing")]
  public void Notice_a_field_that_should_be_empty_and_one_that_should_not(string recorded, string today, string difference) =>
    Differences.Between(JsonNode.Parse(recorded), JsonNode.Parse(today), Kept).Should().Contain(difference);

  [Fact]
  public void Let_a_field_pass_that_the_recording_version_never_had() =>
    Differences.Between(JsonNode.Parse("""{"stage":"Playing"}"""), JsonNode.Parse("""{"stage":"Playing","weather":"Snow"}"""), Kept).Should().BeEmpty();
}
