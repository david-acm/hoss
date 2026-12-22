using System.Buffers.Binary;
using System.Net;
using System.Text.RegularExpressions;
using Alba;
using Hoss.Domain;
using Hoss.Features.GetFeatures;
using Hoss.WebTests.Harness;
using Microsoft.Extensions.DependencyInjection;

namespace Hoss.WebTests.LinkPreview;

/// <summary>
/// What a shared Hoss link shows in Messages, WhatsApp and the like: the title, description and Open Graph tags of the
/// first HTML response (a link previewer runs no JavaScript). They come from the page's address alone.
/// </summary>
public sealed class LinkPreviewShould(AppFixture fixture) : IntegrationTest(fixture)
{
  private const string Picture = "https://playhoss.app/link-preview.jpg";

  /// <summary>The head of the page as served: its one title, and its meta tags by name or property.</summary>
  private sealed record Head(string Html, string Title, IReadOnlyDictionary<string, string> Tags);

  private async Task<Head> HeadOf(string path, params (string Name, string Value)[] headers)
  {
    var result = await Host.Scenario(s =>
    {
      s.Get.Url(path);
      foreach (var (name, value) in headers)
        s.WithRequestHeader(name, value);
      s.StatusCodeShouldBeOk();
    });
    var html = await result.ReadAsTextAsync();
    var head = html[..html.IndexOf("</head>", StringComparison.Ordinal)];
    var title = Regex.Matches(head, "<title>(.*?)</title>").Should().ContainSingle("the served page has one title").Which.Groups[1].Value;
    var tags = Regex.Matches(head, "<meta (?:name|property)=\"([^\"]+)\" content=\"([^\"]*)\"")
      .ToDictionary(m => m.Groups[1].Value, m => WebUtility.HtmlDecode(m.Groups[2].Value));   // a tag given twice throws
    return new(html, WebUtility.HtmlDecode(title), tags);
  }

  [Fact]
  public async Task Introduce_the_game_on_the_landing_page()
  {
    var head = await HeadOf("/");

    head.Title.Should().Be("Hoss: a card game for two teams of two");
    head.Tags["description"].Should().StartWith("Bid how many tricks your team will take");
    head.Tags["og:title"].Should().Be(head.Title);
    head.Tags["og:description"].Should().Be(head.Tags["description"]);
    head.Tags["og:type"].Should().Be("website");
    head.Tags["og:site_name"].Should().Be("Hoss");
    head.Tags["og:locale"].Should().Be("en_US");
    head.Tags["og:url"].Should().Be("https://playhoss.app/");
  }

  [Fact]
  public async Task Show_a_large_picture()
  {
    var head = await HeadOf("/");

    head.Tags["og:image"].Should().Be(Picture);
    head.Tags["og:image:type"].Should().Be("image/jpeg");
    head.Tags["og:image:width"].Should().Be("1200");
    head.Tags["og:image:height"].Should().Be("630");
    head.Tags["og:image:alt"].Should().NotBeNullOrWhiteSpace();
    head.Tags["twitter:card"].Should().Be("summary_large_image");
    head.Tags["twitter:title"].Should().Be(head.Title);
    head.Tags["twitter:description"].Should().Be(head.Tags["description"]);
    head.Tags["twitter:image"].Should().Be(Picture);
    head.Tags["twitter:image:alt"].Should().Be(head.Tags["og:image:alt"]);
  }

  /// <summary>No game is read for it: a code nobody has opened reads the same, and never as an error.</summary>
  [Theory]
  [InlineData("/games/123456")]
  [InlineData("/games/123456?playerId=2&utm=x")]
  [InlineData("/games/123456/play?playerId=2")]
  [InlineData("/games/000123456")]
  public async Task Invite_to_the_game_a_link_opens(string path)
  {
    var head = await HeadOf(path);

    head.Title.Should().Be("Join a game of Hoss");
    head.Tags["og:title"].Should().Be("Join a game of Hoss");
    head.Tags["description"].Should().StartWith("You're invited to a game of Hoss");
    head.Tags["og:url"].Should().Be("https://playhoss.app/games/123456", "the invite's own address, without who opened it");
  }

  [Fact]
  public async Task Tell_nothing_about_the_game_or_who_is_in_it()
  {
    var game = await Host.CreateGameAsync();
    var joined = await Host.JoinAsync(game, "Maximiliana", Team.NorthSouth);

    var head = await HeadOf($"/games/{game}/play?playerId={joined.PlayerId}");
    var unknown = await HeadOf("/games/999999");

    head.Html.Should().NotContain("Maximiliana").And.NotContain(joined.SeatToken).And.NotContain("playerId");
    head.Tags.Where(t => t.Key != "og:url").Should().BeEquivalentTo(unknown.Tags.Where(t => t.Key != "og:url"),
      "a game with a player in it reads like one that does not exist");
  }

  /// <summary>
  /// Azure's ingress ends TLS and forwards plain HTTP with X-Forwarded-Proto; whatever a request says its host is, the
  /// addresses are the public site's.
  /// </summary>
  [Theory]
  [InlineData("Host", "evil.example")]
  [InlineData("X-Forwarded-Host", "evil.example")]
  [InlineData("Forwarded", "host=evil.example;proto=http")]
  [InlineData("X-Forwarded-Proto", "https")]
  public async Task Name_the_public_site_whatever_host_the_request_claims(string header, string value)
  {
    var head = await HeadOf("/games/123456", (header, value));

    head.Tags["og:url"].Should().Be("https://playhoss.app/games/123456");
    head.Tags["og:image"].Should().Be(Picture);
    head.Html.Should().NotContain("evil.example");
  }

  [Fact]
  public async Task Speak_Spanish_to_a_Spanish_device_when_the_flag_is_on()
  {
    var flags = Host.Services.GetRequiredService<FeatureFlags>();
    var before = flags.All.ToDictionary(f => f.Key, f => f.Value);
    var on = new Dictionary<string, bool>(before) { [HossFeatures.Spanish] = true };
    var spanish = ("Accept-Language", "en;q=0.4, es-MX, es;q=0.9");
    try
    {
      flags.Set(on);
      var landing = await HeadOf("/", spanish);
      var invite = await HeadOf("/games/123456", spanish);
      var english = await HeadOf("/", ("Accept-Language", "en-GB, es;q=0.5"));

      landing.Title.Should().Be("Hoss: un juego de cartas para dos equipos");
      landing.Tags["og:locale"].Should().Be("es_LA");
      invite.Title.Should().Be("Únete a una partida de Hoss");
      english.Tags["og:locale"].Should().Be("en_US");
    }
    finally
    {
      flags.Set(before);
    }

    (await HeadOf("/", spanish)).Tags["og:locale"].Should().Be("en_US", "every page is English with the flag off");
  }

  /// <summary>The picture itself: a JPEG of the size the tags give, small enough for every previewer (WhatsApp's 300 KB).</summary>
  [Fact]
  public async Task Serve_the_picture_the_tags_name()
  {
    using var client = Host.Server.CreateClient();

    var response = await client.GetAsync("/link-preview.jpg");
    var bytes = await response.Content.ReadAsByteArrayAsync();

    response.StatusCode.Should().Be(HttpStatusCode.OK);
    response.Content.Headers.ContentType!.MediaType.Should().Be("image/jpeg");
    bytes.Length.Should().BeLessThan(300_000);
    SizeOf(bytes).Should().Be((1200, 630));
  }

  /// <summary>Width and height from the JPEG's start-of-frame segment.</summary>
  private static (int Width, int Height) SizeOf(byte[] jpeg)
  {
    for (var at = 2; at + 9 < jpeg.Length; at += 2 + BinaryPrimitives.ReadUInt16BigEndian(jpeg.AsSpan(at + 2)))
      if (jpeg[at + 1] is 0xC0 or 0xC1 or 0xC2)
        return (BinaryPrimitives.ReadUInt16BigEndian(jpeg.AsSpan(at + 7)), BinaryPrimitives.ReadUInt16BigEndian(jpeg.AsSpan(at + 5)));
    return default;
  }
}
