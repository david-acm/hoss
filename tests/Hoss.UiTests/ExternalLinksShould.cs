using Hoss.Ui;
using Hoss.Ui.Components;
using Hoss.Ui.Pages.Legal;
using Hoss.UiTests.Harness;
using Microsoft.Extensions.DependencyInjection;

namespace Hoss.UiTests;

/// <summary>
/// A page outside the game (GitHub, and the privacy policy and support opened from the table) opens in a new tab on the
/// web. A host with no tabs (the iOS app's web view) passes an opener, and the link goes to the system browser at the
/// site's own address instead (docs/decisions/0008-shared-contracts.md).
/// </summary>
public sealed class ExternalLinksShould : UiTest
{
  private const string GitHubIssues = "https://github.com/david-acm/hoss/issues";

  private readonly List<Uri> _opened = [];

  [Fact]
  public void Open_github_in_a_new_tab_on_the_web()
  {
    var link = Render<Support>().Find($"a[href='{GitHubIssues}']");

    link.GetAttribute("target").Should().Be("_blank");
    link.GetAttribute("rel").Should().Contain("noopener");
  }

  [Fact]
  public void Open_github_with_the_hosts_opener_when_it_has_one()
  {
    InTheApp();

    var link = Render<Support>().Find($"a[href='{GitHubIssues}']");
    link.Click();

    _opened.Should().Equal(new Uri(GitHubIssues));
    link.HasAttribute("target").Should().BeFalse("a web view has no tabs");
  }

  [Fact]
  public void Open_the_privacy_policy_from_the_table_at_the_sites_address_with_the_hosts_opener()
  {
    InTheApp();

    var links = Render<LegalLinks>(ps => ps.Add(l => l.NewTab, true));
    links.Find("a[href='https://hoss.example/privacy?from=ios']").Click();
    links.Find("a[href='https://hoss.example/support?from=ios']").Click();

    // from=ios: the site's page knows the app sent the player, so it shows no outside tip link (issue 305)
    _opened.Should().Equal(new Uri("https://hoss.example/privacy?from=ios"), new Uri("https://hoss.example/support?from=ios"));
  }

  [Fact]
  public void Leave_the_sites_pages_unmarked_on_the_web()
  {
    var links = Render<LegalLinks>(ps => ps.Add(l => l.NewTab, true));

    links.FindAll("a").Select(a => a.GetAttribute("href")).Should().Equal("/privacy", "/support");
  }

  [Fact]
  public void Keep_the_landing_pages_links_in_the_app()
  {
    InTheApp();

    var links = Render<LegalLinks>();

    links.FindAll("a").Select(a => a.GetAttribute("href")).Should().Equal("/privacy", "/support");
    links.FindAll("a[target]").Should().BeEmpty();
  }

  private void InTheApp()
  {
    var site = new Uri("https://hoss.example/");
    Services.AddSingleton(new ApiAddress(site));
    Services.AddSingleton(new ExternalLinks(site, uri =>
    {
      _opened.Add(uri);
      return Task.CompletedTask;
    }));
  }
}
