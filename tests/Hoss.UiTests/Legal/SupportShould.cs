using Hoss.Ui.Pages.Legal;
using Hoss.UiTests.Harness;

namespace Hoss.UiTests.Legal;

/// <summary>The support page at <c>/support</c>: how to report a problem, what to include, the rules, and who to write to.</summary>
public sealed class SupportShould : UiTest
{
  [Fact]
  public void PointToTheFeedbackButton()
  {
    TextOf(Render<Support>().Find("[data-testid=support-feedback]")).Should().Contain("feedback button");
  }

  [Fact]
  public void SayWhatAReportShouldInclude()
  {
    TextOf(Render<Support>().Find("[data-testid=support-include]")).Should().Contain("game code");
  }

  [Fact]
  public void ShowTheRulesTheGameItselfShows()
  {
    var rules = Render<Support>().Find("[data-testid=support-rules]");

    TextOf(rules.QuerySelector("[data-testid=rules]")!).Should().Contain("right bar");
    rules.QuerySelector("a[href$='docs/rules.md']").Should().NotBeNull("the full rules are linked");
  }

  [Fact]
  public void LinkToIssuesOnGitHub()
  {
    Render<Support>().FindAll("a[href='https://github.com/david-acm/hoss/issues']").Should().NotBeEmpty();
  }

  [Fact]
  public void ShowTheContactAddressOrItsPlaceholder()
  {
    TextOf(Render<Support>().Find("[data-testid=support-contact]")).Should().Contain(OwnerDetails.ContactEmailLabel);
  }

  [Fact]
  public void LinkToThePrivacyPolicy()
  {
    Render<Support>().FindAll("a[href='/privacy']").Should().NotBeEmpty();
  }
}
