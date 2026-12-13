using Hoss.Ui.Pages.Legal;
using Hoss.UiTests.Harness;

namespace Hoss.UiTests.Legal;

/// <summary>One owner fact: the value once given, an unmistakable placeholder until then.</summary>
public sealed class OwnerValueShould : UiTest
{
  [Fact]
  public void MarkAMissingFactWithWhatIsMissing()
  {
    var cut = Render<OwnerValue>(p => p.Add(v => v.Value, null).Add(v => v.Label, "effective date"));

    TextOf(cut.Find("mark[data-testid=owner-placeholder]")).Should().Be("[To be provided by the owner: effective date]");
  }

  [Fact]
  public void ShowAGivenFactAsIs()
  {
    var cut = Render<OwnerValue>(p => p.Add(v => v.Value, "1 January 2027").Add(v => v.Label, "effective date"));

    cut.FindAll("[data-testid=owner-placeholder]").Should().BeEmpty();
    TextOf(cut.Find("span")).Should().Be("1 January 2027");
  }

  [Fact]
  public void LinkAGivenEmailAddress()
  {
    var cut = Render<OwnerValue>(p => p.Add(v => v.Value, "hoss@example.com").Add(v => v.Label, "contact email").Add(v => v.IsEmail, true));

    cut.Find("a").GetAttribute("href").Should().Be("mailto:hoss@example.com");
  }
}
