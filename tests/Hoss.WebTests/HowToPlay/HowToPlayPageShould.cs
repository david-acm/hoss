using System.Net;
using System.Text.RegularExpressions;
using Alba;
using Hoss.WebTests.Harness;

namespace Hoss.WebTests.HowToPlay;

/// <summary>
/// The guide's first HTML response, all a search engine is sure to read: its words, title and description are there
/// before any script runs, in the address's language.
/// </summary>
public sealed class HowToPlayPageShould(AppFixture fixture) : IntegrationTest(fixture)
{
  private async Task<string> ServedAsync(string path)
  {
    var result = await Host.Scenario(s =>
    {
      s.Get.Url(path);
      s.WithRequestHeader("Host", "evil.example");
      s.StatusCodeShouldBeOk();
    });
    return WebUtility.HtmlDecode(await result.ReadAsTextAsync());
  }

  [Theory]
  [InlineData("/how-to-play", "en", "How to play Hoss: bidding, trump and the bars", "Hoss is a trick-taking card game", "Trump and the two bars")]
  [InlineData("/como-jugar", "es", "Cómo jugar Hoss: apuestas, trump y los bars", "Hoss es un juego de cartas", "El trump y los dos bars")]
  public async Task Carry_the_guide_its_title_and_its_description(string path, string language, string title, string description, string section)
  {
    var html = await ServedAsync(path);

    html.Should().Contain($"<html lang=\"{language}\">");
    Regex.Matches(html, "<title>(.*?)</title>").Should().ContainSingle().Which.Groups[1].Value.Should().Be(title);
    Regex.Matches(html, "<meta name=\"description\" content=\"([^\"]*)\"").Should().ContainSingle().Which.Groups[1].Value.Should().StartWith(description);
    html.Should().Contain($"<meta property=\"og:title\" content=\"{title}\"");
    html.Should().Contain($"<h2").And.Contain(section);
    html.Should().Contain("data-testid=\"card-JS\"", "the pictures of the cards are there too");
  }

  [Theory]
  [InlineData("/how-to-play")]
  [InlineData("/como-jugar")]
  public async Task Point_search_engines_at_the_public_address_of_each_language(string path)
  {
    var html = await ServedAsync(path);

    html.Should().Contain($"<link rel=\"canonical\" href=\"https://playhoss.app{path}\"");
    html.Should().Contain("<link rel=\"alternate\" hreflang=\"en\" href=\"https://playhoss.app/how-to-play\"");
    html.Should().Contain("<link rel=\"alternate\" hreflang=\"es\" href=\"https://playhoss.app/como-jugar\"");
    html.Should().NotContain("evil.example");
  }

  /// <summary>A shared link to the guide: its own title once, the game's picture, both in the address's language.</summary>
  [Theory]
  [InlineData("/how-to-play", "en_US", "The Hoss sign")]
  [InlineData("/como-jugar", "es_LA", "El letrero de Hoss")]
  public async Task Preview_a_shared_link_in_the_pages_own_language(string path, string locale, string picture)
  {
    var html = await ServedAsync(path);

    Regex.Matches(html, "property=\"og:title\"").Should().ContainSingle();
    Regex.Matches(html, "property=\"og:url\"").Should().ContainSingle();
    html.Should().Contain("<meta property=\"og:image\" content=\"https://playhoss.app/link-preview.jpg\"");
    html.Should().Contain($"<meta property=\"og:locale\" content=\"{locale}\"");
    html.Should().Contain($"<meta property=\"og:image:alt\" content=\"{picture}");
  }

  /// <summary>Only the guide is rendered ahead: a game page's session starts once, in the circuit (App.razor).</summary>
  [Theory]
  [InlineData("/")]
  [InlineData("/games/123456")]
  [InlineData("/support")]
  public async Task Leave_every_other_page_to_the_circuit(string path)
  {
    (await ServedAsync(path)).Should().Contain("<html lang=\"en\">").And.NotContain("corner-bar").And.NotContain("rel=\"canonical\"");
  }
}
