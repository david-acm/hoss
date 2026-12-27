using System.Text.Json.Nodes;

namespace Hoss.Tests.Replay;

/// <summary>Records this version's samples, once per release (README.md beside the samples has the command).</summary>
public class RecordSamplesShould
{
  /// <summary><c>HOSS_RECORD_GAMES="&lt;release&gt;"</c> writes today's samples to <c>Samples/&lt;release&gt;</c>.</summary>
  private static string? Release => Environment.GetEnvironmentVariable("HOSS_RECORD_GAMES") is { Length: > 0 } release ? release : null;

  [Fact]
  public void Write_this_versions_games_when_asked()
  {
    if (Release is not { } release)
      return;

    var folder = Path.Join(Samples.Folder, release);
    Directory.CreateDirectory(folder);
    foreach (var (name, sample) in new SampleRecorder(release, Environment.GetEnvironmentVariable("HOSS_RECORD_COMMIT") ?? "").Record())
      File.WriteAllText(Path.Join(folder, $"{name}.json"), sample.ToText());
  }

  [Fact]
  public void Read_back_what_it_writes()
  {
    // The quick samples of this version, not written anywhere: the recorder keeps working between releases.
    var samples = new SampleRecorder("now", "none", seeds: 200).Record().Take(4).ToList();

    samples.Select(s => s.Name).Should().Contain(["feedback-bug", "stopped-at-a-hoss"]);
    foreach (var (_, sample) in samples)
    {
      var read = StoredSample.Parse(sample.ToText());
      read.Events.Select(e => (e.Save, e.Alias, e.Data)).Should().Equal(sample.Events.Select(e => (e.Save, e.Alias, e.Data)));
      read.Events.Zip(sample.Events).Should().OnlyContain(e => JsonNode.DeepEquals(e.First.State, e.Second.State));
    }
  }
}
