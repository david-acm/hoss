using Hoss.Ui.Pages.Legal;
using Hoss.UiTests.Harness;

namespace Hoss.UiTests.Legal;

/// <summary>
/// The terms of use at <c>/terms</c> (#295): plain words for a free family card game with optional tips, a draft for the
/// owner's approval whose effective date stays a visible placeholder until the owner gives it.
/// </summary>
public sealed class TermsShould : UiTest
{
  [Fact]
  public void SayHossIsFreeWithNoAccountsAdsOrPurchasesToPlay()
  {
    TextOf(Render<Terms>().Find("[data-testid=terms-free]"))
      .Should().Contain("costs nothing").And.Contain("no accounts, no ads and nothing to buy to play");
  }

  [Fact]
  public void SayATipIsOptionalBuysNothingAndWhoTakesThePayment()
  {
    var tips = TextOf(Render<Terms>().Find("[data-testid=terms-tips]"));

    tips.Should().Contain("doesn't buy features").And.Contain("Apple takes the payment")
      .And.Contain("never see your payment details");
  }

  [Fact]
  public void AskPlayersToPlayFairAndSayWhatHappensIfTheyDont()
  {
    var fair = Render<Terms>().Find("[data-testid=terms-fair]");

    fair.QuerySelectorAll("li").Should().HaveCount(4);
    TextOf(fair).Should().Contain("we may remove a name, a game or feedback");
  }

  [Fact]
  public void NameTheOperatorTheContactTheAudienceAndTheLaw()
  {
    var page = Render<Terms>();

    TextOf(page.Find("[data-testid=terms-who]")).Should().Contain(OwnerDetails.OperatorName).And.Contain(OwnerDetails.ContactEmail);
    TextOf(page.Find("[data-testid=terms-age]")).Should().Contain(OwnerDetails.Audience);
    TextOf(page.Find("[data-testid=terms-law]")).Should().Contain(OwnerDetails.Jurisdiction);
  }

  [Fact]
  public void KeepAllRightsLikeTheLicence()
  {
    TextOf(Render<Terms>().Find("[data-testid=terms-ours]")).Should().Contain("all rights are reserved").And.NotContainEquivalentOf("open source");
  }

  [Fact]
  public void SayApplesLicenceAlsoAppliesToTheAppStoreApp()
  {
    TextOf(Render<Terms>().Find("[data-testid=terms-apple]")).Should().Contain("Licensed Application End User License Agreement");
  }

  [Fact]
  public void LinkToThePrivacyPolicyAndSupport()
  {
    var page = Render<Terms>();

    page.FindAll("a[href='/privacy']").Should().NotBeEmpty();
    page.FindAll("a[href='/support']").Should().NotBeEmpty();
  }

  [Fact]
  public void BeLinkedFromTheSupportPage()
  {
    Render<Support>().FindAll("a[href='/terms']").Should().NotBeEmpty();
  }

  /// <summary>A draft until the owner approves it: the date it takes effect is theirs to give.</summary>
  [Fact]
  public void ShowTheEffectiveDateAsTheOwnersToGiveUntilGiven()
  {
    var lead = Render<Terms>().Find("p.lead");

    if (OwnerDetails.TermsEffectiveDate is null)
      TextOf(lead).Should().Contain("To be provided by the owner: date the terms take effect");
    else
      TextOf(lead).Should().Contain(OwnerDetails.TermsEffectiveDate);
  }
}
