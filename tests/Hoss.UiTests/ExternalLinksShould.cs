using Hoss.Ui.Pages.Legal;
using Hoss.UiTests.Harness;

namespace Hoss.UiTests;

/// <summary>
/// A page outside the game (GitHub, and the privacy policy and support opened from the table) opens in a new tab on the
/// web. A host with no tabs (the iOS app's web view) passes an opener, and the link goes to the system browser at the
/// site's own address instead (docs/decisions/0008-shared-contracts.md).
/// </summary>
public sealed class ExternalLinksShould : UiTest
{
  private const string GitHubIssues = "https://github.com/david-acm/hoss/issues";

  [Fact]
  public void Open_github_in_a_new_tab_on_the_web()
  {
    var link = Render<Support>().Find($"a[href='{GitHubIssues}']");

    link.GetAttribute("target").Should().Be("_blank");
    link.GetAttribute("rel").Should().Contain("noopener");
  }
}
