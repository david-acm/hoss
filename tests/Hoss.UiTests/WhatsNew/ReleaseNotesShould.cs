using Hoss.Features.GetFeatures;
using Hoss.Ui.WhatsNew;

namespace Hoss.UiTests.WhatsNew;

/// <summary>
/// The notes the app shows: players' only, newest first, and which of them a device has not seen yet. A device keeps
/// the ids of the newest day's notes it saw (<see cref="ReleaseNotes.SeenMark"/>), so a note added later that same day
/// still counts as new.
/// </summary>
public sealed class ReleaseNotesShould
{
  private static ReleaseNote Note(string id, string audience = "players", string? flag = null) =>
    new(id, DateOnly.ParseExact(id[..10], "yyyy-MM-dd"), $"Title of {id}", audience, ["Body."], flag);

  private static readonly ReleaseNotes Notes = new(
  [
    Note("2026-12-10-bots-wait"),
    Note("2026-12-14-celebrations"),
    Note("2026-12-12-tester-only", "testers"),
    Note("2026-12-14-brass-buttons"),
    Note("2026-12-13-leave-button"),
  ]);

  private static IEnumerable<string> Ids(IEnumerable<ReleaseNote> notes) => notes.Select(n => n.Id);

  [Fact]
  public void ListOnlyThePlayersNotesNewestFirst()
  {
    Ids(Notes.All).Should().Equal("2026-12-14-celebrations", "2026-12-14-brass-buttons", "2026-12-13-leave-button", "2026-12-10-bots-wait");
  }

  [Fact]
  public void CountEveryNoteNewOnADeviceThatHasSeenNone()
  {
    Ids(Notes.NewSince(new HashSet<string>())).Should().Equal(Ids(Notes.All));
  }

  [Fact]
  public void CountNothingNewOnceTheNewestDayWasSeen()
  {
    Notes.NewSince(new HashSet<string> { "2026-12-14-celebrations", "2026-12-14-brass-buttons" }).Should().BeEmpty();
  }

  [Fact]
  public void CountOnlyTheNotesAfterTheNewestDaySeen()
  {
    Ids(Notes.NewSince(new HashSet<string> { "2026-12-13-leave-button" })).Should().Equal("2026-12-14-celebrations", "2026-12-14-brass-buttons");
  }

  [Fact]
  public void CountANoteAddedLaterOnTheDayItSaw()
  {
    Ids(Notes.NewSince(new HashSet<string> { "2026-12-14-celebrations" })).Should().Equal("2026-12-14-brass-buttons");
  }

  [Fact]
  public void CountNothingNewWhenTheDeviceSawANewerNoteThanThisBuildHas()
  {
    Notes.NewSince(new HashSet<string> { "2026-12-20-from-a-newer-build" }).Should().BeEmpty();
  }

  [Fact]
  public void IgnoreAStoredValueThatIsNoNoteId()
  {
    Ids(Notes.NewSince(new HashSet<string> { "rubbish" })).Should().Equal(Ids(Notes.All));
  }

  [Fact]
  public void MarkTheNewestDaysNotesAsSeen()
  {
    Notes.SeenMark.Should().Be("2026-12-14-celebrations 2026-12-14-brass-buttons");
  }

  [Fact]
  public void HaveNothingToShowOrMarkWithoutNotes()
  {
    var none = new ReleaseNotes([]);

    none.All.Should().BeEmpty();
    none.NewSince(new HashSet<string>()).Should().BeEmpty();
    none.SeenMark.Should().BeEmpty();
  }

  // Notes behind a feature flag: shown only while it is on

  private static readonly ReleaseNotes Flagged = new(
  [
    Note("2026-12-14-brass-buttons"),
    Note("2026-12-15-hard-bots", flag: HossFeatures.HardBot),
    Note("2026-12-15-brass-app-icon"),
    Note("2026-12-18-later"),
  ]);

  private static FeatureFlags HardBot(bool on)
  {
    var flags = new FeatureFlags();
    flags.Set(new Dictionary<string, bool> { [HossFeatures.HardBot] = on });
    return flags;
  }

  [Fact]
  public void LeaveOutANoteWhoseFlagIsOff()
  {
    Ids(Flagged.Shown(HardBot(false)).All).Should().Equal("2026-12-18-later", "2026-12-15-brass-app-icon", "2026-12-14-brass-buttons");
  }

  [Fact]
  public void ShowANoteWhoseFlagIsOn()
  {
    Ids(Flagged.Shown(HardBot(true)).All).Should().Equal("2026-12-18-later", "2026-12-15-hard-bots", "2026-12-15-brass-app-icon", "2026-12-14-brass-buttons");
  }

  [Fact]
  public void LeaveOutANoteBehindAFlagHossDoesNotHave()
  {
    var notes = new ReleaseNotes([Note("2026-12-15-ghost", flag: "NoSuchFlag")]);

    notes.Shown(new FeatureFlags()).All.Should().BeEmpty();
  }

  [Fact]
  public void CountAHiddenNoteNewOnceItsFlagIsOnEvenAfterANewerDayWasSeen()
  {
    var seenWhileOff = Flagged.Shown(HardBot(false)).SeenMark;

    var seen = seenWhileOff.Split(' ').ToHashSet();
    Ids(Flagged.Shown(HardBot(true)).NewSince(seen)).Should().Equal("2026-12-15-hard-bots");
  }

  [Fact]
  public void MarkAFlaggedNoteSeenOnceItWasShown()
  {
    var shown = Flagged.Shown(HardBot(true));

    shown.SeenMark.Should().Be("2026-12-18-later 2026-12-15-hard-bots");
    shown.NewSince(shown.SeenMark.Split(' ').ToHashSet()).Should().BeEmpty();
  }

  [Fact]
  public void NameOnlyRealFlagsInTheRepositorysNotes()
  {
    foreach (var file in Directory.EnumerateFiles(Path.Combine(RepositoryRoot(), "release-notes"), "*.md"))
      if (ReleaseNoteParser.Parse(File.ReadAllText(file))?.Flag is { } flag)
        HossFeatures.Defaults.Should().ContainKey(flag, $"{Path.GetFileName(file)} names a flag HossFeatures defines");
  }

  [Fact]
  public void PutTheHardBotsNoteBehindItsFlag()
  {
    ReleaseNoteParser.Parse(File.ReadAllText(Path.Combine(RepositoryRoot(), "release-notes", "2026-12-15-hard-bots.md")))!.Flag
      .Should().Be(HossFeatures.HardBot);
  }

  [Fact]
  public void SkipATextThatIsNoNote()
  {
    var notes = ReleaseNotes.From(["not a note", "---\nid: 2026-12-14-a\ntitle: A\naudience: players\n---\nBody."]);

    Ids(notes.All).Should().Equal("2026-12-14-a");
  }

  [Fact]
  public void BuildInEveryPlayersNoteOfTheRepository()
  {
    var folder = Path.Combine(RepositoryRoot(), "release-notes");
    var expected = Directory.EnumerateFiles(folder, "*.md")
      .Select(f => ReleaseNoteParser.Parse(File.ReadAllText(f)))
      .Where(n => n is { ForPlayers: true })
      .Select(n => n!.Id);

    Ids(ReleaseNotes.Embedded().All).Should().BeEquivalentTo(expected).And.NotBeEmpty();
  }

  [Fact]
  public void NameEachNoteFileAfterItsId()
  {
    foreach (var file in Directory.EnumerateFiles(Path.Combine(RepositoryRoot(), "release-notes"), "*.md"))
      ReleaseNoteParser.Parse(File.ReadAllText(file))?.Id.Should().Be(Path.GetFileNameWithoutExtension(file), $"{Path.GetFileName(file)} is named after its id");
  }

  private static string RepositoryRoot()
  {
    for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
      if (File.Exists(Path.Combine(dir.FullName, "Hoss.sln")))
        return dir.FullName;
    throw new InvalidOperationException("Hoss.sln not found above the test output.");
  }
}
