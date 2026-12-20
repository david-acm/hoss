using System.Globalization;
using System.Text.RegularExpressions;
using Hoss.Ui.Theme;
using Hoss.UiTests.Harness;

namespace Hoss.UiTests;

/// <summary>
/// The music files: our own renders (tools/music), in both formats (Opus for Chromium and Firefox, AAC for Safari and
/// the iOS app), small enough to fetch on a phone, with the loop length hoss-music.js loops on equal to the score's; the
/// carols played through (40 to 90 s), the same three in the module's playlists as on the page.
/// </summary>
public sealed class MusicFilesShould
{
  private static string MusicDir => Path.Combine(Repository.Root(), "src", "Hoss.Ui", "wwwroot", "music");

  public static TheoryData<string> Tunes() => [.. ThemeMusic.Tunes];

  public static TheoryData<string> Loops() => [.. ThemeMusic.Loops];

  public static TheoryData<string> Carols() => [.. ThemeMusic.Carols(SeasonStyle.Folk), .. ThemeMusic.Carols(SeasonStyle.Arcade)];

  private static string Module => File.ReadAllText(Path.Combine(Repository.Root(), "src", "Hoss.Ui", "wwwroot", "hoss-music.js"));

  [Theory]
  [MemberData(nameof(Tunes))]
  public void ShipEachTuneAsOpusAndAac(string tune)
  {
    foreach (var ext in new[] { "ogg", "m4a" })
    {
      var file = new FileInfo(Path.Combine(MusicDir, $"{tune}.{ext}"));
      file.Exists.Should().BeTrue($"{tune}.{ext} is rendered by tools/music/render.py");
      file.Length.Should().BeInRange(150_000, 700_000, "a tune is a small download, even on a phone");
    }
  }

  [Theory]
  [MemberData(nameof(Loops))]
  public void LoopOnTheLengthTheScoreWasRenderedTo(string tune)
  {
    var scores = File.ReadAllText(Path.Combine(Repository.Root(), "tools", "music", "scores.py"));
    var module = Module;

    var scored = Regex.Match(scores, $"\"name\": \"{tune}\",\\s*\"loop_seconds\": ([0-9.]+)");
    var looped = Regex.Match(module, $"'{tune}': \\{{ loop: ([0-9.]+) \\}}");

    scored.Success.Should().BeTrue();
    looped.Success.Should().BeTrue();
    decimal.Parse(looped.Groups[1].Value, CultureInfo.InvariantCulture).Should().Be(decimal.Parse(scored.Groups[1].Value, CultureInfo.InvariantCulture));
  }

  [Theory]
  [MemberData(nameof(Carols))]
  public void PlayEachCarolThroughInUnderAMinuteAndAHalf(string carol)
  {
    var seconds = OpusSeconds(Path.Combine(MusicDir, $"{carol}.ogg"));

    seconds.Should().BeInRange(40, 90, "a carol is played through once, then the next");
    Regex.IsMatch(Module, $"'{carol}': \\{{ carol: true \\}}").Should().BeTrue("the module plays it through, not as a loop");
  }

  [Theory]
  [InlineData("christmas-folk", SeasonStyle.Folk)]
  [InlineData("christmas-arcade", SeasonStyle.Arcade)]
  public void ShuffleTheSameCarolsThePageAsksFor(string playlist, SeasonStyle style)
  {
    var listed = Regex.Match(Module, $"'{playlist}': \\[([^\\]]*)\\]");

    listed.Success.Should().BeTrue();
    Regex.Matches(listed.Groups[1].Value, "'([a-z-]+)'").Select(m => m.Groups[1].Value).Should().Equal(ThemeMusic.Carols(style));
  }

  // An Ogg Opus file's length: the last page's granule position (48 kHz samples) less the header's pre-skip. Walks the
  // pages (27-byte header, its segment table, the segments) so a stray "OggS" inside the audio is never taken for one.
  private static double OpusSeconds(string path)
  {
    var bytes = File.ReadAllBytes(path);
    var preSkip = BitConverter.ToUInt16(bytes, bytes.AsSpan().IndexOf("OpusHead"u8) + 10);
    long granule = 0;
    for (var page = 0; page + 27 <= bytes.Length;)
    {
      bytes.AsSpan(page, 4).SequenceEqual("OggS"u8).Should().BeTrue("an Ogg file is a run of pages");
      granule = BitConverter.ToInt64(bytes, page + 6);
      int segments = bytes[page + 26];
      page += 27 + segments + bytes.AsSpan(page + 27, segments).ToArray().Sum(b => b);
    }
    return (granule - preSkip) / 48_000.0;
  }

  [Fact]
  public void ShipNoOtherAudio()
  {
    Directory.EnumerateFiles(MusicDir).Select(Path.GetFileNameWithoutExtension).Distinct().Should().BeEquivalentTo(ThemeMusic.Tunes);
  }
}
