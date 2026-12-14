using System.Globalization;
using System.Text.RegularExpressions;
using Hoss.Ui.Theme;
using Hoss.UiTests.Harness;

namespace Hoss.UiTests;

/// <summary>
/// The music files: our own renders (tools/music), in both formats (Opus for Chromium and Firefox, AAC for Safari and
/// the iOS app), small enough to fetch on a phone, with the loop length hoss-music.js loops on equal to the score's.
/// </summary>
public sealed class MusicFilesShould
{
  private static string MusicDir => Path.Combine(Repository.Root(), "src", "Hoss.Ui", "wwwroot", "music");

  public static TheoryData<string> Tunes() => [.. ThemeMusic.Tunes];

  [Theory]
  [MemberData(nameof(Tunes))]
  public void ShipEachTuneAsOpusAndAac(string tune)
  {
    foreach (var ext in new[] { "ogg", "m4a" })
    {
      var file = new FileInfo(Path.Combine(MusicDir, $"{tune}.{ext}"));
      file.Exists.Should().BeTrue($"{tune}.{ext} is rendered by tools/music/render.py");
      file.Length.Should().BeInRange(150_000, 620_000, "a loop is a small download, even on a phone");
    }
  }

  [Theory]
  [MemberData(nameof(Tunes))]
  public void LoopOnTheLengthTheScoreWasRenderedTo(string tune)
  {
    var scores = File.ReadAllText(Path.Combine(Repository.Root(), "tools", "music", "scores.py"));
    var module = File.ReadAllText(Path.Combine(Repository.Root(), "src", "Hoss.Ui", "wwwroot", "hoss-music.js"));

    var scored = Regex.Match(scores, $"\"name\": \"{tune}\",\\s*\"loop_seconds\": ([0-9.]+)");
    var looped = Regex.Match(module, $"'{tune}': \\{{ loop: ([0-9.]+) \\}}");

    scored.Success.Should().BeTrue();
    looped.Success.Should().BeTrue();
    decimal.Parse(looped.Groups[1].Value, CultureInfo.InvariantCulture).Should().Be(decimal.Parse(scored.Groups[1].Value, CultureInfo.InvariantCulture));
  }

  [Fact]
  public void ShipNoOtherAudio()
  {
    Directory.EnumerateFiles(MusicDir).Select(Path.GetFileNameWithoutExtension).Distinct().Should().BeEquivalentTo(ThemeMusic.Tunes);
  }
}
