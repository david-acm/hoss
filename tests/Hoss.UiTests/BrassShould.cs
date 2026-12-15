using System.Text.RegularExpressions;

namespace Hoss.UiTests;

/// <summary>
/// Polished brass (design A) is worn in a few key places only: the live main buttons and the landing tiles take the
/// brass face and bevel, the felt a brass frame, the desktop sign brass lettering, and the seat whose turn it is the
/// ring's own colour. Each through a <c>--hoss-*</c> token, so neon (whose brass is its flat yellow) is unchanged.
/// </summary>
public sealed partial class BrassShould
{
  [Fact]
  public void FaceTheLiveMainButtonInBrassAndRingItAcrossAGap()
  {
    var rule = Rule("src/Hoss.Ui/Pages/Game.razor.css", ".actions .main:not(:disabled):not(.swap)");

    rule.Should().Contain("background: var(--hoss-brass-face)")
      .And.Contain("border-color: var(--hoss-brass-edge)")
      .And.Contain("box-shadow: var(--hoss-brass-bevel), var(--hoss-ring-live)");
  }

  [Theory]
  [InlineData("src/Hoss.Ui/Pages/Home.razor.css", ".tile.filled")]
  [InlineData("src/Hoss.Ui/Components/HandSummaryModal/HandSummaryModal.razor.css", ".main:not(:disabled)")]
  [InlineData("src/Hoss.Ui/Components/GameWon/GameWon.razor.css", ".actions .main:not(:disabled)")]
  public void FaceTheOtherMainButtonsInBrass(string file, string selector)
  {
    var rule = Rule(file, selector);

    rule.Should().Contain("background: var(--hoss-brass-face)")
      .And.Contain("border-color: var(--hoss-brass-edge)")
      .And.Contain("box-shadow: var(--hoss-brass-bevel), var(--hoss-card-shadow)");
  }

  /// <summary>
  /// The filled MudButtons (RESUME on BACK TO YOUR GAME, I'M READY, a team's JOIN): MudBlazor paints them flat in
  /// Primary unless the page reaches them through <c>::deep</c>. They keep MudBlazor's own elevation, so neon (whose
  /// brass is its flat yellow and whose bevel is empty) is unchanged.
  /// </summary>
  [Theory]
  [InlineData("src/Hoss.Ui/Pages/Home.razor.css", ".resume ::deep .main:not(:disabled)")]
  [InlineData("src/Hoss.Ui/Pages/Lobby.razor.css", ".lobby ::deep button.ready:not(:disabled)")]
  [InlineData("src/Hoss.Ui/Pages/TeamPanel.razor.css", ".team-panel ::deep .join:not(:disabled)")]
  public void FaceTheFilledMudButtonsInBrass(string file, string selector)
  {
    var rule = Rule(file, selector);

    rule.Should().Contain("background: var(--hoss-brass-face)")
      .And.Contain("box-shadow: var(--hoss-brass-bevel), var(--mud-elevation-2)");
  }

  /// <summary>
  /// The other filled buttons that act (a dialog's safe choice, SEND, INVITE, a stand-in bot's level, the reconnect
  /// banner's TRY NOW / RESUME): the brass face and bevel, and the brass edge where they have a border.
  /// </summary>
  [Theory]
  [InlineData("src/Hoss.Ui/Components/LeaveConfirm/LeaveConfirm.razor.css", ".stay")]
  [InlineData("src/Hoss.Ui/Components/LeaveGuard/LeaveGuard.razor.css", ".stay")]
  [InlineData("src/Hoss.Ui/Layout/FeedbackButton.razor.css", ".send:not(:disabled)")]
  [InlineData("src/Hoss.Ui/Components/InviteLinks/InviteLinks.razor.css", ".invite")]
  [InlineData("src/Hoss.Ui/Components/ReplaceSeat/ReplaceSeat.razor.css", ".level:not(:disabled)")]
  public void FaceTheOtherFilledButtonsInBrass(string file, string selector)
  {
    var rule = Rule(file, selector);

    rule.Should().Contain("background: var(--hoss-brass-face)")
      .And.Contain("border-color: var(--hoss-brass-edge)")
      .And.Contain("box-shadow: var(--hoss-brass-bevel)");
  }

  [Fact]
  public void FaceTheReconnectButtonsInBrass()
  {
    var rule = Rule("src/Hoss.Ui/Layout/ReconnectModal.razor.css", ".reconnect-banner button");

    rule.Should().Contain("background: var(--hoss-brass-face)").And.Contain("box-shadow: var(--hoss-brass-bevel)");
  }

  [Fact]
  public void FrameTheFeltInBrassWithoutCatchingATap()
  {
    var rule = Rule("src/Hoss.Ui/Pages/Game.razor.css", ".felt::after");

    rule.Should().Contain("background: var(--hoss-table-frame)").And.Contain("pointer-events: none");
  }

  /// <summary>The frame is beveled like the brass buttons: it catches the light on its top edge and is shaded at its foot.</summary>
  [Fact]
  public void BevelTheFeltsFrameLikeTheBrassButtons()
  {
    var rule = Rule("src/Hoss.Ui/Pages/Game.razor.css", ".felt::after");

    rule.Should().Contain("box-shadow: var(--hoss-brass-bevel)");
  }

  [Fact]
  public void LetterTheDesktopSignInBrass()
  {
    var rule = Rule("src/Hoss.Ui/Pages/Game.razor.css", ".top-logo");

    rule.Should().Contain("background: var(--hoss-brass-face)")
      .And.Contain("background-clip: text")
      .And.Contain("color: var(--hoss-clear)")
      .And.Contain("border-top: 3px double var(--hoss-brass-ink)");
  }

  [Theory]
  [InlineData("src/Hoss.Ui/Components/SeatBadge/SeatBadge.razor.css", ".seat-badge.turn")]
  [InlineData("src/Hoss.Ui/Components/StatusLine/StatusLine.razor.css", ".me.turn")]
  public void BorderTheTurnInTheRingsOwnColour(string file, string selector)
  {
    Rule(file, selector).Should().Contain("border-color: var(--hoss-ring-colour)");
  }

  /// <summary>The bodies of every rule (at any breakpoint) whose selector list is exactly <paramref name="selector"/>.</summary>
  private static string Rule(string file, string selector)
  {
    var css = File.ReadAllText(Path.Combine(RepositoryRoot(), file));
    var matches = Regex.Matches(css, $@"(?:^|[}}\n])\s*{Regex.Escape(selector)}\s*\{{(?<body>[^}}]*)\}}");
    matches.Should().NotBeEmpty($"{file} has a rule for {selector}");
    return Whitespace().Replace(string.Join(" ", matches.Select(m => m.Groups["body"].Value)), " ");
  }

  [GeneratedRegex(@"\s+")]
  private static partial Regex Whitespace();

  private static string RepositoryRoot()
  {
    for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
      if (File.Exists(Path.Combine(dir.FullName, "Hoss.sln")))
        return dir.FullName;
    throw new InvalidOperationException("Hoss.sln not found above the test output.");
  }
}
